using EstoqueVegetal.Features.Tenancy;

namespace EstoqueVegetal.Features.Auth;

public sealed class User : ITenantOwned
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public string? Name { get; set; }

    public required string Email { get; set; }

    public required string NormalizedEmail { get; set; }

    public required string PasswordHash { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsAdmin { get; set; }

    public int Version { get; set; }

    public int AuthVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public static string NormalizeEmail(string email) =>
        email.Trim().ToUpperInvariant();
}
