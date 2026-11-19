using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Api.Tests.Usuarios;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class UserManagementTests(PostgresFixture postgres)
{
    private const string Password = "Correct-password-123!";

    [Fact]
    public async Task Admin_can_create_list_read_and_edit_without_exposing_secrets()
    {
        await using var factory = await Setup();
        using var client = await Client(factory, true);
        var created = await client.PostAsJsonAsync("/api/v1/usuarios", new { email = " new@example.com ", password = Password, isAdmin = false });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("new@example.com", item.GetProperty("email").GetString());
        Assert.False(item.GetProperty("isAdmin").GetBoolean());
        Assert.True(item.GetProperty("isActive").GetBoolean());
        Assert.False(item.TryGetProperty("passwordHash", out _));
        Assert.False(item.TryGetProperty("password", out _));
        var location = created.Headers.Location!.ToString();
        var read = await client.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal("\"0\"", read.Headers.ETag!.Tag);
        var list = await client.GetFromJsonAsync<JsonElement>("/api/v1/usuarios?email=NEW&isActive=true&page=1&pageSize=20");
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        Assert.Equal(item.GetProperty("id").GetGuid(), list.GetProperty("items")[0].GetProperty("id").GetGuid());
        var edited = await Update(client, location, "\"0\"", "edited@example.com", true, true);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal("\"1\"", edited.Headers.ETag!.Tag);
        var updated = await edited.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("edited@example.com", updated.GetProperty("email").GetString());
        Assert.True(updated.GetProperty("isAdmin").GetBoolean());
    }

    [Theory]
    [InlineData(false, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task All_administrative_routes_require_admin(bool? admin, HttpStatusCode expected)
    {
        await using var factory = await Setup();
        using var client = admin is null ? factory.CreateClient() : await Client(factory, admin.Value);
        var path = "/api/v1/usuarios/" + Guid.NewGuid();
        Assert.Equal(expected, (await client.GetAsync("/api/v1/usuarios")).StatusCode);
        Assert.Equal(expected, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(expected, (await client.PostAsJsonAsync("/api/v1/usuarios", new { email = "user@example.com", password = Password })).StatusCode);
        Assert.Equal(expected, (await Update(client, path, "\"0\"", "user@example.com", false, true)).StatusCode);
    }

    [Fact]
    public async Task Invalid_input_duplicate_and_pagination_are_rejected()
    {
        await using var factory = await Setup();
        using var client = await Client(factory, true);
        foreach (var password in new[] { "short", new string('x', 11), new string('x', 129) })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/usuarios", new { email = "new@example.com", password })).StatusCode);
        foreach (var email in new[] { "invalid", new string('x', 321) + "@a.com" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/usuarios", new { email, password = Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/v1/usuarios", new { email = " ADMIN@EXAMPLE.COM ", password = Password })).StatusCode);
        foreach (var query in new[] { "page=0", "pageSize=101", "pageSize=0", "page=2147483647&pageSize=100" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/usuarios?" + query)).StatusCode);
    }

    [Fact]
    public async Task Foreign_tenant_users_are_hidden_on_read_and_update()
    {
        await using var factory = await Setup();
        using var client = await Client(factory, true);
        var foreign = await Seed(factory, "foreign@example.com", false, Guid.NewGuid());
        var list = await client.GetFromJsonAsync<JsonElement>("/api/v1/usuarios");
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        foreach (var id in new[] { foreign.Id, Guid.NewGuid() })
        {
            var path = "/api/v1/usuarios/" + id;
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Update(client, path, "\"0\"", "x@example.com", false, false)).StatusCode);
        }
    }

    [Fact]
    public async Task Self_lockout_is_blocked_and_stale_or_missing_versions_do_not_overwrite()
    {
        await using var factory = await Setup();
        using var client = await Client(factory, true);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        Assert.True(me.GetProperty("isAdmin").GetBoolean());
        var path = "/api/v1/usuarios/" + me.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await Update(client, path, "\"0\"", "admin@example.com", false, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Update(client, path, "\"0\"", "admin@example.com", true, false)).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await Update(client, path, null, "x@example.com", true, true)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Update(client, path, "\"99\"", "x@example.com", true, true)).StatusCode);
        Assert.Equal("admin@example.com", (await client.GetFromJsonAsync<JsonElement>(path)).GetProperty("email").GetString());
    }

    [Fact]
    public async Task Deactivation_blocks_login_and_token_and_reactivation_keeps_record()
    {
        await using var factory = await Setup();
        using var admin = await Client(factory, true);
        using var member = await Client(factory, false);
        var me = await member.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        var path = "/api/v1/usuarios/" + me.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Update(admin, path, "\"0\"", "member@example.com", false, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", Password))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Update(admin, path, "\"1\"", "member@example.com", false, true)).StatusCode);
        var saved = await admin.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(me.GetProperty("id").GetGuid(), saved.GetProperty("id").GetGuid());
        Assert.True(saved.GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Concurrent_administrators_cannot_remove_all_administrative_access()
    {
        await using var factory = await Setup();
        using var first = await Client(factory, true);
        var secondUser = await Seed(factory, "second-admin@example.com", true);
        using var second = factory.CreateClient();
        await using (var scope = factory.Services.CreateAsyncScope())
            second.DefaultRequestHeaders.Authorization = new("Bearer", scope.ServiceProvider.GetRequiredService<TokenService>().Create(secondUser).AccessToken);
        var me = await first.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        var firstId = me.GetProperty("id").GetGuid();
        var responses = await Task.WhenAll(
            Update(first, $"/api/v1/usuarios/{secondUser.Id}", "\"0\"", secondUser.Email, false, true),
            Update(second, $"/api/v1/usuarios/{firstId}", "\"0\"", "admin@example.com", false, true));
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.Forbidden);
        await using var verification = factory.Services.CreateAsyncScope();
        var db = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Users.CountAsync(user => user.IsAdmin && user.IsActive));
    }

    [Fact]
    public async Task Update_rejects_invalid_fields_and_duplicate_email_without_changing_saved_values()
    {
        await using var factory = await Setup();
        using var client = await Client(factory, true);
        var member = await Seed(factory, "member@example.com", false);
        var path = $"/api/v1/usuarios/{member.Id}";
        Assert.Equal(HttpStatusCode.BadRequest, (await Update(client, path, "\"0\"", "invalid", false, true)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, new { email = member.Email })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Update(client, path, "\"0\"", "ADMIN@example.com", false, true)).StatusCode);
        var saved = await client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(member.Email, saved.GetProperty("email").GetString());
        Assert.Equal(0, saved.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task Default_pagination_sorts_and_filters_accounts_with_exact_metadata()
    {
        await using var factory = await Setup();
        using var client = await Client(factory, true);
        var expected = Enumerable.Range(0, 23).Select(index => $"batch{index:00}@example.com").ToArray();
        User? last = null;
        foreach (var email in expected.Reverse())
        {
            var user = await Seed(factory, email, false);
            if (email == expected[^1]) last = user;
        }
        await Seed(factory, "batch-foreign@example.com", false, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, (await Update(client, $"/api/v1/usuarios/{last!.Id}", "\"0\"", last.Email, false, false)).StatusCode);

        var all = await client.GetFromJsonAsync<JsonElement>("/api/v1/usuarios");
        Assert.Equal(1, all.GetProperty("page").GetInt32());
        Assert.Equal(20, all.GetProperty("pageSize").GetInt32());
        Assert.Equal(24, all.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, all.GetProperty("totalPages").GetInt32());
        Assert.Equal(20, all.GetProperty("items").GetArrayLength());

        var first = await client.GetFromJsonAsync<JsonElement>("/api/v1/usuarios?email=BATCH");
        var second = await client.GetFromJsonAsync<JsonElement>("/api/v1/usuarios?email=batch&page=2");
        Assert.Equal(expected.Take(20), first.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("email").GetString()));
        Assert.Equal(expected.Skip(20), second.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("email").GetString()));
        Assert.Equal(23, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, second.GetProperty("page").GetInt32());

        var inactive = await client.GetFromJsonAsync<JsonElement>("/api/v1/usuarios?email=batch&isActive=false");
        Assert.Equal(1, inactive.GetProperty("totalCount").GetInt32());
        Assert.Equal(last.Email, inactive.GetProperty("items")[0].GetProperty("email").GetString());
        var active = await client.GetFromJsonAsync<JsonElement>("/api/v1/usuarios?email=batch&isActive=true");
        Assert.Equal(22, active.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData(12)]
    [InlineData(128)]
    public async Task Create_accepts_exact_password_boundaries_and_administrator_profile(int length)
    {
        await using var factory = await Setup();
        using var client = await Client(factory, true);
        var password = new string('x', length);
        var created = await client.PostAsJsonAsync("/api/v1/usuarios", new { email = "new-admin@example.com", password, isAdmin = true });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var saved = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(saved.GetProperty("isAdmin").GetBoolean());
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("new-admin@example.com", password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResult>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token!.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/usuarios")).StatusCode);
    }

    private async Task<ApiFactory> Setup()
    {
        var factory = new ApiFactory(postgres.ConnectionString);
        _ = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
        return factory;
    }

    internal static async Task<User> Seed(ApiFactory factory, string email, bool admin, Guid? tenantId = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var db = new AppDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>(), new TenantContext(tenantId ?? Tenant.InitialId));
        if (tenantId is { } id)
        {
            db.Tenants.Add(new Tenant { Id = id, Name = "Other tenant" });
        }
        var user = new User { Id = Guid.NewGuid(), TenantId = tenantId ?? Tenant.InitialId, Email = email, NormalizedEmail = User.NormalizeEmail(email), PasswordHash = "", IsAdmin = admin, CreatedAt = DateTimeOffset.UtcNow };
        user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    internal static async Task<HttpClient> Client(ApiFactory factory, bool admin)
    {
        var user = await Seed(factory, admin ? "admin@example.com" : "member@example.com", admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var token = scope.ServiceProvider.GetRequiredService<TokenService>().Create(user);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);
        return client;
    }

    internal static Task<HttpResponseMessage> Update(HttpClient client, string path, string? etag, string email, bool admin, bool active)
    {
        var message = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(new { email, isAdmin = admin, isActive = active }) };
        if (etag is not null) message.Headers.TryAddWithoutValidation("If-Match", etag);
        return client.SendAsync(message);
    }
}
