using EstoqueVegetal.Data;
using EstoqueVegetal.Features.Estoque;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Features.Sessoes;

public sealed record SessaoVegetalDebito(Guid EstoqueId, int VolumeMl);

public sealed record RegistroSessaoCommand(
    string SessaoNome,
    DateOnly Data,
    string TipoSessao,
    string Dirigente,
    string MestreAssistente,
    string Auxiliar,
    string? Explanacao,
    string? LeituraDocumento,
    int Copos,
    IReadOnlyList<SessaoVegetalDebito> Vegetal,
    int QuantidadeUsadaMl,
    int SaldoMl,
    Guid RegistradoPor);

public sealed record RegistroSessaoResultado(
    Sessao? Sessao,
    IReadOnlyList<SessaoVegetal>? Itens,
    Guid? EstoqueSaldoId,
    string? Erro = null,
    Guid? EstoqueIdRejeitado = null)
{
    public bool Sucesso => Erro is null;

    public static RegistroSessaoResultado Falha(string erro, Guid? estoqueId = null) =>
        new(null, null, null, erro, estoqueId);
}

public sealed class SessaoService(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<RegistroSessaoResultado> RegistrarAsync(
        RegistroSessaoCommand command,
        CancellationToken cancellationToken = default)
    {
        await using var transacao = await dbContext.Database
            .BeginTransactionAsync(cancellationToken);

        var tenantId = dbContext.CurrentTenantId
            ?? throw new InvalidOperationException("A tenant is required to register a session.");
        var ids = command.Vegetal.Select(item => item.EstoqueId).ToArray();
        var estoques = await dbContext.EstoquesLiquidos
            .FromSqlInterpolated(
                $"SELECT * FROM estoques_liquidos WHERE tenant_id = {tenantId} AND id = ANY({ids}) ORDER BY id FOR UPDATE")
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        foreach (var debito in command.Vegetal)
        {
            if (!estoques.TryGetValue(debito.EstoqueId, out _))
            {
                return RegistroSessaoResultado.Falha(
                    $"Estoque {debito.EstoqueId} não encontrado.",
                    debito.EstoqueId);
            }

            if (debito.VolumeMl > estoques[debito.EstoqueId].VolumeMl)
            {
                return RegistroSessaoResultado.Falha(
                    $"Estoque {debito.EstoqueId} não possui volume disponível para o débito.",
                    debito.EstoqueId);
            }
        }

        var agora = timeProvider.GetUtcNow();
        var criadoEm = new DateTimeOffset(
            agora.Ticks - agora.Ticks % TimeSpan.TicksPerMicrosecond,
            agora.Offset);
        var filtradaMl = command.Vegetal.Sum(item => item.VolumeMl);

        var sessao = new Sessao
        {
            Id = Guid.NewGuid(),
            Nome = command.SessaoNome.Trim(),
            Data = command.Data,
            TipoSessao = command.TipoSessao.Trim(),
            Dirigente = command.Dirigente.Trim(),
            MestreAssistente = command.MestreAssistente.Trim(),
            Auxiliar = command.Auxiliar.Trim(),
            Explanacao = string.IsNullOrWhiteSpace(command.Explanacao)
                ? null
                : command.Explanacao.Trim(),
            LeituraDocumento = string.IsNullOrWhiteSpace(command.LeituraDocumento)
                ? null
                : command.LeituraDocumento.Trim(),
            QuantidadeFiltradaMl = filtradaMl,
            SaldoMl = command.SaldoMl,
            QuantidadeConsumidaMl = command.QuantidadeUsadaMl - command.SaldoMl,
            Copos = command.Copos,
            RegistradoPor = command.RegistradoPor,
            CriadoEm = criadoEm,
        };
        dbContext.Sessoes.Add(sessao);

        var itens = new List<SessaoVegetal>();
        foreach (var debito in command.Vegetal)
        {
            estoques[debito.EstoqueId].VolumeMl -= debito.VolumeMl;
            var item = new SessaoVegetal
            {
                Id = Guid.NewGuid(),
                SessaoId = sessao.Id,
                EstoqueId = debito.EstoqueId,
                VolumeMl = debito.VolumeMl,
            };
            dbContext.SessaoVegetais.Add(item);
            itens.Add(item);
        }

        Guid? estoqueSaldoId = null;
        if (command.SaldoMl > 0)
        {
            var estoqueSaldo = new EstoqueLiquido
            {
                Id = Guid.NewGuid(),
                TipoRecipiente = TipoRecipiente.Pet,
                QuantidadeRecipientes = 1,
                VolumeMl = command.SaldoMl,
                MestrePreparo = command.Dirigente.Trim(),
                LocalPreparo = command.SessaoNome.Trim(),
                Observacoes = $"Saldo {command.SessaoNome.Trim()} M {command.Dirigente.Trim()}",
                RegistradoPor = command.RegistradoPor,
                CriadoEm = criadoEm,
            };
            dbContext.EstoquesLiquidos.Add(estoqueSaldo);
            estoqueSaldoId = estoqueSaldo.Id;
            sessao.EstoqueSaldoId = estoqueSaldo.Id;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        return new RegistroSessaoResultado(sessao, itens, estoqueSaldoId);
    }

    public async Task<(Sessao? Sessao, IReadOnlyList<SessaoVegetal>? Itens)> ObterPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var sessao = await dbContext.Sessoes
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (sessao is null)
        {
            return (null, null);
        }

        var itens = await dbContext.SessaoVegetais
            .AsNoTracking()
            .Where(item => item.SessaoId == id)
            .ToListAsync(cancellationToken);

        return (sessao, itens);
    }

    public async Task<PagedResult<Sessao>> ListAsync(
        string? sessao,
        string? tipoSessao,
        string? dirigente,
        string? mestreAssistente,
        DateOnly? data,
        DateOnly? dataInicial,
        DateOnly? dataFinal,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Sessoes.AsNoTracking();
        var nome = NormalizeFilter(sessao);
        var tipo = NormalizeFilter(tipoSessao);
        var mestre = NormalizeFilter(dirigente);
        var assistente = NormalizeFilter(mestreAssistente);

        if (nome is not null)
        {
            var pattern = ContainsPattern(nome);
            query = query.Where(item => EF.Functions.ILike(item.Nome, pattern, "\\"));
        }

        if (tipo is not null)
        {
            var pattern = ContainsPattern(tipo);
            query = query.Where(item => EF.Functions.ILike(item.TipoSessao, pattern, "\\"));
        }

        if (mestre is not null)
        {
            var pattern = ContainsPattern(mestre);
            query = query.Where(item => EF.Functions.ILike(item.Dirigente, pattern, "\\"));
        }

        if (assistente is not null)
        {
            var pattern = ContainsPattern(assistente);
            query = query.Where(item => EF.Functions.ILike(item.MestreAssistente, pattern, "\\"));
        }

        if (data is not null)
        {
            query = query.Where(item => item.Data == data);
        }

        if (dataInicial is not null)
        {
            query = query.Where(item => item.Data >= dataInicial);
        }

        if (dataFinal is not null)
        {
            query = query.Where(item => item.Data <= dataFinal);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (totalCount + pageSize - 1) / pageSize;
        var offset = (long)(page - 1) * pageSize;
        IReadOnlyList<Sessao> items = offset > int.MaxValue
            ? []
            : await query
                .OrderByDescending(item => item.Data)
                .ThenByDescending(item => item.CriadoEm)
                .ThenByDescending(item => item.Id)
                .Skip((int)offset)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

        return new PagedResult<Sessao>(items, page, pageSize, totalCount, totalPages);
    }

    private static string? NormalizeFilter(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string ContainsPattern(string value) =>
        $"%{value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)}%";
}
