using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Api.Tests.Sessoes;
using EstoqueVegetal.Api.Tests.Tenancy;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Estoque;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EstoqueResumoTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Summary_separates_preparations_from_session_balances()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        await SeedClassificationAsync(factory, (20000, false), (5000, true));
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);

        var response = await client.GetAsync("/api/v1/estoques-liquidos/resumo");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(25m, json.GetProperty("totalLitros").GetDecimal());
        Assert.Equal(20m, json.GetProperty("preparacoesLitros").GetDecimal());
        Assert.Equal(5m, json.GetProperty("saldoLitros").GetDecimal());
        Assert.Equal(2, json.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(1, json.GetProperty("preparacoesRegistros").GetInt32());
        Assert.Equal(1, json.GetProperty("saldoRegistros").GetInt32());
    }

    [Fact]
    public async Task Summary_reflects_inventory_net_of_consumption()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, 20000);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);

        var session = await client.PostAsJsonAsync("/api/v1/sessoes", SessionBody(
            [(estoque.Id, 10m)], quantidadeUsadaLitros: 10m, saldoLitros: 0m));
        Assert.Equal(HttpStatusCode.Created, session.StatusCode);

        var json = await client.GetFromJsonAsync<JsonElement>("/api/v1/estoques-liquidos/resumo");
        Assert.Equal(10m, json.GetProperty("preparacoesLitros").GetDecimal());
        Assert.Equal(0m, json.GetProperty("saldoLitros").GetDecimal());
        Assert.Equal(10m, json.GetProperty("totalLitros").GetDecimal());
        Assert.Equal(1, json.GetProperty("preparacoesRegistros").GetInt32());
        Assert.Equal(0, json.GetProperty("saldoRegistros").GetInt32());
    }

    [Fact]
    public async Task Balance_stock_debited_by_later_session_reports_remaining_as_saldo()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var estoque = await SessaoTestHelpers.SeedEstoqueAsync(factory, 20000);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);

        var first = await client.PostAsJsonAsync("/api/v1/sessoes", SessionBody(
            [(estoque.Id, 10m)], quantidadeUsadaLitros: 10m, saldoLitros: 5m));
        var saldoId = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estoqueSaldoId").GetGuid();
        var second = await client.PostAsJsonAsync("/api/v1/sessoes", SessionBody(
            [(saldoId, 3m)], quantidadeUsadaLitros: 3m, saldoLitros: 0m));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var json = await client.GetFromJsonAsync<JsonElement>("/api/v1/estoques-liquidos/resumo");
        Assert.Equal(10m, json.GetProperty("preparacoesLitros").GetDecimal());
        Assert.Equal(2m, json.GetProperty("saldoLitros").GetDecimal());
        Assert.Equal(12m, json.GetProperty("totalLitros").GetDecimal());
        Assert.Equal(1, json.GetProperty("saldoRegistros").GetInt32());
    }

    [Fact]
    public async Task Empty_tenant_returns_zeroed_summary()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);

        var json = await client.GetFromJsonAsync<JsonElement>("/api/v1/estoques-liquidos/resumo");

        Assert.Equal(0m, json.GetProperty("totalLitros").GetDecimal());
        Assert.Equal(0m, json.GetProperty("preparacoesLitros").GetDecimal());
        Assert.Equal(0m, json.GetProperty("saldoLitros").GetDecimal());
        Assert.Equal(0, json.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(0, json.GetProperty("preparacoesRegistros").GetInt32());
        Assert.Equal(0, json.GetProperty("saldoRegistros").GetInt32());
    }

    [Fact]
    public async Task Zero_volume_stock_stays_counted_with_zero_volume()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        await SeedClassificationAsync(factory, (20000, false), (0, false));
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);

        var json = await client.GetFromJsonAsync<JsonElement>("/api/v1/estoques-liquidos/resumo");

        Assert.Equal(2, json.GetProperty("totalRegistros").GetInt32());
        Assert.Equal(2, json.GetProperty("preparacoesRegistros").GetInt32());
        Assert.Equal(0, json.GetProperty("saldoRegistros").GetInt32());
        Assert.Equal(20m, json.GetProperty("totalLitros").GetDecimal());
        Assert.Equal(20m, json.GetProperty("preparacoesLitros").GetDecimal());
        Assert.Equal(0m, json.GetProperty("saldoLitros").GetDecimal());
    }

    [Fact]
    public async Task Missing_token_is_unauthorized()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/estoques-liquidos/resumo");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Neighbor_tenant_stocks_are_not_counted()
    {
        await using var env = new TenantTestEnvironment(postgres.ConnectionString);
        await env.InitializeAsync();
        var owner = await env.SeedUserAsync(Guid.NewGuid(), "owner@example.com");
        await using (var db = env.Context(owner.TenantId))
        {
            await SeedClassificationAsync(db, (20000, false), (5000, true));
        }
        var neighbor = await env.SeedUserAsync(Guid.NewGuid(), "neighbor@example.com");

        using var ownerClient = await env.LoginAsync(owner);
        using var neighborClient = await env.LoginAsync(neighbor);

        var ownerJson = await ownerClient.GetFromJsonAsync<JsonElement>("/api/v1/estoques-liquidos/resumo");
        var neighborJson = await neighborClient.GetFromJsonAsync<JsonElement>("/api/v1/estoques-liquidos/resumo");
        Assert.Equal(25m, ownerJson.GetProperty("totalLitros").GetDecimal());
        Assert.Equal(0m, neighborJson.GetProperty("totalLitros").GetDecimal());
        Assert.Equal(0, neighborJson.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Fractional_litros_keep_up_to_three_decimals()
    {
        await using var factory = await SessaoTestHelpers.CreateFactoryAsync(postgres.ConnectionString);
        await SeedClassificationAsync(factory, (1500, false), (250, true));
        var (client, _) = await SessaoTestHelpers.AuthenticateAsync(factory);

        var json = await client.GetFromJsonAsync<JsonElement>("/api/v1/estoques-liquidos/resumo");

        Assert.Equal(1.5m, json.GetProperty("preparacoesLitros").GetDecimal());
        Assert.Equal(0.25m, json.GetProperty("saldoLitros").GetDecimal());
        Assert.Equal(1.75m, json.GetProperty("totalLitros").GetDecimal());
    }

    [Fact]
    public async Task OpenApi_documents_the_summary_operation()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        response.EnsureSuccessStatusCode();
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        var get = document.GetProperty("paths").GetProperty("/api/v1/estoques-liquidos/resumo").GetProperty("get");
        Assert.Equal("GetEstoqueResumo", get.GetProperty("operationId").GetString());
    }

    private static object SessionBody(
        IReadOnlyList<(Guid EstoqueId, decimal VolumeLitros)> vegetal,
        decimal quantidadeUsadaLitros,
        decimal saldoLitros) => new
        {
            sessao = "Sessão Resumo",
            data = "2026-11-20",
            tipoSessao = "Cerimônia",
            dirigente = "João Pereira",
            mestreAssistente = "Maria Silva",
            auxiliar = "Pedro Souza",
            explanacao = (string?)null,
            leituraDocumento = (string?)null,
            copos = 10,
            vegetal = vegetal.Select(item => new { estoqueId = item.EstoqueId, volumeLitros = item.VolumeLitros }),
            quantidadeUsadaLitros,
            saldoLitros,
        };

    private static EstoqueLiquido NewEstoque(Guid tenantId, int volumeMl, bool saldo) => new()
    {
        TenantId = tenantId,
        Id = Guid.NewGuid(),
        TipoRecipiente = TipoRecipiente.Pet,
        QuantidadeRecipientes = 1,
        VolumeMl = volumeMl,
        MestrePreparo = saldo ? "João Pereira" : "Maria Silva",
        LocalPreparo = saldo ? "Sessão Resumo" : "Galpão 2",
        Observacoes = saldo ? "Saldo Sessão Resumo M João Pereira" : "vegetal mamo",
        RegistradoPor = Guid.NewGuid(),
        CriadoEm = DateTimeOffset.UtcNow,
    };

    /// <summary>Semeia estoques classificados como preparação ou saldo (sessão apontando estoque_saldo_id).</summary>
    private static async Task SeedClassificationAsync(ApiFactory factory, params (int VolumeMl, bool Saldo)[] stocks)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await SeedClassificationAsync(db, stocks);
    }

    private static async Task SeedClassificationAsync(AppDbContext db, params (int VolumeMl, bool Saldo)[] stocks)
    {
        var tenantId = db.TenantContext.TenantId ?? Tenant.InitialId;
        foreach (var (volumeMl, saldo) in stocks)
        {
            var estoque = NewEstoque(tenantId, volumeMl, saldo);
            if (saldo)
            {
                db.Sessoes.Add(new Sessao
                {
                    TenantId = tenantId,
                    Id = Guid.NewGuid(),
                    Nome = "Sessão Resumo",
                    Data = DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date),
                    TipoSessao = "Cerimônia",
                    Dirigente = "João Pereira",
                    MestreAssistente = "Maria Silva",
                    Auxiliar = "Pedro Souza",
                    QuantidadeFiltradaMl = volumeMl,
                    SaldoMl = volumeMl,
                    QuantidadeConsumidaMl = 0,
                    Copos = 1,
                    RegistradoPor = Guid.NewGuid(),
                    EstoqueSaldoId = estoque.Id,
                    CriadoEm = DateTimeOffset.UtcNow,
                });
            }
            db.EstoquesLiquidos.Add(estoque);
        }
        await db.SaveChangesAsync();
    }
}
