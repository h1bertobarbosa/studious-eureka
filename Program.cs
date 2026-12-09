using System.Globalization;
using System.Threading.RateLimiting;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Tenancy;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Contas;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using EstoqueVegetal.Features.Usuarios;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

// Atras do nginx do swarm: confia em X-Forwarded-For so de redes privadas (overlay),
// com 1 salto. O nginx acrescenta o IP real ao final, entao valores forjados pelo
// cliente ficam a esquerda e sao ignorados.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
});
builder.Services.AddProblemDetails();

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("ConnectionStrings:Default is required.");
}

builder.Services.AddScoped<TenantContext>();
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<DbInitializer>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddScoped<ContaService>();
builder.Services.AddScoped<EstoqueLiquidoService>();
builder.Services.AddScoped<SessaoService>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services
    .AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

var configuredJwt = builder.Configuration
    .GetSection(JwtOptions.SectionName)
    .Get<JwtOptions>() ?? new JwtOptions();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.Events = new JwtBearerEvents { OnTokenValidated = TenantTokenValidator.ValidateAsync };
        options.TokenValidationParameters = configuredJwt.CreateValidationParameters();
    });
builder.Services.AddAuthorization(options =>
    options.AddPolicy("ManageUsers", policy => policy.RequireAuthenticatedUser().RequireClaim("can_manage_users", "true")));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var retryAfter = context.Lease.TryGetMetadata(
            MetadataName.RetryAfter,
            out var retryAfterValue)
            ? Math.Max(1, (int)Math.Ceiling(retryAfterValue.TotalSeconds))
            : 60;
        context.HttpContext.Response.Headers.RetryAfter =
            retryAfter.ToString(CultureInfo.InvariantCulture);
        context.HttpContext.Response.ContentType = "application/problem+json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too Many Requests",
                Detail = "Muitas tentativas. Tente novamente mais tarde.",
                Instance = context.HttpContext.Request.Path,
            },
            cancellationToken);
    };
    options.AddPolicy("password", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 10,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1),
            }));
    options.AddPolicy(ContaEndpoints.SignupRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 5,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1),
            }));
    options.AddPolicy(AuthEndpoints.LoginRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 5,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1),
            }));
});

var app = builder.Build();

app.UseForwardedHeaders();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    app.MapOpenApi();
}

if (builder.Configuration.GetValue("HttpsRedirection:Enabled", true))
{
    app.UseHttpsRedirection();
}
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapUsuarioEndpoints();
app.MapContaEndpoints();
app.MapEstoqueLiquidoEndpoints();
app.MapSessaoEndpoints();

// `--migrate-only` aplica migrations + bootstrap e encerra (job do deploy).
// Em producao, Database:MigrateOnStartup=false evita migrations concorrentes entre replicas.
var migrateOnly = args.Contains("--migrate-only");
if (migrateOnly || app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    await using var scope = app.Services.CreateAsyncScope();
    _ = scope.ServiceProvider.GetRequiredService<IOptions<JwtOptions>>().Value;
    await scope.ServiceProvider
        .GetRequiredService<DbInitializer>()
        .InitializeAsync();
}

if (migrateOnly)
{
    return;
}

await app.RunAsync();

public partial class Program;
