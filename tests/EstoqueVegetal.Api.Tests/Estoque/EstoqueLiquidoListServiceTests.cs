using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Estoque;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Estoque;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EstoqueLiquidoListServiceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task List_orders_newest_first_with_id_tiebreaker_and_paginates()
    {
        await using var factory = await CreateFactoryAsync();
        var older = Stock(Guid.Parse("11111111-1111-4111-8111-111111111111"), "Ana", "Casa", "Antigo", 10);
        var lowerId = Stock(Guid.Parse("22222222-2222-4222-8222-222222222222"), "Bia", "Casa", "Novo A", 20);
        var higherId = Stock(Guid.Parse("33333333-3333-4333-8333-333333333333"), "Caio", "Casa", "Novo B", 20);
        await SeedAsync(factory, older, lowerId, higherId);

        var result = await ListAsync(factory, page: 1, pageSize: 2);

        Assert.Equal([higherId.Id, lowerId.Id], result.Items.Select(item => item.Id));
        Assert.Equal(1, result.Page);
        Assert.Equal(2, result.PageSize);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
    }

    [Fact]
    public async Task List_filters_mestre_by_case_insensitive_substring()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Stock(Guid.NewGuid(), "Maria Silva", "Galpão", null, 10);
        await SeedAsync(factory, expected, Stock(Guid.NewGuid(), "Marina", "Galpão", null, 20));

        var result = await ListAsync(factory, mestrePreparo: "RIA sil");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_filters_local_by_case_insensitive_substring()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Stock(Guid.NewGuid(), "Ana", "Galpão Verde", null, 10);
        await SeedAsync(
            factory,
            expected,
            Stock(Guid.NewGuid(), "Bia", "Galpão Azul", null, 20));

        var result = await ListAsync(factory, localPreparo: "PÃO ver");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_filters_observacoes_by_case_insensitive_substring()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Stock(Guid.NewGuid(), "Ana", "Casa", "Primeiro lote especial", 10);
        await SeedAsync(
            factory,
            expected,
            Stock(Guid.NewGuid(), "Bia", "Casa", "Primeiro lote comum", 20));

        var result = await ListAsync(factory, observacoes: "LOTE espe");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task List_combines_local_and_observacoes_with_and_semantics()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Stock(Guid.NewGuid(), "Ana", "Casa Verde", "Lote especial", 10);
        await SeedAsync(
            factory,
            expected,
            Stock(Guid.NewGuid(), "Bia", "Casa Azul", "Lote especial", 20),
            Stock(Guid.NewGuid(), "Caio", "Casa Verde", "Lote comum", 30));

        var result = await ListAsync(factory, localPreparo: "verde", observacoes: "ESPECIAL");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
    }

    [Fact]
    public async Task List_treats_whitespace_filters_as_absent()
    {
        await using var factory = await CreateFactoryAsync();
        await SeedAsync(
            factory,
            Stock(Guid.NewGuid(), "Ana", "Casa", null, 10),
            Stock(Guid.NewGuid(), "Bia", "Galpão", "Lote", 20));

        var result = await ListAsync(factory, mestrePreparo: "   ", localPreparo: "\t", observacoes: "  ");

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public async Task List_treats_sql_wildcards_as_literal_text()
    {
        await using var factory = await CreateFactoryAsync();
        var expected = Stock(Guid.NewGuid(), "Ana", "Casa", @"Rendimento 100%_\final", 10);
        await SeedAsync(
            factory,
            expected,
            Stock(Guid.NewGuid(), "Bia", "Casa", "Rendimento 100X qualquer final", 20));

        var result = await ListAsync(factory, observacoes: @"%_\");

        Assert.Collection(result.Items, item => Assert.Equal(expected.Id, item.Id));
    }

    [Fact]
    public async Task List_returns_empty_items_for_page_beyond_the_end()
    {
        await using var factory = await CreateFactoryAsync();
        await SeedAsync(factory, Stock(Guid.NewGuid(), "Ana", "Casa", null, 10));

        var result = await ListAsync(factory, page: 2, pageSize: 20);

        Assert.Empty(result.Items);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
        Assert.Equal(2, result.Page);
    }

    [Fact]
    public async Task List_returns_zero_metadata_for_empty_collection()
    {
        await using var factory = await CreateFactoryAsync();

        var result = await ListAsync(factory);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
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

    private static async Task SeedAsync(ApiFactory factory, params EstoqueLiquido[] stocks)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.EstoquesLiquidos.AddRange(stocks);
        await dbContext.SaveChangesAsync();
    }

    private static async Task<PagedResult<EstoqueLiquido>> ListAsync(
        ApiFactory factory,
        string? mestrePreparo = null,
        string? localPreparo = null,
        string? observacoes = null,
        int page = 1,
        int pageSize = 20)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<EstoqueLiquidoService>();
        return await service.ListAsync(
            mestrePreparo,
            localPreparo,
            observacoes,
            page,
            pageSize,
            CancellationToken.None);
    }

    private static EstoqueLiquido Stock(
        Guid id,
        string mestrePreparo,
        string localPreparo,
        string? observacoes,
        int minute) =>
        new()
        {
            Id = id,
            TipoRecipiente = TipoRecipiente.Pet,
            QuantidadeRecipientes = 2,
            VolumeMl = 5000,
            MestrePreparo = mestrePreparo,
            LocalPreparo = localPreparo,
            Observacoes = observacoes,
            RegistradoPor = Guid.NewGuid(),
            CriadoEm = new DateTimeOffset(2026, 10, 15, 12, minute, 0, TimeSpan.Zero),
        };
}
