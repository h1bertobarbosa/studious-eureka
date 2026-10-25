namespace EstoqueVegetal.Features.Tenancy;

public sealed class Tenant
{
    public static readonly Guid InitialId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    public Guid Id { get; set; }

    public required string Name { get; set; }

    public bool IsActive { get; set; } = true;
}
