namespace Tellus.Desktop.Models;

public sealed class CanalPublicacao
{
    public string Hash { get; set; } = "";
    public long AutorId { get; set; }
    public string? AutorPubkey { get; set; }
    public string Tipo { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string? Cidade { get; set; }
    public string? Categoria { get; set; }
    public string CriadaEm { get; set; } = "";
    public string? ExpiraEm { get; set; }

    public string TipoLabel => Tipo == "ordem" ? "🔎 Ordem" : "🛠️ Serviço";
    public string LocalInfo => string.IsNullOrWhiteSpace(Cidade) ? "" : $"📍 {Cidade}";
}