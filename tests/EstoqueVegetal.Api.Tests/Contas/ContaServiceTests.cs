using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Contas;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EstoqueVegetal.Api.Tests.Contas;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ContaServiceTests(PostgresFixture postgres)
{
    private const string Senha = "Valid-password-123!";

    [Fact]
    public async Task Create_persists_active_tenant_and_admin_user_trimmed_and_linked()
    {
        await using var dbContext = await CreateCleanContextAsync();
        var service = CreateService(dbContext);

        var result = await service.CreateAsync(
            new CreateConta("  Núcleo Verde  ", " Maria Silva ", "  Maria@Example.com ", Senha));

        Assert.Equal(201, result.Status);
        Assert.NotNull(result.Conta);
        var tenant = await dbContext.Tenants.AsNoTracking()
            .SingleAsync(item => item.Id == result.Conta!.TenantId);
        var user = await dbContext.Users.AsNoTracking()
            .SingleAsync(item => item.Id == result.Conta!.UserId);
        Assert.Equal("Núcleo Verde", tenant.Name);
        Assert.True(tenant.IsActive);
        Assert.Equal("Maria@Example.com", user.Email);
        Assert.Equal("MARIA@EXAMPLE.COM", user.NormalizedEmail);
        Assert.Equal("Maria Silva", user.Name);
        Assert.True(user.IsAdmin);
        Assert.True(user.IsActive);
        Assert.Equal(tenant.Id, user.TenantId);
    }

    [Fact]
    public async Task Create_stores_verifiable_password_hash_instead_of_plaintext()
    {
        await using var dbContext = await CreateCleanContextAsync();
        var service = CreateService(dbContext);

        var result = await service.CreateAsync(
            new CreateConta("Núcleo Verde", "Maria Silva", "maria@example.com", Senha));

        var user = await dbContext.Users.AsNoTracking()
            .SingleAsync(item => item.Id == result.Conta!.UserId);
        Assert.NotEqual(Senha, user.PasswordHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, Senha));
    }

    [Fact]
    public async Task Create_accepts_composition_free_unicode_password()
    {
        await using var dbContext = await CreateCleanContextAsync();
        var service = CreateService(dbContext);
        const string senhaUnicode = "frase secreta com acentuação";

        var result = await service.CreateAsync(
            new CreateConta("Núcleo Verde", "Maria Silva", "maria@example.com", senhaUnicode));

        Assert.Equal(201, result.Status);
        var user = await dbContext.Users.AsNoTracking()
            .SingleAsync(item => item.Id == result.Conta!.UserId);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, senhaUnicode));
    }

    [Fact]
    public async Task Create_returns_conflict_for_duplicate_email_and_keeps_no_orphan_tenant()
    {
        await using var seedContext = await CreateCleanContextAsync();
        await SeedUserAsync(seedContext, "taken@example.com");

        // Cada operação de cadastro usa um contexto próprio, como no escopo por requisição.
        await using var dbContext = CreateContext();
        var service = CreateService(dbContext);
        var result = await service.CreateAsync(
            new CreateConta("Núcleo Duplicado", "Outra Pessoa", "TAKEN@example.com", Senha));

        Assert.Equal(409, result.Status);
        Assert.Null(result.Conta);
        Assert.Equal("Não foi possível utilizar este e-mail.", result.Detail);
        await using var assertionContext = CreateContext();
        Assert.Equal(1, await assertionContext.Users.AsNoTracking().CountAsync());
        Assert.Equal(0, await assertionContext.Tenants.AsNoTracking()
            .CountAsync(item => item.Id != Tenant.InitialId));
    }

    [Fact]
    public async Task Concurrent_create_with_same_email_preserves_exactly_one_account()
    {
        await using (var setupContext = await CreateCleanContextAsync())
        {
        }

        await using var firstContext = CreateContext();
        await using var secondContext = CreateContext();

        var tasks = Task.WhenAll(
            CreateService(firstContext).CreateAsync(
                new CreateConta("Núcleo A", "Maria Silva", "race@example.com", Senha)),
            CreateService(secondContext).CreateAsync(
                new CreateConta("Núcleo B", "Maria Silva", "RACE@example.com", Senha)));
        var results = await tasks;

        Assert.Contains(results, item => item.Status == 201);
        Assert.Contains(results, item => item.Status == 409);
        await using var assertionContext = CreateContext();
        Assert.Equal(1, await assertionContext.Users.AsNoTracking()
            .CountAsync(item => item.NormalizedEmail == "RACE@EXAMPLE.COM"));
        Assert.Equal(1, await assertionContext.Tenants.AsNoTracking()
            .CountAsync(item => item.Id != Tenant.InitialId));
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
        return new AppDbContext(options, new TenantContext());
    }

    private static ContaService CreateService(AppDbContext dbContext) =>
        new(dbContext, new PasswordHasher<User>(), TimeProvider.System);

    private static async Task SeedUserAsync(AppDbContext dbContext, string email)
    {
        dbContext.TenantContext.Initialize(Tenant.InitialId);
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = User.NormalizeEmail(email),
            PasswordHash = string.Empty,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Senha);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
    }
}
