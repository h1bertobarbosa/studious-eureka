using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Usuarios;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class UserNameTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Names_round_trip_through_create_edit_list_detail_and_current_user()
    {
        await using var factory = await Setup();
        using var client = await UserManagementTests.Client(factory, true);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        Assert.Equal(JsonValueKind.Null, me.GetProperty("name").ValueKind);
        var created = await client.PostAsJsonAsync("/api/v1/usuarios", new { name = "  Ana Silva  ", email = "ana@example.com", password = "long-password-123", isAdmin = false });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var saved = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Ana Silva", saved.GetProperty("name").GetString());
        var path = created.Headers.Location!.ToString();
        Assert.Equal("Ana Silva", (await client.GetFromJsonAsync<JsonElement>(path)).GetProperty("name").GetString());
        var list = await client.GetFromJsonAsync<JsonElement>("/api/v1/usuarios?email=ana");
        Assert.Equal("Ana Silva", list.GetProperty("items")[0].GetProperty("name").GetString());
        var edited = await Edit(client, path, "\"0\"", "  Ana Souza  ", "ana@example.com", false);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal("Ana Souza", (await edited.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, (await UserManagementTests.Update(client, path, "\"1\"", "ana@example.com", false, false)).StatusCode);
        Assert.Equal("Ana Souza", (await client.GetFromJsonAsync<JsonElement>(path)).GetProperty("name").GetString());

        var ownPath = "/api/v1/usuarios/" + me.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Edit(client, ownPath, "\"0\"", "  Humberto Barbosa  ", "admin@example.com", true)).StatusCode);
        Assert.Equal("Humberto Barbosa", (await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me")).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, (await UserManagementTests.Update(client, ownPath, "\"1\"", "admin@example.com", true, true)).StatusCode);
        Assert.Equal("Humberto Barbosa", (await client.GetFromJsonAsync<JsonElement>(ownPath)).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Edit(client, ownPath, "\"2\"", null, "admin@example.com", true)).StatusCode);
        Assert.Equal("Humberto Barbosa", (await client.GetFromJsonAsync<JsonElement>(ownPath)).GetProperty("name").GetString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public async Task Accepts_inclusive_trimmed_name_boundaries(int length)
    {
        await using var factory = await Setup();
        using var client = await UserManagementTests.Client(factory, true);
        var name = new string('x', length);
        var response = await client.PostAsJsonAsync("/api/v1/usuarios", new { name = " " + name + " ", email = "name@example.com", password = "long-password-123" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(name, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("too-long")]
    public async Task Rejects_invalid_supplied_names_without_changing_existing_account(string input)
    {
        await using var factory = await Setup();
        using var client = await UserManagementTests.Client(factory, true);
        var name = input == "too-long" ? new string('x', 201) : input;
        var created = await client.PostAsJsonAsync("/api/v1/usuarios", new { name, email = "invalid@example.com", password = "long-password-123" });
        Assert.Equal(HttpStatusCode.BadRequest, created.StatusCode);
        Assert.True((await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("name", out _));
        var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        var response = await Edit(client, "/api/v1/usuarios/" + me.GetProperty("id").GetGuid(), "\"0\"", name, "admin@example.com", true);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me")).GetProperty("name").ValueKind);
    }

    private static Task<HttpResponseMessage> Edit(HttpClient client, string path, string tag, string? name, string email, bool isAdmin)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(new { name, email, isAdmin, isActive = true }) };
        request.Headers.TryAddWithoutValidation("If-Match", tag);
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
