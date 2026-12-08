namespace Tellus.Desktop.Models;

public sealed class HistoricoStatus
{
    public long Id { get; set; }
    public string Entidade { get; set; } = "";   // publicacao | acordo | usuario
    public long EntidadeId { get; set; }
    public string? StatusAnterior { get; set; }
    public string StatusNovo { get; set; } = "";
    public long? AutorId { get; set; }
    public string? Observacao { get; set; }
    public string CreatedAt { get; set; } = "";
}