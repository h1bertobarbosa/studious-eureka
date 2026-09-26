using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EstoqueVegetal.Api.Tests.Infrastructure;

public sealed class InvalidJwtApiFactory(string connectionString)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:Default", connectionString)
            .UseSetting("Jwt:Issuer", "estoque-vegetal-api-tests")
            .UseSetting("Jwt:Audience", "estoque-vegetal-client-tests")
            .UseSetting("Jwt:Key", "too-short")
            .UseSetting("Jwt:ExpirationMinutes", "60");
    }
}
