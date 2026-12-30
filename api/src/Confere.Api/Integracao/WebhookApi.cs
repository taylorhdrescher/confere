using Confere.Api.Comum;
using Confere.Api.Lojas;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Integracao;

public sealed record EventoSaida(long Id, string EventoId, string Tipo, StatusEvento Status, int Tentativas, int Duplicatas, string? Erro, DateTimeOffset OcorridoEm, DateTimeOffset RecebidoEm, DateTimeOffset? ProcessadoEm)
{
    public static EventoSaida De(EventoBanco e) => new(e.Id, e.EventoId, e.Tipo, e.Status, e.Tentativas, e.Duplicatas, e.Erro, e.OcorridoEm, e.RecebidoEm, e.ProcessadoEm);
}

public sealed record IntegracaoSaida(string UrlWebhook, string SegredoFinal, DateTimeOffset SegredoTrocadoEm, IReadOnlyList<EventoSaida> Eventos, int Processados, int Aguardando, int Falharam, int Duplicatas);

public sealed record SegredoSaida(string Segredo, DateTimeOffset TrocadoEm);

public static class WebhookApi
{
    public static readonly TimeSpan Tolerancia = TimeSpan.FromMinutes(5);
    public const int CorpoMaximo = 64 * 1024;

    public static void MapWebhook(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/webhooks/banco/{publicId:guid}", async (Guid publicId, HttpRequest req, AppDb db, ContextoLoja contexto, Protecao protecao, ProcessadorEventos processador, TimeProvider relogio, CancellationToken ct) =>
        {
            if (req.ContentLength is > CorpoMaximo) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            string corpo;
            using (var leitor = new StreamReader(req.Body))
            {
                var buffer = new char[CorpoMaximo + 1];
                var lidos = await leitor.ReadBlockAsync(buffer, ct);
                if (lidos > CorpoMaximo) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
                corpo = new string(buffer, 0, lidos);
            }

            var loja = await db.Lojas.AsNoTracking().FirstOrDefaultAsync(l => l.PublicId == publicId, ct);
            // Assinatura errada e loja inexistente respondem igual: 401.
            if (loja is null || !Protecao.AssinaturaValida(protecao.Decifrar(loja.SegredoWebhookCifrado), req.Headers["Confere-Assinatura"], corpo, relogio.GetUtcNow(), Tolerancia))
            {
                return Results.Problem(statusCode: 401, title: "Assinatura inválida", detail: "Assinatura ausente, errada ou vencida.");
            }

            var envelope = Envelope.Tentar(corpo);
            if (envelope is null) return Results.Problem(statusCode: 400, title: "Aviso inválido", detail: "O corpo não está no formato esperado.");

            contexto.LojaId = loja.Id;
            var resultado = await processador.ReceberAsync(loja, envelope, corpo, ct);
            return Results.Ok(new { recebido = true, duplicado = resultado.Duplicado, status = resultado.Status.ToString() });
        })
        .RequireRateLimiting(Seguranca.LimiteWebhook)
        .WithTags("Integração")
        .WithSummary("Webhook do banco: avisos assinados com HMAC-SHA256 (cabeçalho Confere-Assinatura: t=...,v1=...)")
        .ExcludeFromDescription();

        var integracao = app.MapGroup("/api/integracao").WithTags("Integração").RequireAuthorization(Seguranca.SoDono);

        integracao.MapGet("", async (HttpContext ctx, AppDb db, Protecao protecao, IConfiguration config) =>
        {
            var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == UsuarioAtual.De(ctx.User).LojaId);
            var segredo = protecao.Decifrar(loja.SegredoWebhookCifrado);
            var eventos = await db.Eventos.AsNoTracking().OrderByDescending(e => e.RecebidoEm).ThenByDescending(e => e.Id).Take(40).ToListAsync();
            var porStatus = await db.Eventos.GroupBy(e => e.Status).Select(g => new { g.Key, Qtd = g.Count() }).ToListAsync();
            var duplicatas = await db.Eventos.SumAsync(e => e.Duplicatas);
            var baseUrl = (config["Confere:UrlPublica"] ?? "http://localhost:8092").TrimEnd('/');
            return new IntegracaoSaida(
                $"{baseUrl}/api/webhooks/banco/{loja.PublicId}", segredo[^4..], loja.SegredoTrocadoEm,
                eventos.Select(EventoSaida.De).ToList(),
                porStatus.FirstOrDefault(s => s.Key == StatusEvento.Processado)?.Qtd ?? 0,
                porStatus.FirstOrDefault(s => s.Key == StatusEvento.Aguardando)?.Qtd ?? 0,
                porStatus.FirstOrDefault(s => s.Key == StatusEvento.Falhou)?.Qtd ?? 0,
                duplicatas);
        }).WithSummary("URL do webhook, final do segredo e os últimos avisos do banco");

        integracao.MapPost("/segredo", async (HttpContext ctx, AppDb db, Protecao protecao, TimeProvider relogio) =>
        {
            var loja = await db.Lojas.FirstAsync(l => l.Id == UsuarioAtual.De(ctx.User).LojaId);
            var novo = Protecao.NovoSegredo();
            loja.SegredoWebhookCifrado = protecao.Cifrar(novo);
            loja.SegredoTrocadoEm = relogio.GetUtcNow();
            await db.SaveChangesAsync();
            // O segredo inteiro aparece só agora, uma vez.
            return new SegredoSaida(novo, loja.SegredoTrocadoEm);
        }).WithSummary("Gera um segredo novo para o webhook (o antigo para de valer)");
    }
}
