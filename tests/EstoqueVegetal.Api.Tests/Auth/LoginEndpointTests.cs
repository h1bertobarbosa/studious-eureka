using System.Net;
using System.Net.Http.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Auth;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class LoginEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Valid_credentials_return_the_exact_login_contract()
    {
        await using var factory = await CreateFactoryAsync();
        await SeedUserAsync(factory, "admin@example.com", "Correct-password-123!", true);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin@example.com", "Correct-password-123!"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<TokenResult>();
        Assert.NotNull(payload);
        Assert.Equal("Bearer", payload.TokenType);
        Assert.Equal(3600, payload.ExpiresIn);
        Assert.False(string.IsNullOrWhiteSpace(payload.AccessToken));
    }

    [Theory]
    [InlineData("", "password")]
    [InlineData("not-an-email", "password")]
    [InlineData("admin@example.com", "")]
    public async Task Invalid_input_returns_validation_problem(string email, string password)
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.NotEmpty(problem.Errors);
    }

    [Theory]
    [InlineData("missing@example.com", "Any-password-123!", true)]
    [InlineData("admin@example.com", "Wrong-password-123!", true)]
    [InlineData("admin@example.com", "Correct-password-123!", false)]
    public async Task Invalid_credentials_return_the_same_generic_problem(
        string email,
        string password,
        bool active)
    {
        await using var factory = await CreateFactoryAsync();
        if (email == "admin@example.com")
        {
            await SeedUserAsync(factory, email, "Correct-password-123!", active);
        }

        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, password));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Unauthorized", problem.Title);
        Assert.Equal("Invalid email or password.", problem.Detail);
    }

    [Fact]
    public async Task Unsupported_media_type_returns_415()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();
        using var content = new StringContent("email=admin@example.com&password=invalid");
        content.Headers.ContentType = new("text/plain");

        var response = await client.PostAsync("/api/v1/auth/login", content);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Oversized_body_returns_413()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin@example.com", new string('x', 17 * 1024)));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Sixth_attempt_per_ip_returns_429_with_retry_after()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var allowed = await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new LoginRequest("missing@example.com", "Any-password-123!"));
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var rejected = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("missing@example.com", "Any-password-123!"));

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.TryGetValues("Retry-After", out var values));
        Assert.True(int.Parse(Assert.Single(values)) > 0);
    }

    private async Task<ApiFactory> CreateFactoryAsync()
    {
        var factory = new ApiFactory(postgres.ConnectionString);
        _ = factory.CreateClient();

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.MigrateAsync();
        return factory;
    }

    private static async Task SeedUserAsync(
        ApiFactory factory,
        string email,
        string password,
        bool active)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = User.NormalizeEmail(email),
            PasswordHash = string.Empty,
            IsActive = active,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
    }
}
