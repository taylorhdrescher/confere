using System.ComponentModel.DataAnnotations;
using Confere.Api.Banco;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Confere.Api.Recebimentos;
using Confere.Dominio.Alertas;
using Confere.Dominio.Devolucoes;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Devolucoes;

public sealed record DevolucaoEntrada([Range(1, 100_000_000)] long ValorCentavos, [Required, StringLength(Devolucao.MotivoMaximo, MinimumLength = 3)] string Motivo);

public sealed record RecusaEntrada([Required, StringLength(Devolucao.MotivoMaximo, MinimumLength = 3)] string Motivo);

public sealed record DevolucaoSaida(
    long Id, long RecebimentoId, long ValorCentavos, string Motivo, StatusDevolucao Status, string SolicitadaPor, DateTimeOffset SolicitadaEm,
    string? DecididaPor, DateTimeOffset? DecididaEm, string? MotivoRecusa, string? IdDevolucao, DateTimeOffset? ConcluidaEm, string? Falha,
    RecebimentoResumo Pix);

public sealed class DevolucoesServico(AppDb db, IBancoPix banco, AlertasServico alertas, Notificador notificador, Efeitos efeitos, TimeProvider relogio)
{
    public Task<DevolucaoSaida> SolicitarAsync(UsuarioAtual u, long recebimentoId, DevolucaoEntrada e, CancellationToken ct) =>
        db.ComReleituraAsync(efeitos, () => SolicitarUmaVezAsync(u, recebimentoId, e, ct));

    private async Task<DevolucaoSaida> SolicitarUmaVezAsync(UsuarioAtual u, long recebimentoId, DevolucaoEntrada e, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(u);
        ArgumentNullException.ThrowIfNull(e);
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == u.LojaId, ct);
        var r = await db.Recebimentos.FirstOrDefaultAsync(x => x.Id == recebimentoId, ct) ?? throw new NaoEncontradoException("Pix não encontrado.");
        var agora = relogio.GetUtcNow();
        var d = Devolucao.Solicitar(r, e.ValorCentavos, e.Motivo, u.Id, u.Papel, loja.LimiteDevolucaoCaixaCentavos, agora);
        db.Devolucoes.Add(d);
        if (DetectorAlertas.AoPedirDevolucao(r, agora) is { } alerta) alertas.Criar(loja.Id, [alerta], r.Id);
        await db.SaveChangesAsync(ct); // a versão do Pix impede duas devoluções passarem do valor juntas

        if (d.Status == StatusDevolucao.Enviada) await EnviarAoBancoAsync(d, r, ct);
        var saida = await SaidaAsync(d, ct);
        efeitos.Depois(() => notificador.ParaDono(loja.Id, "devolucao", saida));
        efeitos.Depois(() => notificador.ParaLoja(loja.Id, "recebimento", RecebimentosServico.Resumo(r)));
        await efeitos.RodarAsync();
        return saida;
    }

    public async Task<DevolucaoSaida> AprovarAsync(UsuarioAtual dono, long id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dono);
        var d = await db.Devolucoes.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Devolução não encontrada.");
        var r = await db.Recebimentos.FirstAsync(x => x.Id == d.RecebimentoId, ct);
        d.Aprovar(dono.Id, relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await EnviarAoBancoAsync(d, r, ct);
        return await NotificarAsync(d, ct);
    }

    public Task<DevolucaoSaida> RecusarAsync(UsuarioAtual dono, long id, string motivo, CancellationToken ct) =>
        db.ComReleituraAsync(efeitos, () => RecusarUmaVezAsync(dono, id, motivo, ct));

    private async Task<DevolucaoSaida> RecusarUmaVezAsync(UsuarioAtual dono, long id, string motivo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dono);
        var d = await db.Devolucoes.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Devolução não encontrada.");
        var r = await db.Recebimentos.FirstAsync(x => x.Id == d.RecebimentoId, ct);
        d.Recusar(r, dono.Id, motivo, relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await NotificarAsync(d, ct);
    }

    /// <summary>Aviso do banco sobre uma devolução. Chegou antes de sabermos o id? Espera.</summary>
    public async Task<Aplicacao> AplicarAvisoAsync(string tipo, DevolucaoDados dados, DateTimeOffset em, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dados);
        var d = await db.Devolucoes.FirstOrDefaultAsync(x => x.IdDevolucao == dados.IdDevolucao, ct);
        if (d is null) return Aplicacao.Esperar("A devolução ainda não foi registrada aqui.");
        var r = await db.Recebimentos.FirstAsync(x => x.Id == d.RecebimentoId, ct);
        var mudou = tipo == TiposEvento.DevolucaoConcluida ? d.Concluir(r, em) : d.Falhar(r, dados.Motivo ?? "O banco não conseguiu devolver.");
        await db.SaveChangesAsync(ct);
        if (mudou)
        {
            var saida = await SaidaAsync(d, ct);
            efeitos.Depois(() => notificador.ParaDono(d.LojaId, "devolucao", saida));
            efeitos.Depois(() => notificador.ParaLoja(d.LojaId, "recebimento", RecebimentosServico.Resumo(r)));
        }
        return Aplicacao.Ok;
    }

    private async Task EnviarAoBancoAsync(Devolucao d, Dominio.Recebimentos.Recebimento r, CancellationToken ct)
    {
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == d.LojaId, ct);
        d.RegistrarEnvio(await banco.SolicitarDevolucaoAsync(loja, r, d, ct));
        await db.SaveChangesAsync(ct);
    }

    private async Task<DevolucaoSaida> NotificarAsync(Devolucao d, CancellationToken ct)
    {
        var saida = await SaidaAsync(d, ct);
        await notificador.ParaDono(d.LojaId, "devolucao", saida);
        return saida;
    }

    public async Task<DevolucaoSaida> SaidaAsync(Devolucao d, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(d);
        var r = await db.Recebimentos.AsNoTracking().FirstAsync(x => x.Id == d.RecebimentoId, ct);
        var ids = new[] { d.SolicitadaPorId, d.DecididaPorId ?? 0 };
        var nomes = await db.Usuarios.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Nome, ct);
        return new DevolucaoSaida(d.Id, d.RecebimentoId, d.ValorCentavos, d.Motivo, d.Status, nomes.GetValueOrDefault(d.SolicitadaPorId, "—"), d.SolicitadaEm,
            d.DecididaPorId is { } p ? nomes.GetValueOrDefault(p) : null, d.DecididaEm, d.MotivoRecusa, d.IdDevolucao, d.ConcluidaEm, d.Falha,
            RecebimentosServico.Resumo(r));
    }
}

public static class DevolucoesApi
{
    public static void MapDevolucoes(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/recebimentos/{id:long}/devolucoes", (long id, DevolucaoEntrada e, HttpContext ctx, DevolucoesServico s, CancellationToken ct) =>
            s.SolicitarAsync(UsuarioAtual.De(ctx.User), id, e, ct))
            .RequireAuthorization(Seguranca.Logado).WithTags("Devoluções")
            .WithSummary("Pede a devolução de um Pix pela própria transação (nunca para outra chave)");

        var g = app.MapGroup("/api/devolucoes").WithTags("Devoluções").RequireAuthorization(Seguranca.SoDono);

        g.MapGet("", async (AppDb db, DevolucoesServico s, string? status, CancellationToken ct) =>
        {
            var q = db.Devolucoes.AsNoTracking();
            if (Enum.TryParse<StatusDevolucao>(status, true, out var st)) q = q.Where(d => d.Status == st);
            var lista = await q.OrderByDescending(d => d.SolicitadaEm).Take(100).ToListAsync(ct);
            var saidas = new List<DevolucaoSaida>();
            foreach (var d in lista) saidas.Add(await s.SaidaAsync(d, ct));
            return saidas;
        }).WithSummary("Devoluções (filtre por status)");

        g.MapPost("/{id:long}/aprovar", (long id, HttpContext ctx, DevolucoesServico s, CancellationToken ct) => s.AprovarAsync(UsuarioAtual.De(ctx.User), id, ct))
            .WithSummary("Aprova uma devolução pedida pelo caixa");

        g.MapPost("/{id:long}/recusar", (long id, RecusaEntrada e, HttpContext ctx, DevolucoesServico s, CancellationToken ct) =>
            s.RecusarAsync(UsuarioAtual.De(ctx.User), id, e.Motivo, ct))
            .WithSummary("Recusa uma devolução (o valor volta a ficar livre)");
    }
}
