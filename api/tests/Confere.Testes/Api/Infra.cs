using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Confere.Testes.Api;

/// <summary>
/// Sobe a API inteira na memória. Banco: SQLite num arquivo temporário, ou
/// PostgreSQL se a variável CONFERE_TESTES_PG existir (é o que o CI faz).
/// O relógio é falso e o banco de mentira entrega os avisos direto no
/// servidor de teste, com assinatura de verdade.
/// </summary>
public sealed class ApiFabrica : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset Inicio = new(2027, 1, 15, 17, 30, 0, TimeSpan.Zero); // 14:30 em Brasília

    public FakeTimeProvider Relogio { get; } = new(Inicio);

    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "confere-testes", Guid.NewGuid().ToString("N"));
    private readonly string? _pg = Environment.GetEnvironmentVariable("CONFERE_TESTES_PG");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment("Testing");
        if (_pg is { Length: > 0 })
        {
            builder.UseSetting("Confere:Banco", "postgres");
            builder.UseSetting("ConnectionStrings:Confere", $"{_pg};Database=confere_t_{Guid.NewGuid():N}");
        }
        else
        {
            Directory.CreateDirectory(_pasta);
            builder.UseSetting("ConnectionStrings:Confere", $"Data Source={Path.Combine(_pasta, "teste.db")}");
        }
        builder.UseSetting("Confere:ChavePagador", "chave-de-teste-com-mais-de-trinta-e-dois-caracteres");
        builder.UseSetting("Confere:Simulador:UrlWebhook", "http://localhost");
        builder.UseSetting("Confere:Simulador:AtrasoMs", "0");
        builder.UseSetting("Confere:Simulador:ChanceDuplicata", "0");
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<TimeProvider>();
            s.AddSingleton<TimeProvider>(Relogio);
            s.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            s.AddHttpClient("banco").ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler());
            s.AddSingleton<IStartupFilter, IpDeTeste>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (_pg is { Length: > 0 }) return;
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(_pasta, true);
        }
        catch (IOException)
        {
            // arquivo ainda preso: o sistema limpa a pasta temporária depois
        }
    }

    /// <summary>Cada cliente de teste tem um IP próprio, para os limites de requisição serem por cliente.</summary>
    private sealed class IpDeTeste : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (ctx, proximo) =>
            {
                if (ctx.Request.Headers.TryGetValue("X-Teste-Ip", out var ip) && IPAddress.TryParse(ip, out var endereco))
                    ctx.Connection.RemoteIpAddress = endereco;
                await proximo(ctx);
            });
            next(app);
        };
    }
}

[CollectionDefinition("api")]
public sealed class ColecaoApi : ICollectionFixture<ApiFabrica>;

/// <summary>Um navegador de mentira: guarda os cookies e manda o token CSRF como o site faz.</summary>
public sealed class Cliente : IDisposable
{
    private static int _ips;
    private readonly CookieContainer _cookies = new();

    public HttpClient Http { get; }

    public Cliente(ApiFabrica fabrica)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        var n = Interlocked.Increment(ref _ips);
        Http = fabrica.CreateDefaultClient(new Uri("http://localhost"), new Navegador(_cookies, $"10.{n / 65536 % 256}.{n / 256 % 256}.{n % 256}"));
    }

    public string? Cookie(string nome) => _cookies.GetCookies(new Uri("http://localhost"))[nome]?.Value;

    public Task<HttpResponseMessage> Get(string url) => Http.GetAsync(new Uri(url, UriKind.Relative));

    public Task<HttpResponseMessage> Post(string url, object? corpo = null) => Http.PostAsJsonAsync(new Uri(url, UriKind.Relative), corpo ?? new { });

    public Task<HttpResponseMessage> Put(string url, object corpo) => Http.PutAsJsonAsync(new Uri(url, UriKind.Relative), corpo);

    public Task<HttpResponseMessage> Patch(string url, object corpo) => Http.PatchAsJsonAsync(new Uri(url, UriKind.Relative), corpo);

    public async Task<JsonNode> GetJson(string url) => await Ler(await Get(url), HttpStatusCode.OK);

    public async Task<JsonNode> PostJson(string url, object? corpo = null, HttpStatusCode esperado = HttpStatusCode.OK) => await Ler(await Post(url, corpo), esperado);

    public static async Task<JsonNode> Ler(HttpResponseMessage r, HttpStatusCode esperado)
    {
        ArgumentNullException.ThrowIfNull(r);
        var texto = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == esperado, $"Esperava {(int)esperado}, veio {(int)r.StatusCode}: {texto}");
        return JsonNode.Parse(texto)!;
    }

    public void Dispose() => Http.Dispose();

    private sealed class Navegador(CookieContainer cookies, string ip) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = new Uri("http://localhost");
            var cabecalho = cookies.GetCookieHeader(uri);
            if (cabecalho.Length > 0) request.Headers.Add("Cookie", cabecalho);
            if (request.Method != HttpMethod.Get && cookies.GetCookies(uri)["CONFERE_XSRF"]?.Value is { } token)
                request.Headers.Add("X-XSRF-TOKEN", token);
            request.Headers.Add("X-Teste-Ip", ip);
            var resposta = await base.SendAsync(request, cancellationToken);
            if (resposta.Headers.TryGetValues("Set-Cookie", out var novos))
                foreach (var c in novos) cookies.SetCookies(uri, c);
            return resposta;
        }
    }
}

/// <summary>Uma loja cadastrada, com o dono logado e o segredo do webhook em mãos.</summary>
public sealed class LojaDeTeste : IDisposable
{
    public required Cliente Dono { get; init; }
    public required string ChavePix { get; init; }
    public required string UrlWebhook { get; init; }
    public required string Segredo { get; set; }
    public required ApiFabrica Fabrica { get; init; }

    public static async Task<LojaDeTeste> CriarAsync(ApiFabrica fabrica, string nome = "Mercearia Teste")
    {
        var dono = new Cliente(fabrica);
        await dono.Get("/api/auth/csrf");
        var marca = Guid.NewGuid().ToString("N")[..10];
        var chave = Guid.NewGuid().ToString();
        await dono.PostJson("/api/auth/cadastro", new
        {
            nomeLoja = nome, cidade = "Campinas", chavePix = chave, nome = "Dona Teste", email = $"dona.{marca}@teste.exemplo", senha = "senha-bem-comprida",
        }, HttpStatusCode.Created);
        var segredo = (string)(await dono.PostJson("/api/integracao/segredo"))["segredo"]!;
        var url = new Uri((string)(await dono.GetJson("/api/integracao"))["urlWebhook"]!).AbsolutePath;
        return new LojaDeTeste { Dono = dono, ChavePix = chave, UrlWebhook = url, Segredo = segredo, Fabrica = fabrica };
    }

    /// <summary>Cria um caixa e devolve um cliente já logado como ele.</summary>
    public async Task<Cliente> CaixaAsync(string nome = "Caixa Teste")
    {
        var email = $"caixa.{Guid.NewGuid():N}@teste.exemplo";
        await Dono.PostJson("/api/equipe", new { nome, email, senha = "senha-do-caixa-1" }, HttpStatusCode.Created);
        var c = new Cliente(Fabrica);
        await c.Get("/api/auth/csrf");
        await c.PostJson("/api/auth/entrar", new { email, senha = "senha-do-caixa-1" });
        return c;
    }

    /// <summary>Manda um aviso assinado para o webhook, como o banco faria.</summary>
    public async Task<HttpResponseMessage> AvisarAsync(string tipo, object dados, string? eventoId = null, DateTimeOffset? assinadoEm = null, string? segredo = null)
    {
        var corpo = Envelope.Montar(eventoId ?? "evt_" + Guid.NewGuid().ToString("N"), tipo, Fabrica.Relogio.GetUtcNow(), dados);
        using var pedido = new HttpRequestMessage(HttpMethod.Post, new Uri(UrlWebhook, UriKind.Relative))
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
        };
        pedido.Headers.Add("Confere-Assinatura", Protecao.Assinar(segredo ?? Segredo, (assinadoEm ?? Fabrica.Relogio.GetUtcNow()).ToUnixTimeSeconds(), corpo));
        using var http = Fabrica.CreateClient();
        return await http.SendAsync(pedido);
    }

    public PixRecebidoDados Pix(string e2e, long valor, string? txid = null, string pagador = "Paula Pagadora", string documento = "52998224725", DateTimeOffset? em = null) =>
        new(e2e, txid, valor, new PagadorDados(pagador, documento, "Banco Exemplo"), em ?? Fabrica.Relogio.GetUtcNow());

    public void Dispose() => Dono.Dispose();
}

public static class Esperar
{
    /// <summary>Espera algo que acontece em segundo plano (o banco de mentira entrega os avisos sozinho).</summary>
    public static async Task Ate(Func<Task<bool>> condicao, string oQue, int segundos = 15)
    {
        ArgumentNullException.ThrowIfNull(condicao);
        var fim = DateTime.UtcNow.AddSeconds(segundos);
        while (DateTime.UtcNow < fim)
        {
            if (await condicao()) return;
            await Task.Delay(100);
        }
        Assert.Fail($"Não aconteceu a tempo: {oQue}");
    }
}
