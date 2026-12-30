using System.Net;
using System.Text.Json.Nodes;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Confere.Dominio.Pix;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Confere.Testes.Api;

[Collection("api")]
public sealed class FluxoTestes(ApiFabrica f)
{
    private string E2E() => Identificadores.NovoEndToEnd("12345678", f.Relogio.GetUtcNow());

    private static async Task<long> PixAsync(LojaDeTeste loja, string e2e, long valor)
    {
        await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(e2e, valor));
        var lista = (await loja.Dono.GetJson("/api/recebimentos"))["itens"]!.AsArray();
        return (long)lista.First(r => ((string)r!["endToEndId"]!) == e2e)!["id"]!;
    }

    private static Task<HttpResponseMessage> LimiteDoCaixa(LojaDeTeste loja, long centavos) => loja.Dono.Put("/api/loja", new
    {
        nome = "Mercearia Teste", cidade = "Campinas", chavePix = loja.ChavePix, abre = "08:00:00", fecha = "20:00:00", limiteDevolucaoCaixaCentavos = centavos,
    });

    [Fact]
    public async Task Conferir_comprovante_pega_o_falso_e_o_editado()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        using var caixa = await loja.CaixaAsync();
        var e2e = E2E();
        await PixAsync(loja, e2e, 7450);

        var final = e2e[^8..].ToLowerInvariant(); // o caixa digita do jeito que der
        Assert.Equal("Confirmado", (string)(await caixa.PostJson("/api/conferir", new { codigo = final, valorCentavos = 7450 }))["resultado"]!);
        Assert.Equal("ValorNaoConfere", (string)(await caixa.PostJson("/api/conferir", new { codigo = e2e, valorCentavos = 74500 }))["resultado"]!);
        Assert.Equal("NaoEncontrado", (string)(await caixa.PostJson("/api/conferir", new { codigo = E2E() }))["resultado"]!);
        Assert.Equal("CodigoInvalido", (string)(await caixa.PostJson("/api/conferir", new { codigo = "abc" }))["resultado"]!);

        var alertas = (await loja.Dono.GetJson("/api/alertas")).AsArray();
        Assert.Contains(alertas, a => (string)a!["codigo"]! == "ComprovanteFalso");
        Assert.Equal(2, (int)(await loja.Dono.GetJson("/api/painel"))["barrados30Dias"]!["comprovantesFalsos"]!);
    }

    [Fact]
    public async Task Devolucao_do_caixa_acima_do_limite_espera_o_dono_e_o_banco_conclui()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        Assert.Equal(HttpStatusCode.OK, (await LimiteDoCaixa(loja, 50_00)).StatusCode);
        using var caixa = await loja.CaixaAsync();
        var id = await PixAsync(loja, E2E(), 200_00);

        var pequena = await caixa.PostJson($"/api/recebimentos/{id}/devolucoes", new { valorCentavos = 30_00, motivo = "Troco a mais" });
        Assert.Equal("Enviada", (string)pequena["status"]!);
        var grande = await caixa.PostJson($"/api/recebimentos/{id}/devolucoes", new { valorCentavos = 120_00, motivo = "Cliente desistiu" });
        Assert.Equal("AguardandoAprovacao", (string)grande["status"]!);

        // Só sobra R$ 50: pedir R$ 60 não passa.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await caixa.Post($"/api/recebimentos/{id}/devolucoes", new { valorCentavos = 60_00, motivo = "Mais uma" })).StatusCode);
        // O caixa não aprova a própria devolução.
        Assert.Equal(HttpStatusCode.Forbidden, (await caixa.Post($"/api/devolucoes/{grande["id"]}/aprovar")).StatusCode);

        Assert.Equal("Enviada", (string)(await loja.Dono.PostJson($"/api/devolucoes/{grande["id"]}/aprovar"))["status"]!);

        // O banco de mentira confirma pelo webhook, sozinho.
        await Esperar.Ate(async () =>
        {
            var lista = (await loja.Dono.GetJson("/api/devolucoes")).AsArray();
            return lista.Count == 2 && lista.All(d => (string)d!["status"]! == "Concluida");
        }, "as duas devoluções concluídas pelo banco");
        var pix = (await loja.Dono.GetJson($"/api/recebimentos/{id}"))["pix"]!;
        Assert.Equal(150_00, (long)pix["devolvidoCentavos"]!);
        Assert.Equal(50_00, (long)pix["livreCentavos"]!);
    }

    [Fact]
    public async Task Recusar_a_devolucao_libera_o_valor()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        using var caixa = await loja.CaixaAsync();
        var id = await PixAsync(loja, E2E(), 80_00);
        var d = await caixa.PostJson($"/api/recebimentos/{id}/devolucoes", new { valorCentavos = 80_00, motivo = "Cliente pediu" });
        await loja.Dono.PostJson($"/api/devolucoes/{d["id"]}/recusar", new { motivo = "Cliente levou o produto" });
        Assert.Equal(80_00, (long)(await loja.Dono.GetJson($"/api/recebimentos/{id}"))["pix"]!["livreCentavos"]!);
    }

    [Fact]
    public async Task Duas_devolucoes_ao_mesmo_tempo_nao_devolvem_duas_vezes()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var id = await PixAsync(loja, E2E(), 100_00);
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            loja.Dono.Post($"/api/recebimentos/{id}/devolucoes", new { valorCentavos = 100_00, motivo = "Clique duplo" })));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(respostas.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity }));
        using var escopo = f.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
        Assert.Equal(1, await db.Devolucoes.IgnoreQueryFilters().CountAsync(x => x.RecebimentoId == id));
    }

    [Fact]
    public async Task Med_completo_com_provas_contestacao_e_dinheiro_de_volta()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var e2e = E2E();
        var id = await PixAsync(loja, e2e, 640_00);
        await loja.AvisarAsync(TiposEvento.MedNotificacao, new MedDados("MEDfluxo00001", e2e, 640_00, "Pagador alega fraude", null));
        await loja.AvisarAsync(TiposEvento.MedBloqueio, new MedDados("MEDfluxo00001", e2e, 640_00, null, null));
        await loja.AvisarAsync(TiposEvento.MedDevolucao, new MedDados("MEDfluxo00001", e2e, 640_00, null, null));

        var caso = (await loja.Dono.GetJson("/api/med")).AsArray().Single()!;
        Assert.Equal("Devolvido", (string)caso["status"]!);
        Assert.Equal(80, (int)caso["diasParaContestar"]!); // IN BCB 766: 80 dias
        var casoId = (long)caso["id"]!;

        var semProvas = await loja.Dono.Post($"/api/med/{casoId}/contestar");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, semProvas.StatusCode);
        Assert.Contains("como foi entregue", await semProvas.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        foreach (var (tipo, texto) in new[] { ("Venda", "Nota fiscal 123"), ("Entrega", "Retirou no balcão"), ("Conversa", "Pedido pelo WhatsApp") })
            await loja.Dono.PostJson($"/api/med/{casoId}/evidencias", new { tipo, descricao = texto });

        var dossie = await loja.Dono.GetJson($"/api/med/{casoId}");
        Assert.Equal(3, dossie["evidencias"]!.AsArray().Count);
        Assert.Contains("80 dias", (string)dossie["regraPrazo"]!, StringComparison.Ordinal);

        Assert.Equal("Contestado", (string)(await loja.Dono.PostJson($"/api/med/{casoId}/contestar"))["status"]!);

        // O banco de mentira responde a contestação pelo webhook.
        await Esperar.Ate(async () => (string?)(await loja.Dono.GetJson($"/api/med/{casoId}"))["caso"]!["resultado"] == "Favoravel", "resultado do MED");
        Assert.Equal(0, (long)(await loja.Dono.GetJson($"/api/recebimentos/{id}"))["pix"]!["devolvidoCentavos"]!);
    }

    [Fact]
    public async Task Cliente_paga_o_qr_no_banco_de_mentira_e_o_caixa_ve_cair()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        using var caixa = await loja.CaixaAsync();
        var cobranca = await caixa.PostJson("/api/cobrancas", new { valorCentavos = 23_90, descricao = "Café" }, HttpStatusCode.Created);

        using var celular = new Cliente(f); // o cliente da loja: sem login nenhum
        var comprovante = await celular.PostJson("/api/publico/banco/pagar", new { copiaECola = (string)cobranca["copiaECola"]!, pagador = "Joana Prado" });
        Assert.Equal(23_90, (long)comprovante["valorCentavos"]!);

        await Esperar.Ate(async () => (string?)(await caixa.GetJson($"/api/cobrancas/{cobranca["id"]}"))["status"] == "Paga", "cobrança paga");
        var conferida = await caixa.PostJson("/api/conferir", new { codigo = (string)comprovante["endToEndId"]!, valorCentavos = 23_90 });
        Assert.Equal("Confirmado", (string)conferida["resultado"]!);
    }

    [Fact]
    public async Task Codigo_pix_adulterado_e_recusado_pelo_banco_de_mentira()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var cobranca = await loja.Dono.PostJson("/api/cobrancas", new { valorCentavos = 50_00 }, HttpStatusCode.Created);
        var codigo = ((string)cobranca["copiaECola"]!).Replace("5405", "5406", StringComparison.Ordinal);
        using var celular = new Cliente(f);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await celular.Post("/api/publico/banco/pagar", new { copiaECola = codigo, pagador = "Alguém" })).StatusCode);
    }

    [Fact]
    public async Task Demo_monta_a_loja_com_historia()
    {
        using var c = new Cliente(f);
        await c.Get("/api/auth/csrf");
        var eu = await c.PostJson("/api/demo", new { papel = "Dono" }, HttpStatusCode.Created);
        Assert.Equal("Marina Duarte", (string)eu["usuario"]!["nome"]!);
        Assert.True((bool)eu["loja"]!["demo"]!);

        var painel = await c.GetJson("/api/painel");
        Assert.Equal(2, (int)painel["pendencias"]!["medAbertos"]!);
        Assert.Equal(4, (int)painel["barrados30Dias"]!["comprovantesFalsos"]!);
        Assert.Equal(14, painel["serie"]!.AsArray().Count);
        Assert.True((int)(await c.GetJson("/api/recebimentos"))["total"]! > 300);
        Assert.Equal(3, (await c.GetJson("/api/med")).AsArray().Count);
        Assert.Equal(1, (int)painel["pendencias"]!["devolucoesAguardando"]!);

        using var caixa = new Cliente(f);
        await caixa.Get("/api/auth/csrf");
        var euCaixa = await caixa.PostJson("/api/demo", new { papel = "Caixa" }, HttpStatusCode.Created);
        Assert.Equal("Caixa", (string)euCaixa["usuario"]!["papel"]!);
        Assert.Equal(HttpStatusCode.Forbidden, (await caixa.Get("/api/painel")).StatusCode);
    }

    [Fact]
    public async Task Openapi_documenta_a_api()
    {
        using var c = new Cliente(f);
        var doc = await c.GetJson("/openapi/v1.json");
        Assert.Equal("Confere API", (string)doc["info"]!["title"]!);
        Assert.NotNull(doc["paths"]!["/api/conferir"]);
        Assert.Null(doc["paths"]!.AsObject().FirstOrDefault(p => p.Key.StartsWith("/api/webhooks", StringComparison.Ordinal)).Value);
    }
}

/// <summary>Rotinas mexem no relógio: ficam numa API só delas.</summary>
public sealed class RotinasTestes : IDisposable
{
    private readonly ApiFabrica f = new();

    public void Dispose() => f.Dispose();

    private Task Rodar() => f.Services.GetRequiredService<Rotinas>().RodarUmaVezAsync(CancellationToken.None);

    [Fact]
    public async Task Cobranca_vence_e_demo_some_depois_de_48_horas()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var cobranca = await loja.Dono.PostJson("/api/cobrancas", new { valorCentavos = 10_00, validadeMinutos = 1 }, HttpStatusCode.Created);
        using var demo = new Cliente(f);
        await demo.Get("/api/auth/csrf");
        await demo.PostJson("/api/demo", null, HttpStatusCode.Created);

        f.Relogio.Advance(TimeSpan.FromMinutes(2));
        await Rodar();
        using (var escopo = f.Services.CreateScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
            var id = (long)cobranca["id"]!;
            Assert.Equal(Confere.Dominio.Cobrancas.StatusCobranca.Expirada, (await db.Cobrancas.IgnoreQueryFilters().SingleAsync(c => c.Id == id)).Status);
        }
        Assert.Equal(HttpStatusCode.OK, (await demo.Get("/api/eu")).StatusCode);

        f.Relogio.Advance(TimeSpan.FromHours(49));
        await Rodar();
        Assert.Equal(HttpStatusCode.Unauthorized, (await demo.Get("/api/eu")).StatusCode);
        using var depois = f.Services.CreateScope();
        Assert.Equal(1, await depois.ServiceProvider.GetRequiredService<AppDb>().Lojas.CountAsync(l => !l.Demo)); // a loja de verdade fica
    }
}
