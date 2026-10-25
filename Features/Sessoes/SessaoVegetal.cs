using EstoqueVegetal.Features.Tenancy;

namespace EstoqueVegetal.Features.Sessoes;

public sealed class SessaoVegetal : ITenantOwned
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public Guid SessaoId { get; set; }

    public Guid EstoqueId { get; set; }

    public int VolumeMl { get; set; }
}
