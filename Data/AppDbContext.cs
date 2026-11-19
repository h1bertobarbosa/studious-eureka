using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Tenancy;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Data;

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    TenantContext tenantContext)
    : DbContext(options)
{
    public TenantContext TenantContext { get; } = tenantContext;

    public Guid? CurrentTenantId => TenantContext.TenantId;

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<User> Users => Set<User>();

    public DbSet<EstoqueLiquido> EstoquesLiquidos => Set<EstoqueLiquido>();

    public DbSet<Sessao> Sessoes => Set<Sessao>();

    public DbSet<SessaoVegetal> SessaoVegetais => Set<SessaoVegetal>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var tenant = modelBuilder.Entity<Tenant>();
        tenant.ToTable("tenants");
        tenant.HasKey(item => item.Id);
        tenant.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        tenant.Property(item => item.Name).HasColumnName("name").HasMaxLength(200);
        tenant.Property(item => item.IsActive).HasColumnName("is_active");
        tenant.HasData(new Tenant { Id = Tenant.InitialId, Name = "Organização inicial" });

        ConfigureTenant<User>(modelBuilder);
        ConfigureTenant<EstoqueLiquido>(modelBuilder);
        ConfigureTenant<Sessao>(modelBuilder);
        ConfigureTenant<SessaoVegetal>(modelBuilder);
        modelBuilder.Entity<EstoqueLiquido>()
            .HasQueryFilter(item => CurrentTenantId != null && item.TenantId == CurrentTenantId);
        modelBuilder.Entity<Sessao>()
            .HasQueryFilter(item => CurrentTenantId != null && item.TenantId == CurrentTenantId);
        modelBuilder.Entity<SessaoVegetal>()
            .HasQueryFilter(item => CurrentTenantId != null && item.TenantId == CurrentTenantId);

        var user = modelBuilder.Entity<User>();

        user.ToTable("users");
        user.HasKey(item => item.Id);
        user.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        user.Property(item => item.Name).HasColumnName("name").HasMaxLength(200);
        user.Property(item => item.Email).HasColumnName("email").HasMaxLength(320);
        user.Property(item => item.NormalizedEmail)
            .HasColumnName("normalized_email")
            .HasMaxLength(320);
        user.Property(item => item.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(1024);
        user.Property(item => item.IsActive).HasColumnName("is_active");
        user.Property(item => item.IsAdmin).HasColumnName("is_admin");
        user.Property(item => item.Version).HasColumnName("version").IsConcurrencyToken();
        user.Property(item => item.AuthVersion).HasColumnName("auth_version");
        user.Property(item => item.CreatedAt).HasColumnName("created_at");
        user.HasIndex(item => item.NormalizedEmail)
            .IsUnique()
            .HasDatabaseName("ux_users_normalized_email");

        var estoqueLiquido = modelBuilder.Entity<EstoqueLiquido>();

        estoqueLiquido.ToTable("estoques_liquidos");
        estoqueLiquido.HasKey(item => item.Id);
        estoqueLiquido.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        estoqueLiquido.Property(item => item.TipoRecipiente)
            .HasColumnName("tipo_recipiente")
            .HasConversion(
                tipo => tipo.ToString().ToLowerInvariant(),
                valor => Enum.Parse<TipoRecipiente>(valor, ignoreCase: true))
            .HasMaxLength(10);
        estoqueLiquido.Property(item => item.QuantidadeRecipientes)
            .HasColumnName("quantidade_recipientes");
        estoqueLiquido.Property(item => item.VolumeMl).HasColumnName("volume_ml");
        estoqueLiquido.Property(item => item.MestrePreparo)
            .HasColumnName("mestre_preparo")
            .HasMaxLength(200);
        estoqueLiquido.Property(item => item.LocalPreparo)
            .HasColumnName("local_preparo")
            .HasMaxLength(200);
        estoqueLiquido.Property(item => item.Observacoes)
            .HasColumnName("observacoes")
            .HasMaxLength(1000);
        estoqueLiquido.Property(item => item.RegistradoPor).HasColumnName("registrado_por");
        estoqueLiquido.Property(item => item.CriadoEm).HasColumnName("criado_em");

        var sessao = modelBuilder.Entity<Sessao>();

        sessao.ToTable("sessoes");
        sessao.HasKey(item => item.Id);
        sessao.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        sessao.Property(item => item.Nome).HasColumnName("sessao").HasMaxLength(100);
        sessao.Property(item => item.Data).HasColumnName("data");
        sessao.Property(item => item.TipoSessao).HasColumnName("tipo_sessao").HasMaxLength(100);
        sessao.Property(item => item.Dirigente).HasColumnName("dirigente").HasMaxLength(200);
        sessao.Property(item => item.MestreAssistente)
            .HasColumnName("mestre_assistente")
            .HasMaxLength(200);
        sessao.Property(item => item.Auxiliar).HasColumnName("auxiliar").HasMaxLength(200);
        sessao.Property(item => item.Explanacao).HasColumnName("explanacao").HasMaxLength(1000);
        sessao.Property(item => item.LeituraDocumento)
            .HasColumnName("leitura_documento")
            .HasMaxLength(1000);
        sessao.Property(item => item.QuantidadeFiltradaMl).HasColumnName("quantidade_filtrada_ml");
        sessao.Property(item => item.SaldoMl).HasColumnName("saldo_ml");
        sessao.Property(item => item.QuantidadeConsumidaMl)
            .HasColumnName("quantidade_consumida_ml");
        sessao.Property(item => item.Copos).HasColumnName("copos");
        sessao.Property(item => item.RegistradoPor).HasColumnName("registrado_por");
        sessao.Property(item => item.EstoqueSaldoId).HasColumnName("estoque_saldo_id");
        sessao.Property(item => item.CriadoEm).HasColumnName("criado_em");

        var sessaoVegetal = modelBuilder.Entity<SessaoVegetal>();

        sessaoVegetal.ToTable("sessao_vegetais");
        sessaoVegetal.HasKey(item => item.Id);
        sessaoVegetal.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        sessaoVegetal.Property(item => item.SessaoId).HasColumnName("sessao_id");
        sessaoVegetal.Property(item => item.EstoqueId).HasColumnName("estoque_id");
        sessaoVegetal.Property(item => item.VolumeMl).HasColumnName("volume_ml");
        estoqueLiquido.HasAlternateKey(item => new { item.TenantId, item.Id });
        sessao.HasAlternateKey(item => new { item.TenantId, item.Id });
        sessao.HasOne<EstoqueLiquido>()
            .WithMany()
            .HasForeignKey(item => new { item.TenantId, item.EstoqueSaldoId })
            .HasPrincipalKey(item => new { item.TenantId, item.Id })
            .OnDelete(DeleteBehavior.Restrict);
        sessaoVegetal.HasOne<EstoqueLiquido>()
            .WithMany()
            .HasForeignKey(item => new { item.TenantId, item.EstoqueId })
            .HasPrincipalKey(item => new { item.TenantId, item.Id })
            .OnDelete(DeleteBehavior.Restrict);
        sessaoVegetal.HasOne<Sessao>()
            .WithMany()
            .HasForeignKey(item => new { item.TenantId, item.SessaoId })
            .HasPrincipalKey(item => new { item.TenantId, item.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureTenant<T>(ModelBuilder builder) where T : class, ITenantOwned
    {
        var entity = builder.Entity<T>();
        entity.Property(item => item.TenantId).HasColumnName("tenant_id").IsConcurrencyToken();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(item => item.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceTenant();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnforceTenant();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnforceTenant()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>()
                     .Where(item => item.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (CurrentTenantId is not { } id || id == Guid.Empty)
            {
                throw new InvalidOperationException("A tenant is required to save tenant-owned resources.");
            }

            if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty)
            {
                entry.Entity.TenantId = id;
            }

            if (entry.Entity.TenantId != id ||
                (entry.State != EntityState.Added && entry.Property(nameof(ITenantOwned.TenantId)).OriginalValue is Guid original && original != id))
            {
                throw new InvalidOperationException("Cross-tenant writes are not allowed.");
            }
        }
    }
}
