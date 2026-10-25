using System.Net.Mail;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace EstoqueVegetal.Features.Auth;

public static class AuthEndpoints
{
    public const string LoginRateLimitPolicy = "login";
    private const long MaxLoginRequestBytes = 16 * 1024;

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/auth").WithTags("Authentication");

        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .WithDescription("Returns a signed JWT containing the user ID and tenant_id for an active user and tenant.")
            .Accepts<LoginRequest>("application/json")
            .Produces<TokenResult>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(LoginRateLimitPolicy)
            .AddEndpointFilter(async (context, next) =>
            {
                var request = context.HttpContext.Request;
                if (request.ContentLength > MaxLoginRequestBytes)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status413PayloadTooLarge,
                        title: "Payload Too Large",
                        detail: "The login request body is too large.");
                }

                return await next(context);
            });

        group.MapGet("/me", GetCurrentUser)
            .WithName("GetCurrentUser")
            .WithDescription("Requires a JWT with an active user membership in an active tenant. Returns the existing id and email fields.")
            .Produces<CurrentUserResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        return endpoints;
    }

    private static IResult GetCurrentUser(ClaimsPrincipal principal)
    {
        var subject = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var email = principal.FindFirstValue(JwtRegisteredClaimNames.Email);

        return Guid.TryParse(subject, out var id) && !string.IsNullOrWhiteSpace(email)
            ? Results.Ok(new CurrentUserResponse(id, email))
            : Results.Unauthorized();
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        AuthService authService,
        CancellationToken cancellationToken)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var token = await authService.LoginAsync(
            request.Email,
            request.Password,
            cancellationToken);

        return token is null
            ? Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Unauthorized",
                detail: "Invalid email or password.")
            : Results.Ok(token);
    }

    private static Dictionary<string, string[]> Validate(LoginRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(request.Email) ||
            !MailAddress.TryCreate(request.Email, out _))
        {
            errors[nameof(request.Email)] = ["A valid email is required."];
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            errors[nameof(request.Password)] = ["Password is required."];
        }

        return errors;
    }
}

public sealed record LoginRequest(string Email, string Password);

public sealed record CurrentUserResponse(Guid Id, string Email);
