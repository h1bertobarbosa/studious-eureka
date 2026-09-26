using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Estoque;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<EstoqueLiquido> EstoquesLiquidos => Set<EstoqueLiquido>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<User>();

        user.ToTable("users");
        user.HasKey(item => item.Id);
        user.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        user.Property(item => item.Email).HasColumnName("email").HasMaxLength(320);
        user.Property(item => item.NormalizedEmail)
            .HasColumnName("normalized_email")
            .HasMaxLength(320);
        user.Property(item => item.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(1024);
        user.Property(item => item.IsActive).HasColumnName("is_active");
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
    }
}
