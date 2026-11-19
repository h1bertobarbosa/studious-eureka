using EstoqueVegetal.Features.Tenancy;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EstoqueVegetal.Api.Tests.Auth;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CurrentUserEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Token_from_login_returns_the_authenticated_id_email_and_admin_permission()
    {
        await using var factory = await CreateFactoryAsync();
        var user = await SeedUserAsync(factory);
        using var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin@example.com", "Correct-password-123!"));
        var token = await login.Content.ReadFromJsonAsync<TokenResult>();
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);

        var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4, json.EnumerateObject().Count());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("name").ValueKind);
        Assert.False(json.GetProperty("isAdmin").GetBoolean());
        Assert.Equal(user.Id, json.GetProperty("id").GetGuid());
        Assert.Equal(user.Email, json.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Missing_token_returns_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_with_invalid_signature_returns_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new(
            "Bearer",
            CreateToken(
                "different-signing-key-at-least-32-bytes-long",
                TimeProvider.System));

        var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_returns_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new(
            "Bearer",
            CreateToken(
                "integration-test-signing-key-at-least-32-bytes",
                new FixedTimeProvider(DateTimeOffset.UtcNow.AddHours(-2))));

        var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<ApiFactory> CreateFactoryAsync()
    {
        var factory = new ApiFactory(postgres.ConnectionString);
        _ = factory.CreateClient();

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.MigrateAsync();
        return factory;
    }

    private static async Task<User> SeedUserAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            TenantId = Tenant.InitialId,
            Email = "admin@example.com",
            NormalizedEmail = "ADMIN@EXAMPLE.COM",
            PasswordHash = string.Empty,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, "Correct-password-123!");
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user;
    }

    private static string CreateToken(string key, TimeProvider timeProvider)
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "estoque-vegetal-api-tests",
            Audience = "estoque-vegetal-client-tests",
            Key = key,
            ExpirationMinutes = 60,
        });
        var user = new User
        {
            Id = Guid.NewGuid(),
            TenantId = Tenant.InitialId,
            Email = "admin@example.com",
            NormalizedEmail = "ADMIN@EXAMPLE.COM",
            PasswordHash = "not-used",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        return new TokenService(options, timeProvider).Create(user).AccessToken;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
