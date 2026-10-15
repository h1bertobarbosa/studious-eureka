using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace EstoqueVegetal.Features.Sessoes;

public static class SessaoEndpoints
{
    public const string BaseRoute = "/api/v1/sessoes";
    private const long MaxRequestBytes = 16 * 1024;
    private const int MaxVegetalItens = 50;

    public static IEndpointRouteBuilder MapSessaoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(BaseRoute).WithTags("Sessões");

        group.MapPost("/", CreateAsync)
            .WithName("CreateSessao")
            .Accepts<CreateSessaoRequest>("application/json")
            .Produces<SessaoResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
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
            .WithName("ListSessoes")
            .Produces<PagedSessaoResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        group.MapGet("/{id}", GetByIdAsync)
            .WithName("GetSessao")
            .Produces<SessaoResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        return endpoints;
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest http,
        CreateSessaoRequest request,
        ClaimsPrincipal principal,
        SessaoService service,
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

        var vegetal = request.Vegetal!
            .Select(item => new SessaoVegetalDebito(
                item.EstoqueId!.Value,
                (int)(item.VolumeLitros!.Value * 1000m)))
            .ToList();
        var command = new RegistroSessaoCommand(
            request.Sessao!,
            request.Data!.Value,
            request.TipoSessao!,
            request.Dirigente!,
            request.MestreAssistente!,
            request.Auxiliar!,
            request.Explanacao,
            request.LeituraDocumento,
            request.Copos!.Value,
            vegetal,
            (int)(request.QuantidadeUsadaLitros!.Value * 1000m),
            (int)(request.SaldoLitros!.Value * 1000m),
            registradoPor);

        var resultado = await service.RegistrarAsync(command, cancellationToken);

        return resultado.Sucesso
            ? Results.Created(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{http.Scheme}://{http.Host}{BaseRoute}/{resultado.Sessao!.Id}"),
                ToResponse(resultado.Sessao!, resultado.Itens!, resultado.EstoqueSaldoId))
            : Results.Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "Unprocessable Content",
                detail: resultado.Erro,
                extensions: new Dictionary<string, object?>
                {
                    ["estoqueId"] = resultado.EstoqueIdRejeitado,
                });
    }

    private static async Task<IResult> GetByIdAsync(
        string id,
        SessaoService service,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var sessaoId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["id"] = ["id must be a valid GUID."],
            });
        }

        var (sessao, itens) = await service.ObterPorIdAsync(sessaoId, cancellationToken);

        return sessao is null
            ? Results.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Not Found",
                detail: "Session not found.")
            : Results.Ok(ToResponse(sessao, itens!, sessao.EstoqueSaldoId));
    }

    internal static SessaoResponse ToResponse(
        Sessao sessao,
        IReadOnlyList<SessaoVegetal> itens,
        Guid? estoqueSaldoId) =>
        new(
            sessao.Id,
            sessao.Nome,
            sessao.Data,
            sessao.TipoSessao,
            sessao.Dirigente,
            sessao.MestreAssistente,
            sessao.Auxiliar,
            sessao.Explanacao,
            sessao.LeituraDocumento,
            sessao.QuantidadeFiltradaMl / 1000m,
            sessao.SaldoMl / 1000m,
            sessao.QuantidadeConsumidaMl / 1000m,
            sessao.Copos,
            [.. itens.Select(item => new SessaoVegetalItemResponse(
                item.EstoqueId,
                item.VolumeMl / 1000m))],
            estoqueSaldoId,
            sessao.CriadoEm);

    private static Dictionary<string, string[]> Validate(CreateSessaoRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(request.Sessao) || request.Sessao.Trim().Length > 100)
        {
            errors[nameof(request.Sessao)] = ["sessao is required with at most 100 characters."];
        }

        if (request.Data is null)
        {
            errors[nameof(request.Data)] = ["data is required."];
        }

        if (string.IsNullOrWhiteSpace(request.TipoSessao) || request.TipoSessao.Trim().Length > 100)
        {
            errors[nameof(request.TipoSessao)] = ["tipoSessao is required with at most 100 characters."];
        }

        foreach (var (campo, valor) in new[]
        {
            (nameof(request.Dirigente), request.Dirigente),
            (nameof(request.MestreAssistente), request.MestreAssistente),
            (nameof(request.Auxiliar), request.Auxiliar),
        })
        {
            if (string.IsNullOrWhiteSpace(valor) || valor.Trim().Length > 200)
            {
                errors[campo] = [$"{campo.ToLowerInvariant()} is required with at most 200 characters."];
            }
        }

        foreach (var (campo, valor) in new[]
        {
            (nameof(request.Explanacao), request.Explanacao),
            (nameof(request.LeituraDocumento), request.LeituraDocumento),
        })
        {
            if (valor?.Trim().Length > 1000)
            {
                errors[campo] = [$"{campo.ToLowerInvariant()} must have at most 1000 characters."];
            }
        }

        if (request.Copos is null or < 0 or > 100000)
        {
            errors[nameof(request.Copos)] = ["copos must be between 0 and 100000."];
        }

        var volumeLitrosValido = true;
        if (request.Vegetal is null || request.Vegetal.Count is < 1 or > MaxVegetalItens)
        {
            errors[nameof(request.Vegetal)] =
                [$"vegetal is required with 1 to {MaxVegetalItens} items."];
            volumeLitrosValido = false;
        }
        else
        {
            if (request.Vegetal.Any(item => item.EstoqueId is null || item.EstoqueId == Guid.Empty))
            {
                errors[nameof(request.Vegetal)] = ["Each vegetal item requires estoqueId."];
                volumeLitrosValido = false;
            }

            if (request.Vegetal.Any(item => !VolumeValido(item.VolumeLitros)))
            {
                errors[nameof(request.Vegetal)] =
                    ["Each vegetal item requires volumeLitros greater than 0, at most 100000, with up to 3 decimal places."];
                volumeLitrosValido = false;
            }

            if (request.Vegetal.Select(item => item.EstoqueId).Distinct().Count() != request.Vegetal.Count)
            {
                errors[nameof(request.Vegetal)] =
                    ["vegetal must not repeat the same estoqueId."];
                volumeLitrosValido = false;
            }
        }

        if (!VolumeValido(request.QuantidadeUsadaLitros))
        {
            errors[nameof(request.QuantidadeUsadaLitros)] =
                ["quantidadeUsadaLitros is required, greater than 0, at most 100000, with up to 3 decimal places."];
        }
        else if (volumeLitrosValido &&
            request.QuantidadeUsadaLitros != request.Vegetal!.Sum(item => item.VolumeLitros))
        {
            errors[nameof(request.QuantidadeUsadaLitros)] =
                ["quantidadeUsadaLitros must equal the sum of the vegetal items."];
        }

        var saldoValido = request.SaldoLitros is >= 0 and <= 100000
            && request.SaldoLitros == decimal.Round(request.SaldoLitros.Value, 3);
        if (!saldoValido ||
            (saldoValido && request.QuantidadeUsadaLitros.HasValue &&
            request.SaldoLitros > request.QuantidadeUsadaLitros))
        {
            errors[nameof(request.SaldoLitros)] =
                ["saldoLitros is required, at least 0, at most 100000 and not greater than quantidadeUsadaLitros, with up to 3 decimal places."];
        }

        return errors;
    }

    internal static SessaoResumoResponse ToResumoResponse(Sessao sessao) =>
        new(
            sessao.Id,
            sessao.Nome,
            sessao.Data,
            sessao.TipoSessao,
            sessao.Dirigente,
            sessao.MestreAssistente,
            sessao.QuantidadeFiltradaMl / 1000m,
            sessao.QuantidadeConsumidaMl / 1000m,
            sessao.SaldoMl / 1000m,
            sessao.Copos,
            sessao.CriadoEm);

    private static bool VolumeValido(decimal? volumeLitros) =>
        volumeLitros is > 0m and <= 100000m &&
        volumeLitros == decimal.Round(volumeLitros.Value, 3);

    private static async Task<IResult> ListAsync(
        string? sessao,
        string? tipoSessao,
        string? dirigente,
        string? mestreAssistente,
        string? data,
        string? dataInicial,
        string? dataFinal,
        int? page,
        int? pageSize,
        SessaoService service,
        CancellationToken cancellationToken)
    {
        sessao = NormalizeFilter(sessao);
        tipoSessao = NormalizeFilter(tipoSessao);
        dirigente = NormalizeFilter(dirigente);
        mestreAssistente = NormalizeFilter(mestreAssistente);
        var requestedPage = page ?? 1;
        var requestedPageSize = pageSize ?? 20;
        var errors = ValidateList(
            sessao,
            tipoSessao,
            dirigente,
            mestreAssistente,
            requestedPage,
            requestedPageSize);
        var dataExata = ParseDate(data, "data", errors);
        var inicio = ParseDate(dataInicial, "dataInicial", errors);
        var fim = ParseDate(dataFinal, "dataFinal", errors);

        if (inicio is not null && fim is not null && inicio > fim)
        {
            errors["dataInicial"] = ["dataInicial must not be later than dataFinal."];
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var result = await service.ListAsync(
            sessao,
            tipoSessao,
            dirigente,
            mestreAssistente,
            dataExata,
            inicio,
            fim,
            requestedPage,
            requestedPageSize,
            cancellationToken);

        return Results.Ok(new PagedSessaoResponse(
            result.Items.Select(ToResumoResponse).ToArray(),
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages));
    }

    private static Dictionary<string, string[]> ValidateList(
        string? sessao,
        string? tipoSessao,
        string? dirigente,
        string? mestreAssistente,
        int page,
        int pageSize)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (sessao?.Length > 100)
        {
            errors["sessao"] = ["sessao must have at most 100 characters."];
        }

        if (tipoSessao?.Length > 100)
        {
            errors["tipoSessao"] = ["tipoSessao must have at most 100 characters."];
        }

        if (dirigente?.Length > 200)
        {
            errors["dirigente"] = ["dirigente must have at most 200 characters."];
        }

        if (mestreAssistente?.Length > 200)
        {
            errors["mestreAssistente"] = ["mestreAssistente must have at most 200 characters."];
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

    private static DateOnly? ParseDate(
        string? value,
        string field,
        Dictionary<string, string[]> errors)
    {
        if (value is null)
        {
            return null;
        }

        if (DateOnly.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            return parsed;
        }

        errors[field] = [$"{field} must use the yyyy-MM-dd format."];
        return null;
    }

    private static string? NormalizeFilter(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record SessaoVegetalItemRequest(Guid? EstoqueId, decimal? VolumeLitros);

public sealed record CreateSessaoRequest(
    string? Sessao,
    DateOnly? Data,
    string? TipoSessao,
    string? Dirigente,
    string? MestreAssistente,
    string? Auxiliar,
    string? Explanacao,
    string? LeituraDocumento,
    int? Copos,
    IReadOnlyList<SessaoVegetalItemRequest>? Vegetal,
    decimal? QuantidadeUsadaLitros,
    decimal? SaldoLitros);

public sealed record SessaoVegetalItemResponse(Guid EstoqueId, decimal VolumeLitros);

public sealed record SessaoResumoResponse(
    Guid Id,
    string Sessao,
    DateOnly Data,
    string TipoSessao,
    string Dirigente,
    string MestreAssistente,
    decimal QuantidadeFiltradaLitros,
    decimal QuantidadeConsumidaLitros,
    decimal SaldoLitros,
    int Copos,
    DateTimeOffset CriadoEm);

public sealed record PagedSessaoResponse(
    IReadOnlyList<SessaoResumoResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record SessaoResponse(
    Guid Id,
    string Sessao,
    DateOnly Data,
    string TipoSessao,
    string Dirigente,
    string MestreAssistente,
    string Auxiliar,
    string? Explanacao,
    string? LeituraDocumento,
    decimal QuantidadeFiltradaLitros,
    decimal SaldoLitros,
    decimal QuantidadeConsumidaLitros,
    int Copos,
    IReadOnlyList<SessaoVegetalItemResponse> Vegetal,
    Guid? EstoqueSaldoId,
    DateTimeOffset CriadoEm);
