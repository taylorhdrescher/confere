using System.ComponentModel.DataAnnotations;
using Confere.Api.Comum;
using Confere.Api.Lojas;
using Confere.Dominio.Cobrancas;
using Confere.Dominio.Pix;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Cobrancas;

public sealed record CobrancaEntrada(
    [Range(1, Cobranca.ValorMaximoCentavos)] long ValorCentavos,
    [StringLength(80)] string? Descricao,
    [Range(1, 1440)] int? ValidadeMinutos);

public sealed record CobrancaSaida(
    long Id, string Txid, long ValorCentavos, string? Descricao, StatusCobranca Status, DateTimeOffset CriadaEm, DateTimeOffset ExpiraEm,
    string CopiaECola, long? RecebimentoId, long? ValorRecebidoCentavos, DateTimeOffset? PagaEm, string? Pagador, string CriadaPor)
{
    public static CobrancaSaida De(Cobranca c, Loja loja, DateTimeOffset agora, string? pagador, string criadaPor)
    {
        ArgumentNullException.ThrowIfNull(c);
        ArgumentNullException.ThrowIfNull(loja);
        return new(c.Id, c.Txid, c.ValorCentavos, c.Descricao, c.StatusEm(agora), c.CriadaEm, c.ExpiraEm,
            BrCode.Gerar(loja.ChavePix, loja.Nome, loja.Cidade, c.ValorCentavos, c.Txid),
            c.RecebimentoId, c.ValorRecebidoCentavos, c.PagaEm, pagador, criadaPor);
    }
}

public static class CobrancasApi
{
    /// <summary>"Maria Souza Lima" vira "Maria L.": o caixa reconhece a pessoa sem ver o nome inteiro.</summary>
    public static string NomeCurto(string nome)
    {
        var partes = (nome ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return partes.Length switch
        {
            0 => "—",
            1 => partes[0],
            _ => $"{partes[0]} {char.ToUpperInvariant(partes[^1][0])}.",
        };
    }

    public static async Task<CobrancaSaida> SaidaAsync(AppDb db, Cobranca c, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(c);
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == c.LojaId);
        var pagador = c.RecebimentoId is { } rid ? await db.Recebimentos.Where(r => r.Id == rid).Select(r => r.PagadorNome).FirstOrDefaultAsync() : null;
        var criador = await db.Usuarios.Where(u => u.Id == c.CriadaPorId).Select(u => u.Nome).FirstOrDefaultAsync() ?? "";
        return CobrancaSaida.De(c, loja, relogio.GetUtcNow(), pagador is null ? null : NomeCurto(pagador), NomeCurto(criador));
    }

    public static void MapCobrancas(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/cobrancas").WithTags("Caixa").RequireAuthorization(Seguranca.Logado);

        g.MapPost("", async (CobrancaEntrada e, HttpContext ctx, AppDb db, TimeProvider relogio) =>
        {
            var u = UsuarioAtual.De(ctx.User);
            var c = Cobranca.Nova(u.LojaId, e.ValorCentavos, e.Descricao, u.Id, relogio.GetUtcNow(),
                e.ValidadeMinutos is { } m ? TimeSpan.FromMinutes(m) : null);
            db.Cobrancas.Add(c);
            await db.SaveChangesAsync();
            return Results.Created($"/api/cobrancas/{c.Id}", await SaidaAsync(db, c, relogio));
        }).WithSummary("Cria uma cobrança: devolve o Pix copia e cola para virar QR Code");

        g.MapGet("", async (AppDb db, TimeProvider relogio) =>
        {
            var desde = relogio.GetUtcNow().AddHours(-12);
            var lista = await db.Cobrancas.AsNoTracking().Where(c => c.CriadaEm >= desde).OrderByDescending(c => c.CriadaEm).Take(50).ToListAsync();
            var saidas = new List<CobrancaSaida>();
            foreach (var c in lista) saidas.Add(await SaidaAsync(db, c, relogio));
            return saidas;
        }).WithSummary("Cobranças das últimas 12 horas");

        g.MapGet("/{id:long}", async (long id, AppDb db, TimeProvider relogio) =>
        {
            var c = await db.Cobrancas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw new NaoEncontradoException("Cobrança não encontrada.");
            return await SaidaAsync(db, c, relogio);
        }).WithSummary("Uma cobrança (a tela do caixa também recebe pelo tempo real)");

        g.MapPost("/{id:long}/cancelar", async (long id, AppDb db, Notificador notificador, TimeProvider relogio) =>
        {
            var c = await db.Cobrancas.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NaoEncontradoException("Cobrança não encontrada.");
            c.Cancelar(relogio.GetUtcNow());
            await db.SaveChangesAsync();
            var saida = await SaidaAsync(db, c, relogio);
            await notificador.ParaLoja(c.LojaId, "cobranca", saida);
            return saida;
        }).WithSummary("Cancela uma cobrança que ainda não foi paga");
    }
}
