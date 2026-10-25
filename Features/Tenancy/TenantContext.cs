namespace EstoqueVegetal.Features.Tenancy;

public sealed class TenantContext(Guid? tenantId = null)
{
    public const string ClaimType = "tenant_id";

    public Guid? TenantId { get; private set; } = tenantId;

    public void Initialize(Guid id)
    {
        if (id == Guid.Empty || (TenantId.HasValue && TenantId != id))
        {
            throw new InvalidOperationException("A valid, consistent tenant context is required.");
        }

        TenantId = id;
    }
}

public interface ITenantOwned
{
    Guid TenantId { get; set; }
}
