using System.Net;
using System.Net.Http.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Sessoes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Sessoes;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ListSessaoEndpointTests(PostgresFixture postgres)
{
    private const string Route = "/api/v1/sessoes";

    [Fact]
    public async Task List_returns_default_page_envelope_and_summary_items()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);
        var session = Session(Guid.NewGuid());
        await SeedSessionsAsync(factory, session);

        using var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PagedPayload>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.Page);
        Assert.Equal(20, payload.PageSize);
        Assert.Equal(1, payload.TotalCount);
        Assert.Equal(1, payload.TotalPages);
        var item = Assert.Single(payload.Items);
        Assert.Equal(session.Id, item.Id);
        Assert.Equal("Sessão Aurora", item.Sessao);
        Assert.Equal("2026-10-15", item.Data);
        Assert.Equal("Concentração", item.TipoSessao);
        Assert.Equal("João Pereira", item.Dirigente);
        Assert.Equal("Maria Silva", item.MestreAssistente);
        Assert.Equal(10m, item.QuantidadeFiltradaLitros);
        Assert.Equal(7.5m, item.QuantidadeConsumidaLitros);
        Assert.Equal(2.5m, item.SaldoLitros);
        Assert.Equal(30, item.Copos);
        Assert.Equal(session.CriadoEm, item.CriadoEm);
    }

    [Fact]
    public async Task List_applies_all_query_filters()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);
        var expected = Session(
            Guid.NewGuid(),
            dirigente: "João Pereira",
            data: new DateOnly(2026, 10, 15),
            criadoEmMinute: 30);
        await SeedSessionsAsync(
            factory,
            expected,
            Session(Guid.NewGuid(), dirigente: "João Pereira", data: new DateOnly(2026, 10, 14)),
            Session(Guid.NewGuid(), dirigente: "Jonas Alves", data: new DateOnly(2026, 10, 15)));

        using var response = await client.GetAsync(
            $"{Route}?sessao=aurora&tipoSessao=concentra&dirigente=jo%C3%A3o&mestreAssistente=maria"
            + "&data=2026-10-15&dataInicial=2026-10-10&dataFinal=2026-10-20&page=1&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PagedPayload>();
        Assert.NotNull(payload);
        Assert.Collection(payload.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, payload.TotalCount);
        Assert.Equal(10, payload.PageSize);
    }

    [Fact]
    public async Task List_treats_whitespace_filters_as_absent()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);
        await SeedSessionsAsync(
            factory,
            Session(Guid.NewGuid(), dirigente: "João Pereira"),
            Session(Guid.NewGuid(), dirigente: "Jonas Alves"));

        using var response = await client.GetAsync(
            $"{Route}?sessao=%20%20&tipoSessao=%20&dirigente=%20%20%20&mestreAssistente=%20");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PagedPayload>();
        Assert.NotNull(payload);
        Assert.Equal(2, payload.TotalCount);
    }

    [Fact]
    public async Task List_returns_zero_metadata_for_empty_collection()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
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
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);
        await SeedSessionsAsync(factory, Session(Guid.NewGuid()));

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
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);

        using var response = await client.GetAsync($"{Route}?{parameter}={value}");

        await AssertValidationErrorAsync(response, parameter);
    }

    [Theory]
    [InlineData("sessao", 101)]
    [InlineData("tipoSessao", 101)]
    [InlineData("dirigente", 201)]
    [InlineData("mestreAssistente", 201)]
    public async Task List_rejects_oversized_filters(string parameter, int length)
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);

        using var response = await client.GetAsync($"{Route}?{parameter}={new string('a', length)}");

        await AssertValidationErrorAsync(response, parameter);
    }

    [Theory]
    [InlineData("data", "15-10-2026")]
    [InlineData("dataInicial", "2026/10/15")]
    [InlineData("dataFinal", "october")]
    public async Task List_rejects_dates_outside_iso_format(string parameter, string value)
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);

        using var response = await client.GetAsync($"{Route}?{parameter}={value}");

        await AssertValidationErrorAsync(response, parameter);
    }

    [Fact]
    public async Task List_rejects_inverted_date_range()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);

        using var response = await client.GetAsync(
            $"{Route}?dataInicial=2026-10-20&dataFinal=2026-10-10");

        await AssertValidationErrorAsync(response, "dataInicial");
    }

    [Fact]
    public async Task List_without_token_returns_401()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Existing_get_by_id_contract_remains_available()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var client = await AuthenticateAsync(factory);
        var (session, items) = await SeedSessionWithVegetalAsync(factory);

        using var response = await client.GetAsync($"{Route}/{session.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SessaoPayload>();
        Assert.NotNull(payload);
        Assert.Equal(session.Id, payload.Id);
        var debit = Assert.Single(payload.Vegetal);
        Assert.Equal(items[0].EstoqueId, debit.EstoqueId);
        Assert.Equal(10m, debit.VolumeLitros);
    }

    private static async Task<HttpClient> AuthenticateAsync(ApiFactory factory)
    {
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        return client;
    }

    private static async Task SeedSessionsAsync(ApiFactory factory, params Sessao[] sessoes)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Sessoes.AddRange(sessoes);
        await dbContext.SaveChangesAsync();
    }

    private static async Task<(Sessao Sessao, IReadOnlyList<SessaoVegetal> Items)> SeedSessionWithVegetalAsync(
        ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stock = await SessaoTestHelpers.SeedEstoqueAsync(factory, 10000);
        var session = Session(Guid.NewGuid());
        var item = new SessaoVegetal
        {
            Id = Guid.NewGuid(),
            SessaoId = session.Id,
            EstoqueId = stock.Id,
            VolumeMl = 10000,
        };
        dbContext.Sessoes.Add(session);
        dbContext.SessaoVegetais.Add(item);
        await dbContext.SaveChangesAsync();
        return (session, [item]);
    }

    private static async Task AssertValidationErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(field, problem.Errors.Keys, StringComparer.OrdinalIgnoreCase);
    }

    private static Sessao Session(
        Guid id,
        DateOnly? data = null,
        string dirigente = "João Pereira",
        int criadoEmMinute = 0) =>
        new()
        {
            Id = id,
            Nome = "Sessão Aurora",
            Data = data ?? new DateOnly(2026, 10, 15),
            TipoSessao = "Concentração",
            Dirigente = dirigente,
            MestreAssistente = "Maria Silva",
            Auxiliar = "Pedro Souza",
            QuantidadeFiltradaMl = 10000,
            SaldoMl = 2500,
            QuantidadeConsumidaMl = 7500,
            Copos = 30,
            RegistradoPor = Guid.NewGuid(),
            CriadoEm = new DateTimeOffset(2026, 10, 15, 12, criadoEmMinute, 0, TimeSpan.Zero),
        };

    private sealed record PagedPayload(
        IReadOnlyList<SessaoResumoPayload> Items,
        int Page,
        int PageSize,
        int TotalCount,
        int TotalPages);

    private sealed record SessaoResumoPayload(
        Guid Id,
        string Sessao,
        string Data,
        string TipoSessao,
        string Dirigente,
        string MestreAssistente,
        decimal QuantidadeFiltradaLitros,
        decimal QuantidadeConsumidaLitros,
        decimal SaldoLitros,
        int Copos,
        DateTimeOffset CriadoEm);

    private sealed record SessaoVegetalItemPayload(Guid EstoqueId, decimal VolumeLitros);

    private sealed record SessaoPayload(
        Guid Id,
        string Sessao,
        string Data,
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
