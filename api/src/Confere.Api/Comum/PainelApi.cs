using Confere.Api.Recebimentos;
using Confere.Dominio;
using Confere.Dominio.Devolucoes;
using Confere.Dominio.Med;
using Confere.Dominio.Recebimentos;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Comum;

public sealed record DiaSerie(DateOnly Dia, long RecebidoCentavos, int Quantidade);

public sealed record Hoje(long RecebidoCentavos, int Quantidade, long TicketMedioCentavos, int Soltos, long DevolvidoCentavos, long RecebidoOntemMesmaHoraCentavos);

public sealed record Pendencias(int DevolucoesAguardando, int AlertasAbertos, int AlertasPerigo, int MedAbertos, int? MedMenorPrazoDias, int EventosAguardando, int EventosFalharam);

public sealed record Barrados(int ComprovantesFalsos, long ValorCentavos, int Conferencias);

public sealed record Painel(Hoje Hoje, Pendencias Pendencias, long BloqueadoCentavos, Barrados Barrados30Dias, IReadOnlyList<DiaSerie> Serie, IReadOnlyList<AlertaSaida> Alertas);

public static class PainelApi
{
    public static void MapPainel(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/painel", async (AppDb db, TimeProvider relogio) =>
        {
            var agora = relogio.GetUtcNow();
            var hoje = RecebimentosApi.InicioDoDia(agora);
            var ontem = hoje.AddDays(-1);
            var inicioSerie = hoje.AddDays(-13);

            // Uma consulta só para a série e o "hoje": 14 dias de Pix cabem na memória com folga.
            var pix = await db.Recebimentos.AsNoTracking().Where(r => r.RecebidoEm >= inicioSerie)
                .Select(r => new { r.ValorCentavos, r.RecebidoEm, r.CobrancaId, r.Venda, r.DevolvidoCentavos }).ToListAsync();
            var deHoje = pix.Where(p => p.RecebidoEm >= hoje).ToList();
            var ontemAteAgora = pix.Where(p => p.RecebidoEm >= ontem && p.RecebidoEm < agora.AddDays(-1)).Sum(p => p.ValorCentavos);
            var totalHoje = deHoje.Sum(p => p.ValorCentavos);

            var serie = Enumerable.Range(0, 14).Select(i =>
            {
                var inicio = inicioSerie.AddDays(i);
                var fim = inicio.AddDays(1);
                var doDia = pix.Where(p => p.RecebidoEm >= inicio && p.RecebidoEm < fim).ToList();
                return new DiaSerie(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(inicio, Expediente.Fuso).Date), doDia.Sum(p => p.ValorCentavos), doDia.Count);
            }).ToList();

            var casos = await db.CasosMed.AsNoTracking().Where(c => c.Status != StatusMed.Encerrado).ToListAsync();
            var prazos = casos.Select(c => c.DiasParaContestar(agora)).Where(d => d is not null).ToList();
            var desde30 = agora.AddDays(-30);
            var conferencias = await db.Conferencias.AsNoTracking().Where(c => c.Em >= desde30)
                .Select(c => new { c.Resultado, c.ValorInformadoCentavos }).ToListAsync();
            var falsos = conferencias.Where(c => c.Resultado is ResultadoConferencia.NaoEncontrado or ResultadoConferencia.ValorNaoConfere).ToList();

            var alertasAbertos = await db.Alertas.AsNoTracking().Where(a => a.ResolvidoEm == null).OrderByDescending(a => a.CriadoEm).ThenByDescending(a => a.Id).ToListAsync();
            var eventos = await db.Eventos.Where(e => e.Status == StatusEvento.Aguardando || e.Status == StatusEvento.Falhou)
                .GroupBy(e => e.Status).Select(g => new { g.Key, Qtd = g.Count() }).ToListAsync();

            return new Painel(
                new Hoje(totalHoje, deHoje.Count, deHoje.Count == 0 ? 0 : totalHoje / deHoje.Count,
                    deHoje.Count(p => p.CobrancaId == null && p.Venda == null), deHoje.Sum(p => p.DevolvidoCentavos), ontemAteAgora),
                new Pendencias(
                    await db.Devolucoes.CountAsync(d => d.Status == StatusDevolucao.AguardandoAprovacao),
                    alertasAbertos.Count, alertasAbertos.Count(a => a.Gravidade == Dominio.Alertas.Gravidade.Perigo),
                    casos.Count, prazos.Count == 0 ? null : prazos.Min(),
                    eventos.FirstOrDefault(e => e.Key == StatusEvento.Aguardando)?.Qtd ?? 0,
                    eventos.FirstOrDefault(e => e.Key == StatusEvento.Falhou)?.Qtd ?? 0),
                await db.Recebimentos.SumAsync(r => r.BloqueadoCentavos),
                new Barrados(falsos.Count, falsos.Sum(f => f.ValorInformadoCentavos ?? 0), conferencias.Count),
                serie,
                alertasAbertos.Take(5).Select(AlertaSaida.De).ToList());
        }).RequireAuthorization(Seguranca.SoDono).WithTags("Painel").WithSummary("O resumo do dia para o dono");
    }
}
