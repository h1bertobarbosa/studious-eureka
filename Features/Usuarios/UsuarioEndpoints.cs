using System.IdentityModel.Tokens.Jwt;
using System.Net.Mail;
using System.Security.Claims;
using EstoqueVegetal.Features.Auth;

namespace EstoqueVegetal.Features.Usuarios;

public static class UsuarioEndpoints
{
    public static IEndpointRouteBuilder MapUsuarioEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/usuarios").WithTags("Usuários").RequireAuthorization("ManageUsers");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            if (context.HttpContext.Request.ContentLength > 16 * 1024)
                return Results.Problem(statusCode: 413, detail: "O corpo da requisição excede o limite permitido.");
            return await next(context);
        });
        group.MapGet("", List).WithName("ListUsuarios").Produces<PagedUsuarios>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403);
        group.MapGet("/{id:guid}", Get).WithName("GetUsuario").Produces<UsuarioResponse>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        group.MapPost("", Create).WithName("CreateUsuario").Accepts<CreateUsuario>("application/json")
            .Produces<UsuarioResponse>(201).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);
        group.MapPut("/{id:guid}", Update).WithName("UpdateUsuario").Accepts<UpdateUsuario>("application/json")
            .Produces<UsuarioResponse>().ProducesValidationProblem().ProducesProblem(404).ProducesProblem(409)
            .ProducesProblem(401).ProducesProblem(403).ProducesProblem(412).ProducesProblem(428);
        group.MapPut("/{id:guid}/senha", ResetPassword).WithName("ResetUsuarioPassword")
            .Accepts<ResetUsuarioPassword>("application/json").Produces<UsuarioResponse>()
            .ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404)
            .ProducesProblem(412).ProducesProblem(428).ProducesProblem(429)
            .RequireRateLimiting("password");
        endpoints.MapPut("/api/v1/auth/senha", ChangeOwnPassword).WithTags("Authentication")
            .WithName("ChangeOwnPassword").RequireAuthorization().RequireRateLimiting("password")
            .Accepts<ChangeOwnPasswordRequest>("application/json").Produces<PasswordChanged>()
            .ProducesValidationProblem().ProducesProblem(400).ProducesProblem(401).ProducesProblem(412).ProducesProblem(429);
        return endpoints;
    }

    private static async Task<IResult> ResetPassword(Guid id, ResetUsuarioPassword request, HttpContext http, UsuarioService service, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePassword(request.Password, errors);
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var user = await service.GetAsync(id, ct);
        if (user is null) return Results.Problem(statusCode: 404, detail: "Usuário não encontrado.");
        if (CheckVersion(http, user) is { } failure) return failure;
        return Respond(http, await service.ChangePasswordAsync(user, null, request.Password!, false, ct));
    }

    private static async Task<IResult> ChangeOwnPassword(ChangeOwnPasswordRequest request, HttpContext http, UsuarioService service, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var errors = new Dictionary<string, string[]>();
        ValidatePassword(request.Password, errors);
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var id = Guid.Parse(http.User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        var user = await service.GetAsync(id, ct);
        if (user is null) return Results.Unauthorized();
        var result = await service.ChangePasswordAsync(user, request.CurrentPassword, request.Password!, true, ct);
        return result.User is null ? Respond(http, result) : Results.Ok(new PasswordChanged("Senha alterada. Entre novamente."));
    }

    private static async Task<IResult> List(string? email, bool? isActive, int? page, int? pageSize, UsuarioService service, CancellationToken ct)
    {
        var p = page ?? 1;
        var size = pageSize ?? 20;
        if (p < 1 || size is < 1 or > 100 || (long)(p - 1) * size > int.MaxValue || email?.Length > 320)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["query"] = ["Use página >= 1, tamanho entre 1 e 100 e e-mail de até 320 caracteres."] });
        return Results.Ok(await service.ListAsync(email, isActive, p, size, ct));
    }

    private static async Task<IResult> Get(Guid id, HttpContext http, UsuarioService service, CancellationToken ct)
    {
        var user = await service.GetAsync(id, ct);
        return user is null ? Results.Problem(statusCode: 404, detail: "Usuário não encontrado.") : Respond(http, new(200, user));
    }

    private static async Task<IResult> Create(CreateUsuario request, HttpContext http, UsuarioService service, CancellationToken ct)
    {
        var errors = ValidateEmail(request.Email);
        ValidateName(request.Name, errors);
        ValidatePassword(request.Password, errors);
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var result = await service.CreateAsync(request, ct);
        if (result.User is null) return Respond(http, result);
        http.Response.Headers.ETag = Tag(result.User);
        return Results.Created($"/api/v1/usuarios/{result.User.Id}", UsuarioResponse.From(result.User));
    }

    private static async Task<IResult> Update(Guid id, UpdateUsuario request, HttpContext http, UsuarioService service, CancellationToken ct)
    {
        var errors = ValidateEmail(request.Email);
        ValidateName(request.Name, errors);
        if (request.IsAdmin is null || request.IsActive is null) errors["profile"] = ["Informe perfil e estado do usuário."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var user = await service.GetAsync(id, ct);
        if (user is null) return Results.Problem(statusCode: 404, detail: "Usuário não encontrado.");
        if (CheckVersion(http, user) is { } failure) return failure;
        return Respond(http, await service.UpdateAsync(user, request, Guid.Parse(http.User.FindFirstValue(JwtRegisteredClaimNames.Sub)!), ct));
    }

    internal static IResult? CheckVersion(HttpContext http, User user)
    {
        if (!http.Request.Headers.ContainsKey("If-Match")) return Results.Problem(statusCode: 428, detail: "Atualize o usuário antes de salvar.");
        return http.Request.Headers.IfMatch.ToString() != Tag(user)
            ? Results.Problem(statusCode: 412, detail: "O usuário foi alterado. Atualize a listagem e tente novamente.") : null;
    }

    internal static string Tag(User user) => $"\"{user.Version}\"";

    internal static IResult Respond(HttpContext http, UsuarioOperation result)
    {
        if (result.User is null) return Results.Problem(statusCode: result.Status, detail: result.Detail);
        http.Response.Headers.ETag = Tag(result.User);
        return Results.Ok(UsuarioResponse.From(result.User));
    }

    internal static Dictionary<string, string[]> ValidateEmail(string? email)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(email) || email.Trim().Length > 320 || !MailAddress.TryCreate(email.Trim(), out var address) || address.Address != email.Trim())
            errors["email"] = ["Informe um e-mail válido com até 320 caracteres."];
        return errors;
    }

    private static void ValidateName(string? name, Dictionary<string, string[]> errors)
    {
        if (name is not null && (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200))
            errors["name"] = ["Informe o nome com até 200 caracteres."];
    }

    internal static void ValidatePassword(string? password, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length is < 12 or > 128)
            errors["password"] = ["A senha deve ter entre 12 e 128 caracteres."];
    }
}

public sealed record ResetUsuarioPassword(string? Password);
public sealed record ChangeOwnPasswordRequest(string? CurrentPassword, string? Password);
public sealed record PasswordChanged(string Message);
