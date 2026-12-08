using System.Text.Json;

namespace Tellus.Desktop.Models;

public sealed class CacheEntry
{
    public string Hash { get; set; } = "";
    public long? PublicacaoId { get; set; }
    public long AutorId { get; set; }
    public string? AutorPubkey { get; set; }
    public JsonElement Conteudo { get; set; }
    public string? Assinatura { get; set; }
    public string? CanalOrigem { get; set; }
    public string? Origem { get; set; }
    public string ViuEm { get; set; } = "";
    public string? ExpiraEm { get; set; }

    public string? Titulo =>
        Conteudo.TryGetProperty("titulo", out var t) ? t.GetString() : null;

    public string? Tipo =>
        Conteudo.TryGetProperty("tipo", out var t) ? t.GetString() : null;

    public string? Cidade =>
        Conteudo.TryGetProperty("cidade", out var c) ? c.GetString() : null;
}