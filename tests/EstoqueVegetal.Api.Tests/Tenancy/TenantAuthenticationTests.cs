using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace EstoqueVegetal.Api.Tests.Tenancy;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class TenantAuthenticationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Login_emits_persisted_tenant_and_preserves_existing_response_contracts()
    {
        await using var env = await EnvironmentAsync();
        var user = await env.SeedUserAsync(Guid.NewGuid(), "tenant@example.com");
        using var client = env.Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(user.Email, TenantTestEnvironment.Password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, json.EnumerateObject().Count());
        Assert.Equal("Bearer", json.GetProperty("tokenType").GetString());
        Assert.Equal(3600, json.GetProperty("expiresIn").GetInt32());
        var encoded = json.GetProperty("accessToken").GetString()!;
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(encoded);
        Assert.Equal(user.TenantId.ToString(), Assert.Single(jwt.Claims, item => item.Type == "tenant_id").Value);
        client.DefaultRequestHeaders.Authorization = new("Bearer", encoded);
        var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var current = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4, current.EnumerateObject().Count());
        Assert.Equal(JsonValueKind.Null, current.GetProperty("name").ValueKind);
        Assert.False(current.GetProperty("isAdmin").GetBoolean());
        Assert.Equal(user.Id, current.GetProperty("id").GetGuid());
        Assert.Equal(user.Email, current.GetProperty("email").GetString());
    }

    [Theory]
    [InlineData("missing-tenant")]
    [InlineData("invalid-tenant")]
    [InlineData("empty-tenant")]
    [InlineData("missing-sub")]
    [InlineData("invalid-sub")]
    [InlineData("empty-sub")]
    [InlineData("duplicate-tenant")]
    [InlineData("duplicate-sub")]
    [InlineData("wrong-membership")]
    [InlineData("missing-user")]
    [InlineData("inactive-user")]
    [InlineData("inactive-tenant")]
    public async Task Invalid_identity_is_rejected_by_every_protected_operation(string scenario)
    {
        await using var env = await EnvironmentAsync();
        var user = await env.SeedUserAsync(Guid.NewGuid(), "tenant@example.com");
        var claims = new List<Claim> { new("sub", user.Id.ToString()), new("tenant_id", user.TenantId.ToString()), new("email", user.Email) };
        if (scenario.StartsWith("missing-", StringComparison.Ordinal) && scenario != "missing-user")
        {
            claims.RemoveAll(item => item.Type == (scenario == "missing-sub" ? "sub" : "tenant_id"));
        }
        if (scenario.StartsWith("invalid-", StringComparison.Ordinal) || scenario.StartsWith("empty-", StringComparison.Ordinal))
        {
            var type = scenario.EndsWith("sub", StringComparison.Ordinal) ? "sub" : "tenant_id";
            claims.RemoveAll(item => item.Type == type);
            claims.Add(new Claim(type, scenario.StartsWith("empty-", StringComparison.Ordinal) ? Guid.Empty.ToString() : "invalid"));
        }
        if (scenario.StartsWith("duplicate-", StringComparison.Ordinal))
        {
            var type = scenario == "duplicate-sub" ? "sub" : "tenant_id";
            claims.Add(new Claim(type, Guid.NewGuid().ToString()));
        }
        if (scenario == "wrong-membership")
        {
            await env.SeedUserAsync(Tenant.InitialId, "other@example.com");
            claims.RemoveAll(item => item.Type == "tenant_id");
            claims.Add(new Claim("tenant_id", Tenant.InitialId.ToString()));
        }
        await using (var db = env.Context(user.TenantId))
        {
            if (scenario == "missing-user") db.Users.Remove(await db.Users.SingleAsync());
            if (scenario == "inactive-user") (await db.Users.SingleAsync()).IsActive = false;
            if (scenario == "inactive-tenant") (await db.Tenants.SingleAsync(item => item.Id == user.TenantId)).IsActive = false;
            await db.SaveChangesAsync();
        }
        using var client = env.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", env.SignedToken(claims));
        foreach (var path in new[] { "/api/v1/auth/me", "/api/v1/estoques-liquidos", "/api/v1/sessoes", $"/api/v1/estoques-liquidos/{Guid.NewGuid()}", $"/api/v1/sessoes/{Guid.NewGuid()}" })
        {
            using var result = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
        }
        foreach (var path in new[] { "/api/v1/estoques-liquidos", "/api/v1/sessoes" })
        {
            using var result = await client.PostAsJsonAsync(path, new { });
            Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
        }
    }

    [Theory]
    [InlineData("inactive-user")]
    [InlineData("inactive-tenant")]
    public async Task Login_with_inactive_identity_uses_generic_invalid_credentials_response(string scenario)
    {
        await using var env = await EnvironmentAsync();
        var user = await env.SeedUserAsync(Guid.NewGuid(), "tenant@example.com");
        await using (var db = env.Context(user.TenantId))
        {
            if (scenario == "inactive-user") (await db.Users.SingleAsync()).IsActive = false;
            else (await db.Tenants.SingleAsync(item => item.Id == user.TenantId)).IsActive = false;
            await db.SaveChangesAsync();
        }
        using var client = env.Factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(user.Email, TenantTestEnvironment.Password));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Invalid email or password.", json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Bootstrap_provisions_explicit_tenant_and_is_idempotent()
    {
        await using var env = await EnvironmentAsync();
        var id = Guid.NewGuid();
        for (var i = 0; i < 2; i++)
        {
            await using var db = env.Context(null);
            await Bootstrap(db, id.ToString(), "Núcleo A").InitializeAsync();
        }
        await using var assertion = env.Context(id);
        var tenant = await assertion.Tenants.SingleAsync(item => item.Id == id);
        Assert.Equal("Núcleo A", tenant.Name);
        Assert.True(tenant.IsActive);
        var user = Assert.Single(await assertion.Users.ToListAsync());
        Assert.Equal(id, user.TenantId);
        Assert.Equal(2, await assertion.Tenants.CountAsync());
        using var client = await env.LoginAsync(user);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData("invalid", "Núcleo")]
    [InlineData("00000000-0000-0000-0000-000000000000", "Núcleo")]
    [InlineData("22222222-2222-4222-8222-222222222222", "")]
    public async Task Bootstrap_rejects_invalid_tenant_configuration(string id, string name)
    {
        await using var env = await EnvironmentAsync();
        await using var db = env.Context(null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Bootstrap(db, id, name).InitializeAsync());
        Assert.Empty(await db.Users.ToListAsync());
    }

    [Fact]
    public async Task Bootstrap_does_not_move_existing_user_to_another_tenant()
    {
        await using var env = await EnvironmentAsync();
        var original = await env.SeedUserAsync(Tenant.InitialId, "bootstrap@example.com");
        await using var db = env.Context(null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Bootstrap(db, Guid.NewGuid().ToString(), "Other").InitializeAsync());
        Assert.Equal(original.TenantId, (await db.Users.SingleAsync()).TenantId);
        Assert.Single(await db.Tenants.ToListAsync());
    }

    private static DbInitializer Bootstrap(AppDbContext db, string id, string name) => new(
        db, new PasswordHasher<User>(), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BOOTSTRAP_ADMIN_EMAIL"] = "bootstrap@example.com",
            ["BOOTSTRAP_ADMIN_PASSWORD"] = TenantTestEnvironment.Password,
            ["BOOTSTRAP_TENANT_ID"] = id,
            ["BOOTSTRAP_TENANT_NAME"] = name,
        }).Build(), NullLogger<DbInitializer>.Instance);

    private async Task<TenantTestEnvironment> EnvironmentAsync()
    {
        var env = new TenantTestEnvironment(postgres.ConnectionString);
        await env.InitializeAsync();
        return env;
    }
}
