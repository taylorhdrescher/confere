using Confere.Api.Lojas;
using Confere.Dominio.Cobrancas;
using Confere.Dominio.Devolucoes;
using Confere.Dominio.Med;
using Confere.Dominio.Recebimentos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Confere.Api.Comum;

/// <summary>
/// Qual loja está sendo atendida neste pedido. Preenchido pelo login (ou pelo
/// webhook, a partir da URL). Toda consulta filtra por ela automaticamente.
/// </summary>
public sealed class ContextoLoja
{
    public long? LojaId { get; set; }
}

public sealed class AppDb(DbContextOptions<AppDb> options, ContextoLoja contexto) : DbContext(options)
{
    public DbSet<Loja> Lojas => Set<Loja>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Cobranca> Cobrancas => Set<Cobranca>();
    public DbSet<Recebimento> Recebimentos => Set<Recebimento>();
    public DbSet<Devolucao> Devolucoes => Set<Devolucao>();
    public DbSet<CasoMed> CasosMed => Set<CasoMed>();
    public DbSet<Alerta> Alertas => Set<Alerta>();
    public DbSet<ConferenciaComprovante> Conferencias => Set<ConferenciaComprovante>();
    public DbSet<EventoBanco> Eventos => Set<EventoBanco>();

    /// <summary>Lido pelos filtros a cada consulta (por isso é propriedade do próprio contexto).</summary>
    public long LojaAtual => contexto.LojaId ?? -1;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        // Enums como texto: o banco fica legível ("Paga", não "2").
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);

        // Horários sempre em UTC. O PostgreSQL só aceita UTC em timestamptz; o
        // SQLite não sabe ordenar DateTimeOffset, então lá vira número (ticks).
        if (Database.IsSqlite())
        {
            configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();
            configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<UtcTicksConverter>();
        }
        else
        {
            configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcConverter>();
            configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<UtcConverter>();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<Loja>(e =>
        {
            e.ToTable("loja");
            e.HasIndex(l => l.PublicId).IsUnique();
            e.HasIndex(l => l.ChavePix).IsUnique();
            e.Property(l => l.Nome).HasMaxLength(80);
            e.Property(l => l.Cidade).HasMaxLength(60);
            e.Property(l => l.ChavePix).HasMaxLength(77);
            e.Ignore(l => l.Expediente);
        });

        modelBuilder.Entity<Usuario>(e =>
        {
            e.ToTable("usuario");
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Nome).HasMaxLength(80);
            e.Property(u => u.Email).HasMaxLength(120);
            e.HasOne<Loja>().WithMany().HasForeignKey(u => u.LojaId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(u => u.LojaId == LojaAtual);
        });

        modelBuilder.Entity<Cobranca>(e =>
        {
            e.ToTable("cobranca");
            e.HasIndex(c => new { c.LojaId, c.Txid }).IsUnique();
            e.HasIndex(c => new { c.LojaId, c.CriadaEm });
            e.Property(c => c.Txid).HasMaxLength(25);
            e.Property(c => c.Descricao).HasMaxLength(80);
            e.HasOne<Loja>().WithMany().HasForeignKey(c => c.LojaId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(c => c.LojaId == LojaAtual);
        });

        modelBuilder.Entity<Recebimento>(e =>
        {
            e.ToTable("recebimento");
            e.HasIndex(r => new { r.LojaId, r.EndToEndId }).IsUnique();
            e.HasIndex(r => new { r.LojaId, r.RecebidoEm });
            e.HasIndex(r => new { r.LojaId, r.PagadorChave });
            e.Property(r => r.EndToEndId).HasMaxLength(32);
            e.Property(r => r.CodigoBusca).HasMaxLength(32);
            e.HasIndex(r => new { r.LojaId, r.CodigoBusca });
            e.Property(r => r.Txid).HasMaxLength(35);
            e.Property(r => r.PagadorNome).HasMaxLength(120);
            e.Property(r => r.PagadorDocumento).HasMaxLength(20);
            e.Property(r => r.PagadorChave).HasMaxLength(64);
            e.Property(r => r.PagadorBanco).HasMaxLength(60);
            e.Property(r => r.Venda).HasMaxLength(140);
            e.Property(r => r.Versao).IsConcurrencyToken();
            e.Ignore(r => r.LivreCentavos);
            e.Ignore(r => r.Situacao);
            e.Ignore(r => r.Solto);
            e.HasOne<Loja>().WithMany().HasForeignKey(r => r.LojaId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(r => r.LojaId == LojaAtual);
        });

        modelBuilder.Entity<Devolucao>(e =>
        {
            e.ToTable("devolucao");
            e.HasIndex(d => new { d.LojaId, d.IdDevolucao }).IsUnique();
            e.HasIndex(d => new { d.LojaId, d.Status });
            e.Property(d => d.Motivo).HasMaxLength(Devolucao.MotivoMaximo);
            e.Property(d => d.MotivoRecusa).HasMaxLength(Devolucao.MotivoMaximo);
            e.Property(d => d.IdDevolucao).HasMaxLength(32);
            e.Property(d => d.Falha).HasMaxLength(200);
            e.Ignore(d => d.EmAndamento);
            e.HasOne<Recebimento>().WithMany().HasForeignKey(d => d.RecebimentoId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(d => d.LojaId == LojaAtual);
        });

        modelBuilder.Entity<CasoMed>(e =>
        {
            e.ToTable("caso_med");
            e.HasIndex(c => new { c.LojaId, c.IdNotificacao }).IsUnique();
            e.Property(c => c.IdNotificacao).HasMaxLength(64);
            e.Property(c => c.Motivo).HasMaxLength(200);
            e.Ignore(c => c.Aberto);
            e.HasOne<Recebimento>().WithMany().HasForeignKey(c => c.RecebimentoId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(c => c.Evidencias).WithOne().HasForeignKey(ev => ev.CasoMedId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(c => c.Evidencias).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.HasQueryFilter(c => c.LojaId == LojaAtual);
        });

        modelBuilder.Entity<EvidenciaMed>(e =>
        {
            e.ToTable("evidencia_med");
            e.Property(ev => ev.Descricao).HasMaxLength(CasoMed.EvidenciaMaxima);
        });

        modelBuilder.Entity<Alerta>(e =>
        {
            e.ToTable("alerta");
            e.HasIndex(a => new { a.LojaId, a.CriadoEm });
            e.Property(a => a.Mensagem).HasMaxLength(400);
            e.Property(a => a.Nota).HasMaxLength(200);
            e.HasOne<Loja>().WithMany().HasForeignKey(a => a.LojaId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(a => a.LojaId == LojaAtual);
        });

        modelBuilder.Entity<ConferenciaComprovante>(e =>
        {
            e.ToTable("conferencia");
            e.HasIndex(c => new { c.LojaId, c.Em });
            e.Property(c => c.Codigo).HasMaxLength(40);
            e.HasOne<Loja>().WithMany().HasForeignKey(c => c.LojaId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(c => c.LojaId == LojaAtual);
        });

        modelBuilder.Entity<EventoBanco>(e =>
        {
            e.ToTable("evento_banco");
            e.HasIndex(ev => new { ev.LojaId, ev.EventoId }).IsUnique();
            e.HasIndex(ev => new { ev.LojaId, ev.Status });
            e.Property(ev => ev.EventoId).HasMaxLength(64);
            e.Property(ev => ev.Tipo).HasMaxLength(40);
            e.Property(ev => ev.Erro).HasMaxLength(300);
            e.Property(ev => ev.EndToEndId).HasMaxLength(32);
            e.HasOne<Loja>().WithMany().HasForeignKey(ev => ev.LojaId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(ev => ev.LojaId == LojaAtual);
        });
    }

    private sealed class UtcTicksConverter() : ValueConverter<DateTimeOffset, long>(
        v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero));

    private sealed class UtcConverter() : ValueConverter<DateTimeOffset, DateTimeOffset>(
        v => v.ToUniversalTime(), v => v);
}
