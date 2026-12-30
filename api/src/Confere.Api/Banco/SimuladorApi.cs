using System.ComponentModel.DataAnnotations;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Confere.Dominio;
using Confere.Dominio.Pix;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Banco;

public sealed record PagarEntrada(
    [Required, StringLength(512, MinimumLength = 20)] string CopiaECola,
    [Required, StringLength(80, MinimumLength = 3)] string Pagador,
    [Range(1, 100_000_000)] long? ValorCentavos);

public sealed record PagarChaveEntrada(
    [Required, StringLength(77, MinimumLength = 5)] string Chave,
    [Required, StringLength(80, MinimumLength = 3)] string Pagador,
    [Range(1, 100_000_000)] long ValorCentavos);

public sealed record MedEntrada([Required, StringLength(32, MinimumLength = 32)] string EndToEndId, [StringLength(140)] string? Motivo);

/// <summary>O comprovante que o app do banco mostra para o cliente.</summary>
public sealed record Comprovante(string EndToEndId, long ValorCentavos, string Recebedor, string Chave, string Pagador, string Banco, DateTimeOffset Em);

public sealed record MedAberto(string IdNotificacao, string Mensagem);

/// <summary>
/// O "celular do cliente" da demonstração: um app de banco de mentira que
/// paga o QR do caixa. Ele não grava nada na loja: só manda os avisos
/// assinados para o webhook, como um banco de verdade faria.
/// </summary>
public static class SimuladorApi
{
    public const string NomeBanco = "Banco Exemplo";

    public static void MapSimulador(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/publico/banco").WithTags("Banco de mentira").RequireRateLimiting(Seguranca.LimiteSimulador);

        g.MapPost("/pagar", async (PagarEntrada e, AppDb db, FilaWebhooks fila, OpcoesSimulador opcoes, TimeProvider relogio) =>
        {
            var dados = BrCode.Ler(e.CopiaECola.Trim()) ?? throw new RegraException("Esse código Pix não é válido. Copie de novo o código da tela do caixa.");
            var valor = dados.ValorCentavos ?? e.ValorCentavos ?? throw new RegraException("Digite o valor.");
            return await PagarAsync(db, fila, opcoes, relogio, dados.Chave, dados.Txid is "***" ? null : dados.Txid, valor, e.Pagador);
        }).WithSummary("Paga um Pix copia e cola (o cliente leu o QR do caixa)");

        g.MapPost("/pagar-chave", (PagarChaveEntrada e, AppDb db, FilaWebhooks fila, OpcoesSimulador opcoes, TimeProvider relogio) =>
            PagarAsync(db, fila, opcoes, relogio, e.Chave.Trim(), null, e.ValorCentavos, e.Pagador))
            .WithSummary("Paga direto na chave da loja, sem cobrança");

        g.MapPost("/med", async (MedEntrada e, AppDb db, FilaWebhooks fila, TimeProvider relogio) =>
        {
            var codigo = Identificadores.Normalizar(e.EndToEndId);
            var r = await db.Recebimentos.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.CodigoBusca == codigo)
                ?? throw new NaoEncontradoException("Esse Pix ainda não chegou na loja.");
            if (await db.CasosMed.IgnoreQueryFilters().AnyAsync(c => c.RecebimentoId == r.Id)) throw new RegraException("Esse Pix já tem um MED aberto.");

            var idNotificacao = "MED" + Identificadores.NovoTxid()[..17];
            var motivo = string.IsNullOrWhiteSpace(e.Motivo) ? "Cliente diz que não reconhece o Pix (fraude)" : e.Motivo.Trim();
            // De propósito fora de ordem: o bloqueio sai antes da notificação.
            // O Confere guarda o bloqueio "aguardando" e aplica quando a notificação chega.
            fila.Agendar(r.LojaId, TiposEvento.MedBloqueio, new MedDados(idNotificacao, r.EndToEndId, r.ValorCentavos, null, null), 1);
            fila.Agendar(r.LojaId, TiposEvento.MedNotificacao, new MedDados(idNotificacao, r.EndToEndId, r.ValorCentavos, motivo, null), 2.5);
            fila.Agendar(r.LojaId, TiposEvento.MedDevolucao, new MedDados(idNotificacao, r.EndToEndId, r.ValorCentavos, null, null), 6);
            return new MedAberto(idNotificacao, "Pedido de devolução aberto. O banco da loja vai bloquear e devolver o dinheiro ao pagador.");
        }).WithSummary("O golpista pede o dinheiro de volta pelo MED depois de levar a mercadoria");
    }

    private static async Task<Comprovante> PagarAsync(AppDb db, FilaWebhooks fila, OpcoesSimulador opcoes, TimeProvider relogio, string chave, string? txid, long valor, string pagador)
    {
        if (valor <= 0) throw new RegraException("Digite o valor.");
        if (valor > 100_000_000) throw new RegraException("No Banco Exemplo o limite por Pix é R$ 1 milhão.");
        var loja = await db.Lojas.AsNoTracking().FirstOrDefaultAsync(l => l.ChavePix == chave)
            ?? throw new RegraException("Essa chave Pix não é de nenhuma loja do Confere.");
        var agora = relogio.GetUtcNow();
        var e2e = Identificadores.NovoEndToEnd(opcoes.Ispb, agora);
        var nome = pagador.Trim();
        fila.Agendar(loja.Id, TiposEvento.PixRecebido,
            new PixRecebidoDados(e2e, txid, valor, new PagadorDados(nome, BancoSimulado.CpfFicticio(nome), NomeBanco), agora));
        return new Comprovante(e2e, valor, loja.Nome, loja.ChavePix, nome, NomeBanco, agora);
    }
}
