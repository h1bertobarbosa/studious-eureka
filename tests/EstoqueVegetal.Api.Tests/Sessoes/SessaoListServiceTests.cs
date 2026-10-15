using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Sessoes;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SessaoListServiceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task List_orders_by_data_desc_then_criadoem_desc_and_paginates()
    {
        await using var factory = await CreateFactoryAsync();
        var olderDate = Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 1), criadoEmMinute: 10);
        var sameDayEarlier = Session(
            Guid.Parse("22222222-2222-4222-8222-222222222222"),
            data: new DateOnly(2026, 10, 15),
            criadoEmMinute: 20);
        var sameDayLater = Session(
            Guid.Parse("33333333-3333-4333-8333-333333333333"),
            data: new DateOnly(2026, 10, 15),
            criadoEmMinute: 30);
        await SeedAsync(factory, olderDate, sameDayEarlier, sameDayLater);

        var result = await ListAsync(factory, page: 1, pageSize: 2);

        Assert.Equal(
            [sameDayLater.Id, sameDayEarlier.Id],
            result.Items.Select(item => item.Id));
        Assert.Equal(1, result.Page);
        Assert.Equal(2, result.PageSize);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
    }

    [Fact]
    public async Task List_uses_id_desc_as_final_tiebreaker()
    {
        await using var factory = await CreateFactoryAsync();
        var lowerId = Session(
            Guid.Parse("11111111-1111-4111-8111-111111111111"),
            data: new DateOnly(2026, 10, 15),
            criadoEmMinute: 42);
        var higherId = Session(
            Guid.Parse("99999999-9999-4999-8999-999999999999"),
            data: new DateOnly(2026, 10, 15),
            criadoEmMinute: 42);
        await SeedAsync(factory, lowerId, higherId);

        var result = await ListAsync(factory);

        Assert.Equal([higherId.Id, lowerId.Id], result.Items.Select(item => item.Id));
    }

    [Fact]
    public async Task List_filters_sessao_by_case_insensitive_substring()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Session(Guid.NewGuid(), sessao: "Sessão Aurora");
        await SeedAsync(factory, expected, Session(Guid.NewGuid(), sessao: "Sessão Alvorada"));

        var result = await ListAsync(factory, sessao: "ÃO AUR");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_filters_tipoSessao_by_case_insensitive_substring()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Session(Guid.NewGuid(), tipoSessao: "Concentração");
        await SeedAsync(factory, expected, Session(Guid.NewGuid(), tipoSessao: "Cerimônia"));

        var result = await ListAsync(factory, tipoSessao: "CENTRA");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_filters_dirigente_by_case_insensitive_substring()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Session(Guid.NewGuid(), dirigente: "João Pereira");
        await SeedAsync(factory, expected, Session(Guid.NewGuid(), dirigente: "Jonas Alves"));

        var result = await ListAsync(factory, dirigente: "ÃO PER");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_filters_mestreAssistente_by_case_insensitive_substring()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Session(Guid.NewGuid(), mestreAssistente: "Maria Silva");
        await SeedAsync(factory, expected, Session(Guid.NewGuid(), mestreAssistente: "Marina Souza"));

        var result = await ListAsync(factory, mestreAssistente: "RIA SIL");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_combines_textual_and_date_filters_with_and_semantics()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Session(
            Guid.NewGuid(),
            dirigente: "João Pereira",
            data: new DateOnly(2026, 10, 15));
        await SeedAsync(
            factory,
            expected,
            Session(Guid.NewGuid(), dirigente: "João Pereira", data: new DateOnly(2026, 10, 14)),
            Session(Guid.NewGuid(), dirigente: "Jonas Alves", data: new DateOnly(2026, 10, 15)));

        var result = await ListAsync(
            factory,
            dirigente: "joão",
            data: new DateOnly(2026, 10, 15));

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_filters_by_exact_date()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 15));
        await SeedAsync(
            factory,
            expected,
            Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 14)),
            Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 16)));

        var result = await ListAsync(factory, data: new DateOnly(2026, 10, 15));

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_filters_by_inclusive_date_range()
    {
        await using var factory = await CreateFactoryAsync();
        var start = Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 10));
        var end = Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 20));
        await SeedAsync(
            factory,
            start,
            end,
            Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 9)),
            Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 21)));

        var result = await ListAsync(
            factory,
            dataInicial: new DateOnly(2026, 10, 10),
            dataFinal: new DateOnly(2026, 10, 20));

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(
            new HashSet<Guid> { start.Id, end.Id },
            result.Items.Select(item => item.Id).ToHashSet());
    }

    [Fact]
    public async Task List_applies_only_the_bounds_present_in_the_range()
    {
        await using var factory = await CreateFactoryAsync();
        var before = Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 19));
        var after = Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 20));
        await SeedAsync(factory, before, after);

        var onlyFinal = await ListAsync(factory, dataFinal: new DateOnly(2026, 10, 19));
        var onlyInicial = await ListAsync(factory, dataInicial: new DateOnly(2026, 10, 20));

        Assert.Collection(onlyFinal.Items, item => Assert.Equal(before.Id, item.Id));
        Assert.Collection(onlyInicial.Items, item => Assert.Equal(after.Id, item.Id));
    }

    [Fact]
    public async Task List_combines_exact_date_with_range()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 15));
        var outsideRange = Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 5));
        await SeedAsync(
            factory,
            expected,
            outsideRange,
            Session(Guid.NewGuid(), data: new DateOnly(2026, 10, 16)));

        var result = await ListAsync(
            factory,
            data: new DateOnly(2026, 10, 15),
            dataInicial: new DateOnly(2026, 10, 10),
            dataFinal: new DateOnly(2026, 10, 20));

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);

        var exactOutsideRange = await ListAsync(
            factory,
            data: new DateOnly(2026, 10, 5),
            dataInicial: new DateOnly(2026, 10, 10),
            dataFinal: new DateOnly(2026, 10, 20));

        Assert.Empty(exactOutsideRange.Items);
        Assert.Equal(0, exactOutsideRange.TotalCount);
    }

    [Fact]
    public async Task List_treats_whitespace_filters_as_absent()
    {
        await using var factory = await CreateFactoryAsync();
        await SeedAsync(
            factory,
            Session(Guid.NewGuid(), sessao: "Sessão Aurora"),
            Session(Guid.NewGuid(), dirigente: "João Pereira"));

        var result = await ListAsync(
            factory,
            sessao: "   ",
            tipoSessao: "\t",
            dirigente: "  ",
            mestreAssistente: " ");

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public async Task List_treats_sql_wildcards_as_literal_text()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Session(Guid.NewGuid(), dirigente: @"Mestre 100%_\final");
        await SeedAsync(
            factory,
            expected,
            Session(Guid.NewGuid(), dirigente: "Mestre 100X qualquer final"));

        var result = await ListAsync(factory, dirigente: @"%_\");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
    }

    [Fact]
    public async Task List_returns_empty_items_for_page_beyond_the_end()
    {
        await using var factory = await CreateFactoryAsync();
        await SeedAsync(factory, Session(Guid.NewGuid()));

        var result = await ListAsync(factory, page: 2, pageSize: 20);

        Assert.Empty(result.Items);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
        Assert.Equal(2, result.Page);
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

    private static async Task SeedAsync(ApiFactory factory, params Sessao[] sessoes)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Sessoes.AddRange(sessoes);
        await dbContext.SaveChangesAsync();
    }

    private static async Task<PagedResult<Sessao>> ListAsync(
        ApiFactory factory,
        string? sessao = null,
        string? tipoSessao = null,
        string? dirigente = null,
        string? mestreAssistente = null,
        DateOnly? data = null,
        DateOnly? dataInicial = null,
        DateOnly? dataFinal = null,
        int page = 1,
        int pageSize = 20)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SessaoService>();
        return await service.ListAsync(
            sessao,
            tipoSessao,
            dirigente,
            mestreAssistente,
            data,
            dataInicial,
            dataFinal,
            page,
            pageSize,
            CancellationToken.None);
    }

    private static Sessao Session(
        Guid id,
        string sessao = "Sessão 42",
        DateOnly? data = null,
        string tipoSessao = "Cerimônia",
        string dirigente = "João Pereira",
        string mestreAssistente = "Maria Silva",
        int criadoEmMinute = 0) =>
        new()
        {
            Id = id,
            Nome = sessao,
            Data = data ?? new DateOnly(2026, 10, 15),
            TipoSessao = tipoSessao,
            Dirigente = dirigente,
            MestreAssistente = mestreAssistente,
            Auxiliar = "Pedro Souza",
            QuantidadeFiltradaMl = 10000,
            SaldoMl = 5000,
            QuantidadeConsumidaMl = 5000,
            Copos = 30,
            RegistradoPor = Guid.NewGuid(),
            CriadoEm = new DateTimeOffset(2026, 10, 15, 12, criadoEmMinute, 0, TimeSpan.Zero),
        };
}
