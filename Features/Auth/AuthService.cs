using EstoqueVegetal.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Features.Auth;

public sealed class AuthService
{
    private readonly AppDbContext dbContext;
    private readonly IPasswordHasher<User> passwordHasher;
    private readonly TokenService tokenService;
    private readonly User sentinelUser;
    private readonly string sentinelHash;

    public AuthService(
        AppDbContext dbContext,
        IPasswordHasher<User> passwordHasher,
        TokenService tokenService)
    {
        this.dbContext = dbContext;
        this.passwordHasher = passwordHasher;
        this.tokenService = tokenService;
        sentinelUser = new User
        {
            Id = Guid.Empty,
            Email = "sentinel@invalid.local",
            NormalizedEmail = "SENTINEL@INVALID.LOCAL",
            PasswordHash = string.Empty,
            IsActive = false,
            CreatedAt = DateTimeOffset.UnixEpoch,
        };
        sentinelHash = passwordHasher.HashPassword(sentinelUser, Guid.NewGuid().ToString());
        sentinelUser.PasswordHash = sentinelHash;
    }

    public async Task<TokenResult?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = User.NormalizeEmail(email);
        var user = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                candidate => candidate.NormalizedEmail == normalizedEmail,
                cancellationToken);
        var userToVerify = user ?? sentinelUser;
        var hashToVerify = user?.PasswordHash ?? sentinelHash;
        var verification = passwordHasher.VerifyHashedPassword(
            userToVerify,
            hashToVerify,
            password);

        if (user is null ||
            !user.IsActive ||
            verification == PasswordVerificationResult.Failed ||
            !await dbContext.Tenants.AsNoTracking().AnyAsync(
                tenant => tenant.Id == user.TenantId && tenant.IsActive,
                cancellationToken))
        {
            return null;
        }

        return tokenService.Create(user);
    }
}
