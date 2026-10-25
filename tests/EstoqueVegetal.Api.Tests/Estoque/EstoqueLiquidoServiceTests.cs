using EstoqueVegetal.Features.Tenancy;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Estoque;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Api.Tests.Estoque;

[Trait("Category", "Unit")]
public sealed class EstoqueLiquidoServiceTests
{
    private static readonly DateTimeOffset AgoraUtc = new(2026, 9, 26, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(20, 20000)]
    [InlineData(20.5, 20500)]
    [InlineData(0.25, 250)]
    [InlineData(0.001, 1)]
    public async Task Create_persists_volume_as_integer_milliliters(
        decimal volumeLitros,
        int volumeMlEsperado)
    {
        await using var dbContext = CreateContext();
        var service = CreateService(dbContext);

        var estoque = await service.CreateAsync(
            TipoRecipiente.Pet,
            quantidadeRecipientes: 10,
            volumeLitros: volumeLitros,
            mestrePreparo: "Maria Silva",
            localPreparo: "Galpão 2",
            observacoes: null,
            registradoPor: Guid.NewGuid());

        Assert.Equal(volumeMlEsperado, estoque.VolumeMl);
        var persistido = await dbContext.EstoquesLiquidos
            .AsNoTracking()
            .SingleAsync(item => item.Id == estoque.Id);
        Assert.Equal(volumeMlEsperado, persistido.VolumeMl);
    }

    [Fact]
    public async Task Create_trims_text_fields_and_stores_null_for_blank_observacoes()
    {
        await using var dbContext = CreateContext();
        var service = CreateService(dbContext);

        var estoque = await service.CreateAsync(
            TipoRecipiente.Vidro,
            quantidadeRecipientes: 10,
            volumeLitros: 20,
            mestrePreparo: "  Maria Silva  ",
            localPreparo: " Galpão 2 ",
            observacoes: "   ",
            registradoPor: Guid.NewGuid());

        Assert.Equal("Maria Silva", estoque.MestrePreparo);
        Assert.Equal("Galpão 2", estoque.LocalPreparo);
        Assert.Null(estoque.Observacoes);
    }

    [Fact]
    public async Task Create_records_registrado_por_and_utc_creation_time()
    {
        await using var dbContext = CreateContext();
        var service = CreateService(dbContext);
        var registradoPor = Guid.NewGuid();

        var estoque = await service.CreateAsync(
            TipoRecipiente.Pet,
            quantidadeRecipientes: 10,
            volumeLitros: 20,
            mestrePreparo: "Maria Silva",
            localPreparo: "Galpão 2",
            observacoes: "Primeiro lote",
            registradoPor: registradoPor);

        Assert.Equal(registradoPor, estoque.RegistradoPor);
        Assert.Equal(AgoraUtc, estoque.CriadoEm);
    }

    [Fact]
    public async Task Create_stores_container_type_and_quantity()
    {
        await using var dbContext = CreateContext();
        var service = CreateService(dbContext);

        var estoque = await service.CreateAsync(
            TipoRecipiente.Vidro,
            quantidadeRecipientes: 10,
            volumeLitros: 20,
            mestrePreparo: "Maria Silva",
            localPreparo: "Galpão 2",
            observacoes: null,
            registradoPor: Guid.NewGuid());

        Assert.Equal(TipoRecipiente.Vidro, estoque.TipoRecipiente);
        Assert.Equal(10, estoque.QuantidadeRecipientes);
    }

    [Fact]
    public async Task GetById_returns_the_created_entry()
    {
        await using var dbContext = CreateContext();
        var service = CreateService(dbContext);
        var criado = await service.CreateAsync(
            TipoRecipiente.Pet,
            quantidadeRecipientes: 10,
            volumeLitros: 20,
            mestrePreparo: "Maria Silva",
            localPreparo: "Galpão 2",
            observacoes: null,
            registradoPor: Guid.NewGuid());

        var encontrado = await service.GetByIdAsync(criado.Id);

        Assert.NotNull(encontrado);
        Assert.Equal(criado.Id, encontrado.Id);
        Assert.Equal(20000, encontrado.VolumeMl);
    }

    [Fact]
    public async Task GetById_returns_null_for_missing_id()
    {
        await using var dbContext = CreateContext();
        var service = CreateService(dbContext);

        var encontrado = await service.GetByIdAsync(Guid.NewGuid());

        Assert.Null(encontrado);
    }

    [Fact]
    public async Task Create_truncates_creation_time_to_microsecond_precision()
    {
        await using var dbContext = CreateContext();
        var agora = new DateTimeOffset(
            2026, 9, 26, 12, 0, 0, TimeSpan.Zero).AddTicks(1234567);
        var service = new EstoqueLiquidoService(dbContext, new FixedTimeProvider(agora));

        var estoque = await service.CreateAsync(
            TipoRecipiente.Pet,
            quantidadeRecipientes: 10,
            volumeLitros: 20,
            mestrePreparo: "Maria Silva",
            localPreparo: "Galpão 2",
            observacoes: null,
            registradoPor: Guid.NewGuid());

        Assert.Equal(0, estoque.CriadoEm.Ticks % TimeSpan.TicksPerMicrosecond);
        Assert.Equal(agora.AddTicks(-7), estoque.CriadoEm);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options, new TenantContext(Tenant.InitialId));
    }

    private static EstoqueLiquidoService CreateService(AppDbContext dbContext) =>
        new(dbContext, new FixedTimeProvider(AgoraUtc));

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
