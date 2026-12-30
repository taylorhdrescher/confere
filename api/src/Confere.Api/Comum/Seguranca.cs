using System.Security.Claims;
using System.Threading.RateLimiting;
using Confere.Api.Lojas;
using Confere.Dominio;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Comum;

/// <summary>Quem está logado neste pedido (lido do cookie de sessão).</summary>
public sealed record UsuarioAtual(long Id, long LojaId, string Nome, Papel Papel)
{
    public bool Dono => Papel == Papel.Dono;

    public static UsuarioAtual De(ClaimsPrincipal p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return new(
            long.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!, System.Globalization.CultureInfo.InvariantCulture),
            long.Parse(p.FindFirstValue(Seguranca.ClaimLoja)!, System.Globalization.CultureInfo.InvariantCulture),
            p.FindFirstValue(ClaimTypes.Name) ?? "",
            Enum.Parse<Papel>(p.FindFirstValue(ClaimTypes.Role)!));
    }
}

public static class Seguranca
{
    public const string Cookie = "CONFERE_SESSAO";
    public const string ClaimLoja = "loja";
    public const string ClaimVersao = "versao";
    public const string SoDono = "dono";
    public const string Logado = "logado";
    public const string CookieCsrf = "CONFERE_XSRF";
    public const string CabecalhoCsrf = "X-XSRF-TOKEN";

    // Nomes das regras de limite de requisições.
    public const string LimiteLogin = "login";
    public const string LimiteCadastro = "cadastro";
    public const string LimiteDemo = "demo";
    public const string LimiteConferir = "conferir";
    public const string LimiteWebhook = "webhook";
    public const string LimiteSimulador = "simulador";

    public static IServiceCollection AddSegurancaConfere(this IServiceCollection services)
    {
        services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(o =>
            {
                o.Cookie.Name = Cookie;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.ExpireTimeSpan = TimeSpan.FromHours(12);
                o.SlidingExpiration = true;
                // API não redireciona para tela de login: responde 401/403.
                o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
                o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
                // A cada pedido confere se a pessoa ainda pode entrar: caixa
                // desligado ou senha trocada derrubam a sessão na hora.
                o.Events.OnValidatePrincipal = ValidarSessao;
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Logado, p => p.RequireAuthenticatedUser())
            .AddPolicy(SoDono, p => p.RequireRole(nameof(Papel.Dono)));

        services.AddAntiforgery(o =>
        {
            o.HeaderName = CabecalhoCsrf;
            o.Cookie.Name = "CONFERE_AF";
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.HttpOnly = true;
        });

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, ct) =>
            {
                ctx.HttpContext.Response.ContentType = "application/problem+json";
                await ctx.HttpContext.Response.WriteAsJsonAsync(new { status = 429, title = "Muitas tentativas", detail = "Muitas tentativas seguidas. Espere um pouco e tente de novo." }, ct);
            };
            Janela(o, LimiteLogin, 10, TimeSpan.FromMinutes(1));
            Janela(o, LimiteCadastro, 5, TimeSpan.FromHours(1));
            Janela(o, LimiteDemo, 20, TimeSpan.FromHours(1));
            Janela(o, LimiteSimulador, 60, TimeSpan.FromMinutes(1));
            Janela(o, LimiteWebhook, 600, TimeSpan.FromMinutes(1));
            // Conferir comprovante: por usuário, para ninguém "chutar" códigos.
            o.AddPolicy(LimiteConferir, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Ip(ctx),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
        });
        return services;
    }

    private static void Janela(Microsoft.AspNetCore.RateLimiting.RateLimiterOptions o, string nome, int limite, TimeSpan janela) =>
        o.AddPolicy(nome, ctx => RateLimitPartition.GetFixedWindowLimiter(
            Ip(ctx), _ => new FixedWindowRateLimiterOptions { PermitLimit = limite, Window = janela }));

    private static string Ip(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";

    private static async Task ValidarSessao(CookieValidatePrincipalContext ctx)
    {
        var p = ctx.Principal;
        if (p is null) return;
        var id = long.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        var versao = p.FindFirstValue(ClaimVersao);
        var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDb>();
        var u = await db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Ativo, x.VersaoSessao, x.LojaId })
            .FirstOrDefaultAsync(ctx.HttpContext.RequestAborted);
        if (u is null || !u.Ativo || u.VersaoSessao.ToString(System.Globalization.CultureInfo.InvariantCulture) != versao)
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }
        ctx.HttpContext.RequestServices.GetRequiredService<ContextoLoja>().LojaId = u.LojaId;
    }

    public static ClaimsPrincipal Principal(Usuario u) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, u.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimLoja, u.LojaId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, u.Nome),
            new Claim(ClaimTypes.Role, u.Papel.ToString()),
            new Claim(ClaimVersao, u.VersaoSessao.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        ], CookieAuthenticationDefaults.AuthenticationScheme));

    /// <summary>Entra e já entrega um token CSRF novo, ligado à nova sessão.</summary>
    public static async Task EntrarAsync(HttpContext ctx, Usuario u)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(u);
        var principal = Principal(u);
        await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        ctx.User = principal;
        EmitirCsrf(ctx);
    }

    /// <summary>
    /// Token anti-CSRF: o cookie CONFERE_XSRF pode ser lido pelo site (não é
    /// HttpOnly) e volta no cabeçalho X-XSRF-TOKEN. Outro site não consegue
    /// ler o cookie, então não consegue forjar o pedido.
    /// </summary>
    public static void EmitirCsrf(HttpContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var tokens = ctx.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(ctx);
        ctx.Response.Cookies.Append(CookieCsrf, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Strict,
            Secure = ctx.Request.IsHttps,
            Path = "/",
        });
    }

    /// <summary>
    /// Confere o token CSRF em todo pedido que altera algo na API. Ficam de fora
    /// o webhook do banco (que se prova pela assinatura HMAC) e o simulador
    /// público do "celular do cliente" da demonstração.
    /// </summary>
    public static IApplicationBuilder UseCsrfConfere(this IApplicationBuilder app) => app.Use(async (ctx, next) =>
    {
        var caminho = ctx.Request.Path;
        var altera = !(HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method) || HttpMethods.IsOptions(ctx.Request.Method));
        if (altera && caminho.StartsWithSegments("/api") && !caminho.StartsWithSegments("/api/webhooks") && !caminho.StartsWithSegments("/api/publico"))
        {
            try
            {
                await ctx.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(ctx);
            }
            catch (AntiforgeryValidationException)
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { status = 403, title = "CSRF", detail = "A página ficou velha. Recarregue e tente de novo." });
                return;
            }
        }
        await next();
    });
}
