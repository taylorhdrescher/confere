using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Confere.Api.Comum;

/// <summary>
/// O modelo muda um pouco entre SQLite e PostgreSQL (como as datas são
/// gravadas). O EF guarda um modelo por tipo de contexto; aqui guardamos um
/// por banco, para os dois poderem rodar no mesmo processo (nos testes).
/// </summary>
public sealed class ChaveModeloPorBanco : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
    {
        ArgumentNullException.ThrowIfNull(context);
        return (context.GetType(), context.Database.ProviderName, designTime);
    }
}

/// <summary>Usado só pelo "dotnet ef" para gerar as migrações do PostgreSQL.</summary>
public sealed class AppDbParaMigracoes : IDesignTimeDbContextFactory<AppDb>
{
    public AppDb CreateDbContext(string[] args) => new(Opcoes("Host=localhost;Database=confere;Username=confere;Password=confere"), new ContextoLoja());

    public static DbContextOptions<AppDb> Opcoes(string conexao) => new DbContextOptionsBuilder<AppDb>()
        .UseNpgsql(conexao)
        .ReplaceService<IModelCacheKeyFactory, ChaveModeloPorBanco>()
        .Options;
}
