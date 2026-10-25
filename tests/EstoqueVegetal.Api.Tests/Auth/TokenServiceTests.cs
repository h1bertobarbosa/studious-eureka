using EstoqueVegetal.Features.Tenancy;
using System.IdentityModel.Tokens.Jwt;
using EstoqueVegetal.Features.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace EstoqueVegetal.Api.Tests.Auth;

[Trait("Category", "Unit")]
public sealed class TokenServiceTests
{
    private static readonly DateTimeOffset IssuedAt = DateTimeOffset.FromUnixTimeSeconds(
        DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    [Fact]
    public async Task Create_emits_the_specified_signed_token()
    {
        var options = CreateOptions();
        var user = new User
        {
            Id = Guid.Parse("b934f649-95c8-4f47-a125-2a5df44ef75d"),
            TenantId = Tenant.InitialId,
            Email = "admin@example.com",
            NormalizedEmail = "ADMIN@EXAMPLE.COM",
            PasswordHash = "not-used",
            CreatedAt = IssuedAt,
        };
        var service = new TokenService(Options.Create(options), new FixedTimeProvider(IssuedAt));

        var result = service.Create(user);

        Assert.Equal("Bearer", result.TokenType);
        Assert.Equal(3600, result.ExpiresIn);

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var validation = await handler.ValidateTokenAsync(
            result.AccessToken,
            options.CreateValidationParameters());

        Assert.True(validation.IsValid, validation.Exception?.Message);
        Assert.Equal(user.Id.ToString(), validation.Claims[JwtRegisteredClaimNames.Sub]);
        Assert.Equal(user.Email, validation.Claims[JwtRegisteredClaimNames.Email]);
        Assert.False(string.IsNullOrWhiteSpace((string)validation.Claims[JwtRegisteredClaimNames.Jti]));
        Assert.Equal(IssuedAt.ToUnixTimeSeconds(), validation.Claims[JwtRegisteredClaimNames.Iat]);

        var token = handler.ReadJwtToken(result.AccessToken);
        Assert.Equal(options.Issuer, token.Issuer);
        Assert.Equal(options.Audience, Assert.Single(token.Audiences));
        Assert.Equal(IssuedAt.UtcDateTime, token.ValidFrom);
        Assert.Equal(IssuedAt.AddHours(1).UtcDateTime, token.ValidTo);
        Assert.Equal(SecurityAlgorithms.HmacSha256, token.SignatureAlgorithm);
    }

    [Fact]
    public async Task Validation_rejects_a_token_with_a_different_signature()
    {
        var options = CreateOptions();
        var service = new TokenService(
            Options.Create(options),
            new FixedTimeProvider(IssuedAt));
        var result = service.Create(CreateUser());
        var otherOptions = new JwtOptions
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Key = "different-signing-key-at-least-32-bytes-long",
            ExpirationMinutes = 60,
        };

        var validation = await new JwtSecurityTokenHandler().ValidateTokenAsync(
            result.AccessToken,
            otherOptions.CreateValidationParameters());

        Assert.False(validation.IsValid);
        Assert.IsAssignableFrom<SecurityTokenInvalidSignatureException>(validation.Exception);
    }

    [Theory]
    [InlineData("", "audience", "a-secure-signing-key-at-least-32-bytes", 60)]
    [InlineData("issuer", "", "a-secure-signing-key-at-least-32-bytes", 60)]
    [InlineData("issuer", "audience", "too-short", 60)]
    [InlineData("issuer", "audience", "a-secure-signing-key-at-least-32-bytes", 15)]
    public void Validator_rejects_invalid_configuration(
        string issuer,
        string audience,
        string key,
        int expirationMinutes)
    {
        var result = new JwtOptionsValidator().Validate(
            null,
            new JwtOptions
            {
                Issuer = issuer,
                Audience = audience,
                Key = key,
                ExpirationMinutes = expirationMinutes,
            });

        Assert.True(result.Failed);
        Assert.NotEmpty(result.Failures);
    }

    [Fact]
    public void Validation_parameters_require_all_security_checks()
    {
        var parameters = CreateOptions().CreateValidationParameters();

        Assert.True(parameters.ValidateIssuer);
        Assert.True(parameters.ValidateAudience);
        Assert.True(parameters.ValidateIssuerSigningKey);
        Assert.True(parameters.ValidateLifetime);
        Assert.True(parameters.RequireExpirationTime);
        Assert.True(parameters.RequireSignedTokens);
        Assert.Equal(TimeSpan.Zero, parameters.ClockSkew);
    }

    private static JwtOptions CreateOptions() => new()
    {
        Issuer = "estoque-vegetal-api",
        Audience = "estoque-vegetal-client",
        Key = "a-secure-signing-key-at-least-32-bytes",
        ExpirationMinutes = 60,
    };

    private static User CreateUser() => new()
    {
        Id = Guid.NewGuid(),
        TenantId = Tenant.InitialId,
        Email = "admin@example.com",
        NormalizedEmail = "ADMIN@EXAMPLE.COM",
        PasswordHash = "not-used",
        CreatedAt = IssuedAt,
    };

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
