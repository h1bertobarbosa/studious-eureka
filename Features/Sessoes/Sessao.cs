using EstoqueVegetal.Features.Tenancy;

namespace EstoqueVegetal.Features.Sessoes;

public sealed class Sessao : ITenantOwned
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public string Nome { get; set; } = string.Empty;

    public DateOnly Data { get; set; }

    public string TipoSessao { get; set; } = string.Empty;

    public string Dirigente { get; set; } = string.Empty;

    public string MestreAssistente { get; set; } = string.Empty;

    public string Auxiliar { get; set; } = string.Empty;

    public string? Explanacao { get; set; }

    public string? LeituraDocumento { get; set; }

    public int QuantidadeFiltradaMl { get; set; }

    public int SaldoMl { get; set; }

    public int QuantidadeConsumidaMl { get; set; }

    public int Copos { get; set; }

    public Guid RegistradoPor { get; set; }

    public Guid? EstoqueSaldoId { get; set; }

    public DateTimeOffset CriadoEm { get; set; }
}
