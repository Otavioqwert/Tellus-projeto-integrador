using System.Text.Json;
using Tellus.Desktop.Models;

namespace Tellus.Desktop.Services;

public sealed class SyncService
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    private readonly DbService _db = new();

    public sealed record PublicarResultado(bool Ok, string? Hash, string? Erro);
    public sealed record BaixarResultado(bool Ok, string? Motivo, string? De, JsonElement? Conteudo);

    // ---------------------------------------------------------
    // PUBLICAR no canal
    // ---------------------------------------------------------
    public async Task<PublicarResultado> PublicarAsync(string canalUrl, long publicacaoId)
    {
        try
        {
            var saida = await _db.ExecutarScriptAsync(
                "sync.js",
                $"publicar \"{canalUrl}\" {publicacaoId}");

            var doc = JsonDocument.Parse(saida);
            var raiz = doc.RootElement;

            if (!raiz.TryGetProperty("ok", out var okEl) || !okEl.GetBoolean())
                return new PublicarResultado(false, null, "Canal rejeitou a publicação.");

            var hash = raiz.TryGetProperty("hash", out var h) ? h.GetString() : null;
            return new PublicarResultado(true, hash, null);
        }
        catch (Exception ex)
        {
            return new PublicarResultado(false, null, ex.Message);
        }
    }

    // ---------------------------------------------------------
    // BAIXAR uma publicação pelo hash
    // ---------------------------------------------------------
    public async Task<BaixarResultado> BaixarAsync(string canalUrl, string hash)
    {
        try
        {
            var saida = await _db.ExecutarScriptAsync(
                "sync.js",
                $"baixar \"{canalUrl}\" {hash}");

            var doc = JsonDocument.Parse(saida);
            var raiz = doc.RootElement;

            var ok = raiz.TryGetProperty("ok", out var okEl) && okEl.GetBoolean();
            if (!ok)
            {
                var motivo = raiz.TryGetProperty("motivo", out var m) ? m.GetString() : null;
                return new BaixarResultado(false, motivo, null, null);
            }

            var de = raiz.TryGetProperty("de", out var d) ? d.GetString() : null;
            JsonElement? conteudo = raiz.TryGetProperty("conteudo", out var c)
                ? c.Clone() : null;

            return new BaixarResultado(true, null, de, conteudo);
        }
        catch (Exception ex)
        {
            return new BaixarResultado(false, ex.Message, null, null);
        }
    }

    // ---------------------------------------------------------
    // REGISTRAR peer conhecido (localmente)
    // ---------------------------------------------------------
    public async Task RegistrarPeerAsync(string peerId, string url, string? pubkey = null)
    {
        var args = $"registrar-peer {peerId} \"{url}\"";
        if (!string.IsNullOrWhiteSpace(pubkey))
            args += $" {pubkey}";

        await _db.ExecutarScriptAsync("sync.js", args);
    }

    // ---------------------------------------------------------
    // BUSCAR publicações no canal (via Node)
    // ---------------------------------------------------------
    public async Task<JsonDocument> BuscarAsync(string canalUrl, string? tipo, string? cidade)
    {
        var args = $"buscar \"{canalUrl}\"";
        if (!string.IsNullOrWhiteSpace(tipo))   args += $" {tipo}";
        else                                    args += " \"\"";
        if (!string.IsNullOrWhiteSpace(cidade)) args += $" {cidade}";

        var saida = await _db.ExecutarScriptAsync("sync.js", args);
        return JsonDocument.Parse(saida);
    }

    // ---------------------------------------------------------
    // SINCRONIZAR EM LOTE — publica todas as pendentes
    // ---------------------------------------------------------
    public async Task<(int Sucesso, int Falhas, List<string> Erros)> SincronizarPendentesAsync(
        string canalUrl, long usuarioId)
    {
        var ok = 0;
        var falhas = 0;
        var erros = new List<string>();

        try
        {
            var saida = await _db.LerTabelaJsonAsync($"--minhas-publicacoes {usuarioId}");

            var pendentes = new List<(long Id, string Titulo)>();
            if (saida.RootElement.TryGetProperty("publicacoes", out var arr))
            {
                foreach (var el in arr.EnumerateArray())
                {
                    var canalOrigem = el.TryGetProperty("canal_origem", out var co)
                        ? co.GetString()
                        : null;

                    // Só as que nunca foram publicadas num canal
                    if (string.IsNullOrEmpty(canalOrigem))
                    {
                        var id = el.GetProperty("id").GetInt64();
                        var titulo = el.TryGetProperty("titulo", out var t)
                            ? t.GetString() ?? $"#{id}"
                            : $"#{id}";
                        pendentes.Add((id, titulo));
                    }
                }
            }

            foreach (var (id, titulo) in pendentes)
            {
                var r = await PublicarAsync(canalUrl, id);
                if (r.Ok)
                {
                    ok++;
                }
                else
                {
                    falhas++;
                    erros.Add($"{titulo}: {r.Erro}");
                }
            }
        }
        catch (Exception ex)
        {
            erros.Add($"Erro geral: {ex.Message}");
            falhas++;
        }

        return (ok, falhas, erros);
    }
}