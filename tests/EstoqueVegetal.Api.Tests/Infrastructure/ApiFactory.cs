using Microsoft.AspNetCore.Hosting;
using EstoqueVegetal.Features.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EstoqueVegetal.Api.Tests.Infrastructure;

public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.AddHttpContextAccessor();
            services.AddScoped(provider =>
                provider.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext is null
                    ? new TenantContext(Tenant.InitialId)
                    : new TenantContext());
        });
        builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:Default", connectionString)
            .UseSetting("Jwt:Issuer", "estoque-vegetal-api-tests")
            .UseSetting("Jwt:Audience", "estoque-vegetal-client-tests")
            .UseSetting("Jwt:Key", "integration-test-signing-key-at-least-32-bytes")
            .UseSetting("Jwt:ExpirationMinutes", "60");
    }
}
