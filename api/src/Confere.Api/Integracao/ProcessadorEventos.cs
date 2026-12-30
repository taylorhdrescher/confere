using System.Text.Json;
using Confere.Api.Comum;
using Confere.Api.Devolucoes;
using Confere.Api.Lojas;
using Confere.Api.Med;
using Confere.Api.Recebimentos;
using Confere.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Integracao;

/// <summary>O que aconteceu ao tentar aplicar um aviso.</summary>
public sealed record Aplicacao(StatusEvento Status, string? Erro = null)
{
    public static readonly Aplicacao Ok = new(StatusEvento.Processado);
    public static Aplicacao Esperar(string motivo) => new(StatusEvento.Aguardando, motivo);
}

public sealed record Recepcao(bool Duplicado, StatusEvento Status);

/// <summary>
/// Recebe os avisos do banco e aplica cada um UMA vez.
///
/// 1. Guarda o aviso na caixa de entrada (id único por loja). Se o banco
///    mandar de novo, só conta a duplicata: nada é aplicado duas vezes.
/// 2. Aplica o aviso dentro de uma transação. Se ele depende de algo que
///    ainda não chegou (o bloqueio do MED antes da notificação, por
///    exemplo), fica "aguardando" e é tentado de novo depois.
/// 3. Quando um aviso é aplicado, tenta de novo os que estavam esperando.
/// </summary>
public sealed partial class ProcessadorEventos(
    AppDb db, Efeitos efeitos, Protecao protecao, RecebimentosServico recebimentos, DevolucoesServico devolucoes, MedServico med,
    Notificador notificador, TimeProvider relogio, ILogger<ProcessadorEventos> log)
{
    public static readonly TimeSpan EsperaMaxima = TimeSpan.FromHours(24);

    public async Task<Recepcao> ReceberAsync(Loja loja, Envelope envelope, string corpo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loja);
        ArgumentNullException.ThrowIfNull(envelope);
        var existente = await db.Eventos.FirstOrDefaultAsync(e => e.EventoId == envelope.Id, ct);
        if (existente is not null) return await DuplicataAsync(existente, ct);

        // O aviso fica guardado, mas sem o CPF/CNPJ inteiro de quem pagou.
        corpo = Redigir(envelope, corpo);
        envelope = Envelope.Tentar(corpo) ?? envelope;

        var evento = new EventoBanco
        {
            LojaId = loja.Id, EventoId = envelope.Id, Tipo = envelope.Tipo, Corpo = corpo, OcorridoEm = envelope.OcorridoEm,
            RecebidoEm = relogio.GetUtcNow(), Status = StatusEvento.Aguardando, EndToEndId = E2E(envelope),
        };
        db.Eventos.Add(evento);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Duas entregas do mesmo aviso ao mesmo tempo: a outra ganhou.
            db.ChangeTracker.Clear();
            var outra = await db.Eventos.FirstAsync(e => e.EventoId == envelope.Id, ct);
            return await DuplicataAsync(outra, ct);
        }

        var status = await AplicarAsync(loja, evento, envelope, ct);
        if (status == StatusEvento.Processado) await ReprocessarAsync(loja, ct);
        return new Recepcao(false, status);
    }

    /// <summary>Tenta de novo os avisos que estavam esperando, até não sobrar progresso.</summary>
    public async Task ReprocessarAsync(Loja loja, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loja);
        for (var rodada = 0; rodada < 5; rodada++)
        {
            // Só os ids: cada aviso é relido na hora, porque uma falha no meio
            // limpa o que o contexto estava acompanhando.
            var pendentes = await db.Eventos.Where(e => e.Status == StatusEvento.Aguardando)
                .OrderBy(e => e.OcorridoEm).ThenBy(e => e.Id).Select(e => e.Id).Take(100).ToListAsync(ct);
            var progresso = false;
            foreach (var id in pendentes)
            {
                var ev = await db.Eventos.FirstAsync(e => e.Id == id, ct);
                if (ev.Status != StatusEvento.Aguardando) continue;
                var envelope = Envelope.Tentar(ev.Corpo);
                if (envelope is null || relogio.GetUtcNow() - ev.RecebidoEm > EsperaMaxima)
                {
                    ev.Status = StatusEvento.Falhou;
                    ev.Erro = envelope is null ? "Aviso ilegível." : "Esperou mais de 24 h pelo que precisava.";
                    await db.SaveChangesAsync(ct);
                    continue;
                }
                if (await AplicarAsync(loja, ev, envelope, ct) == StatusEvento.Processado) progresso = true;
            }
            if (!progresso) return;
        }
    }

    private async Task<StatusEvento> AplicarAsync(Loja loja, EventoBanco evento, Envelope envelope, CancellationToken ct)
    {
        Aplicacao resultado;
        for (var vez = 1; ; vez++)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                resultado = await DespacharAsync(loja, envelope, ct);
                evento.Tentativas++;
                evento.Status = resultado.Status;
                evento.Erro = resultado.Erro;
                if (resultado.Status != StatusEvento.Aguardando) evento.ProcessadoEm = relogio.GetUtcNow();
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                break;
            }
            catch (DbUpdateConcurrencyException) when (vez < 3)
            {
                // Alguém (o caixa, outro aviso) mexeu no mesmo Pix agora: relê e aplica de novo.
                await tx.RollbackAsync(ct);
                efeitos.Descartar();
                db.ChangeTracker.Clear();
                evento = await db.Eventos.FirstAsync(e => e.Id == evento.Id, ct);
                await Task.Delay(15 * vez, ct);
            }
            catch (Exception ex) when (ex is RegraException or JsonException or DbUpdateException or ArgumentException or InvalidOperationException)
            {
                await tx.RollbackAsync(ct);
                efeitos.Descartar();
                db.ChangeTracker.Clear();
                var concorrencia = ex is DbUpdateConcurrencyException;
                resultado = concorrencia ? Aplicacao.Esperar("Conflito de concorrência; tenta de novo.") : new Aplicacao(StatusEvento.Falhou, Curto(ex.Message));
                if (!concorrencia) NaoAplicou(log, envelope.Tipo, envelope.Id, ex);
                var ev = await db.Eventos.FirstAsync(e => e.Id == evento.Id, ct);
                ev.Tentativas++;
                ev.Status = resultado.Status;
                ev.Erro = resultado.Erro;
                await db.SaveChangesAsync(ct);
                evento = ev;
                break;
            }
        }
        var saida = EventoSaida.De(evento);
        efeitos.Depois(() => notificador.ParaDono(loja.Id, "evento", saida));
        await efeitos.RodarAsync();
        return resultado.Status;
    }

    private Task<Aplicacao> DespacharAsync(Loja loja, Envelope e, CancellationToken ct) => e.Tipo switch
    {
        TiposEvento.PixRecebido => recebimentos.RegistrarPixAsync(loja, e.Ler<PixRecebidoDados>(), ct),
        TiposEvento.DevolucaoConcluida or TiposEvento.DevolucaoFalhou => devolucoes.AplicarAvisoAsync(e.Tipo, e.Ler<DevolucaoDados>(), e.OcorridoEm, ct),
        TiposEvento.MedNotificacao or TiposEvento.MedBloqueio or TiposEvento.MedDevolucao or TiposEvento.MedRejeitada or TiposEvento.MedResultado
            => med.AplicarAvisoAsync(loja, e.Tipo, e.Ler<MedDados>(), e.OcorridoEm, ct),
        _ => Task.FromResult(new Aplicacao(StatusEvento.Ignorado, "Tipo de aviso que o Confere não usa.")),
    };

    private async Task<Recepcao> DuplicataAsync(EventoBanco existente, CancellationToken ct)
    {
        existente.Duplicatas++;
        await db.SaveChangesAsync(ct);
        return new Recepcao(true, existente.Status);
    }

    /// <summary>Troca o documento do pagador por "mascarado + HMAC" antes de gravar o aviso.</summary>
    private string Redigir(Envelope e, string corpo)
    {
        if (e.Tipo != TiposEvento.PixRecebido) return corpo;
        var raiz = System.Text.Json.Nodes.JsonNode.Parse(corpo);
        if (raiz?["dados"]?["pagador"] is not System.Text.Json.Nodes.JsonObject pagador) return corpo;
        if (pagador["documentoChave"] is not null || pagador["documento"]?.GetValueKind() != JsonValueKind.String) return corpo;
        var documento = pagador["documento"]!.GetValue<string>();
        pagador["documento"] = Protecao.Mascarar(documento);
        pagador["documentoChave"] = protecao.ChavePagador(documento);
        return raiz.ToJsonString();
    }

    private static string? E2E(Envelope e) =>
        e.Dados.TryGetPropertyValue("endToEndId", out var v) && v?.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() is { Length: <= 32 } s ? s : null : null;

    private static string Curto(string msg) => msg.Length <= 300 ? msg : msg[..300];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Aviso {Tipo} {Id} não aplicado")]
    private static partial void NaoAplicou(ILogger logger, string tipo, string id, Exception ex);
}
