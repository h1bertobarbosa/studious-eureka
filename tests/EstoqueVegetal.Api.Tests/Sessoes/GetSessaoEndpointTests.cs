using System.Net;
using System.Net.Http.Json;
using EstoqueVegetal.Api.Tests.Sessoes;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Features.Sessoes;
using Microsoft.AspNetCore.Mvc;

namespace EstoqueVegetal.Api.Tests.Sessoes;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class GetSessaoEndpointTests(PostgresFixture postgres)
{
    private const string Rota = "/api/v1/sessoes";

    [Fact]
    public async Task Existing_id_returns_200_with_the_same_payload_in_liters()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        var criada = await CreateSessionAsync(client, estoque.Id);

        using var response = await client.GetAsync($"{Rota}/{criada.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SessaoPayload>();
        Assert.NotNull(payload);
        Assert.Equal(criada.Id, payload.Id);
        Assert.Equal("Sessão 42", payload.Sessao);
        Assert.Equal(new DateOnly(2026, 9, 26), payload.Data);
        Assert.Equal("Cerimônia", payload.TipoSessao);
        Assert.Equal("João Pereira", payload.Dirigente);
        Assert.Equal("Maria Silva", payload.MestreAssistente);
        Assert.Equal("Pedro Souza", payload.Auxiliar);
        Assert.Equal(30, payload.Copos);
        Assert.Equal(10m, payload.QuantidadeFiltradaLitros);
        Assert.Equal(5m, payload.SaldoLitros);
        Assert.Equal(5m, payload.QuantidadeConsumidaLitros);
        Assert.Equal(criada.EstoqueSaldoId, payload.EstoqueSaldoId);
        Assert.NotNull(payload.EstoqueSaldoId);
        var item = Assert.Single(payload.Vegetal);
        Assert.Equal(estoque.Id, item.EstoqueId);
        Assert.Equal(10m, item.VolumeLitros);
        Assert.Equal(criada.CriadoEm, payload.CriadoEm);
    }

    [Fact]
    public async Task Non_guid_id_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);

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
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);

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
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Rota}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<SessaoPayload> CreateSessionAsync(HttpClient client, Guid estoqueId)
    {
        using var response = await client.PostAsJsonAsync(
            Rota,
            new CreateSessaoRequest(
                Sessao: "Sessão 42",
                Data: new DateOnly(2026, 9, 26),
                TipoSessao: "Cerimônia",
                Dirigente: "João Pereira",
                MestreAssistente: "Maria Silva",
                Auxiliar: "Pedro Souza",
                Explanacao: null,
                LeituraDocumento: null,
                Copos: 30,
                Vegetal: [new SessaoVegetalItemRequest(estoqueId, 10m)],
                QuantidadeUsadaLitros: 10m,
                SaldoLitros: 5m));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SessaoPayload>();
        Assert.NotNull(payload);
        return payload;
    }

    private sealed record SessaoVegetalItemPayload(Guid EstoqueId, decimal VolumeLitros);

    private sealed record SessaoPayload(
        Guid Id,
        string Sessao,
        DateOnly Data,
        string TipoSessao,
        string Dirigente,
        string MestreAssistente,
        string Auxiliar,
        string? Explanacao,
        string? LeituraDocumento,
        decimal QuantidadeFiltradaLitros,
        decimal SaldoLitros,
        decimal QuantidadeConsumidaLitros,
        int Copos,
        IReadOnlyList<SessaoVegetalItemPayload> Vegetal,
        Guid? EstoqueSaldoId,
        DateTimeOffset CriadoEm);
}
