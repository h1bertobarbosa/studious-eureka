using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EstoqueVegetal.Api.Tests.Tenancy;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class TenantEndpointTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("estoques-liquidos")]
    [InlineData("sessoes")]
    public async Task Filtered_lists_and_pagination_totals_include_only_current_tenant(string resource)
    {
        await using var env = await EnvironmentAsync();
        var a = await env.SeedUserAsync(Tenant.InitialId, "a@example.com");
        var b = await env.SeedUserAsync(Guid.NewGuid(), "b@example.com");
        var aIds = await SeedResourcesAsync(env, a, 2, resource);
        var bIds = await SeedResourcesAsync(env, b, 3, resource);
        using var clientA = await env.LoginAsync(a);
        using var clientB = await env.LoginAsync(b);
        var filters = resource == "sessoes"
            ? "sessao=Comum&dirigente=Mestre&data=2026-10-24"
            : "mestrePreparo=Mestre&localPreparo=Comum";
        var first = await clientA.GetFromJsonAsync<JsonElement>($"/api/v1/{resource}?{filters}&page=1&pageSize=1");
        Assert.Equal(2, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, first.GetProperty("totalPages").GetInt32());
        var firstId = Assert.Single(first.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
        Assert.Contains(firstId, aIds);
        Assert.DoesNotContain(firstId, bIds);
        var second = await clientA.GetFromJsonAsync<JsonElement>($"/api/v1/{resource}?{filters}&page=2&pageSize=1");
        var secondId = Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
        Assert.Contains(secondId, aIds);
        Assert.NotEqual(firstId, secondId);
        var other = await clientB.GetFromJsonAsync<JsonElement>($"/api/v1/{resource}?{filters}&pageSize=20");
        Assert.Equal(3, other.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, other.GetProperty("totalPages").GetInt32());
        Assert.Equal(bIds.Order(), other.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).Order());
    }

    [Theory]
    [InlineData("estoques-liquidos")]
    [InlineData("sessoes")]
    public async Task Foreign_resource_has_same_not_found_response_as_missing_resource(string resource)
    {
        await using var env = await EnvironmentAsync();
        var a = await env.SeedUserAsync(Tenant.InitialId, "a@example.com");
        var b = await env.SeedUserAsync(Guid.NewGuid(), "b@example.com");
        var foreignId = Assert.Single(await SeedResourcesAsync(env, b, 1, resource));
        using var clientA = await env.LoginAsync(a);
        using var clientB = await env.LoginAsync(b);
        using var foreign = await clientA.GetAsync($"/api/v1/{resource}/{foreignId}");
        using var missing = await clientA.GetAsync($"/api/v1/{resource}/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var f = await foreign.Content.ReadFromJsonAsync<JsonElement>();
        var m = await missing.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(m.GetProperty("detail").GetString(), f.GetProperty("detail").GetString());
        using var own = await clientB.GetAsync($"/api/v1/{resource}/{foreignId}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
    }

    [Fact]
    public async Task Stock_creation_ignores_tenant_supplied_in_header_query_and_body()
    {
        await using var env = await EnvironmentAsync();
        var a = await env.SeedUserAsync(Tenant.InitialId, "a@example.com");
        var b = await env.SeedUserAsync(Guid.NewGuid(), "b@example.com");
        using var client = await env.LoginAsync(a);
        client.DefaultRequestHeaders.Add("X-Tenant-Id", b.TenantId.ToString());
        using var response = await client.PostAsJsonAsync($"/api/v1/estoques-liquidos?tenantId={b.TenantId}", new
        {
            tenantId = b.TenantId,
            tenant_id = b.TenantId,
            tipoRecipiente = "pet",
            quantidadeRecipientes = 1,
            volumeLitros = 10m,
            mestrePreparo = "Mestre",
            localPreparo = "Comum",
            observacoes = "Teste",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = json.GetProperty("id").GetGuid();
        Assert.EndsWith($"/api/v1/estoques-liquidos/{id}", response.Headers.Location!.ToString());
        await using var own = env.Context(a.TenantId);
        var stock = await own.EstoquesLiquidos.SingleAsync();
        Assert.Equal(id, stock.Id);
        Assert.Equal(a.TenantId, stock.TenantId);
        Assert.Equal(a.Id, stock.RegistradoPor);
        Assert.Equal(10000, stock.VolumeMl);
        await using var other = env.Context(b.TenantId);
        Assert.Empty(await other.EstoquesLiquidos.ToListAsync());
    }

    [Fact]
    public async Task Session_and_balance_creation_use_authenticated_tenant_for_every_record()
    {
        await using var env = await EnvironmentAsync();
        var a = await env.SeedUserAsync(Tenant.InitialId, "a@example.com");
        var b = await env.SeedUserAsync(Guid.NewGuid(), "b@example.com");
        var stockId = Assert.Single(await SeedResourcesAsync(env, a, 1, "estoques-liquidos"));
        using var client = await env.LoginAsync(a);
        client.DefaultRequestHeaders.Add("X-Tenant-Id", b.TenantId.ToString());
        using var response = await client.PostAsJsonAsync($"/api/v1/sessoes?tenantId={b.TenantId}", SessionBody([stockId], b.TenantId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = json.GetProperty("id").GetGuid();
        Assert.EndsWith($"/api/v1/sessoes/{id}", response.Headers.Location!.ToString());
        await using var own = env.Context(a.TenantId);
        var session = Assert.Single(await own.Sessoes.ToListAsync());
        Assert.Equal(id, session.Id);
        Assert.Equal(a.TenantId, session.TenantId);
        Assert.Equal(a.Id, session.RegistradoPor);
        Assert.Equal(1000, session.SaldoMl);
        var item = Assert.Single(await own.SessaoVegetais.ToListAsync());
        Assert.Equal(a.TenantId, item.TenantId);
        Assert.Equal(id, item.SessaoId);
        Assert.Equal(stockId, item.EstoqueId);
        Assert.Equal(5000, item.VolumeMl);
        var balance = await own.EstoquesLiquidos.SingleAsync(row => row.Id == session.EstoqueSaldoId);
        Assert.Equal(a.TenantId, balance.TenantId);
        Assert.Equal(1000, balance.VolumeMl);
        Assert.Equal(a.Id, balance.RegistradoPor);
        Assert.Equal(5000, (await own.EstoquesLiquidos.SingleAsync(row => row.Id == stockId)).VolumeMl);
        using var details = await client.GetAsync($"/api/v1/sessoes/{id}");
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        var detail = await details.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(stockId, Assert.Single(detail.GetProperty("vegetal").EnumerateArray()).GetProperty("estoqueId").GetGuid());
        await using var other = env.Context(b.TenantId);
        Assert.Empty(await other.Sessoes.ToListAsync());
        Assert.Empty(await other.SessaoVegetais.ToListAsync());
        Assert.Empty(await other.EstoquesLiquidos.ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Foreign_or_mixed_stock_debit_returns_422_and_rolls_back_every_resource(bool mixed)
    {
        await using var env = await EnvironmentAsync();
        var a = await env.SeedUserAsync(Tenant.InitialId, "a@example.com");
        var b = await env.SeedUserAsync(Guid.NewGuid(), "b@example.com");
        var local = Assert.Single(await SeedResourcesAsync(env, a, 1, "estoques-liquidos"));
        var foreign = Assert.Single(await SeedResourcesAsync(env, b, 1, "estoques-liquidos"));
        using var client = await env.LoginAsync(a);
        using var response = await client.PostAsJsonAsync("/api/v1/sessoes", SessionBody(mixed ? [local, foreign] : [foreign], b.TenantId));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal($"Estoque {foreign} não encontrado.", json.GetProperty("detail").GetString());
        Assert.Equal(foreign, json.GetProperty("estoqueId").GetGuid());
        await using var own = env.Context(a.TenantId);
        await using var other = env.Context(b.TenantId);
        Assert.Equal(10000, (await own.EstoquesLiquidos.SingleAsync()).VolumeMl);
        Assert.Equal(10000, (await other.EstoquesLiquidos.SingleAsync()).VolumeMl);
        Assert.Empty(await own.Sessoes.ToListAsync());
        Assert.Empty(await own.SessaoVegetais.ToListAsync());
        Assert.Empty(await other.Sessoes.ToListAsync());
        Assert.Empty(await other.SessaoVegetais.ToListAsync());
    }

    [Fact]
    public async Task Foreign_stock_lock_does_not_block_rejection_in_another_tenant()
    {
        await using var env = await EnvironmentAsync();
        var a = await env.SeedUserAsync(Tenant.InitialId, "a@example.com");
        var b = await env.SeedUserAsync(Guid.NewGuid(), "b@example.com");
        var foreign = Assert.Single(await SeedResourcesAsync(env, b, 1, "estoques-liquidos"));
        await using var db = env.Context(b.TenantId);
        await using var transaction = await db.Database.BeginTransactionAsync();
        _ = await db.EstoquesLiquidos.FromSqlInterpolated($"SELECT * FROM estoques_liquidos WHERE id = {foreign} FOR UPDATE").SingleAsync();
        using var client = await env.LoginAsync(a);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var response = await client.PostAsJsonAsync("/api/v1/sessoes", SessionBody([foreign], b.TenantId), timeout.Token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Cancellation_during_save_rolls_back_session_stock_and_balance()
    {
        await using var env = await EnvironmentAsync();
        var a = await env.SeedUserAsync(Tenant.InitialId, "a@example.com");
        var stockId = Assert.Single(await SeedResourcesAsync(env, a, 1, "estoques-liquidos"));
        using var cancellation = new CancellationTokenSource();
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(postgres.ConnectionString)
                .AddInterceptors(new CancelDuringSave(cancellation)).Options,
            new TenantContext(a.TenantId));
        var service = new SessaoService(db, TimeProvider.System);
        var command = new RegistroSessaoCommand(
            "Comum", new DateOnly(2026, 10, 24), "Cerimônia", "Mestre", "Assistente", "Auxiliar",
            null, null, 10, [new SessaoVegetalDebito(stockId, 5000)], 5000, 1000, a.Id);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.RegistrarAsync(command, cancellation.Token));
        await using var assertion = env.Context(a.TenantId);
        Assert.Equal(10000, (await assertion.EstoquesLiquidos.SingleAsync()).VolumeMl);
        Assert.Empty(await assertion.Sessoes.ToListAsync());
        Assert.Empty(await assertion.SessaoVegetais.ToListAsync());
    }

    private sealed class CancelDuringSave(CancellationTokenSource source) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            source.Cancel();
            return ValueTask.FromResult(result);
        }
    }

    private static object SessionBody(Guid[] stocks, Guid injectedTenant) => new
    {
        tenantId = injectedTenant,
        tenant_id = injectedTenant,
        sessao = "Comum",
        data = "2026-10-24",
        tipoSessao = "Cerimônia",
        dirigente = "Mestre",
        mestreAssistente = "Assistente",
        auxiliar = "Auxiliar",
        explanacao = (string?)null,
        leituraDocumento = (string?)null,
        copos = 10,
        vegetal = stocks.Select(id => new { estoqueId = id, volumeLitros = 5m }).ToArray(),
        quantidadeUsadaLitros = stocks.Length * 5m,
        saldoLitros = 1m,
    };

    private static async Task<Guid[]> SeedResourcesAsync(TenantTestEnvironment env, User user, int count, string resource)
    {
        await using var db = env.Context(user.TenantId);
        var ids = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in ids)
        {
            if (resource == "estoques-liquidos") db.EstoquesLiquidos.Add(new EstoqueLiquido
            {
                Id = id,
                VolumeMl = 10000,
                TipoRecipiente = TipoRecipiente.Pet,
                QuantidadeRecipientes = 1,
                MestrePreparo = "Mestre",
                LocalPreparo = "Comum",
                CriadoEm = DateTimeOffset.UtcNow,
                RegistradoPor = user.Id,
            });
            else db.Sessoes.Add(new Sessao
            {
                Id = id,
                Nome = "Comum",
                Dirigente = "Mestre",
                Data = new DateOnly(2026, 10, 24),
                CriadoEm = DateTimeOffset.UtcNow,
                RegistradoPor = user.Id,
            });
        }
        await db.SaveChangesAsync();
        return ids;
    }

    private async Task<TenantTestEnvironment> EnvironmentAsync()
    {
        var env = new TenantTestEnvironment(postgres.ConnectionString);
        await env.InitializeAsync();
        return env;
    }
}
