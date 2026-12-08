namespace Tellus.Desktop.Models;

public sealed class Avaliacao
{
    public long Id { get; set; }
    public long AcordoId { get; set; }
    public long AvaliadorId { get; set; }
    public long AvaliadoId { get; set; }
    public int Nota { get; set; }
    public string? Comentario { get; set; }
    public string? Tipo { get; set; }          // positiva | neutra | negativa
    public bool Sinalizada { get; set; }
    public string CreatedAt { get; set; } = "";
}