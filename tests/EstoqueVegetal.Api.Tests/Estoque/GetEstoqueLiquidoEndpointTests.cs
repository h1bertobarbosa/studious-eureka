using System.Net;
using System.Net.Http.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Estoque;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Estoque;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class GetEstoqueLiquidoEndpointTests(PostgresFixture postgres)
{
    private const string Rota = "/api/v1/estoques-liquidos";
    private const string Senha = "Correct-password-123!";

    [Fact]
    public async Task Existing_id_returns_200_with_the_same_payload_in_liters()
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);
        var criado = await CreateEntryAsync(client);

        using var response = await client.GetAsync($"{Rota}/{criado.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<EstoqueLiquidoPayload>();
        Assert.NotNull(payload);
        Assert.Equal(criado.Id, payload.Id);
        Assert.Equal("pet", payload.TipoRecipiente);
        Assert.Equal(10, payload.QuantidadeRecipientes);
        Assert.Equal(20m, payload.VolumeLitros);
        Assert.Equal("Maria Silva", payload.MestrePreparo);
        Assert.Equal("Galpão 2", payload.LocalPreparo);
        Assert.Equal("Primeiro lote", payload.Observacoes);
        Assert.Equal(criado.CriadoEm, payload.CriadoEm);
    }

    [Fact]
    public async Task Non_guid_id_returns_400()
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);

        using var response = await client.GetAsync($"{Rota}/not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("id", problem.Errors.Keys, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Missing_id_returns_404_with_problem_details()
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);

        using var response = await client.GetAsync($"{Rota}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Not Found", problem.Title);
    }

    [Fact]
    public async Task Missing_token_returns_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Rota}/{Guid.NewGuid()}");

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

    private static async Task<(HttpClient Client, Guid UserId)> AuthenticateAsync(ApiFactory factory)
    {
        var userId = await SeedUserAsync(factory);
        using var loginClient = factory.CreateClient();
        using var login = await loginClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin@example.com", Senha));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResult>();
        Assert.NotNull(token);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);
        return (client, userId);
    }

    private static async Task<Guid> SeedUserAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "admin@example.com",
            NormalizedEmail = User.NormalizeEmail("admin@example.com"),
            PasswordHash = string.Empty,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, Senha);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user.Id;
    }

    private static async Task<EstoqueLiquidoPayload> CreateEntryAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest(
                "pet",
                10,
                20,
                "Maria Silva",
                "Galpão 2",
                "Primeiro lote"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<EstoqueLiquidoPayload>();
        Assert.NotNull(payload);
        return payload;
    }

    private sealed record EstoqueLiquidoPayload(
        Guid Id,
        string TipoRecipiente,
        int QuantidadeRecipientes,
        decimal VolumeLitros,
        string MestrePreparo,
        string LocalPreparo,
        string? Observacoes,
        DateTimeOffset CriadoEm);
}
