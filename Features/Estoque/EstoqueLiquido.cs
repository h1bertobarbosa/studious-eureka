namespace EstoqueVegetal.Features.Estoque;

public enum TipoRecipiente
{
    Pet = 1,
    Vidro = 2,
}

public sealed class EstoqueLiquido
{
    public Guid Id { get; set; }

    public TipoRecipiente TipoRecipiente { get; set; }

    public int QuantidadeRecipientes { get; set; }

    public int VolumeMl { get; set; }

    public string MestrePreparo { get; set; } = string.Empty;

    public string LocalPreparo { get; set; } = string.Empty;

    public string? Observacoes { get; set; }

    public Guid RegistradoPor { get; set; }

    public DateTimeOffset CriadoEm { get; set; }
}
