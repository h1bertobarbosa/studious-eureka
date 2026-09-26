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
}
