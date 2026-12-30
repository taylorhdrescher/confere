using System.ComponentModel.DataAnnotations;
using Confere.Api.Banco;
using Confere.Api.Cobrancas;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Confere.Api.Lojas;
using Confere.Api.Recebimentos;
using Confere.Dominio.Alertas;
using Confere.Dominio.Med;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Med;

public sealed record EvidenciaEntrada(TipoEvidencia Tipo, [Required, StringLength(CasoMed.EvidenciaMaxima, MinimumLength = 3)] string Descricao);

public sealed record EvidenciaSaida(long Id, TipoEvidencia Tipo, string Descricao, string CriadaPor, DateTimeOffset CriadaEm);

public sealed record CasoResumo(
    long Id, long RecebimentoId, string IdNotificacao, string Motivo, StatusMed Status, ResultadoMed? Resultado,
    long ValorPixCentavos, long BloqueadoCentavos, long DevolvidoCentavos, string Pagador, DateTimeOffset AbertoEm,
    DateTimeOffset? DevolvidoEm, DateTimeOffset? PrazoContestacao, int? DiasParaContestar, int Evidencias, IReadOnlyList<TipoEvidencia> Faltando);

/// <summary>Tudo o que vai no dossiê de contestação.</summary>
public sealed record CasoDetalhe(
    CasoResumo Caso, RecebimentoSaida Pix, string? Venda, string? Atendente, DateTimeOffset? CobrancaCriadaEm,
    IReadOnlyList<EvidenciaSaida> Evidencias, IReadOnlyList<AlertaSaida> Alertas, int ConferenciasDoComprovante,
    string Loja, string LojaChave, string? ContestadoPor, DateTimeOffset? ContestadoEm, string RegraPrazo);

public sealed class MedServico(AppDb db, IBancoPix banco, AlertasServico alertas, Notificador notificador, Efeitos efeitos, TimeProvider relogio)
{
    public async Task<Aplicacao> AplicarAvisoAsync(Loja loja, string tipo, MedDados d, DateTimeOffset em, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loja);
        ArgumentNullException.ThrowIfNull(d);
        var r = await db.Recebimentos.FirstOrDefaultAsync(x => x.EndToEndId == d.EndToEndId, ct);
        if (r is null) return Aplicacao.Esperar("O Pix desse MED ainda não chegou aqui.");
        var caso = await db.CasosMed.Include(c => c.Evidencias).FirstOrDefaultAsync(c => c.IdNotificacao == d.IdNotificacao, ct);

        if (tipo == TiposEvento.MedNotificacao)
        {
            if (caso is not null) return Aplicacao.Ok;
            caso = CasoMed.Abrir(r, d.IdNotificacao, d.Motivo ?? "", em);
            db.CasosMed.Add(caso);
            alertas.Criar(loja.Id, [DetectorAlertas.MedAberto(r)], r.Id);
        }
        else
        {
            if (caso is null) return Aplicacao.Esperar("A notificação desse MED ainda não chegou.");
            switch (tipo)
            {
                case TiposEvento.MedBloqueio: caso.RegistrarBloqueio(r, d.Valor ?? r.ValorCentavos); break;
                case TiposEvento.MedDevolucao: caso.RegistrarDevolucao(r, d.Valor ?? r.ValorCentavos, em); break;
                case TiposEvento.MedRejeitada: caso.Rejeitar(r, em); break;
                case TiposEvento.MedResultado: caso.RegistrarResultado(r, d.Favoravel == true, em); break;
                default: break;
            }
        }
        await db.SaveChangesAsync(ct);
        var resumo = await ResumoAsync(caso, ct);
        efeitos.Depois(() => notificador.ParaDono(loja.Id, "med", resumo));
        efeitos.Depois(() => notificador.ParaLoja(loja.Id, "recebimento", RecebimentosServico.Resumo(r)));
        return Aplicacao.Ok;
    }

    public async Task<EvidenciaSaida> AdicionarEvidenciaAsync(UsuarioAtual u, long id, EvidenciaEntrada e, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(u);
        ArgumentNullException.ThrowIfNull(e);
        var caso = await Carregar(id, ct);
        var ev = caso.AdicionarEvidencia(e.Tipo, e.Descricao, u.Id, relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return new EvidenciaSaida(ev.Id, ev.Tipo, ev.Descricao, u.Nome, ev.CriadaEm);
    }

    public async Task<CasoResumo> ContestarAsync(UsuarioAtual u, long id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(u);
        var caso = await Carregar(id, ct);
        caso.Contestar(u.Id, relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == caso.LojaId, ct);
        var r = await db.Recebimentos.AsNoTracking().FirstAsync(x => x.Id == caso.RecebimentoId, ct);
        await banco.ContestarMedAsync(loja, caso, r, ct);
        return await ResumoAsync(caso, ct);
    }

    public async Task<CasoMed> Carregar(long id, CancellationToken ct) =>
        await db.CasosMed.Include(c => c.Evidencias).FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NaoEncontradoException("Caso não encontrado.");

    public async Task<CasoResumo> ResumoAsync(CasoMed c, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(c);
        var r = await db.Recebimentos.AsNoTracking().FirstAsync(x => x.Id == c.RecebimentoId, ct);
        var agora = relogio.GetUtcNow();
        return new CasoResumo(c.Id, c.RecebimentoId, c.IdNotificacao, c.Motivo, c.Status, c.Resultado, r.ValorCentavos, c.BloqueadoCentavos,
            c.DevolvidoCentavos, r.PagadorNome, c.AbertoEm, c.DevolvidoEm, c.PrazoContestacao, c.DiasParaContestar(agora), c.Evidencias.Count, c.Faltando());
    }

    public async Task<CasoDetalhe> DetalheAsync(long id, CancellationToken ct)
    {
        var c = await Carregar(id, ct);
        var r = await db.Recebimentos.AsNoTracking().FirstAsync(x => x.Id == c.RecebimentoId, ct);
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == c.LojaId, ct);
        var nomes = await db.Usuarios.ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
        var cobranca = r.CobrancaId is { } cid ? await db.Cobrancas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == cid, ct) : null;
        var atendente = cobranca is not null ? nomes.GetValueOrDefault(cobranca.CriadaPorId) : r.AssociadoPorId is { } a ? nomes.GetValueOrDefault(a) : null;
        var alertasDoPix = (await db.Alertas.AsNoTracking().Where(x => x.RecebimentoId == r.Id).OrderBy(x => x.CriadoEm).ToListAsync(ct)).Select(AlertaSaida.De).ToList();
        var conferencias = await db.Conferencias.CountAsync(x => x.RecebimentoId == r.Id, ct);
        var regra = c.DevolvidoEm is { } dev ? PrazosMed.Para(dev) : PrazosMed.Para(relogio.GetUtcNow());
        return new CasoDetalhe(
            await ResumoAsync(c, ct), RecebimentoSaida.De(r, cobranca?.Descricao, 0, true), r.Venda ?? cobranca?.Descricao, atendente, cobranca?.CriadaEm,
            c.Evidencias.OrderBy(e => e.CriadaEm).Select(e => new EvidenciaSaida(e.Id, e.Tipo, e.Descricao, nomes.GetValueOrDefault(e.CriadaPorId, "—"), e.CriadaEm)).ToList(),
            alertasDoPix, conferencias, loja.Nome, loja.ChavePix, c.ContestadoPorId is { } p ? nomes.GetValueOrDefault(p) : null, c.ContestadoEm,
            $"{regra.Dias} dias a partir da devolução ({regra.Fonte})");
    }
}

public static class MedApi
{
    public static void MapMed(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/med").WithTags("MED").RequireAuthorization(Seguranca.SoDono);

        g.MapGet("", async (AppDb db, MedServico s, bool? abertos, CancellationToken ct) =>
        {
            var q = db.CasosMed.Include(c => c.Evidencias).AsNoTracking();
            if (abertos == true) q = q.Where(c => c.Status != StatusMed.Encerrado);
            var lista = await q.OrderByDescending(c => c.AbertoEm).Take(100).ToListAsync(ct);
            var saidas = new List<CasoResumo>();
            foreach (var c in lista) saidas.Add(await s.ResumoAsync(c, ct));
            // O mais urgente primeiro: prazo correndo, do menor para o maior.
            return saidas.OrderBy(c => c.DiasParaContestar ?? int.MaxValue).ThenByDescending(c => c.AbertoEm);
        }).WithSummary("Casos de MED, o prazo mais curto primeiro");

        g.MapGet("/{id:long}", (long id, MedServico s, CancellationToken ct) => s.DetalheAsync(id, ct))
            .WithSummary("O caso com tudo que vai no dossiê");

        g.MapPost("/{id:long}/evidencias", (long id, EvidenciaEntrada e, HttpContext ctx, MedServico s, CancellationToken ct) =>
            s.AdicionarEvidenciaAsync(UsuarioAtual.De(ctx.User), id, e, ct))
            .WithSummary("Junta uma prova ao caso");

        g.MapPost("/{id:long}/contestar", (long id, HttpContext ctx, MedServico s, CancellationToken ct) => s.ContestarAsync(UsuarioAtual.De(ctx.User), id, ct))
            .WithSummary("Envia a contestação ao banco (precisa da venda e da entrega, dentro do prazo)");
    }
}

public static class AlertasApi
{
    public sealed record ResolverEntrada([StringLength(200)] string? Nota);

    public static void MapAlertas(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/alertas").WithTags("Alertas").RequireAuthorization(Seguranca.SoDono);

        g.MapGet("", async (AppDb db, bool? abertos) =>
        {
            var q = db.Alertas.AsNoTracking();
            if (abertos == true) q = q.Where(a => a.ResolvidoEm == null);
            return (await q.OrderByDescending(a => a.CriadoEm).ThenByDescending(a => a.Id).Take(100).ToListAsync()).Select(AlertaSaida.De);
        }).WithSummary("Alertas de possível golpe");

        g.MapPost("/{id:long}/resolver", async (long id, ResolverEntrada e, HttpContext ctx, AppDb db, TimeProvider relogio) =>
        {
            var a = await db.Alertas.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NaoEncontradoException("Alerta não encontrado.");
            if (a.ResolvidoEm is null)
            {
                a.ResolvidoEm = relogio.GetUtcNow();
                a.ResolvidoPorId = UsuarioAtual.De(ctx.User).Id;
                a.Nota = string.IsNullOrWhiteSpace(e.Nota) ? null : e.Nota.Trim();
                await db.SaveChangesAsync();
            }
            return AlertaSaida.De(a);
        }).WithSummary("Marca um alerta como visto, com uma nota");
    }
}
