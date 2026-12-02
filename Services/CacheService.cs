using System.IO;
using System.Text.Json;
using Tellus.Desktop.Models;

namespace Tellus.Desktop.Services;

public sealed class CacheService
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    private readonly DbService _db = new();

    public sealed record GravarResultado(bool Ok, string? Hash, string? ExpiraEm, string? Erro);

    public async Task<GravarResultado> GravarAsync(
        long? publicacaoId,
        long autorId,
        string? autorPubkey,
        object conteudo,
        string? assinatura = null,
        string? canalOrigem = null,
        string origem = "direto",
        int ttlHoras = 168)
    {
        try
        {
            var entrada = new
            {
                publicacao_id = publicacaoId,
                autor_id = autorId,
                autor_pubkey = autorPubkey,
                conteudo,
                assinatura,
                canal_origem = canalOrigem,
                origem,
                ttl_horas = ttlHoras
            };

            var json = JsonSerializer.Serialize(entrada, _json);
            var payloadPath = Path.Combine(AppContext.BaseDirectory, "Data", "cache-payload.json");
            await File.WriteAllTextAsync(payloadPath, json);

            var saida = await _db.ExecutarScriptAsync("cache.js", "gravar");
            var doc = JsonDocument.Parse(saida);
            var raiz = doc.RootElement;

            return new GravarResultado(
                Ok: raiz.TryGetProperty("ok", out var okEl) && okEl.GetBoolean(),
                Hash: raiz.TryGetProperty("hash", out var h) ? h.GetString() : null,
                ExpiraEm: raiz.TryGetProperty("expira_em", out var e) ? e.GetString() : null,
                Erro: null);
        }
        catch (Exception ex)
        {
            return new GravarResultado(false, null, null, ex.Message);
        }
    }

    public async Task<List<CacheEntry>> ListarAsync(string? tipo = null, string? cidade = null)
    {
        var args = "listar";
        if (!string.IsNullOrWhiteSpace(tipo))   args += $" {tipo}";
        else                                    args += " \"\"";
        if (!string.IsNullOrWhiteSpace(cidade)) args += $" {cidade}";

        var saida = await _db.ExecutarScriptAsync("cache.js", args);
        var doc = JsonDocument.Parse(saida);

        var lista = new List<CacheEntry>();
        if (doc.RootElement.TryGetProperty("publicacoes", out var arr))
        {
            foreach (var el in arr.EnumerateArray())
            {
                var e = JsonSerializer.Deserialize<CacheEntry>(el.GetRawText(), _json);
                if (e is not null) lista.Add(e);
            }
        }
        return lista;
    }

    public async Task<List<string>> HashesAsync()
    {
        var saida = await _db.ExecutarScriptAsync("cache.js", "hashes");
        var doc = JsonDocument.Parse(saida);

        var lista = new List<string>();
        if (doc.RootElement.TryGetProperty("hashes", out var arr))
        {
            foreach (var el in arr.EnumerateArray())
                lista.Add(el.GetString() ?? "");
        }
        return lista;
    }

    public async Task<int> ExpirarAsync()
    {
        var saida = await _db.ExecutarScriptAsync("cache.js", "expirar");
        var doc = JsonDocument.Parse(saida);
        return doc.RootElement.TryGetProperty("removidos", out var r) ? r.GetInt32() : 0;
    }
}