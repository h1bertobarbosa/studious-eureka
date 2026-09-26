using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Api.Tests.Sessoes;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Sessoes;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CreateSessaoEndpointTests(PostgresFixture postgres)
{
    private const string Rota = "/api/v1/sessoes";

    [Fact]
    public async Task Valid_session_returns_201_with_liters_payload_and_debits_stocks()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, userId) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoqueA = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        var estoqueB = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest(
                (estoqueA.Id, 10m),
                (estoqueB.Id, 10m)) with
            { SaldoLitros = 5m });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SessaoPayload>();
        Assert.NotNull(payload);
        Assert.NotEqual(Guid.Empty, payload.Id);
        Assert.Equal("Sessão 42", payload.Sessao);
        Assert.Equal(new DateOnly(2026, 9, 26), payload.Data);
        Assert.Equal("Cerimônia", payload.TipoSessao);
        Assert.Equal("João Pereira", payload.Dirigente);
        Assert.Equal("Maria Silva", payload.MestreAssistente);
        Assert.Equal("Pedro Souza", payload.Auxiliar);
        Assert.Equal(30, payload.Copos);
        Assert.Equal(20m, payload.QuantidadeFiltradaLitros);
        Assert.Equal(5m, payload.SaldoLitros);
        Assert.Equal(15m, payload.QuantidadeConsumidaLitros);
        Assert.Equal(2, payload.Vegetal.Count);
        Assert.Contains(payload.Vegetal, item => item.EstoqueId == estoqueA.Id && item.VolumeLitros == 10m);
        Assert.Contains(payload.Vegetal, item => item.EstoqueId == estoqueB.Id && item.VolumeLitros == 10m);

        Assert.NotNull(response.Headers.Location);
        Assert.Equal($"{Rota}/{payload.Id}", response.Headers.Location.AbsolutePath, ignoreCase: true);

        Assert.Equal(10000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoqueA.Id)).VolumeMl);
        Assert.Equal(10000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoqueB.Id)).VolumeMl);

        Assert.NotNull(payload.EstoqueSaldoId);
        var saldo = await SessaoTestHelpers.FindEstoqueAsync(factory, payload.EstoqueSaldoId!.Value);
        Assert.Equal(5000, saldo.VolumeMl);
        Assert.Equal("Saldo Sessão 42 M João Pereira", saldo.Observacoes);
        Assert.Equal(userId, saldo.RegistradoPor);

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sessao = await dbContext.Sessoes.AsNoTracking()
            .SingleAsync(item => item.Id == payload.Id);
        Assert.Equal(userId, sessao.RegistradoPor);
        Assert.Equal(15000, sessao.QuantidadeConsumidaMl);
        var itens = await dbContext.SessaoVegetais.AsNoTracking()
            .Where(item => item.SessaoId == payload.Id)
            .ToListAsync();
        Assert.Equal(2, itens.Count);
    }

    [Fact]
    public async Task Zero_balance_creates_no_stock_and_returns_null_estoque_saldo_id()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        var totalAntes = await SessaoTestHelpers.CountEstoquesAsync(factory);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 15m)) with { SaldoLitros = 0m });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SessaoPayload>();
        Assert.NotNull(payload);
        Assert.Null(payload.EstoqueSaldoId);
        Assert.Equal(0m, payload.SaldoLitros);
        Assert.Equal(15m, payload.QuantidadeConsumidaLitros);
        Assert.Equal(totalAntes, await SessaoTestHelpers.CountEstoquesAsync(factory));
    }

    [Fact]
    public async Task Missing_stock_returns_422_without_any_change()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        var inexistente = Guid.NewGuid();

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 5m), (inexistente, 5m)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Unprocessable Content", problem.GetProperty("title").GetString());
        Assert.Equal(inexistente.ToString(), problem.GetProperty("estoqueId").GetString());
        Assert.Equal(20000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoque.Id)).VolumeMl);
        Assert.Equal(0, await SessaoTestHelpers.CountSessoesAsync(factory));
    }

    [Fact]
    public async Task Debit_above_available_returns_422_without_any_change()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 25m)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(estoque.Id.ToString(), problem.GetProperty("estoqueId").GetString());
        Assert.Equal(20000, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoque.Id)).VolumeMl);
        Assert.Equal(0, await SessaoTestHelpers.CountSessoesAsync(factory));
    }

    [Fact]
    public async Task Fully_debited_stock_stays_at_zero()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 20m)) with { SaldoLitros = 0m });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(0, (await SessaoTestHelpers.FindEstoqueAsync(factory, estoque.Id)).VolumeMl);
    }

    [Fact]
    public async Task Used_quantity_diverging_from_items_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { QuantidadeUsadaLitros = 8m });

        await AssertFieldErrorAsync(response, "quantidadeUsadaLitros");
    }

    [Fact]
    public async Task Negative_balance_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { SaldoLitros = -1m });

        await AssertFieldErrorAsync(response, "saldoLitros");
    }

    [Fact]
    public async Task Balance_above_used_quantity_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { SaldoLitros = 11m });

        await AssertFieldErrorAsync(response, "saldoLitros");
    }

    [Fact]
    public async Task Item_volume_with_four_decimals_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10.0005m)) with { QuantidadeUsadaLitros = 10.0005m });

        await AssertFieldErrorAsync(response, "vegetal");
    }

    [Fact]
    public async Task Repeated_estoque_id_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 5m), (estoque.Id, 5m)));

        await AssertFieldErrorAsync(response, "vegetal");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(101)]
    public async Task Invalid_session_name_returns_400(object? sessaoNome)
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        var valor = sessaoNome switch
        {
            null => null,
            101 => new string('s', 101),
            _ => (string)sessaoNome,
        };
        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { Sessao = valor });

        await AssertFieldErrorAsync(response, "sessao");
    }

    [Fact]
    public async Task Missing_date_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { Data = null });

        await AssertFieldErrorAsync(response, "data");
    }

    [Theory]
    [InlineData("tipoSessao", null)]
    [InlineData("dirigente", "")]
    [InlineData("mestreAssistente", "   ")]
    [InlineData("auxiliar", 201)]
    public async Task Invalid_required_texts_return_400(string campo, object? valor)
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        var request = campo switch
        {
            "tipoSessao" => ValidRequest((estoque.Id, 10m)) with { TipoSessao = (string?)valor },
            "dirigente" => ValidRequest((estoque.Id, 10m)) with { Dirigente = (string?)valor },
            "mestreAssistente" => ValidRequest((estoque.Id, 10m)) with { MestreAssistente = (string?)valor },
            _ => ValidRequest((estoque.Id, 10m)) with
            {
                Auxiliar = valor is int tamanho ? new string('a', tamanho) : (string?)valor,
            },
        };
        using var response = await client.PostAsJsonAsync(Rota, request);

        await AssertFieldErrorAsync(response, campo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(100001)]
    public async Task Invalid_copos_returns_400(int? copos)
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { Copos = copos });

        await AssertFieldErrorAsync(response, "copos");
    }

    [Fact]
    public async Task Null_vegetal_array_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { Vegetal = null });

        await AssertFieldErrorAsync(response, "vegetal");
    }

    [Fact]
    public async Task Vegetal_above_fifty_items_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);
        var itens = Enumerable.Range(0, 51)
            .Select(_ => new SessaoVegetalItemRequest(Guid.NewGuid(), 0.001m))
            .ToList();

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((Guid.NewGuid(), 0.001m)) with
            {
                Vegetal = itens,
                QuantidadeUsadaLitros = 0.051m,
            });

        await AssertFieldErrorAsync(response, "vegetal");
    }

    [Fact]
    public async Task Item_with_null_volume_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with
            {
                Vegetal = [new SessaoVegetalItemRequest(estoque.Id, null)],
                QuantidadeUsadaLitros = null,
            });

        await AssertFieldErrorAsync(response, "vegetal");
    }

    [Fact]
    public async Task Item_volume_above_100000_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with
            {
                Vegetal = [new SessaoVegetalItemRequest(estoque.Id, 100001m)],
                QuantidadeUsadaLitros = 100001m,
            });

        await AssertFieldErrorAsync(response, "vegetal");
    }

    [Fact]
    public async Task Oversized_tipo_sessao_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { TipoSessao = new string('t', 101) });

        await AssertFieldErrorAsync(response, "tipoSessao");
    }

    [Fact]
    public async Task Oversized_leitura_documento_returns_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { LeituraDocumento = new string('l', 1001) });

        await AssertFieldErrorAsync(response, "leituraDocumento");
    }

    [Fact]
    public async Task Debit_from_zero_volume_stock_returns_422()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 0);

        using var response = await client.PostAsJsonAsync(Rota, ValidRequest((estoque.Id, 5m)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(estoque.Id.ToString(), problem.GetProperty("estoqueId").GetString());
    }

    [Theory]
    [InlineData("vazio")]
    [InlineData("volume-zero")]
    [InlineData("sem-estoque-id")]
    public async Task Invalid_vegetal_array_returns_400(string caso)
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        var request = caso switch
        {
            "vazio" => ValidRequest((estoque.Id, 10m)) with { Vegetal = [] },
            "volume-zero" => ValidRequest((estoque.Id, 0m)) with { QuantidadeUsadaLitros = 0m },
            _ => ValidRequest((estoque.Id, 10m)) with
            {
                Vegetal = [new SessaoVegetalItemRequest(null, 10m)],
            },
        };
        using var response = await client.PostAsJsonAsync(Rota, request);

        await AssertFieldErrorAsync(response, "vegetal");
    }

    [Fact]
    public async Task Oversized_optional_texts_return_400()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { Explanacao = new string('e', 1001) });

        await AssertFieldErrorAsync(response, "explanacao");
    }

    [Fact]
    public async Task Optional_texts_are_trimmed_and_blank_stored_as_null()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with
            {
                Dirigente = "  João Pereira  ",
                Explanacao = "  Leitura do documento  ",
                LeituraDocumento = "   ",
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SessaoPayload>();
        Assert.NotNull(payload);
        Assert.Equal("João Pereira", payload.Dirigente);
        Assert.Equal("Leitura do documento", payload.Explanacao);
        Assert.Null(payload.LeituraDocumento);
    }

    [Fact]
    public async Task Missing_token_returns_401()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        using var client = factory.CreateClient();
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(Rota, ValidRequest((estoque.Id, 10m)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Oversized_body_returns_413()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, volumeMl: 20000);

        using var response = await client.PostAsJsonAsync(
            Rota,
            ValidRequest((estoque.Id, 10m)) with { LeituraDocumento = new string('l', 17 * 1024) });

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    private static CreateSessaoRequest ValidRequest(params (Guid EstoqueId, decimal VolumeLitros)[] itens) =>
        new(
            Sessao: "Sessão 42",
            Data: new DateOnly(2026, 9, 26),
            TipoSessao: "Cerimônia",
            Dirigente: "João Pereira",
            MestreAssistente: "Maria Silva",
            Auxiliar: "Pedro Souza",
            Explanacao: null,
            LeituraDocumento: null,
            Copos: 30,
            Vegetal: [.. itens.Select(item => new SessaoVegetalItemRequest(item.EstoqueId, item.VolumeLitros))],
            QuantidadeUsadaLitros: itens.Sum(item => item.VolumeLitros),
            SaldoLitros: 0m);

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
