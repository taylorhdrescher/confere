using Confere.Api.Cobrancas;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Confere.Api.Lojas;
using Confere.Dominio.Alertas;
using Confere.Dominio.Cobrancas;
using Confere.Dominio.Pix;
using Confere.Dominio.Recebimentos;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Recebimentos;

/// <summary>O que o caixa vê de um Pix: sem documento, nome curto, sem saldo.</summary>
public sealed record RecebimentoResumo(
    long Id, string EndToEndFinal, long ValorCentavos, string Pagador, DateTimeOffset RecebidoEm, Origem Origem,
    SituacaoDinheiro Situacao, long? CobrancaId, string? Venda, bool Solto);

public sealed class RecebimentosServico(AppDb db, Protecao protecao, AlertasServico alertas, Notificador notificador, Efeitos efeitos, TimeProvider relogio)
{
    public static readonly TimeSpan JanelaDoPagador = TimeSpan.FromHours(2);

    public static RecebimentoResumo Resumo(Recebimento r)
    {
        ArgumentNullException.ThrowIfNull(r);
        return new(r.Id, r.EndToEndId[^8..], r.ValorCentavos, CobrancasApi.NomeCurto(r.PagadorNome), r.RecebidoEm, r.Origem, r.Situacao, r.CobrancaId, r.Venda, r.Solto);
    }

    /// <summary>
    /// O banco avisou que entrou um Pix. Casa com a cobrança pelo txid,
    /// procura padrões de golpe e avisa as telas (depois de gravar).
    /// </summary>
    public async Task<Aplicacao> RegistrarPixAsync(Loja loja, PixRecebidoDados d, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loja);
        ArgumentNullException.ThrowIfNull(d);
        if (!Identificadores.EndToEndValido(d.EndToEndId)) return new(StatusEvento.Falhou, "EndToEndId inválido.");
        if (d.Valor <= 0) return new(StatusEvento.Falhou, "Valor inválido.");
        // O mesmo Pix pode vir em dois avisos diferentes: a chave de verdade é o E2E.
        if (await db.Recebimentos.AnyAsync(r => r.EndToEndId == d.EndToEndId, ct)) return Aplicacao.Ok;

        var agora = relogio.GetUtcNow();
        // Normalmente o aviso já chega aqui redigido (documento mascarado + HMAC).
        var (mascarado, chavePagador) = d.Pagador.DocumentoChave is { Length: > 0 } ch
            ? (d.Pagador.Documento, ch)
            : (Protecao.Mascarar(d.Pagador.Documento), protecao.ChavePagador(d.Pagador.Documento));
        var r = Recebimento.Novo(loja.Id, d.EndToEndId, d.Txid, d.Valor, d.Pagador.Nome, mascarado, chavePagador, d.Pagador.Banco, d.RecebidoEm, agora);
        db.Recebimentos.Add(r);
        await db.SaveChangesAsync(ct);

        Cobranca? cobranca = null;
        Conciliacao? conciliacao = null;
        if (r.Txid is not null)
        {
            cobranca = await db.Cobrancas.FirstOrDefaultAsync(c => c.Txid == r.Txid, ct);
            if (cobranca is not null)
            {
                conciliacao = cobranca.Conciliar(r);
                if (conciliacao != Conciliacao.Repetido) r.LigarCobranca(cobranca.Id);
            }
        }

        var desde = r.RecebidoEm - JanelaDoPagador;
        var anteriores = await db.Recebimentos
            .Where(x => x.PagadorChave == r.PagadorChave && x.Id != r.Id && x.RecebidoEm >= desde && x.RecebidoEm <= r.RecebidoEm)
            .ToListAsync(ct);
        var recebimentosDoPagador = db.Recebimentos.Where(x => x.PagadorChave == r.PagadorChave && x.Id != r.Id).Select(x => x.Id);
        var teveMed = await db.CasosMed.AnyAsync(c => recebimentosDoPagador.Contains(c.RecebimentoId), ct);

        alertas.Criar(loja.Id, DetectorAlertas.AoReceber(r, anteriores, teveMed, conciliacao, cobranca, loja.Expediente), r.Id);
        await db.SaveChangesAsync(ct);

        var resumo = Resumo(r);
        efeitos.Depois(() => notificador.ParaLoja(loja.Id, "recebimento", resumo));
        if (cobranca is not null && conciliacao != Conciliacao.Repetido)
        {
            var saida = await CobrancasApi.SaidaAsync(db, cobranca, relogio);
            efeitos.Depois(() => notificador.ParaLoja(loja.Id, "cobranca", saida));
        }
        return Aplicacao.Ok;
    }
}
