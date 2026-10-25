using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Api.Tests.Tenancy;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class TenantPersistenceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Fresh_schema_has_initial_tenant_and_mandatory_tenant_columns()
    {
        await using var db = await CleanAsync();
        var tenant = Assert.Single(await db.Tenants.ToListAsync());
        Assert.Equal(Tenant.InitialId, tenant.Id);
        Assert.True(tenant.IsActive);
        foreach (var type in new[] { typeof(EstoqueLiquido), typeof(Sessao), typeof(SessaoVegetal) })
        {
            Assert.False(db.Model.FindEntityType(type)!.FindProperty("TenantId")!.IsNullable);
        }
    }

    [Fact]
    public async Task Context_without_tenant_returns_no_resources_and_rejects_writes()
    {
        await using var setup = await CleanAsync();
        setup.EstoquesLiquidos.Add(Stock());
        setup.Sessoes.Add(new Sessao { Id = Guid.NewGuid() });
        await setup.SaveChangesAsync();
        await using var db = Context(null);
        Assert.Empty(await db.EstoquesLiquidos.ToListAsync());
        Assert.Empty(await db.Sessoes.ToListAsync());
        Assert.Empty(await db.SessaoVegetais.ToListAsync());
        db.EstoquesLiquidos.Add(Stock());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Added_resources_receive_current_tenant_and_queries_are_partitioned()
    {
        await using var db = await CleanAsync();
        var a = Stock();
        db.EstoquesLiquidos.Add(a);
        await db.SaveChangesAsync();
        var other = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = other, Name = "Other" });
        await db.SaveChangesAsync();
        await using var b = Context(other);
        var foreign = Stock();
        b.EstoquesLiquidos.Add(foreign);
        await b.SaveChangesAsync();
        Assert.Equal(Tenant.InitialId, a.TenantId);
        Assert.Equal(other, foreign.TenantId);
        Assert.Equal(a.Id, Assert.Single(await db.EstoquesLiquidos.AsNoTracking().ToListAsync()).Id);
        Assert.Equal(foreign.Id, Assert.Single(await b.EstoquesLiquidos.AsNoTracking().ToListAsync()).Id);
    }

    [Theory]
    [InlineData("add", false)]
    [InlineData("update", false)]
    [InlineData("delete", false)]
    [InlineData("add", true)]
    [InlineData("update", true)]
    [InlineData("delete", true)]
    public async Task Cross_tenant_writes_are_rejected(string operation, bool synchronous)
    {
        await using var db = await CleanAsync();
        var other = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = other, Name = "Other" });
        await db.SaveChangesAsync();
        var stock = Stock();
        await using (var b = Context(other))
        {
            b.EstoquesLiquidos.Add(stock);
            await b.SaveChangesAsync();
        }
        db.Entry(stock).State = operation switch
        {
            "add" => EntityState.Added,
            "update" => EntityState.Modified,
            _ => EntityState.Deleted,
        };
        if (synchronous)
        {
            Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }
        await using var assertion = Context(other);
        Assert.Equal(10000, (await assertion.EstoquesLiquidos.SingleAsync()).VolumeMl);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Detached_foreign_id_with_forged_local_tenant_cannot_update_or_delete(bool delete)
    {
        await using var db = await CleanAsync();
        var original = Stock();
        db.EstoquesLiquidos.Add(original);
        await db.SaveChangesAsync();
        var other = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = other, Name = "Other" });
        await db.SaveChangesAsync();
        await using var b = Context(other);
        var forged = Stock();
        forged.Id = original.Id;
        forged.TenantId = other;
        b.Entry(forged).State = delete ? EntityState.Deleted : EntityState.Modified;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
        Assert.Equal(10000, (await db.EstoquesLiquidos.AsNoTracking().SingleAsync()).VolumeMl);
    }

    [Theory]
    [InlineData("item-stock")]
    [InlineData("item-session")]
    [InlineData("balance")]
    public async Task Composite_foreign_keys_reject_cross_tenant_links(string relation)
    {
        await using var db = await CleanAsync();
        var stock = Stock();
        var session = new Sessao { Id = Guid.NewGuid() };
        db.AddRange(stock, session);
        await db.SaveChangesAsync();
        var other = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = other, Name = "Other" });
        await db.SaveChangesAsync();
        await using var b = Context(other);
        var localStock = Stock();
        var localSession = new Sessao { Id = Guid.NewGuid() };
        b.AddRange(localStock, localSession);
        await b.SaveChangesAsync();
        if (relation == "balance")
        {
            localSession.EstoqueSaldoId = stock.Id;
        }
        else
        {
            b.SessaoVegetais.Add(new SessaoVegetal
            {
                Id = Guid.NewGuid(),
                SessaoId = relation == "item-session" ? session.Id : localSession.Id,
                EstoqueId = relation == "item-stock" ? stock.Id : localStock.Id,
                VolumeMl = 1000,
            });
        }
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => b.SaveChangesAsync());
        Assert.Equal("23503", Assert.IsType<Npgsql.PostgresException>(error.InnerException).SqlState);
    }

    private AppDbContext Context(Guid? tenantId) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(postgres.ConnectionString).Options,
        new TenantContext(tenantId));

    private async Task<AppDbContext> CleanAsync()
    {
        var db = Context(Tenant.InitialId);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
        return db;
    }

    private static EstoqueLiquido Stock() => new()
    {
        Id = Guid.NewGuid(),
        VolumeMl = 10000,
        TipoRecipiente = TipoRecipiente.Pet,
        QuantidadeRecipientes = 1,
        MestrePreparo = "Mestre",
        LocalPreparo = "Local",
        CriadoEm = DateTimeOffset.UtcNow,
    };
}
