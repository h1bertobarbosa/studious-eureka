using System.Net.Mail;

namespace EstoqueVegetal.Features.Contas;

public static class ContaEndpoints
{
    public const string SignupRateLimitPolicy = "signup";
    private const long MaxSignupRequestBytes = 16 * 1024;
    public const string SignupEnabledSetting = "SIGNUP_ENABLED";

    public static IEndpointRouteBuilder MapContaEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/contas").WithTags("Contas");

        group.MapPost("", Create)
            .WithName("CreateConta")
            .WithDescription("Public self-service signup: creates an active tenant and its administrator user. Gated by SIGNUP_ENABLED.")
            .Accepts<CreateConta>("application/json")
            .Produces<ContaCriada>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(SignupRateLimitPolicy)
            .AddEndpointFilter(async (context, next) =>
            {
                var request = context.HttpContext.Request;
                if (request.ContentLength > MaxSignupRequestBytes)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status413PayloadTooLarge,
                        title: "Payload Too Large",
                        detail: "The signup request body is too large.");
                }

                return await next(context);
            });

        return endpoints;
    }

    private static async Task<IResult> Create(
        CreateConta request,
        ContaService service,
        IConfiguration configuration,
        CancellationToken ct)
    {
        if (!SignupEnabled(configuration))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "O cadastro de contas está desativado.");
        }

        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var result = await service.CreateAsync(request, ct);
        return result.Conta is null
            ? Results.Problem(statusCode: result.Status, detail: result.Detail)
            : Results.Created($"/api/v1/usuarios/{result.Conta.UserId}", result.Conta);
    }

    internal static bool SignupEnabled(IConfiguration configuration)
    {
        var raw = configuration[SignupEnabledSetting];
        return raw is null || (bool.TryParse(raw, out var enabled) && enabled);
    }

    internal static Dictionary<string, string[]> Validate(CreateConta request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(request.OrganizationName) || request.OrganizationName.Trim().Length > 200)
            errors[nameof(request.OrganizationName)] = ["Informe o nome da organização com até 200 caracteres."];

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200)
            errors[nameof(request.Name)] = ["Informe o nome com até 200 caracteres."];

        if (string.IsNullOrWhiteSpace(request.Email) ||
            request.Email.Trim().Length > 320 ||
            !MailAddress.TryCreate(request.Email.Trim(), out var address) ||
            address.Address != request.Email.Trim())
            errors[nameof(request.Email)] = ["Informe um e-mail válido com até 320 caracteres."];

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length is < 12 or > 128)
            errors[nameof(request.Password)] = ["A senha deve ter entre 12 e 128 caracteres."];

        return errors;
    }
}
