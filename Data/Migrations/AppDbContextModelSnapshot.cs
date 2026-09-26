using EstoqueVegetal.Features.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace EstoqueVegetal.Data.Migrations;

[DbContext(typeof(AppDbContext))]
public partial class AppDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasAnnotation("ProductVersion", "10.0.4")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(item => item.Id)
                .ValueGeneratedNever()
                .HasColumnType("uuid")
                .HasColumnName("id");
            entity.Property(item => item.CreatedAt)
                .HasColumnType("timestamp with time zone")
                .HasColumnName("created_at");
            entity.Property(item => item.Email)
                .IsRequired()
                .HasMaxLength(320)
                .HasColumnType("character varying(320)")
                .HasColumnName("email");
            entity.Property(item => item.IsActive)
                .HasColumnType("boolean")
                .HasColumnName("is_active");
            entity.Property(item => item.NormalizedEmail)
                .IsRequired()
                .HasMaxLength(320)
                .HasColumnType("character varying(320)")
                .HasColumnName("normalized_email");
            entity.Property(item => item.PasswordHash)
                .IsRequired()
                .HasMaxLength(1024)
                .HasColumnType("character varying(1024)")
                .HasColumnName("password_hash");

            entity.HasKey(item => item.Id);
            entity.HasIndex(item => item.NormalizedEmail)
                .IsUnique()
                .HasDatabaseName("ux_users_normalized_email");
            entity.ToTable("users");
        });
    }
}
