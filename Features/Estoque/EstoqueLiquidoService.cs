using EstoqueVegetal.Data;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Features.Estoque;

public sealed class EstoqueLiquidoService(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<EstoqueLiquido> CreateAsync(
        TipoRecipiente tipoRecipiente,
        int quantidadeRecipientes,
        decimal volumeLitros,
        string mestrePreparo,
        string localPreparo,
        string? observacoes,
        Guid registradoPor,
        CancellationToken cancellationToken = default)
    {
        var criadoEm = timeProvider.GetUtcNow();
        var estoque = new EstoqueLiquido
        {
            Id = Guid.NewGuid(),
            TipoRecipiente = tipoRecipiente,
            QuantidadeRecipientes = quantidadeRecipientes,
            VolumeMl = (int)(volumeLitros * 1000m),
            MestrePreparo = mestrePreparo.Trim(),
            LocalPreparo = localPreparo.Trim(),
            Observacoes = string.IsNullOrWhiteSpace(observacoes) ? null : observacoes.Trim(),
            RegistradoPor = registradoPor,
            CriadoEm = new DateTimeOffset(
                criadoEm.Ticks - criadoEm.Ticks % TimeSpan.TicksPerMicrosecond,
                criadoEm.Offset),
        };

        dbContext.EstoquesLiquidos.Add(estoque);
        await dbContext.SaveChangesAsync(cancellationToken);

        return estoque;
    }

    public Task<EstoqueLiquido?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default) =>
        dbContext.EstoquesLiquidos
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<EstoqueResumo> ResumoAsync(CancellationToken cancellationToken = default)
    {
        var aggregate = await dbContext.EstoquesLiquidos
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(group => new
            {
                TotalMl = group.Sum(item => item.VolumeMl),
                TotalRegistros = group.Count(),
                SaldoMl = group.Sum(item => dbContext.Sessoes.Any(
                    sessao => sessao.EstoqueSaldoId == item.Id)
                    ? item.VolumeMl
                    : 0),
                SaldoRegistros = group.Count(item => dbContext.Sessoes.Any(
                    sessao => sessao.EstoqueSaldoId == item.Id)),
            })
            .SingleOrDefaultAsync(cancellationToken);

        return new EstoqueResumo(
            Litros(aggregate?.TotalMl ?? 0),
            Litros((aggregate?.TotalMl ?? 0) - (aggregate?.SaldoMl ?? 0)),
            Litros(aggregate?.SaldoMl ?? 0),
            aggregate?.TotalRegistros ?? 0,
            (aggregate?.TotalRegistros ?? 0) - (aggregate?.SaldoRegistros ?? 0),
            aggregate?.SaldoRegistros ?? 0);
    }

    private static decimal Litros(int volumeMl) => volumeMl / 1000m;

    public async Task<PagedResult<EstoqueLiquido>> ListAsync(
        string? mestrePreparo,
        string? localPreparo,
        string? observacoes,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.EstoquesLiquidos.AsNoTracking();
        var mestre = NormalizeFilter(mestrePreparo);
        var local = NormalizeFilter(localPreparo);
        var notas = NormalizeFilter(observacoes);

        if (mestre is not null)
        {
            var pattern = ContainsPattern(mestre);
            query = query.Where(item => EF.Functions.ILike(item.MestrePreparo, pattern, "\\"));
        }

        if (local is not null)
        {
            var pattern = ContainsPattern(local);
            query = query.Where(item => EF.Functions.ILike(item.LocalPreparo, pattern, "\\"));
        }

        if (notas is not null)
        {
            var pattern = ContainsPattern(notas);
            query = query.Where(item =>
                item.Observacoes != null &&
                EF.Functions.ILike(item.Observacoes, pattern, "\\"));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (totalCount + pageSize - 1) / pageSize;
        var offset = (long)(page - 1) * pageSize;
        IReadOnlyList<EstoqueLiquido> items = offset > int.MaxValue
            ? []
            : await query
                .OrderByDescending(item => item.CriadoEm)
                .ThenByDescending(item => item.Id)
                .Skip((int)offset)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

        return new PagedResult<EstoqueLiquido>(items, page, pageSize, totalCount, totalPages);
    }

    private static string? NormalizeFilter(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string ContainsPattern(string value) =>
        $"%{value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)}%";
}

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record EstoqueResumo(
    decimal TotalLitros,
    decimal PreparacoesLitros,
    decimal SaldoLitros,
    int TotalRegistros,
    int PreparacoesRegistros,
    int SaldoRegistros);
