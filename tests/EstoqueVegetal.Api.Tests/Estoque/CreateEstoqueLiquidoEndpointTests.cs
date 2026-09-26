using System.Globalization;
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
public sealed class CreateEstoqueLiquidoEndpointTests(PostgresFixture postgres)
{
    private const string Rota = "/api/v1/estoques-liquidos";
    private const string Senha = "Correct-password-123!";

    [Theory]
    [InlineData("pet", 10, 20, 20000)]
    [InlineData("vidro", 10, 20.5, 20500)]
    public async Task Valid_entry_returns_201_with_location_and_liters_payload(
        string tipoRecipiente,
        int quantidadeRecipientes,
        decimal volumeLitros,
        int volumeMlEsperado)
    {
        var (factory, client, userId) = await CreateAuthenticatedClientAsync();

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest(
                tipoRecipiente,
                quantidadeRecipientes,
                volumeLitros,
                "Maria Silva",
                "Galpão 2",
                null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<EstoqueLiquidoPayload>();
        Assert.NotNull(payload);
        Assert.NotEqual(Guid.Empty, payload.Id);
        Assert.Equal(tipoRecipiente, payload.TipoRecipiente);
        Assert.Equal(quantidadeRecipientes, payload.QuantidadeRecipientes);
        Assert.Equal(volumeLitros, payload.VolumeLitros);
        Assert.Equal("Maria Silva", payload.MestrePreparo);
        Assert.Equal("Galpão 2", payload.LocalPreparo);
        Assert.Null(payload.Observacoes);
        Assert.True(payload.CriadoEm > DateTimeOffset.MinValue);

        Assert.NotNull(response.Headers.Location);
        Assert.Equal(
            $"{Rota}/{payload.Id}",
            response.Headers.Location.AbsolutePath,
            ignoreCase: true);

        var persistido = await FindAsync(factory, payload.Id);
        Assert.NotNull(persistido);
        Assert.Equal(volumeMlEsperado, persistido.VolumeMl);
        Assert.Equal(userId, persistido.RegistradoPor);
        Assert.Equal(
            tipoRecipiente == "pet" ? TipoRecipiente.Pet : TipoRecipiente.Vidro,
            persistido.TipoRecipiente);
        Assert.Equal(quantidadeRecipientes, persistido.QuantidadeRecipientes);

        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Container_type_is_case_insensitive_and_texts_are_trimmed()
    {
        var (factory, client, _) = await CreateAuthenticatedClientAsync();

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest(
                "PET",
                10,
                20,
                "  Maria Silva  ",
                " Galpão 2 ",
                "  Primeiro lote  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<EstoqueLiquidoPayload>();
        Assert.NotNull(payload);
        Assert.Equal("pet", payload.TipoRecipiente);
        Assert.Equal("Maria Silva", payload.MestrePreparo);
        Assert.Equal("Galpão 2", payload.LocalPreparo);
        Assert.Equal("Primeiro lote", payload.Observacoes);

        var persistido = await FindAsync(factory, payload.Id);
        Assert.NotNull(persistido);
        Assert.Equal(TipoRecipiente.Pet, persistido.TipoRecipiente);
        Assert.Equal(
            "pet",
            await FindTipoRecipienteColumnAsync(factory, payload.Id));

        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Blank_observacoes_is_accepted_and_stored_as_null()
    {
        var (factory, client, _) = await CreateAuthenticatedClientAsync();

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest("vidro", 10, 20, "Maria Silva", "Galpão 2", "   "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<EstoqueLiquidoPayload>();
        Assert.NotNull(payload);
        Assert.Null(payload.Observacoes);

        var persistido = await FindAsync(factory, payload.Id);
        Assert.NotNull(persistido);
        Assert.Null(persistido.Observacoes);

        await factory.DisposeAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("100001")]
    [InlineData("20.0005")]
    public async Task Invalid_volume_liters_returns_validation_problem(string? volumeLitros)
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);
        var volume = volumeLitros is null
            ? (decimal?)null
            : decimal.Parse(volumeLitros, CultureInfo.InvariantCulture);

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest("pet", 10, volume, "Maria Silva", "Galpão 2", null));

        await AssertFieldErrorAsync(response, "volumeLitros");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("lata")]
    [InlineData("garrafa")]
    public async Task Invalid_container_type_returns_validation_problem(string? tipoRecipiente)
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest(tipoRecipiente, 10, 20, "Maria Silva", "Galpão 2", null));

        await AssertFieldErrorAsync(response, "tipoRecipiente");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(10001)]
    public async Task Invalid_recipient_count_returns_validation_problem(int? quantidadeRecipientes)
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest("pet", quantidadeRecipientes, 20, "Maria Silva", "Galpão 2", null));

        await AssertFieldErrorAsync(response, "quantidadeRecipientes");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(201)]
    public async Task Invalid_mestre_preparo_returns_validation_problem(object? mestrePreparo)
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);

        var valor = mestrePreparo switch
        {
            null => null,
            201 => new string('m', 201),
            _ => (string)mestrePreparo,
        };

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest("pet", 10, 20, valor, "Galpão 2", null));

        await AssertFieldErrorAsync(response, "mestrePreparo");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(201)]
    public async Task Invalid_local_preparo_returns_validation_problem(object? localPreparo)
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);

        var valor = localPreparo switch
        {
            null => null,
            201 => new string('l', 201),
            _ => (string)localPreparo,
        };

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest("pet", 10, 20, "Maria Silva", valor, null));

        await AssertFieldErrorAsync(response, "localPreparo");
    }

    [Fact]
    public async Task Oversized_observacoes_returns_validation_problem()
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest(
                "pet",
                10,
                20,
                "Maria Silva",
                "Galpão 2",
                new string('o', 1001)));

        await AssertFieldErrorAsync(response, "observacoes");
    }

    [Fact]
    public async Task Missing_token_returns_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest("pet", 10, 20, "Maria Silva", "Galpão 2", null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Oversized_body_returns_413()
    {
        await using var factory = await CreateFactoryAsync();
        var (client, _) = await AuthenticateAsync(factory);

        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateEstoqueLiquidoRequest(
                "pet",
                10,
                20,
                "Maria Silva",
                "Galpão 2",
                new string('o', 17 * 1024)));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    private static async Task AssertFieldErrorAsync(
        HttpResponseMessage response,
        string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(campo, problem.Errors.Keys, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<(ApiFactory Factory, HttpClient Client, Guid UserId)> CreateAuthenticatedClientAsync()
    {
        var factory = await CreateFactoryAsync();
        var (client, userId) = await AuthenticateAsync(factory);
        return (factory, client, userId);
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

    private static async Task<EstoqueLiquido?> FindAsync(ApiFactory factory, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.EstoquesLiquidos
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id);
    }

    private static async Task<string> FindTipoRecipienteColumnAsync(ApiFactory factory, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Database.SqlQueryRaw<string>(
            "SELECT tipo_recipiente AS \"Value\" FROM estoques_liquidos WHERE id = {0}",
            id).SingleAsync();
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
