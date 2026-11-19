using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EstoqueVegetal.Features.Usuarios;

public sealed class UsuarioService(AppDbContext db, IPasswordHasher<User> hasher, TimeProvider clock)
{
    private IQueryable<User> Scoped => db.Users.Where(user => user.TenantId == db.CurrentTenantId);

    public Task<User?> GetAsync(Guid id, CancellationToken ct) => Scoped.SingleOrDefaultAsync(user => user.Id == id, ct);

    public async Task<PagedUsuarios> ListAsync(string? email, bool? active, int page, int pageSize, CancellationToken ct)
    {
        var query = Scoped.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(email))
        {
            var search = User.NormalizeEmail(email);
            query = query.Where(user => user.NormalizedEmail.Contains(search));
        }
        if (active.HasValue) query = query.Where(user => user.IsActive == active.Value);
        var count = await query.CountAsync(ct);
        var users = await query.OrderBy(user => user.NormalizedEmail).ThenBy(user => user.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(users.Select(UsuarioResponse.From).ToArray(), page, pageSize, count, (int)Math.Ceiling(count / (double)pageSize));
    }

    public async Task<UsuarioOperation> CreateAsync(CreateUsuario request, CancellationToken ct)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = request.Name?.Trim(),
            Email = request.Email!.Trim(),
            NormalizedEmail = User.NormalizeEmail(request.Email),
            PasswordHash = "",
            IsAdmin = request.IsAdmin,
            CreatedAt = clock.GetUtcNow(),
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        db.Users.Add(user);
        return await SaveAsync(user, ct);
    }

    public async Task<UsuarioOperation> UpdateAsync(User user, UpdateUsuario request, Guid actor, CancellationToken ct)
    {
        // Serialize access changes per organization and recheck the actor under the lock.
        // This prevents two administrators from concurrently removing each other's access.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM tenants WHERE id = {db.CurrentTenantId} FOR UPDATE", ct);
        if (!await Scoped.AnyAsync(candidate => candidate.Id == actor && candidate.IsActive && candidate.IsAdmin, ct))
            return new(403, null, "Seu acesso administrativo foi alterado. Entre novamente.");
        if (user.Id == actor && (!request.IsActive!.Value || !request.IsAdmin!.Value))
            return new(409, null, "Você não pode desativar sua conta ou remover seu próprio perfil de administrador.");
        if (user.IsActive != request.IsActive!.Value) user.AuthVersion++;
        if (request.Name is not null) user.Name = request.Name.Trim();
        user.Email = request.Email!.Trim();
        user.NormalizedEmail = User.NormalizeEmail(request.Email);
        user.IsAdmin = request.IsAdmin!.Value;
        user.IsActive = request.IsActive!.Value;
        user.Version++;
        var result = await SaveAsync(user, ct);
        if (result.User is not null) await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<UsuarioOperation> ChangePasswordAsync(User user, string? currentPassword, string password, bool requireCurrent, CancellationToken ct)
    {
        if (requireCurrent && (string.IsNullOrEmpty(currentPassword) || currentPassword.Length > 128 ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword) == PasswordVerificationResult.Failed))
            return new(400, null, "A senha atual está incorreta.");
        user.PasswordHash = hasher.HashPassword(user, password);
        user.AuthVersion++;
        user.Version++;
        return await SaveAsync(user, ct);
    }

    internal async Task<UsuarioOperation> SaveAsync(User user, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return new(200, user);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(412, null, "O usuário foi alterado. Atualize a listagem e tente novamente.");
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new(409, null, "Não foi possível utilizar este e-mail.");
        }
    }
}

public sealed record UsuarioOperation(int Status, User? User, string? Detail = null);
public sealed record CreateUsuario(string? Email, string? Password, bool IsAdmin = false, string? Name = null);
public sealed record UpdateUsuario(string? Email, bool? IsAdmin, bool? IsActive, string? Name = null);
public sealed record UsuarioResponse(Guid Id, string Email, bool IsAdmin, bool IsActive, DateTimeOffset CreatedAt, int Version, string? Name)
{
    public static UsuarioResponse From(User user) => new(user.Id, user.Email, user.IsAdmin, user.IsActive, user.CreatedAt, user.Version, user.Name);
}
public sealed record PagedUsuarios(IReadOnlyList<UsuarioResponse> Items, int Page, int PageSize, int TotalCount, int TotalPages);
