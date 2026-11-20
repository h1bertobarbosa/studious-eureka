using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace EstoqueVegetal.Features.Estoque;

public static class EstoqueLiquidoEndpoints
{
    public const string BaseRoute = "/api/v1/estoques-liquidos";
    private const long MaxRequestBytes = 16 * 1024;

    public static IEndpointRouteBuilder MapEstoqueLiquidoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(BaseRoute).WithTags("Estoque líquido");

        group.MapPost("/", CreateAsync)
            .WithName("CreateEstoqueLiquido")
            .Accepts<CreateEstoqueLiquidoRequest>("application/json")
            .Produces<EstoqueLiquidoResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .RequireAuthorization()
            .AddEndpointFilter(async (context, next) =>
            {
                var request = context.HttpContext.Request;
                if (request.ContentLength > MaxRequestBytes)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status413PayloadTooLarge,
                        title: "Payload Too Large",
                        detail: "The request body is too large.");
                }

                return await next(context);
            });

        group.MapGet("/", ListAsync)
            .WithName("ListEstoquesLiquidos")
            .Produces<PagedEstoqueLiquidoResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        group.MapGet("/resumo", GetResumoAsync)
            .WithName("GetEstoqueResumo")
            .WithDescription("Returns the tenant's current stock aggregate in liters, split between preparations and session balances.")
            .Produces<EstoqueResumo>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        group.MapGet("/{id}", GetByIdAsync)
            .WithName("GetEstoqueLiquido")
            .Produces<EstoqueLiquidoResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        return endpoints;
    }

    private static async Task<IResult> GetResumoAsync(
        EstoqueLiquidoService service,
        CancellationToken cancellationToken) =>
        Results.Ok(await service.ResumoAsync(cancellationToken));

    private static async Task<IResult> CreateAsync(
        HttpRequest http,
        CreateEstoqueLiquidoRequest request,
        ClaimsPrincipal principal,
        EstoqueLiquidoService service,
        CancellationToken cancellationToken)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (!Guid.TryParse(
                principal.FindFirstValue(JwtRegisteredClaimNames.Sub),
                out var registradoPor))
        {
            return Results.Unauthorized();
        }

        var tipoRecipiente = request.TipoRecipiente!.Trim().ToLowerInvariant() switch
        {
            "pet" => TipoRecipiente.Pet,
            _ => TipoRecipiente.Vidro,
        };

        var estoque = await service.CreateAsync(
            tipoRecipiente,
            request.QuantidadeRecipientes!.Value,
            request.VolumeLitros!.Value,
            request.MestrePreparo!,
            request.LocalPreparo!,
            request.Observacoes,
            registradoPor,
            cancellationToken);

        return Results.Created(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{http.Scheme}://{http.Host}{BaseRoute}/{estoque.Id}"),
            ToResponse(estoque));
    }

    private static async Task<IResult> ListAsync(
        string? mestrePreparo,
        string? localPreparo,
        string? observacoes,
        int? page,
        int? pageSize,
        EstoqueLiquidoService service,
        CancellationToken cancellationToken)
    {
        mestrePreparo = NormalizeFilter(mestrePreparo);
        localPreparo = NormalizeFilter(localPreparo);
        observacoes = NormalizeFilter(observacoes);
        var requestedPage = page ?? 1;
        var requestedPageSize = pageSize ?? 20;
        var errors = ValidateList(
            mestrePreparo,
            localPreparo,
            observacoes,
            requestedPage,
            requestedPageSize);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var result = await service.ListAsync(
            mestrePreparo,
            localPreparo,
            observacoes,
            requestedPage,
            requestedPageSize,
            cancellationToken);

        return Results.Ok(new PagedEstoqueLiquidoResponse(
            result.Items.Select(ToResponse).ToArray(),
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages));
    }

    private static async Task<IResult> GetByIdAsync(
        string id,
        EstoqueLiquidoService service,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var estoqueId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["id"] = ["id must be a valid GUID."],
            });
        }

        var estoque = await service.GetByIdAsync(estoqueId, cancellationToken);

        return estoque is null
            ? Results.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Not Found",
                detail: "Liquid stock entry not found.")
            : Results.Ok(ToResponse(estoque));
    }

    internal static EstoqueLiquidoResponse ToResponse(EstoqueLiquido estoque) =>
        new(
            estoque.Id,
            estoque.TipoRecipiente.ToString().ToLowerInvariant(),
            estoque.QuantidadeRecipientes,
            estoque.VolumeMl / 1000m,
            estoque.MestrePreparo,
            estoque.LocalPreparo,
            estoque.Observacoes,
            estoque.CriadoEm);

    private static Dictionary<string, string[]> Validate(CreateEstoqueLiquidoRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        var tipoRecipiente = request.TipoRecipiente?.Trim().ToLowerInvariant();
        if (tipoRecipiente is not ("pet" or "vidro"))
        {
            errors[nameof(request.TipoRecipiente)] =
                ["tipoRecipiente must be 'pet' or 'vidro'."];
        }

        if (request.QuantidadeRecipientes is null or < 1 or > 10000)
        {
            errors[nameof(request.QuantidadeRecipientes)] =
                ["quantidadeRecipientes must be between 1 and 10000."];
        }

        var volumeLitros = request.VolumeLitros;
        if (volumeLitros is null ||
            volumeLitros <= 0m ||
            volumeLitros > 100000m ||
            volumeLitros != decimal.Round(volumeLitros.Value, 3))
        {
            errors[nameof(request.VolumeLitros)] =
                ["volumeLitros is required, greater than 0, at most 100000, with up to 3 decimal places."];
        }

        if (string.IsNullOrWhiteSpace(request.MestrePreparo) ||
            request.MestrePreparo.Trim().Length > 200)
        {
            errors[nameof(request.MestrePreparo)] =
                ["mestrePreparo is required with at most 200 characters."];
        }

        if (string.IsNullOrWhiteSpace(request.LocalPreparo) ||
            request.LocalPreparo.Trim().Length > 200)
        {
            errors[nameof(request.LocalPreparo)] =
                ["localPreparo is required with at most 200 characters."];
        }

        if (request.Observacoes?.Trim().Length > 1000)
        {
            errors[nameof(request.Observacoes)] =
                ["observacoes must have at most 1000 characters."];
        }

        return errors;
    }

    private static Dictionary<string, string[]> ValidateList(
        string? mestrePreparo,
        string? localPreparo,
        string? observacoes,
        int page,
        int pageSize)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (mestrePreparo?.Length > 200)
        {
            errors["mestrePreparo"] = ["mestrePreparo must have at most 200 characters."];
        }

        if (localPreparo?.Length > 200)
        {
            errors["localPreparo"] = ["localPreparo must have at most 200 characters."];
        }

        if (observacoes?.Length > 1000)
        {
            errors["observacoes"] = ["observacoes must have at most 1000 characters."];
        }

        if (page < 1)
        {
            errors["page"] = ["page must be greater than or equal to 1."];
        }

        if (pageSize is < 1 or > 100)
        {
            errors["pageSize"] = ["pageSize must be between 1 and 100."];
        }

        return errors;
    }

    private static string? NormalizeFilter(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record CreateEstoqueLiquidoRequest(
    string? TipoRecipiente,
    int? QuantidadeRecipientes,
    decimal? VolumeLitros,
    string? MestrePreparo,
    string? LocalPreparo,
    string? Observacoes);

public sealed record EstoqueLiquidoResponse(
    Guid Id,
    string TipoRecipiente,
    int QuantidadeRecipientes,
    decimal VolumeLitros,
    string MestrePreparo,
    string LocalPreparo,
    string? Observacoes,
    DateTimeOffset CriadoEm);

public sealed record PagedEstoqueLiquidoResponse(
    IReadOnlyList<EstoqueLiquidoResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
