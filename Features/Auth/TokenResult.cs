namespace EstoqueVegetal.Features.Auth;

public sealed record TokenResult(
    string AccessToken,
    string TokenType,
    int ExpiresIn);
