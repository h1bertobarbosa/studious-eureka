using System.Net;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Contas;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Contas;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ContaEndpointTests(PostgresFixture postgres)
{
    private const string Senha = "Valid-password-123!";

    [Fact]
    public async Task Valid_signup_creates_account_and_returns_201_with_location()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/contas",
            new CreateConta("Núcleo Verde", "Maria Silva", "maria@example.com", Senha));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.EnumerateObject().Count());
        var tenantId = body.GetProperty("tenantId").GetGuid();
        var userId = body.GetProperty("userId").GetGuid();
        Assert.NotEqual(Guid.Empty, tenantId);
        Assert.NotEqual(Guid.Empty, userId);
        Assert.Equal($"/api/v1/usuarios/{userId}", response.Headers.Location?.ToString());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(item => item.Id == tenantId);
        var user = await db.Users.AsNoTracking().SingleAsync(item => item.Id == userId);
        Assert.True(tenant.IsActive);
        Assert.Equal("Núcleo Verde", tenant.Name);
        Assert.True(user.IsAdmin);
        Assert.True(user.IsActive);
        Assert.Equal(tenantId, user.TenantId);
    }

    [Fact]
    public async Task Fresh_signup_credentials_log_in_with_the_created_tenant()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/v1/contas",
            new CreateConta("Núcleo Verde", "Maria Silva", "maria@example.com", Senha));
        var conta = await created.Content.ReadFromJsonAsync<JsonElement>();

        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("maria@example.com", Senha));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResult>();
        Assert.NotNull(token);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token.AccessToken);
        Assert.Equal(
            conta.GetProperty("tenantId").GetGuid(),
            Guid.Parse(Assert.Single(jwt.Claims, claim => claim.Type == "tenant_id").Value));
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);
        var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var current = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(conta.GetProperty("userId").GetGuid(), current.GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData("missing-organization")]
    [InlineData("blank-organization")]
    [InlineData("long-organization")]
    [InlineData("missing-name")]
    [InlineData("blank-name")]
    [InlineData("long-name")]
    [InlineData("invalid-email")]
    [InlineData("long-email")]
    [InlineData("short-password")]
    [InlineData("long-password")]
    public async Task Invalid_fields_return_400_with_field_errors(string scenario)
    {
        var (payload, expectedField) = InvalidPayload(scenario);
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/contas", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(expectedField, out _));
    }

    private static (CreateConta Payload, string ExpectedField) InvalidPayload(string scenario) => scenario switch
    {
        "missing-organization" => (new CreateConta(null, "Maria Silva", "maria@example.com", Senha), "OrganizationName"),
        "blank-organization" => (new CreateConta("   ", "Maria Silva", "maria@example.com", Senha), "OrganizationName"),
        "long-organization" => (new CreateConta(new string('n', 201), "Maria Silva", "maria@example.com", Senha), "OrganizationName"),
        "missing-name" => (new CreateConta("Núcleo Verde", null, "maria@example.com", Senha), "Name"),
        "blank-name" => (new CreateConta("Núcleo Verde", "  ", "maria@example.com", Senha), "Name"),
        "long-name" => (new CreateConta("Núcleo Verde", new string('n', 201), "maria@example.com", Senha), "Name"),
        "invalid-email" => (new CreateConta("Núcleo Verde", "Maria Silva", "maria-at-example", Senha), "Email"),
        "long-email" => (new CreateConta("Núcleo Verde", "Maria Silva", new string('e', 321) + "@example.com", Senha), "Email"),
        "short-password" => (new CreateConta("Núcleo Verde", "Maria Silva", "maria@example.com", "short"), "Password"),
        _ => (new CreateConta("Núcleo Verde", "Maria Silva", "maria@example.com", new string('s', 129)), "Password"),
    };

    [Fact]
    public async Task Invalid_request_persists_no_tenant_or_user()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/v1/contas",
            new CreateConta("", "Maria Silva", "maria@example.com", Senha));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Users.AsNoTracking().CountAsync());
        Assert.Equal(1, await db.Tenants.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task Duplicate_email_returns_409_and_no_orphan_tenant()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/contas",
            new CreateConta("Núcleo Verde", "Maria Silva", "maria@example.com", Senha));

        var response = await client.PostAsJsonAsync("/api/v1/contas",
            new CreateConta("Outro Núcleo", "Outra Pessoa", "MARIA@example.com", Senha));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Não foi possível utilizar este e-mail.", problem.GetProperty("detail").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Users.AsNoTracking().CountAsync());
        Assert.Equal(2, await db.Tenants.AsNoTracking().CountAsync());
    }

    [Theory]
    [InlineData("false")]
    [InlineData("not-a-boolean")]
    public async Task Disabled_signup_returns_403_before_validating_the_body(string flag)
    {
        await using var factory = await CreateFactoryAsync(flag);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/contas",
            new CreateConta(null, null, "invalid", null));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("O cadastro de contas está desativado.", problem.GetProperty("detail").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Users.AsNoTracking().CountAsync());
        Assert.Equal(1, await db.Tenants.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task Sixth_signup_per_ip_returns_429_with_retry_after()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var allowed = await client.PostAsJsonAsync("/api/v1/contas",
                new CreateConta("Núcleo Verde", "Maria Silva", $"maria{attempt}@example.com", Senha));
            Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        }

        var rejected = await client.PostAsJsonAsync("/api/v1/contas",
            new CreateConta("Núcleo Verde", "Maria Silva", "maria6@example.com", Senha));

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.TryGetValues("Retry-After", out var values));
        Assert.True(int.Parse(Assert.Single(values)) > 0);
    }

    [Fact]
    public async Task Oversized_body_returns_413()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/contas",
            new CreateConta("Núcleo Verde", "Maria Silva", "maria@example.com", new string('x', 17 * 1024)));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_documents_the_public_signup_endpoint()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        response.EnsureSuccessStatusCode();
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        var post = document.GetProperty("paths").GetProperty("/api/v1/contas").GetProperty("post");
        Assert.Equal("CreateConta", post.GetProperty("operationId").GetString());
        Assert.Equal(
            new[] { "201", "400", "403", "409", "413", "429" },
            post.GetProperty("responses").EnumerateObject().Select(item => item.Name).Order().ToArray());
    }

    private async Task<ApiFactory> CreateFactoryAsync(string? signupEnabled = null)
    {
        var factory = signupEnabled is null
            ? new ApiFactory(postgres.ConnectionString)
            : new ApiFactory(
                postgres.ConnectionString,
                new Dictionary<string, string?> { [ContaEndpoints.SignupEnabledSetting] = signupEnabled });
        _ = factory.CreateClient();

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.MigrateAsync();
        return factory;
    }
}
