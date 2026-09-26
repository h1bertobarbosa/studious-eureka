using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Sessoes;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SessaoServiceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Register_debits_multiple_stocks_and_creates_balance_stock()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoqueA = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        var estoqueB = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SessaoService>();
        var registradoPor = Guid.NewGuid();

        var resultado = await service.RegistrarAsync(
            SessaoTestHelpers.CreateCommand(
                [new SessaoVegetalDebito(estoqueA.Id, 10000), new SessaoVegetalDebito(estoqueB.Id, 10000)],
                quantidadeUsadaMl: 20000,
                saldoMl: 5000,
                registradoPor),
            CancellationToken.None);

        Assert.True(resultado.Sucesso, resultado.Erro);
        Assert.NotNull(resultado.Sessao);
        Assert.Equal(20000, resultado.Sessao!.QuantidadeFiltradaMl);
        Assert.Equal(5000, resultado.Sessao.SaldoMl);
        Assert.Equal(15000, resultado.Sessao.QuantidadeConsumidaMl);
        Assert.Equal(2, resultado.Itens!.Count);
        Assert.Equal(registradoPor, resultado.Sessao.RegistradoPor);
        Assert.Equal(0, resultado.Sessao.CriadoEm.Ticks % TimeSpan.TicksPerMicrosecond);

        Assert.Equal(10000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoqueA.Id)).VolumeMl);
        Assert.Equal(10000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoqueB.Id)).VolumeMl);
        Assert.Equal(10, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoqueA.Id)).QuantidadeRecipientes);

        Assert.NotNull(resultado.EstoqueSaldoId);
        var saldo = await SessaoTestHelpers.FindEstoqueAsync(factory, resultado.EstoqueSaldoId!.Value);
        Assert.Equal(5000, saldo.VolumeMl);
        Assert.Equal("Saldo Sessão 42 M João Pereira", saldo.Observacoes);
        Assert.Equal(TipoRecipiente.Pet, saldo.TipoRecipiente);
        Assert.Equal(1, saldo.QuantidadeRecipientes);
        Assert.Equal("João Pereira", saldo.MestrePreparo);
        Assert.Equal("Sessão 42", saldo.LocalPreparo);
        Assert.Equal(registradoPor, saldo.RegistradoPor);
    }

    [Fact]
    public async Task Register_with_zero_balance_does_not_create_stock()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        var totalAntes = await SessaoTestHelpers.CountEstoquesAsync(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SessaoService>();

        var resultado = await service.RegistrarAsync(
            SessaoTestHelpers.CreateCommand(
                [new SessaoVegetalDebito(estoque.Id, 15000)],
                quantidadeUsadaMl: 15000,
                saldoMl: 0,
                registradoPor: Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(resultado.Sucesso, resultado.Erro);
        Assert.Null(resultado.EstoqueSaldoId);
        Assert.Equal(0, resultado.Sessao!.SaldoMl);
        Assert.Equal(15000, resultado.Sessao.QuantidadeConsumidaMl);
        Assert.Equal(totalAntes, await SessaoTestHelpers.CountEstoquesAsync(factory));
    }

    [Fact]
    public async Task Register_with_missing_stock_fails_without_any_change()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SessaoService>();
        var idInexistente = Guid.NewGuid();

        var resultado = await service.RegistrarAsync(
            SessaoTestHelpers.CreateCommand(
                [new SessaoVegetalDebito(estoque.Id, 5000), new SessaoVegetalDebito(idInexistente, 5000)],
                quantidadeUsadaMl: 10000,
                saldoMl: 1000,
                registradoPor: Guid.NewGuid()),
            CancellationToken.None);

        Assert.False(resultado.Sucesso);
        Assert.Equal(idInexistente, resultado.EstoqueIdRejeitado);
        Assert.Equal(20000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoque.Id)).VolumeMl);
        Assert.Equal(0, await SessaoTestHelpers.CountSessoesAsync(factory));
    }

    [Fact]
    public async Task Register_exceeding_available_volume_fails_without_any_change()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoqueA = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        var estoqueB = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 5000);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SessaoService>();

        var resultado = await service.RegistrarAsync(
            SessaoTestHelpers.CreateCommand(
                [new SessaoVegetalDebito(estoqueA.Id, 10000), new SessaoVegetalDebito(estoqueB.Id, 30000)],
                quantidadeUsadaMl: 40000,
                saldoMl: 5000,
                registradoPor: Guid.NewGuid()),
            CancellationToken.None);

        Assert.False(resultado.Sucesso);
        Assert.Equal(estoqueB.Id, resultado.EstoqueIdRejeitado);
        Assert.Equal(20000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoqueA.Id)).VolumeMl);
        Assert.Equal(5000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoqueB.Id)).VolumeMl);
        Assert.Equal(0, await SessaoTestHelpers.CountSessoesAsync(factory));
    }

    [Fact]
    public async Task Register_fully_debited_stock_stays_at_zero()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SessaoService>();

        var resultado = await service.RegistrarAsync(
            SessaoTestHelpers.CreateCommand(
                [new SessaoVegetalDebito(estoque.Id, 20000)],
                quantidadeUsadaMl: 20000,
                saldoMl: 0,
                registradoPor: Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(resultado.Sucesso, resultado.Erro);
        Assert.Equal(0, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoque.Id)).VolumeMl);
    }

    [Fact]
    public async Task Sequential_debits_beyond_available_fail_on_second()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SessaoService>();

        var primeira = await service.RegistrarAsync(
            SessaoTestHelpers.CreateCommand(
                [new SessaoVegetalDebito(estoque.Id, 15000)],
                quantidadeUsadaMl: 15000,
                saldoMl: 0,
                registradoPor: Guid.NewGuid()),
            CancellationToken.None);
        var segunda = await service.RegistrarAsync(
            SessaoTestHelpers.CreateCommand(
                [new SessaoVegetalDebito(estoque.Id, 10000)],
                quantidadeUsadaMl: 10000,
                saldoMl: 0,
                registradoPor: Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(primeira.Sucesso, primeira.Erro);
        Assert.False(segunda.Sucesso);
        Assert.Equal(estoque.Id, segunda.EstoqueIdRejeitado);
        Assert.Equal(5000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoque.Id)).VolumeMl);
    }

    [Fact]
    public async Task Concurrent_debits_beyond_available_allow_only_the_available_volume()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        var tarefas = Enumerable.Range(0, 10)
            .Select(_ => Task.Run(async () =>
            {
                await using var escopo = factory.Services.CreateAsyncScope();
                var servico = escopo.ServiceProvider.GetRequiredService<SessaoService>();
                return await servico.RegistrarAsync(
                    SessaoTestHelpers.CreateCommand(
                        [new SessaoVegetalDebito(estoque.Id, 5000)],
                        quantidadeUsadaMl: 5000,
                        saldoMl: 0,
                        registradoPor: Guid.NewGuid()),
                    CancellationToken.None);
            }))
            .ToArray();
        var resultados = await Task.WhenAll(tarefas);

        Assert.Equal(4, resultados.Count(resultado => resultado.Sucesso));
        Assert.Equal(6, resultados.Count(resultado => !resultado.Sucesso));
        Assert.Equal(0, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoque.Id)).VolumeMl);
        Assert.Equal(4, await SessaoTestHelpers.CountSessoesAsync(factory));
    }

    [Fact]
    public async Task GetById_returns_session_with_items_or_null()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SessaoService>();
        var criada = await service.RegistrarAsync(
            SessaoTestHelpers.CreateCommand(
                [new SessaoVegetalDebito(estoque.Id, 10000)],
                quantidadeUsadaMl: 10000,
                saldoMl: 2000,
                registradoPor: Guid.NewGuid()),
            CancellationToken.None);

        var (encontrada, itens) = await service.ObterPorIdAsync(criada.Sessao!.Id);
        var (ausente, itensAusente) = await service.ObterPorIdAsync(Guid.NewGuid());

        Assert.NotNull(encontrada);
        Assert.Equal(criada.Sessao!.Id, encontrada!.Id);
        Assert.Equal(criada.EstoqueSaldoId, encontrada.EstoqueSaldoId);
        Assert.Single(itens!);
        Assert.Equal(estoque.Id, itens![0].EstoqueId);
        Assert.Equal(10000, itens[0].VolumeMl);
        Assert.Null(ausente);
        Assert.Null(itensAusente);
    }
}
