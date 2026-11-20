using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EstoqueVegetal.Features.Contas;

public sealed class ContaService(AppDbContext db, IPasswordHasher<User> hasher, TimeProvider clock)
{
    public async Task<ContaOperation> CreateAsync(CreateConta request, CancellationToken ct = default)
    {
        var tenantId = Guid.NewGuid();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = request.Name!.Trim(),
            Email = request.Email!.Trim(),
            NormalizedEmail = User.NormalizeEmail(request.Email),
            PasswordHash = string.Empty,
            IsAdmin = true,
            CreatedAt = clock.GetUtcNow(),
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);

        // Self-service signup is an unauthenticated path: the new tenant becomes
        // the context for this save, exactly like the trusted bootstrap path.
        db.TenantContext.Initialize(tenantId);
        db.Tenants.Add(new Tenant { Id = tenantId, Name = request.OrganizationName!.Trim() });
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
            return new(201, new ContaCriada(tenantId, user.Id));
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
        })
        {
            return new(409, null, "Não foi possível utilizar este e-mail.");
        }
    }
}

public sealed record CreateConta(string? OrganizationName, string? Name, string? Email, string? Password);
public sealed record ContaCriada(Guid TenantId, Guid UserId);
public sealed record ContaOperation(int Status, ContaCriada? Conta, string? Detail = null);
