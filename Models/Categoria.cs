namespace Tellus.Desktop.Models;

public sealed class Categoria
{
    public long Id { get; set; }
    public string Nome { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Icone { get; set; }
    public int Ordem { get; set; }
    public bool Ativo { get; set; } = true;
}