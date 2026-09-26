using EstoqueVegetal.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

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
    }
}
