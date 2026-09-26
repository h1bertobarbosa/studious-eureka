using System.Net;
using System.Net.Http.Json;
using EstoqueVegetal.Api.Tests.Infrastructure;
using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Auth;
using EstoqueVegetal.Features.Estoque;
using EstoqueVegetal.Features.Sessoes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstoqueVegetal.Api.Tests.Sessoes;

internal static class SessaoTestHelpers
{
    private const string Senha = "Correct-password-123!";

    public static async Task<ApiFactory> CreateFactoryAsync(string connectionString)
    {
        var factory = new ApiFactory(connectionString);
        _ = factory.CreateClient();

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.MigrateAsync();
        return factory;
    }

    public static async Task<Guid> SeedUserAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "admin@example.com",
            NormalizedEmail = User.NormalizeEmail("admin@example.com"),
            PasswordHash = string.Empty,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, Senha);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user.Id;
    }

    public static async Task<(HttpClient Client, Guid UserId)> AuthenticateAsync(ApiFactory factory)
    {
        var userId = await SeedUserAsync(factory);
        using var loginClient = factory.CreateClient();
        using var login = await loginClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin@example.com", Senha));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResult>();
        Assert.NotNull(token);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);
        return (client, userId);
    }

    public static async Task<EstoqueLiquido> SeedEstoqueAsync(
        ApiFactory factory,
        int volumeMl,
        TipoRecipiente tipoRecipiente = TipoRecipiente.Pet,
        int quantidadeRecipientes = 10)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var estoque = new EstoqueLiquido
        {
            Id = Guid.NewGuid(),
            TipoRecipiente = tipoRecipiente,
            QuantidadeRecipientes = quantidadeRecipientes,
            VolumeMl = volumeMl,
            MestrePreparo = "Maria Silva",
            LocalPreparo = "Galpão 2",
            Observacoes = "vegetal mamo",
            RegistradoPor = Guid.NewGuid(),
            CriadoEm = DateTimeOffset.UtcNow,
        };
        dbContext.EstoquesLiquidos.Add(estoque);
        await dbContext.SaveChangesAsync();
        return estoque;
    }

    public static async Task<EstoqueLiquido> FindEstoqueAsync(ApiFactory factory, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.EstoquesLiquidos
            .AsNoTracking()
            .SingleAsync(item => item.Id == id);
    }

    public static async Task<int> CountSessoesAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Sessoes.CountAsync();
    }

    public static async Task<int> CountEstoquesAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.EstoquesLiquidos.CountAsync();
    }

    public static RegistroSessaoCommand CreateCommand(
        IReadOnlyList<SessaoVegetalDebito> vegetal,
        int quantidadeUsadaMl,
        int saldoMl,
        Guid registradoPor) =>
        new(
            SessaoNome: "Sessão 42",
            Data: new DateOnly(2026, 9, 26),
            TipoSessao: "Cerimônia",
            Dirigente: "João Pereira",
            MestreAssistente: "Maria Silva",
            Auxiliar: "Pedro Souza",
            Explanacao: null,
            LeituraDocumento: null,
            Copos: 30,
            Vegetal: vegetal,
            QuantidadeUsadaMl: quantidadeUsadaMl,
            SaldoMl: saldoMl,
            RegistradoPor: registradoPor);
}
