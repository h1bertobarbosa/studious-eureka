using System.Net.Http.Json;
using System.Text.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using Microsoft.Extensions.Options;

namespace EstoqueVegetal.Api.Tests.Infrastructure;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class HostCompositionTests(PostgresFixture postgres)
{
    [Fact]
    public async Task OpenApi_contains_login_and_current_user_operations()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        response.EnsureSuccessStatusCode();
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        var paths = document.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/v1/auth/login").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/v1/auth/me").TryGetProperty("get", out _));
    }

    [Fact]
    public void Invalid_jwt_key_prevents_application_startup()
    {
        using var factory = new InvalidJwtApiFactory(postgres.ConnectionString);

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.True(
            ContainsOptionsValidationException(exception),
            $"Expected an options validation failure, received {exception.GetType().Name}.");
    }

    private static bool ContainsOptionsValidationException(Exception exception)
    {
        if (exception is OptionsValidationException)
        {
            return true;
        }

        if (exception is AggregateException aggregate)
        {
            return aggregate.InnerExceptions.Any(ContainsOptionsValidationException);
        }

        return exception.InnerException is not null &&
            ContainsOptionsValidationException(exception.InnerException);
    }
}
