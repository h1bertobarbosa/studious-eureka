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
public sealed class ListEstoqueLiquidoEndpointTests(PostgresFixture postgres)
{
    private const string Route = "/api/v1/estoques-liquidos";
    private const string Password = "ValidPassword123!";

    [Fact]
    public async Task List_returns_default_page_envelope_and_complete_items()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await AuthenticateAsync(factory);
        var expected = Stock(Guid.NewGuid(), "Maria Silva", "Galpão 2", "Primeiro lote");
        await SeedStocksAsync(factory, expected);

        using var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PagedPayload>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.Page);
        Assert.Equal(20, payload.PageSize);
        Assert.Equal(1, payload.TotalCount);
        Assert.Equal(1, payload.TotalPages);
        var item = Assert.Single(payload.Items);
        Assert.Equal(expected.Id, item.Id);
        Assert.Equal("pet", item.TipoRecipiente);
        Assert.Equal(2, item.QuantidadeRecipientes);
        Assert.Equal(5m, item.VolumeLitros);
        Assert.Equal("Maria Silva", item.MestrePreparo);
        Assert.Equal("Galpão 2", item.LocalPreparo);
        Assert.Equal("Primeiro lote", item.Observacoes);
        Assert.Equal(expected.CriadoEm, item.CriadoEm);
    }

    [Fact]
    public async Task List_applies_all_query_filters()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await AuthenticateAsync(factory);
        var expected = Stock(Guid.NewGuid(), "Maria Silva", "Galpão Verde", "Lote especial");
        await SeedStocksAsync(
            factory,
            expected,
            Stock(Guid.NewGuid(), "Maria Silva", "Galpão Azul", "Lote especial"));

        using var response = await client.GetAsync(
            $"{Route}?mestrePreparo=maria&localPreparo=verde&observacoes=especial&page=1&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PagedPayload>();
        Assert.NotNull(payload);
        Assert.Collection(payload.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(10, payload.PageSize);
    }

    [Fact]
    public async Task List_treats_whitespace_filters_as_absent()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await AuthenticateAsync(factory);
        await SeedStocksAsync(factory, Stock(Guid.NewGuid(), "Ana", "Casa", null));

        using var response = await client.GetAsync(
            $"{Route}?mestrePreparo=%20%20&localPreparo=%20&observacoes=%20%20%20");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PagedPayload>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.TotalCount);
    }

    [Fact]
    public async Task List_returns_zero_metadata_for_empty_collection()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await AuthenticateAsync(factory);

        using var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PagedPayload>();
        Assert.NotNull(payload);
        Assert.Empty(payload.Items);
        Assert.Equal(0, payload.TotalCount);
        Assert.Equal(0, payload.TotalPages);
    }

    [Fact]
    public async Task List_returns_empty_items_for_page_beyond_the_end()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await AuthenticateAsync(factory);
        await SeedStocksAsync(factory, Stock(Guid.NewGuid(), "Ana", "Casa", null));

        using var response = await client.GetAsync($"{Route}?page=2&pageSize=20");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PagedPayload>();
        Assert.NotNull(payload);
        Assert.Empty(payload.Items);
        Assert.Equal(2, payload.Page);
        Assert.Equal(1, payload.TotalCount);
        Assert.Equal(1, payload.TotalPages);
    }

    [Theory]
    [InlineData("page", "0")]
    [InlineData("page", "-1")]
    [InlineData("pageSize", "0")]
    [InlineData("pageSize", "101")]
    public async Task List_rejects_invalid_pagination(string parameter, string value)
    {
        await using var factory = await CreateFactoryAsync();
        var client = await AuthenticateAsync(factory);

        using var response = await client.GetAsync($"{Route}?{parameter}={value}");

        await AssertValidationErrorAsync(response, parameter);
    }

    [Theory]
    [InlineData("mestrePreparo", 201)]
    [InlineData("localPreparo", 201)]
    [InlineData("observacoes", 1001)]
    public async Task List_rejects_oversized_filters(string parameter, int length)
    {
        await using var factory = await CreateFactoryAsync();
        var client = await AuthenticateAsync(factory);

        using var response = await client.GetAsync($"{Route}?{parameter}={new string('a', length)}");

        await AssertValidationErrorAsync(response, parameter);
    }

    [Fact]
    public async Task List_without_token_returns_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Existing_get_by_id_contract_remains_available()
    {
        await using var factory = await CreateFactoryAsync();
        var client = await AuthenticateAsync(factory);
        var stock = Stock(Guid.NewGuid(), "Ana", "Casa", null);
        await SeedStocksAsync(factory, stock);

        using var response = await client.GetAsync($"{Route}/{stock.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<EstoquePayload>();
        Assert.NotNull(payload);
        Assert.Equal(stock.Id, payload.Id);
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

    private static async Task<HttpClient> AuthenticateAsync(ApiFactory factory)
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            var user = new User
            {
                Id = Guid.NewGuid(),
                Email = "admin@example.com",
                NormalizedEmail = User.NormalizeEmail("admin@example.com"),
                PasswordHash = string.Empty,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow,
            };
            user.PasswordHash = hasher.HashPassword(user, Password);
            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync();
        }

        using var loginClient = factory.CreateClient();
        using var login = await loginClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin@example.com", Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResult>();
        Assert.NotNull(token);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);
        return client;
    }

    private static async Task SeedStocksAsync(ApiFactory factory, params EstoqueLiquido[] stocks)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.EstoquesLiquidos.AddRange(stocks);
        await dbContext.SaveChangesAsync();
    }

    private static async Task AssertValidationErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(field, problem.Errors.Keys, StringComparer.OrdinalIgnoreCase);
    }

    private static EstoqueLiquido Stock(Guid id, string mestre, string local, string? observacoes) =>
        new()
        {
            Id = id,
            TipoRecipiente = TipoRecipiente.Pet,
            QuantidadeRecipientes = 2,
            VolumeMl = 5000,
            MestrePreparo = mestre,
            LocalPreparo = local,
            Observacoes = observacoes,
            RegistradoPor = Guid.NewGuid(),
            CriadoEm = new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero),
        };

    private sealed record PagedPayload(
        IReadOnlyList<EstoquePayload> Items,
        int Page,
        int PageSize,
        int TotalCount,
        int TotalPages);

    private sealed record EstoquePayload(
        Guid Id,
        string TipoRecipiente,
        int QuantidadeRecipientes,
        decimal VolumeLitros,
        string MestrePreparo,
        string LocalPreparo,
        string? Observacoes,
        DateTimeOffset CriadoEm);
}
