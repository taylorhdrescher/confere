using System.Net;
using Confere.Api.Comum;
using Microsoft.EntityFrameworkCore;

namespace Confere.Testes.Api;

[Collection("api")]
public sealed class AcessoTestes(ApiFabrica f)
{
    [Fact]
    public async Task Cadastro_entra_e_sair_derruba_a_sessao()
    {
        using var loja = await LojaDeTeste.CriarAsync(f, "Padaria Aurora");
        var eu = await loja.Dono.GetJson("/api/eu");
        Assert.Equal("Dono", (string)eu["usuario"]!["papel"]!);
        Assert.Equal("Padaria Aurora", (string)eu["loja"]!["nome"]!);

        Assert.Equal(HttpStatusCode.NoContent, (await loja.Dono.Post("/api/auth/sair")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await loja.Dono.Get("/api/eu")).StatusCode);
    }

    [Fact]
    public async Task Senha_errada_e_email_inexistente_dao_o_mesmo_erro()
    {
        using var c = new Cliente(f);
        await c.Get("/api/auth/csrf");
        var a = await c.Post("/api/auth/entrar", new { email = "ninguem@teste.exemplo", senha = "qualquer-coisa" });
        Assert.Equal(HttpStatusCode.Unauthorized, a.StatusCode);
        Assert.Contains("não conferem", await a.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_tem_limite_de_tentativas()
    {
        using var c = new Cliente(f);
        await c.Get("/api/auth/csrf");
        HttpStatusCode ultimo = 0;
        for (var i = 0; i < 12; i++) ultimo = (await c.Post("/api/auth/entrar", new { email = "x@teste.exemplo", senha = "errada-errada" })).StatusCode;
        Assert.Equal(HttpStatusCode.TooManyRequests, ultimo);
    }

    [Fact]
    public async Task Pedido_sem_token_csrf_e_recusado()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        using var http = f.CreateClient(); // sem o cookie CONFERE_XSRF nem o cabeçalho
        var cookie = loja.Dono.Cookie(Seguranca.Cookie)!;
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/cobrancas") { Content = System.Net.Http.Json.JsonContent.Create(new { valorCentavos = 1000 }) };
        pedido.Headers.Add("Cookie", $"{Seguranca.Cookie}={cookie}");
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(pedido)).StatusCode);
    }

    [Fact]
    public async Task Validacao_recusa_dados_ruins()
    {
        using var c = new Cliente(f);
        await c.Get("/api/auth/csrf");
        var r = await c.Post("/api/auth/cadastro", new { nomeLoja = "X", cidade = "", chavePix = "", nome = "", email = "nao-e-email", senha = "curta" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Caixa_nao_ve_o_que_e_do_dono()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        using var caixa = await loja.CaixaAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await caixa.Get("/api/painel")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await caixa.Get("/api/recebimentos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await caixa.Get("/api/integracao")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await caixa.Post("/api/cobrancas", new { valorCentavos = 1990 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await caixa.Get("/api/caixa/hoje")).StatusCode);
    }

    [Fact]
    public async Task Desligar_o_caixa_derruba_a_sessao_dele_na_hora()
    {
        using var loja = await LojaDeTeste.CriarAsync(f);
        using var caixa = await loja.CaixaAsync();
        var id = (long)(await caixa.GetJson("/api/eu"))["usuario"]!["id"]!;

        Assert.Equal(HttpStatusCode.OK, (await loja.Dono.Patch($"/api/equipe/{id}", new { ativo = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await caixa.Get("/api/caixa/hoje")).StatusCode);
    }

    [Fact]
    public async Task Uma_loja_nao_enxerga_a_outra()
    {
        using var a = await LojaDeTeste.CriarAsync(f, "Loja A");
        using var b = await LojaDeTeste.CriarAsync(f, "Loja B");
        var cobranca = await a.Dono.PostJson("/api/cobrancas", new { valorCentavos = 5000 }, HttpStatusCode.Created);
        var e2e = Confere.Dominio.Pix.Identificadores.NovoEndToEnd("12345678", f.Relogio.GetUtcNow());
        await a.AvisarAsync("pix.recebido", a.Pix(e2e, 5000, (string)cobranca["txid"]!));
        var pixDeA = (long)(await a.Dono.GetJson("/api/recebimentos"))["itens"]![0]!["id"]!;

        Assert.Equal(HttpStatusCode.NotFound, (await b.Dono.Get($"/api/cobrancas/{cobranca["id"]}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Dono.Get($"/api/recebimentos/{pixDeA}")).StatusCode);
        Assert.Equal(0, (int)(await b.Dono.GetJson("/api/recebimentos"))["total"]!);
        // O comprovante da loja A não "confere" na loja B.
        Assert.Equal("NaoEncontrado", (string)(await b.Dono.PostJson("/api/conferir", new { codigo = e2e }))["resultado"]!);
        // E não dá para pedir devolução do Pix de outra loja.
        Assert.Equal(HttpStatusCode.NotFound, (await b.Dono.Post($"/api/recebimentos/{pixDeA}/devolucoes", new { valorCentavos = 100, motivo = "tentativa" })).StatusCode);
    }

    [Fact]
    public void Migracoes_do_postgres_estao_em_dia_com_o_modelo()
    {
        using var db = new AppDb(AppDbParaMigracoes.Opcoes("Host=localhost;Database=x"), new ContextoLoja());
        Assert.False(db.Database.HasPendingModelChanges(), "Rode: dotnet ef migrations add <Nome> -p src/Confere.Api -o Comum/Migracoes");
    }
}
