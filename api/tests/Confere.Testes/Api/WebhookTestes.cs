using System.Net;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Confere.Dominio.Pix;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Confere.Testes.Api;

[Collection("api")]
public sealed class WebhookTestes(ApiFabrica f)
{
    private string E2E() => Identificadores.NovoEndToEnd("12345678", f.Relogio.GetUtcNow());

    [Fact]
    public async Task Assinatura_errada_ou_ausente_e_recusada()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var r = await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 1000), segredo: "whsec_outro");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);

        using var http = f.CreateClient();
        var sem = await http.PostAsync(new Uri(loja.UrlWebhook, UriKind.Relative), new StringContent("{}"));
        Assert.Equal(HttpStatusCode.Unauthorized, sem.StatusCode);
        Assert.Equal(0, (int)(await loja.Dono.GetJson("/api/recebimentos"))["total"]!);
    }

    [Fact]
    public async Task Aviso_velho_e_recusado_para_ninguem_reenviar_um_aviso_capturado()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var r = await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 1000), assinadoEm: f.Relogio.GetUtcNow().AddMinutes(-6));
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Trocar_o_segredo_invalida_o_antigo()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var antigo = loja.Segredo;
        loja.Segredo = (string)(await loja.Dono.PostJson("/api/integracao/segredo"))["segredo"]!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 1000), segredo: antigo)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 1000))).StatusCode);
    }

    [Fact]
    public async Task O_mesmo_aviso_duas_vezes_conta_uma_so()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var e2e = E2E();
        var dados = loja.Pix(e2e, 2500);
        var primeira = await Cliente.Ler(await loja.AvisarAsync(TiposEvento.PixRecebido, dados, "evt_repetido_1"), HttpStatusCode.OK);
        var segunda = await Cliente.Ler(await loja.AvisarAsync(TiposEvento.PixRecebido, dados, "evt_repetido_1"), HttpStatusCode.OK);
        // E o mesmo Pix num aviso com outro id (bancos fazem isso) também não duplica.
        await loja.AvisarAsync(TiposEvento.PixRecebido, dados, "evt_repetido_2");

        Assert.False((bool)primeira["duplicado"]!);
        Assert.True((bool)segunda["duplicado"]!);
        Assert.Equal(1, (int)(await loja.Dono.GetJson("/api/recebimentos"))["total"]!);
        var integracao = await loja.Dono.GetJson("/api/integracao");
        Assert.Equal(1, (int)integracao["duplicatas"]!);
        Assert.Equal(2, (int)integracao["processados"]!);
    }

    [Fact]
    public async Task Aviso_fora_de_ordem_espera_e_e_aplicado_quando_chega_o_que_faltava()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var e2e = E2E();
        // O bloqueio do MED chega ANTES do próprio Pix e da notificação.
        var bloqueio = await Cliente.Ler(await loja.AvisarAsync(TiposEvento.MedBloqueio, new MedDados("MEDteste0001", e2e, 4000, null, null)), HttpStatusCode.OK);
        Assert.Equal("Aguardando", (string)bloqueio["status"]!);

        await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(e2e, 4000));
        await loja.AvisarAsync(TiposEvento.MedNotificacao, new MedDados("MEDteste0001", e2e, 4000, "fraude", null));

        var id = (long)(await loja.Dono.GetJson("/api/recebimentos"))["itens"]![0]!["id"]!;
        var pix = (await loja.Dono.GetJson($"/api/recebimentos/{id}"))["pix"]!;
        Assert.Equal(4000, (long)pix["bloqueadoCentavos"]!);
        Assert.Equal("Bloqueado", (string)pix["situacao"]!);
        var integracao = await loja.Dono.GetJson("/api/integracao");
        Assert.Equal(0, (int)integracao["aguardando"]!);
        var ev = integracao["eventos"]!.AsArray().First(e => (string)e!["tipo"]! == TiposEvento.MedBloqueio)!;
        Assert.True((int)ev["tentativas"]! >= 2, "o bloqueio foi tentado de novo depois");
        Assert.Equal("Processado", (string)ev["status"]!);
    }

    [Fact]
    public async Task O_documento_do_pagador_nunca_e_guardado_inteiro()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 1500, documento: "529.982.247-25"));

        var id = (long)(await loja.Dono.GetJson("/api/recebimentos"))["itens"]![0]!["id"]!;
        Assert.Equal("***.982.247-**", (string)(await loja.Dono.GetJson($"/api/recebimentos/{id}"))["pix"]!["pagadorDocumento"]!);

        using var escopo = f.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
        var corpos = await db.Eventos.IgnoreQueryFilters().Select(e => e.Corpo).ToListAsync();
        Assert.DoesNotContain(corpos, c => c.Contains("52998224725", StringComparison.Ordinal) || c.Contains("529.982.247-25", StringComparison.Ordinal));
        var docs = await db.Recebimentos.IgnoreQueryFilters().Select(r => r.PagadorDocumento + r.PagadorChave).ToListAsync();
        Assert.DoesNotContain(docs, d => d.Contains("52998224725", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pix_na_cobranca_marca_paga_e_valor_diferente_gera_alerta()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        var certa = await loja.Dono.PostJson("/api/cobrancas", new { valorCentavos = 3990, descricao = "Queijo" }, HttpStatusCode.Created);
        var errada = await loja.Dono.PostJson("/api/cobrancas", new { valorCentavos = 9800 }, HttpStatusCode.Created);
        Assert.StartsWith("000201", (string)certa["copiaECola"]!, StringComparison.Ordinal);

        await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 3990, (string)certa["txid"]!));
        await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 8900, (string)errada["txid"]!));

        Assert.Equal("Paga", (string)(await loja.Dono.GetJson($"/api/cobrancas/{certa["id"]}"))["status"]!);
        Assert.Equal("Divergente", (string)(await loja.Dono.GetJson($"/api/cobrancas/{errada["id"]}"))["status"]!);
        var alertas = (await loja.Dono.GetJson("/api/alertas")).AsArray();
        Assert.Contains(alertas, a => (string)a!["codigo"]! == "ValorDiferente");
    }

    [Fact]
    public async Task Pix_de_teste_antes_de_valor_alto_acende_o_alerta()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 1, pagador: "Golpista Teste", documento: "11144477735"));
        await loja.AvisarAsync(TiposEvento.PixRecebido, loja.Pix(E2E(), 120_000, pagador: "Golpista Teste", documento: "11144477735", em: f.Relogio.GetUtcNow().AddMinutes(4)));
        var alertas = (await loja.Dono.GetJson("/api/alertas")).AsArray();
        Assert.Contains(alertas, a => (string)a!["codigo"]! == "PixDeTeste" && (string)a["gravidade"]! == "Perigo");
    }
}
