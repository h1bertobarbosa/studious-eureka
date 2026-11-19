using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Usuarios;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PasswordEndpointTests(PostgresFixture postgres)
{
    private const string Old = "Correct-password-123!";
    private const string New = "New-password-456!";

    [Fact]
    public async Task Member_changes_own_password_and_old_token_and_password_stop_working()
    {
        await using var factory = await Setup();
        using var client = await UserManagementTests.Client(factory, false);
        var response = await client.PutAsJsonAsync("/api/v1/auth/senha", new { currentPassword = Old, password = New });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", Old))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", New))).StatusCode);
    }

    [Theory]
    [InlineData("incorrect", New)]
    [InlineData(Old, "short")]
    [InlineData("", New)]
    public async Task Invalid_current_or_new_password_leaves_account_unchanged(string currentPassword, string password)
    {
        await using var factory = await Setup();
        using var client = await UserManagementTests.Client(factory, false);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/auth/senha", new { currentPassword, password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", Old))).StatusCode);
    }

    [Fact]
    public async Task Admin_reset_is_tenant_scoped_requires_version_and_revokes_old_credentials()
    {
        await using var factory = await Setup();
        using var admin = await UserManagementTests.Client(factory, true);
        using var member = await UserManagementTests.Client(factory, false);
        var me = await member.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        var path = "/api/v1/usuarios/" + me.GetProperty("id").GetGuid() + "/senha";
        Assert.Equal(HttpStatusCode.Forbidden, (await Reset(member, path, "\"0\"", New)).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await Reset(admin, path, null, New)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Reset(admin, path, "\"99\"", New)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(admin, path, "\"0\"", "short")).StatusCode);
        var response = await Reset(admin, path, "\"0\"", New);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(New, await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", Old))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", New))).StatusCode);
        var foreign = await UserManagementTests.Seed(factory, "foreign@example.com", false, Guid.NewGuid());
        foreach (var id in new[] { foreign.Id, Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.NotFound, (await Reset(admin, $"/api/v1/usuarios/{id}/senha", "\"0\"", New)).StatusCode);
    }

    [Fact]
    public async Task Anonymous_password_requests_are_denied()
    {
        await using var factory = await Setup();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync("/api/v1/auth/senha", new { currentPassword = Old, password = New })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Reset(client, $"/api/v1/usuarios/{Guid.NewGuid()}/senha", "\"0\"", New)).StatusCode);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(128)]
    public async Task Own_change_and_reset_accept_inclusive_boundaries_and_preserve_spaces(int length)
    {
        await using var factory = await Setup();
        using var admin = await UserManagementTests.Client(factory, true);
        using var member = await UserManagementTests.Client(factory, false);
        var me = await member.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        var ownPassword = " " + new string('x', length - 2) + " ";
        Assert.Equal(HttpStatusCode.OK, (await member.PutAsJsonAsync("/api/v1/auth/senha", new { currentPassword = Old, password = ownPassword })).StatusCode);
        var ownLogin = await member.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", ownPassword));
        Assert.Equal(HttpStatusCode.OK, ownLogin.StatusCode);
        var ownToken = await ownLogin.Content.ReadFromJsonAsync<TokenResult>();
        member.DefaultRequestHeaders.Authorization = new("Bearer", ownToken!.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", ownPassword.Trim()))).StatusCode);
        var resetPassword = " " + new string('y', length - 2) + " ";
        var path = "/api/v1/usuarios/" + me.GetProperty("id").GetGuid() + "/senha";
        Assert.Equal(HttpStatusCode.OK, (await Reset(admin, path, "\"1\"", resetPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", resetPassword))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("member@example.com", resetPassword.Trim()))).StatusCode);
    }

    private static Task<HttpResponseMessage> Reset(HttpClient client, string path, string? tag, string password)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(new { password }) };
        if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
        return client.SendAsync(request);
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
}
