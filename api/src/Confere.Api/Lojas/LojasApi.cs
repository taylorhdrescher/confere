using System.ComponentModel.DataAnnotations;
using Confere.Api.Comum;
using Confere.Dominio;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Lojas;

public sealed record CadastroEntrada(
    [Required, StringLength(80, MinimumLength = 2)] string NomeLoja,
    [Required, StringLength(60, MinimumLength = 2)] string Cidade,
    [Required, StringLength(77, MinimumLength = 5)] string ChavePix,
    [Required, StringLength(80, MinimumLength = 2)] string Nome,
    [Required, EmailAddress, StringLength(120)] string Email,
    [Required, StringLength(72, MinimumLength = 10)] string Senha);

public sealed record LoginEntrada([Required, EmailAddress] string Email, [Required, StringLength(72)] string Senha);

public sealed record LojaEntrada(
    [Required, StringLength(80, MinimumLength = 2)] string Nome,
    [Required, StringLength(60, MinimumLength = 2)] string Cidade,
    [Required, StringLength(77, MinimumLength = 5)] string ChavePix,
    TimeOnly Abre,
    TimeOnly Fecha,
    [Range(0, 5_000_00)] long LimiteDevolucaoCaixaCentavos);

public sealed record CaixaEntrada(
    [Required, StringLength(80, MinimumLength = 2)] string Nome,
    [Required, EmailAddress, StringLength(120)] string Email,
    [Required, StringLength(72, MinimumLength = 10)] string Senha);

public sealed record AtivoEntrada(bool Ativo);

public sealed record LojaSaida(long Id, string Nome, string Cidade, string ChavePix, TimeOnly Abre, TimeOnly Fecha, long LimiteDevolucaoCaixaCentavos, bool Demo, DateTimeOffset? ExpiraEm)
{
    public static LojaSaida De(Loja l) => new(l.Id, l.Nome, l.Cidade, l.ChavePix, l.Abre, l.Fecha, l.LimiteDevolucaoCaixaCentavos, l.Demo, l.ExpiraEm);
}

public sealed record UsuarioSaida(long Id, string Nome, string Email, Papel Papel, bool Ativo, DateTimeOffset? UltimoAcesso)
{
    public static UsuarioSaida De(Usuario u) => new(u.Id, u.Nome, u.Email, u.Papel, u.Ativo, u.UltimoAcesso);
}

public sealed record EuSaida(UsuarioSaida Usuario, LojaSaida Loja, DateTimeOffset Agora);

public static class LojasApi
{
    public static void MapLojas(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Acesso");

        auth.MapGet("/csrf", (HttpContext ctx) =>
        {
            Seguranca.EmitirCsrf(ctx);
            return Results.NoContent();
        }).WithSummary("Entrega o token anti-CSRF no cookie CONFERE_XSRF");

        auth.MapPost("/cadastro", async (CadastroEntrada e, HttpContext ctx, AppDb db, ContextoLoja contexto, IPasswordHasher<Usuario> hasher, Protecao protecao, TimeProvider relogio) =>
        {
            var email = e.Email.Trim().ToLowerInvariant();
            if (await db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email)) throw new RegraException("Já existe uma conta com esse e-mail.");
            var chave = e.ChavePix.Trim();
            if (await db.Lojas.AnyAsync(l => l.ChavePix == chave)) throw new RegraException("Essa chave Pix já está cadastrada em outra loja.");

            var agora = relogio.GetUtcNow();
            var loja = new Loja
            {
                Nome = e.NomeLoja.Trim(), Cidade = e.Cidade.Trim(), ChavePix = chave, CriadaEm = agora,
                SegredoWebhookCifrado = protecao.Cifrar(Protecao.NovoSegredo()), SegredoTrocadoEm = agora,
            };
            db.Lojas.Add(loja);
            await db.SaveChangesAsync();
            contexto.LojaId = loja.Id;

            var dono = new Usuario { LojaId = loja.Id, Nome = e.Nome.Trim(), Email = email, Papel = Papel.Dono, CriadoEm = agora };
            dono.SenhaHash = hasher.HashPassword(dono, e.Senha);
            db.Usuarios.Add(dono);
            await db.SaveChangesAsync();

            await Seguranca.EntrarAsync(ctx, dono);
            return Results.Created("/api/eu", new EuSaida(UsuarioSaida.De(dono), LojaSaida.De(loja), agora));
        }).RequireRateLimiting(Seguranca.LimiteCadastro).WithSummary("Cria a loja e a conta do dono, e já entra");

        auth.MapPost("/entrar", async (LoginEntrada e, HttpContext ctx, AppDb db, ContextoLoja contexto, IPasswordHasher<Usuario> hasher, TimeProvider relogio) =>
        {
            var email = e.Email.Trim().ToLowerInvariant();
            var u = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Email == email);
            // Mesmo erro para e-mail inexistente e senha errada: não revela quem tem conta.
            if (u is null || !u.Ativo || hasher.VerifyHashedPassword(u, u.SenhaHash, e.Senha) == PasswordVerificationResult.Failed)
            {
                return Results.Problem(statusCode: 401, title: "Não entrou", detail: "E-mail ou senha não conferem.");
            }
            u.UltimoAcesso = relogio.GetUtcNow();
            await db.SaveChangesAsync();
            contexto.LojaId = u.LojaId;
            await Seguranca.EntrarAsync(ctx, u);
            var loja = await db.Lojas.FirstAsync(l => l.Id == u.LojaId);
            return Results.Ok(new EuSaida(UsuarioSaida.De(u), LojaSaida.De(loja), relogio.GetUtcNow()));
        }).RequireRateLimiting(Seguranca.LimiteLogin).WithSummary("Entra com e-mail e senha");

        auth.MapPost("/sair", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            ctx.Response.Cookies.Delete(Seguranca.CookieCsrf);
            return Results.NoContent();
        }).WithSummary("Sai");

        app.MapGet("/api/eu", async (HttpContext ctx, AppDb db, TimeProvider relogio) =>
        {
            var atual = UsuarioAtual.De(ctx.User);
            var u = await db.Usuarios.FirstAsync(x => x.Id == atual.Id);
            var loja = await db.Lojas.FirstAsync(l => l.Id == atual.LojaId);
            return new EuSaida(UsuarioSaida.De(u), LojaSaida.De(loja), relogio.GetUtcNow());
        }).RequireAuthorization(Seguranca.Logado).WithTags("Acesso").WithSummary("Quem está logado e qual a loja");

        var loja = app.MapGroup("/api/loja").WithTags("Loja").RequireAuthorization(Seguranca.SoDono);

        loja.MapPut("", async (LojaEntrada e, HttpContext ctx, AppDb db) =>
        {
            var l = await db.Lojas.FirstAsync(x => x.Id == UsuarioAtual.De(ctx.User).LojaId);
            var chave = e.ChavePix.Trim();
            if (chave != l.ChavePix && await db.Lojas.AnyAsync(x => x.ChavePix == chave)) throw new RegraException("Essa chave Pix já está cadastrada em outra loja.");
            if (l.Demo && chave != l.ChavePix) throw new RegraException("Na demonstração a chave Pix é fictícia e não muda.");
            l.Nome = e.Nome.Trim();
            l.Cidade = e.Cidade.Trim();
            l.ChavePix = chave;
            l.Abre = e.Abre;
            l.Fecha = e.Fecha;
            l.LimiteDevolucaoCaixaCentavos = e.LimiteDevolucaoCaixaCentavos;
            await db.SaveChangesAsync();
            return LojaSaida.De(l);
        }).WithSummary("Muda os dados e as regras da loja");

        var equipe = app.MapGroup("/api/equipe").WithTags("Equipe").RequireAuthorization(Seguranca.SoDono);

        equipe.MapGet("", async (AppDb db) =>
            (await db.Usuarios.OrderBy(u => u.Papel).ThenBy(u => u.Nome).ToListAsync()).Select(UsuarioSaida.De))
            .WithSummary("Quem acessa a loja");

        equipe.MapPost("", async (CaixaEntrada e, HttpContext ctx, AppDb db, IPasswordHasher<Usuario> hasher, TimeProvider relogio) =>
        {
            var atual = UsuarioAtual.De(ctx.User);
            var l = await db.Lojas.FirstAsync(x => x.Id == atual.LojaId);
            if (l.Demo) throw new RegraException("Na demonstração não dá para criar acessos. Cadastre sua loja para isso.");
            var email = e.Email.Trim().ToLowerInvariant();
            if (await db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email)) throw new RegraException("Já existe uma conta com esse e-mail.");
            var caixa = new Usuario { LojaId = atual.LojaId, Nome = e.Nome.Trim(), Email = email, Papel = Papel.Caixa, CriadoEm = relogio.GetUtcNow() };
            caixa.SenhaHash = hasher.HashPassword(caixa, e.Senha);
            db.Usuarios.Add(caixa);
            await db.SaveChangesAsync();
            return Results.Created($"/api/equipe/{caixa.Id}", UsuarioSaida.De(caixa));
        }).WithSummary("Cria o acesso de um caixa");

        equipe.MapPatch("/{id:long}", async (long id, AtivoEntrada e, HttpContext ctx, AppDb db) =>
        {
            var atual = UsuarioAtual.De(ctx.User);
            var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NaoEncontradoException("Pessoa não encontrada.");
            if (u.Id == atual.Id) throw new RegraException("Você não pode desligar o seu próprio acesso.");
            if (u.Ativo != e.Ativo)
            {
                u.Ativo = e.Ativo;
                u.VersaoSessao++; // derruba as sessões abertas dessa pessoa
            }
            await db.SaveChangesAsync();
            return UsuarioSaida.De(u);
        }).WithSummary("Liga ou desliga um acesso (desligar derruba a sessão na hora)");
    }
}
