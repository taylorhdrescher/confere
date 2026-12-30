using Confere.Api.Cobrancas;
using Confere.Api.Integracao;
using Confere.Api.Lojas;
using Confere.Dominio.Cobrancas;
using Confere.Dominio.Med;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Comum;

/// <summary>
/// O que roda sozinho a cada meio minuto:
/// - marca como vencidas as cobranças que passaram do prazo (e avisa o caixa);
/// - tenta de novo os avisos do banco que estavam esperando;
/// - encerra os MED cujo prazo de contestação acabou;
/// - apaga as lojas de demonstração vencidas.
/// </summary>
public sealed partial class Rotinas(IServiceScopeFactory escopos, TimeProvider relogio, ILogger<Rotinas> log) : BackgroundService
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Intervalo, relogio);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RodarUmaVezAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Falhou(log, ex);
            }
        }
    }

    public async Task RodarUmaVezAsync(CancellationToken ct)
    {
        await ExpirarCobrancasAsync(ct);
        await ReprocessarEventosAsync(ct);
        await EncerrarMedsAsync(ct);
        await ApagarDemosVencidasAsync(ct);
    }

    private async Task ExpirarCobrancasAsync(CancellationToken ct)
    {
        using var escopo = escopos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
        var notificador = escopo.ServiceProvider.GetRequiredService<Notificador>();
        var agora = relogio.GetUtcNow();
        var vencidas = await db.Cobrancas.IgnoreQueryFilters()
            .Where(c => c.Status == StatusCobranca.Aguardando && c.ExpiraEm <= agora).Take(500).ToListAsync(ct);
        if (vencidas.Count == 0) return;
        foreach (var c in vencidas) c.Expirar(agora);
        await db.SaveChangesAsync(ct);
        foreach (var c in vencidas) await notificador.ParaLoja(c.LojaId, "cobranca", await CobrancasApi.SaidaAsync(db, c, relogio));
    }

    private async Task ReprocessarEventosAsync(CancellationToken ct)
    {
        List<long> lojas;
        using (var escopo = escopos.CreateScope())
        {
            lojas = await escopo.ServiceProvider.GetRequiredService<AppDb>().Eventos.IgnoreQueryFilters()
                .Where(e => e.Status == StatusEvento.Aguardando).Select(e => e.LojaId).Distinct().ToListAsync(ct);
        }
        foreach (var lojaId in lojas)
        {
            using var escopo = escopos.CreateScope();
            escopo.ServiceProvider.GetRequiredService<ContextoLoja>().LojaId = lojaId;
            var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
            var loja = await db.Lojas.AsNoTracking().FirstOrDefaultAsync(l => l.Id == lojaId, ct);
            if (loja is not null) await escopo.ServiceProvider.GetRequiredService<ProcessadorEventos>().ReprocessarAsync(loja, ct);
        }
    }

    private async Task EncerrarMedsAsync(CancellationToken ct)
    {
        using var escopo = escopos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
        var agora = relogio.GetUtcNow();
        var vencidos = await db.CasosMed.IgnoreQueryFilters()
            .Where(c => c.Status == StatusMed.Devolvido && c.PrazoContestacao < agora).Take(200).ToListAsync(ct);
        foreach (var c in vencidos) c.EncerrarSePrazoPassou(agora);
        if (vencidos.Count > 0) await db.SaveChangesAsync(ct);
    }

    private async Task ApagarDemosVencidasAsync(CancellationToken ct)
    {
        using var escopo = escopos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
        var agora = relogio.GetUtcNow();
        var ids = await db.Lojas.Where(l => l.Demo && l.ExpiraEm < agora).Select(l => l.Id).Take(50).ToListAsync(ct);
        foreach (var id in ids) await ApagarLojaAsync(db, id, ct);
        if (ids.Count > 0) ApagouDemos(log, ids.Count);
    }

    /// <summary>Apaga a loja e tudo dela, na ordem certa por causa das chaves.</summary>
    public static async Task ApagarLojaAsync(AppDb db, long lojaId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var casos = db.CasosMed.IgnoreQueryFilters().Where(c => c.LojaId == lojaId).Select(c => c.Id);
        await db.Set<EvidenciaMed>().Where(e => casos.Contains(e.CasoMedId)).ExecuteDeleteAsync(ct);
        await db.CasosMed.IgnoreQueryFilters().Where(c => c.LojaId == lojaId).ExecuteDeleteAsync(ct);
        await db.Devolucoes.IgnoreQueryFilters().Where(x => x.LojaId == lojaId).ExecuteDeleteAsync(ct);
        await db.Alertas.IgnoreQueryFilters().Where(x => x.LojaId == lojaId).ExecuteDeleteAsync(ct);
        await db.Conferencias.IgnoreQueryFilters().Where(x => x.LojaId == lojaId).ExecuteDeleteAsync(ct);
        await db.Eventos.IgnoreQueryFilters().Where(x => x.LojaId == lojaId).ExecuteDeleteAsync(ct);
        await db.Cobrancas.IgnoreQueryFilters().Where(x => x.LojaId == lojaId).ExecuteDeleteAsync(ct);
        await db.Recebimentos.IgnoreQueryFilters().Where(x => x.LojaId == lojaId).ExecuteDeleteAsync(ct);
        await db.Usuarios.IgnoreQueryFilters().Where(x => x.LojaId == lojaId).ExecuteDeleteAsync(ct);
        await db.Lojas.Where(x => x.Id == lojaId).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Rotina falhou")]
    private static partial void Falhou(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Qtd} demonstrações vencidas apagadas")]
    private static partial void ApagouDemos(ILogger logger, int qtd);
}
