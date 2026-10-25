using EstoqueVegetal.Features.Tenancy;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace EstoqueVegetal.Api.Tests.Data;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DbInitializerTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migration_enforces_unique_normalized_email()
    {
        await using var dbContext = await CreateCleanContextAsync();
        dbContext.Users.Add(CreateUser("plantas@example.com"));
        dbContext.Users.Add(CreateUser("PLANTAS@example.com"));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());

        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public async Task Bootstrap_creates_one_user_with_a_non_plaintext_password()
    {
        await using var dbContext = await CreateCleanContextAsync();
        var initializer = CreateInitializer(dbContext, "admin@example.com", "Valid-password-123!");

        await initializer.InitializeAsync();

        var users = await dbContext.Users.AsNoTracking().ToListAsync();
        var user = Assert.Single(users);
        Assert.Equal("admin@example.com", user.Email);
        Assert.Equal("ADMIN@EXAMPLE.COM", user.NormalizedEmail);
        Assert.NotEqual("Valid-password-123!", user.PasswordHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(
                user,
                user.PasswordHash,
                "Valid-password-123!"));
        Assert.True(user.IsActive);
    }

    [Fact]
    public async Task Bootstrap_is_idempotent_and_does_not_replace_existing_password()
    {
        await using var dbContext = await CreateCleanContextAsync();
        var initializer = CreateInitializer(dbContext, "admin@example.com", "First-password-123!");
        await initializer.InitializeAsync();
        var firstHash = await dbContext.Users.Select(user => user.PasswordHash).SingleAsync();

        var secondInitializer = CreateInitializer(
            dbContext,
            "ADMIN@example.com",
            "Different-password-123!");
        await secondInitializer.InitializeAsync();

        Assert.Equal(1, await dbContext.Users.CountAsync());
        Assert.Equal(firstHash, await dbContext.Users.Select(user => user.PasswordHash).SingleAsync());
    }

    [Fact]
    public async Task Bootstrap_without_complete_credentials_creates_no_user()
    {
        await using var dbContext = await CreateCleanContextAsync();
        var logger = new ListLogger<DbInitializer>();
        var initializer = CreateInitializer(dbContext, "admin@example.com", null, logger);

        await initializer.InitializeAsync();

        Assert.Equal(0, await dbContext.Users.CountAsync());
        var message = Assert.Single(logger.Messages);
        Assert.Equal("Bootstrap administrator credentials are not configured.", message);
        Assert.DoesNotContain("admin@example.com", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Concurrent_bootstrap_preserves_one_user()
    {
        await using (var setupContext = await CreateCleanContextAsync())
        {
        }

        await using var firstContext = CreateContext();
        await using var secondContext = CreateContext();
        var first = CreateInitializer(firstContext, "admin@example.com", "Valid-password-123!");
        var second = CreateInitializer(secondContext, "ADMIN@example.com", "Valid-password-123!");

        await Task.WhenAll(first.InitializeAsync(), second.InitializeAsync());

        await using var assertionContext = CreateContext();
        Assert.Equal(1, await assertionContext.Users.CountAsync());
    }

    private async Task<AppDbContext> CreateCleanContextAsync()
    {
        var dbContext = CreateContext();
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.MigrateAsync();
        return dbContext;
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .Options;
        return new AppDbContext(options, new TenantContext(Tenant.InitialId));
    }

    private static DbInitializer CreateInitializer(
        AppDbContext dbContext,
        string? email,
        string? password,
        ILogger<DbInitializer>? logger = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["BOOTSTRAP_ADMIN_EMAIL"] = email,
            ["BOOTSTRAP_ADMIN_PASSWORD"] = password,
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        return new DbInitializer(
            dbContext,
            new PasswordHasher<User>(),
            configuration,
            logger ?? NullLogger<DbInitializer>.Instance);
    }

    private static User CreateUser(string email)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = User.NormalizeEmail(email),
            PasswordHash = string.Empty,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, "Valid-password-123!");
        return user;
    }
}
