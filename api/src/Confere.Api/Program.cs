using System.Text.Json.Serialization;
using Confere.Api.Banco;
using Confere.Api.Cobrancas;
using Confere.Api.Comum;
using Confere.Api.Devolucoes;
using Confere.Api.Integracao;
using Confere.Api.Lojas;
using Confere.Api.Med;
using Confere.Api.Recebimentos;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Banco de dados: SQLite no computador, PostgreSQL no CI e em produção ----------
var provedor = config["Confere:Banco"] ?? "sqlite";
var conexao = config.GetConnectionString("Confere") ?? "Data Source=data/confere.db";
builder.Services.AddScoped<ContextoLoja>();
builder.Services.AddDbContext<AppDb>(o =>
{
    if (provedor == "postgres") o.UseNpgsql(conexao);
    else o.UseSqlite(conexao);
    o.ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory, ChaveModeloPorBanco>();
});

// ---------- Segredos ----------
var dp = builder.Services.AddDataProtection().SetApplicationName("Confere");
if (config["Confere:PastaChaves"] is { Length: > 0 } pasta) dp.PersistKeysToFileSystem(new DirectoryInfo(pasta));
builder.Services.AddSingleton<Protecao>();

// ---------- HTTP ----------
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();
builder.Services.AddSegurancaConfere();
builder.Services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "Confere API";
    doc.Info.Description = "Confirma Pix de verdade no caixa, devolve com segurança e organiza a defesa no MED.";
    return Task.CompletedTask;
}));
builder.Services.AddHttpClient("banco", c => c.Timeout = TimeSpan.FromSeconds(10));

// ---------- Relógio, serviços e o banco de mentira ----------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<Efeitos>();
builder.Services.AddScoped<AlertasServico>();
builder.Services.AddScoped<RecebimentosServico>();
builder.Services.AddScoped<DevolucoesServico>();
builder.Services.AddScoped<MedServico>();
builder.Services.AddScoped<ProcessadorEventos>();
builder.Services.AddScoped<Demo>();
builder.Services.AddSingleton<Notificador>();

var simulador = config.GetSection("Confere:Simulador").Get<OpcoesSimulador>() ?? new OpcoesSimulador();
builder.Services.AddSingleton(simulador);
builder.Services.AddSingleton<FilaWebhooks>();
builder.Services.AddScoped<IBancoPix, BancoSimulado>();
builder.Services.AddHostedService<EntregadorWebhooks>();
builder.Services.AddSingleton<Rotinas>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Rotinas>());

var app = builder.Build();

// ---------- Cria/atualiza o banco ----------
using (var escopo = app.Services.CreateScope())
{
    var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
    if (db.Database.IsSqlite())
    {
        var arquivo = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(conexao).DataSource;
        if (Path.GetDirectoryName(arquivo) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
        await db.Database.EnsureCreatedAsync();
    }
    else
    {
        await db.Database.MigrateAsync();
    }
}

if (config.GetValue<bool>("Confere:AtrasDeProxy"))
{
    var encaminhar = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
    encaminhar.KnownIPNetworks.Clear();
    encaminhar.KnownProxies.Clear();
    app.UseForwardedHeaders(encaminhar);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h.XContentTypeOptions = "nosniff";
    h.XFrameOptions = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    await next();
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseCsrfConfere();

app.MapOpenApi();
app.MapScalarApiReference("/docs", o => o.WithTitle("Confere API"));

app.MapGet("/api/saude", () => Results.Ok(new { ok = true })).WithTags("Saúde").ExcludeFromDescription();
app.MapLojas();
app.MapDemo();
app.MapCobrancas();
app.MapRecebimentos();
app.MapDevolucoes();
app.MapMed();
app.MapAlertas();
app.MapPainel();
app.MapWebhook();
if (config.GetValue("Confere:Simulador:Ativo", true)) app.MapSimulador();
app.MapHub<LojaHub>("/hubs/loja");

await app.RunAsync();

/// <summary>Para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
