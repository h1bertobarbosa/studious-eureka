using EstoqueVegetal.Features.Tenancy;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EstoqueVegetal.Api.Tests.Auth;

[Trait("Category", "Unit")]
public sealed class AuthServiceTests
{
    [Fact]
    public async Task Valid_credentials_return_the_specified_bearer_token()
    {
        await using var dbContext = CreateContext();
        var passwordHasher = new TrackingPasswordHasher();
        var user = CreateUser("admin@example.com", passwordHasher, "Correct-password-123!");
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext, passwordHasher);

        var result = await service.LoginAsync(" ADMIN@example.com ", "Correct-password-123!");

        Assert.NotNull(result);
        Assert.Equal("Bearer", result.TokenType);
        Assert.Equal(3600, result.ExpiresIn);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
        Assert.Equal(1, passwordHasher.VerifyCalls);
    }

    [Fact]
    public async Task Unknown_email_returns_the_same_invalid_result_after_hash_verification()
    {
        await using var dbContext = CreateContext();
        var passwordHasher = new TrackingPasswordHasher();
        var service = CreateService(dbContext, passwordHasher);

        var result = await service.LoginAsync("missing@example.com", "Any-password-123!");

        Assert.Null(result);
        Assert.Equal(1, passwordHasher.VerifyCalls);
        Assert.Equal(Guid.Empty, passwordHasher.LastVerifiedUserId);
    }

    [Fact]
    public async Task Wrong_password_returns_the_same_invalid_result()
    {
        await using var dbContext = CreateContext();
        var passwordHasher = new TrackingPasswordHasher();
        var user = CreateUser("admin@example.com", passwordHasher, "Correct-password-123!");
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext, passwordHasher);

        var result = await service.LoginAsync("admin@example.com", "Wrong-password-123!");

        Assert.Null(result);
        Assert.Equal(1, passwordHasher.VerifyCalls);
        Assert.Equal(user.Id, passwordHasher.LastVerifiedUserId);
    }

    [Fact]
    public async Task Inactive_user_returns_the_same_invalid_result()
    {
        await using var dbContext = CreateContext();
        var passwordHasher = new TrackingPasswordHasher();
        var user = CreateUser("admin@example.com", passwordHasher, "Correct-password-123!");
        user.IsActive = false;
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext, passwordHasher);

        var result = await service.LoginAsync("admin@example.com", "Correct-password-123!");

        Assert.Null(result);
        Assert.Equal(1, passwordHasher.VerifyCalls);
        Assert.Equal(user.Id, passwordHasher.LastVerifiedUserId);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options, new TenantContext(Tenant.InitialId));
        db.Tenants.Add(new Tenant { Id = Tenant.InitialId, Name = "Test" });
        db.SaveChanges();
        return db;
    }

    private static AuthService CreateService(
        AppDbContext dbContext,
        IPasswordHasher<User> passwordHasher)
    {
        var jwtOptions = Options.Create(new JwtOptions
        {
            Issuer = "estoque-vegetal-api",
            Audience = "estoque-vegetal-client",
            Key = "a-secure-signing-key-at-least-32-bytes",
            ExpirationMinutes = 60,
        });
        return new AuthService(
            dbContext,
            passwordHasher,
            new TokenService(jwtOptions, TimeProvider.System));
    }

    private static User CreateUser(
        string email,
        IPasswordHasher<User> passwordHasher,
        string password)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = User.NormalizeEmail(email),
            PasswordHash = string.Empty,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        return user;
    }

    private sealed class TrackingPasswordHasher : IPasswordHasher<User>
    {
        public int VerifyCalls { get; private set; }

        public Guid? LastVerifiedUserId { get; private set; }

        public string HashPassword(User user, string providedPassword) =>
            $"hashed:{providedPassword}";

        public PasswordVerificationResult VerifyHashedPassword(
            User user,
            string hashedPassword,
            string providedPassword)
        {
            VerifyCalls++;
            LastVerifiedUserId = user.Id;
            return hashedPassword == $"hashed:{providedPassword}"
                ? PasswordVerificationResult.Success
                : PasswordVerificationResult.Failed;
        }
    }
}
