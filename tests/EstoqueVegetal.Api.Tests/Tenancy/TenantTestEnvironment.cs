using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace EstoqueVegetal.Api.Tests.Tenancy;

internal sealed class TenantTestEnvironment(string connectionString) : IAsyncDisposable
{
    public const string Password = "Tenant-test-password-123!";
    public ApiFactory Factory { get; } = new(connectionString);

    public AppDbContext Context(Guid? tenantId) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options,
        new TenantContext(tenantId));

    public async Task InitializeAsync()
    {
        _ = Factory.CreateClient();
        await using var db = Context(null);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public async Task<User> SeedUserAsync(Guid tenantId, string email)
    {
        await using var db = Context(tenantId);
        if (!await db.Tenants.AnyAsync(item => item.Id == tenantId))
        {
            db.Tenants.Add(new Tenant { Id = tenantId, Name = email });
        }
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = User.NormalizeEmail(email),
            PasswordHash = string.Empty,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public async Task<HttpClient> LoginAsync(User user)
    {
        using var loginClient = Factory.CreateClient();
        using var login = await loginClient.PostAsJsonAsync(
            "/api/v1/auth/login", new LoginRequest(user.Email, Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResult>();
        Assert.NotNull(token);
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);
        return client;
    }

    public string SignedToken(IEnumerable<Claim> claims)
    {
        var options = new JwtOptions
        {
            Issuer = "estoque-vegetal-api-tests",
            Audience = "estoque-vegetal-client-tests",
            Key = "integration-test-signing-key-at-least-32-bytes",
            ExpirationMinutes = 60,
        };
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: options.Issuer, audience: options.Audience, claims: claims,
            notBefore: DateTime.UtcNow.AddSeconds(-5), expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: new SigningCredentials(options.CreateSecurityKey(), SecurityAlgorithms.HmacSha256)));
    }

    public ValueTask DisposeAsync() => Factory.DisposeAsync();
}
