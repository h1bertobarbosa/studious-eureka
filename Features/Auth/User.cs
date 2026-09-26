namespace EstoqueVegetal.Features.Auth;

public sealed class User
{
    public Guid Id { get; set; }

    public required string Email { get; set; }

    public required string NormalizedEmail { get; set; }

    public required string PasswordHash { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public static string NormalizeEmail(string email) =>
        email.Trim().ToUpperInvariant();
}
