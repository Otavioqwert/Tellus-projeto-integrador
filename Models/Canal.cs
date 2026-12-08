namespace Tellus.Desktop.Models;

public sealed class Canal
{
    public string Id { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Url { get; set; } = "";
    public string Tipo { get; set; } = "publico";   // "publico" | "privado"
    public string Descricao { get; set; } = "";
    public bool Ativo { get; set; } = true;
    public string? UltimaSync { get; set; }

    // Runtime (não persistido em canais.json)
    public bool Online { get; set; }
    public int TotalPublicacoes { get; set; }
    public int TotalPeers { get; set; }

    public string TipoLabel   => Tipo == "privado" ? "🔒 Privado" : "🌎 Público";
    public string StatusLabel => Online ? "🟢 Online" : "⚫ Offline";
}