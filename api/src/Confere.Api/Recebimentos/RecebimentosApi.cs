using System.ComponentModel.DataAnnotations;
using Confere.Api.Cobrancas;
using Confere.Api.Comum;
using Confere.Dominio;
using Confere.Dominio.Alertas;
using Confere.Dominio.Devolucoes;
using Confere.Dominio.Med;
using Confere.Dominio.Pix;
using Confere.Dominio.Recebimentos;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Recebimentos;

public sealed record AssociarEntrada([Required, StringLength(140, MinimumLength = 2)] string Venda);

public sealed record ConferirEntrada([Required, StringLength(40, MinimumLength = 1)] string Codigo, [Range(1, 100_000_000)] long? ValorCentavos);

public sealed record ConferirSaida(ResultadoConferencia Resultado, string Mensagem, RecebimentoResumo? Pix);

public sealed record RecebimentoSaida(
    long Id, string EndToEndId, string? Txid, long ValorCentavos, string PagadorNome, string PagadorDocumento, string? PagadorBanco,
    DateTimeOffset RecebidoEm, Origem Origem, SituacaoDinheiro Situacao, long LivreCentavos, long ReservadoCentavos,
    long BloqueadoCentavos, long DevolvidoCentavos, long? CobrancaId, string? CobrancaDescricao, string? Venda, bool Solto,
    int Alertas, bool TemMed)
{
    public static RecebimentoSaida De(Recebimento r, string? descricao, int alertas, bool med) => new(
        r.Id, r.EndToEndId, r.Txid, r.ValorCentavos, r.PagadorNome, r.PagadorDocumento, r.PagadorBanco, r.RecebidoEm, r.Origem, r.Situacao,
        r.LivreCentavos, r.ReservadoCentavos, r.BloqueadoCentavos, r.DevolvidoCentavos, r.CobrancaId, descricao, r.Venda, r.Solto, alertas, med);
}

public sealed record Pagina<T>(IReadOnlyList<T> Itens, int Total, int Numero, int Tamanho);

public sealed record DevolucaoResumo(long Id, long ValorCentavos, string Motivo, StatusDevolucao Status, DateTimeOffset SolicitadaEm, string SolicitadaPor, DateTimeOffset? ConcluidaEm, string? MotivoRecusa, string? Falha);

public sealed record DetalheRecebimento(
    RecebimentoSaida Pix, IReadOnlyList<DevolucaoResumo> Devolucoes, IReadOnlyList<AlertaSaida> Alertas, long? CasoMedId,
    IReadOnlyList<RecebimentoResumo> OutrosDoPagador, int ConferenciasDoComprovante, string? AssociadoPor);

public static class RecebimentosApi
{
    public static void MapRecebimentos(this IEndpointRouteBuilder app)
    {
        var caixa = app.MapGroup("/api").WithTags("Caixa").RequireAuthorization(Seguranca.Logado);

        caixa.MapGet("/caixa/hoje", async (AppDb db, TimeProvider relogio) =>
        {
            var inicio = InicioDoDia(relogio.GetUtcNow());
            var lista = await db.Recebimentos.AsNoTracking().Where(r => r.RecebidoEm >= inicio).OrderByDescending(r => r.RecebidoEm).Take(200).ToListAsync();
            return lista.Select(RecebimentosServico.Resumo);
        }).WithSummary("Os Pix que entraram hoje (sem saldo, sem documento)");

        caixa.MapGet("/recebimentos/soltos", async (AppDb db, TimeProvider relogio) =>
        {
            var desde = relogio.GetUtcNow().AddDays(-7);
            var lista = await db.Recebimentos.AsNoTracking()
                .Where(r => r.CobrancaId == null && r.Venda == null && r.RecebidoEm >= desde)
                .OrderByDescending(r => r.RecebidoEm).Take(100).ToListAsync();
            return lista.Select(RecebimentosServico.Resumo);
        }).WithSummary("Pix que caíram direto na chave e ainda não têm venda");

        caixa.MapPost("/recebimentos/{id:long}/associar", async (long id, AssociarEntrada e, HttpContext ctx, AppDb db, Notificador notificador, TimeProvider relogio) =>
        {
            var u = UsuarioAtual.De(ctx.User);
            var r = await db.Recebimentos.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NaoEncontradoException("Pix não encontrado.");
            r.Associar(e.Venda, u.Id, relogio.GetUtcNow());
            await db.SaveChangesAsync();
            var resumo = RecebimentosServico.Resumo(r);
            await notificador.ParaLoja(r.LojaId, "recebimento", resumo);
            return resumo;
        }).WithSummary("Diz de qual venda é um Pix que caiu na chave");

        caixa.MapPost("/conferir", async (ConferirEntrada e, HttpContext ctx, AppDb db, AlertasServico alertas, Efeitos efeitos, TimeProvider relogio) =>
        {
            var u = UsuarioAtual.De(ctx.User);
            var codigo = Identificadores.Normalizar(e.Codigo);
            Recebimento? achado = null;
            if (Conferencia.CodigoAceitavel(codigo))
            {
                var desde = relogio.GetUtcNow().AddDays(-30);
                achado = codigo.Length == 32
                    ? await db.Recebimentos.FirstOrDefaultAsync(r => r.CodigoBusca == codigo)
                    : await db.Recebimentos.Where(r => r.RecebidoEm >= desde && r.CodigoBusca.EndsWith(codigo)).OrderByDescending(r => r.RecebidoEm).FirstOrDefaultAsync();
            }
            var resultado = Conferencia.Avaliar(codigo, e.ValorCentavos, achado);
            db.Conferencias.Add(new ConferenciaComprovante
            {
                LojaId = u.LojaId, UsuarioId = u.Id, Codigo = codigo.Length > 40 ? codigo[..40] : codigo, ValorInformadoCentavos = e.ValorCentavos,
                Resultado = resultado, RecebimentoId = achado?.Id, Em = relogio.GetUtcNow(),
            });
            if (resultado == ResultadoConferencia.NaoEncontrado) alertas.Criar(u.LojaId, [DetectorAlertas.ComprovanteNaoEncontrado(codigo, u.Nome)], null);
            if (resultado == ResultadoConferencia.ValorNaoConfere && achado is not null)
            {
                alertas.Criar(u.LojaId, [new NovoAlerta(CodigoAlerta.ComprovanteFalso, Gravidade.Perigo,
                    $"{u.Nome} conferiu um comprovante de {Dinheiro.Formatar(e.ValorCentavos ?? 0)}, mas esse Pix entrou com {Dinheiro.Formatar(achado.ValorCentavos)}. Comprovante editado.")], achado.Id);
            }
            await db.SaveChangesAsync();
            await efeitos.RodarAsync();
            return new ConferirSaida(resultado, Mensagem(resultado, achado), achado is null ? null : RecebimentosServico.Resumo(achado));
        }).RequireRateLimiting(Seguranca.LimiteConferir).WithSummary("Confere o código de um comprovante contra os Pix que o banco avisou");

        var dono = app.MapGroup("/api/recebimentos").WithTags("Recebimentos").RequireAuthorization(Seguranca.SoDono);

        dono.MapGet("", async (AppDb db, string? filtro, string? busca, int? pagina, int? tamanho) =>
        {
            var q = db.Recebimentos.AsNoTracking();
            q = filtro switch
            {
                "soltos" => q.Where(r => r.CobrancaId == null && r.Venda == null),
                "devolvidos" => q.Where(r => r.DevolvidoCentavos > 0),
                "bloqueados" => q.Where(r => r.BloqueadoCentavos > 0),
                "med" => q.Where(r => db.CasosMed.Any(c => c.RecebimentoId == r.Id)),
                "alertas" => q.Where(r => db.Alertas.Any(a => a.RecebimentoId == r.Id && a.ResolvidoEm == null)),
                _ => q,
            };
            if (!string.IsNullOrWhiteSpace(busca))
            {
                var termo = busca.Trim();
                var codigo = Identificadores.Normalizar(termo);
                q = q.Where(r => r.PagadorNome.Contains(termo) || (codigo.Length >= 6 && r.CodigoBusca.Contains(codigo)) || (r.Venda != null && r.Venda.Contains(termo)));
            }
            var tam = Math.Clamp(tamanho ?? 25, 5, 100);
            var pag = Math.Max(1, pagina ?? 1);
            var total = await q.CountAsync();
            var itens = await q.OrderByDescending(r => r.RecebidoEm).ThenByDescending(r => r.Id).Skip((pag - 1) * tam).Take(tam).ToListAsync();
            var ids = itens.Select(r => r.Id).ToList();
            var cobrancaIds = itens.Where(r => r.CobrancaId != null).Select(r => r.CobrancaId!.Value).ToList();
            var descricoes = await db.Cobrancas.Where(c => cobrancaIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Descricao);
            var alertas = await db.Alertas.Where(a => a.RecebimentoId != null && ids.Contains(a.RecebimentoId.Value) && a.ResolvidoEm == null)
                .GroupBy(a => a.RecebimentoId!.Value).Select(g => new { g.Key, Qtd = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Qtd);
            var meds = (await db.CasosMed.Where(c => ids.Contains(c.RecebimentoId)).Select(c => c.RecebimentoId).ToListAsync()).ToHashSet();
            return new Pagina<RecebimentoSaida>(
                itens.Select(r => RecebimentoSaida.De(r, r.CobrancaId is { } cid ? descricoes.GetValueOrDefault(cid) : null, alertas.GetValueOrDefault(r.Id), meds.Contains(r.Id))).ToList(),
                total, pag, tam);
        }).WithSummary("Todos os Pix, com filtro e busca");

        dono.MapGet("/{id:long}", async (long id, AppDb db) =>
        {
            var r = await db.Recebimentos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw new NaoEncontradoException("Pix não encontrado.");
            var descricao = r.CobrancaId is { } cid ? await db.Cobrancas.Where(c => c.Id == cid).Select(c => c.Descricao).FirstOrDefaultAsync() : null;
            var nomes = await db.Usuarios.ToDictionaryAsync(u => u.Id, u => u.Nome);
            var devolucoes = (await db.Devolucoes.AsNoTracking().Where(d => d.RecebimentoId == id).OrderByDescending(d => d.SolicitadaEm).ToListAsync())
                .Select(d => new DevolucaoResumo(d.Id, d.ValorCentavos, d.Motivo, d.Status, d.SolicitadaEm, nomes.GetValueOrDefault(d.SolicitadaPorId, "—"), d.ConcluidaEm, d.MotivoRecusa, d.Falha))
                .ToList();
            var alertas = (await db.Alertas.AsNoTracking().Where(a => a.RecebimentoId == id).OrderByDescending(a => a.CriadoEm).ToListAsync()).Select(AlertaSaida.De).ToList();
            var caso = await db.CasosMed.Where(c => c.RecebimentoId == id).Select(c => (long?)c.Id).FirstOrDefaultAsync();
            var outros = (await db.Recebimentos.AsNoTracking().Where(x => x.PagadorChave == r.PagadorChave && x.Id != r.Id)
                .OrderByDescending(x => x.RecebidoEm).Take(10).ToListAsync()).Select(RecebimentosServico.Resumo).ToList();
            var conferencias = await db.Conferencias.CountAsync(c => c.RecebimentoId == id);
            return new DetalheRecebimento(
                RecebimentoSaida.De(r, descricao, alertas.Count(a => a.ResolvidoEm is null), caso is not null),
                devolucoes, alertas, caso, outros, conferencias, r.AssociadoPorId is { } a ? nomes.GetValueOrDefault(a) : null);
        }).WithSummary("Um Pix com devoluções, alertas, MED e outros Pix do mesmo pagador");
    }

    /// <summary>Meia-noite de hoje no horário de Brasília.</summary>
    public static DateTimeOffset InicioDoDia(DateTimeOffset agora)
    {
        var local = TimeZoneInfo.ConvertTime(agora, Expediente.Fuso);
        return new DateTimeOffset(local.Date, local.Offset);
    }

    private static string Mensagem(ResultadoConferencia r, Recebimento? pix) => r switch
    {
        ResultadoConferencia.Confirmado => $"Pode entregar: entrou {Dinheiro.Formatar(pix!.ValorCentavos)} de {CobrancasApi.NomeCurto(pix.PagadorNome)}",
        ResultadoConferencia.ValorNaoConfere => $"Esse Pix existe, mas entrou com {Dinheiro.Formatar(pix!.ValorCentavos)}. O valor do comprovante foi alterado: não entregue.",
        ResultadoConferencia.NaoEncontrado => "Nenhum Pix com esse código entrou na conta da loja. Não entregue. Peça para o cliente pagar pelo QR do caixa.",
        ResultadoConferencia.Indisponivel => "Esse Pix entrou, mas foi devolvido ou está bloqueado pelo banco. Fale com o dono.",
        _ => "Digite o código do comprovante (ID da transação) inteiro, ou pelo menos os 8 últimos caracteres.",
    };
}
