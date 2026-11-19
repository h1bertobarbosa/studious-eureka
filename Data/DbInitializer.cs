using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EstoqueVegetal.Data;

public sealed class DbInitializer(
    AppDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration,
    ILogger<DbInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.MigrateAsync(cancellationToken);

        var email = configuration["BOOTSTRAP_ADMIN_EMAIL"];
        var password = configuration["BOOTSTRAP_ADMIN_PASSWORD"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Bootstrap administrator credentials are not configured.");
            return;
        }

        var configuredId = configuration["BOOTSTRAP_TENANT_ID"];
        var tenantId = Tenant.InitialId;
        if (configuredId is not null &&
            (!Guid.TryParse(configuredId, out tenantId) || tenantId == Guid.Empty))
        {
            throw new InvalidOperationException("BOOTSTRAP_TENANT_ID must be a non-empty UUID.");
        }
        var tenantName = configuration["BOOTSTRAP_TENANT_NAME"] ?? "Organização inicial";
        if (string.IsNullOrWhiteSpace(tenantName) || tenantName.Trim().Length > 200)
        {
            throw new InvalidOperationException("BOOTSTRAP_TENANT_NAME requires 1 to 200 characters.");
        }

        dbContext.TenantContext.Initialize(tenantId);
        var normalizedEmail = User.NormalizeEmail(email);
        var existing = await dbContext.Users.AsNoTracking().SingleOrDefaultAsync(
            user => user.NormalizedEmail == normalizedEmail, cancellationToken);
        if (existing is not null)
        {
            if (existing.TenantId != tenantId)
            {
                throw new InvalidOperationException("The bootstrap user already belongs to another tenant.");
            }
            return;
        }

        // Bootstrap is a trusted administrative path, before an HTTP identity exists.
        // Conflict handling also protects simultaneous application startup.
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO tenants (id, name, is_active) VALUES ({tenantId}, {tenantName.Trim()}, TRUE) ON CONFLICT (id) DO NOTHING",
            cancellationToken);

        var user = new User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Email = email.Trim(),
            NormalizedEmail = normalizedEmail,
            PasswordHash = string.Empty,
            CreatedAt = DateTimeOffset.UtcNow,
            IsAdmin = true,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        dbContext.Users.Add(user);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
            })
        {
            dbContext.Entry(user).State = EntityState.Detached;
            if (!await dbContext.Users.AsNoTracking().AnyAsync(
                    candidate => candidate.NormalizedEmail == normalizedEmail && candidate.TenantId == tenantId,
                    cancellationToken))
            {
                throw;
            }
        }
    }
}
