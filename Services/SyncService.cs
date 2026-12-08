using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Tellus.Desktop.Services;

public sealed class SyncService
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private readonly DbService _db = new();
    private readonly CacheService _cache = new();

    public sealed record PublicarResultado(bool Ok, string? Hash, string? Erro);
    public sealed record BaixarResultado(bool Ok, string? Motivo, string? De, JsonElement? Conteudo);

    public async Task<PublicarResultado> PublicarItemAsync(string canalUrl, PublicacaoSyncItem item)
    {
        try
        {
            var payload = new
            {
                hash = item.HashSync,
                autor_id = item.CriadorId,
                autor_pubkey = (string?)null,
                tipo = item.Tipo,
                titulo = item.Titulo,
                cidade = item.Cidade,
                categoria = item.CategoriaSlug,
                assinatura = item.Assinatura
            };

            var resp = await _http.PostAsJsonAsync($"{canalUrl.TrimEnd('/')}/publicacoes", payload, _json);
            if (!resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync();
                return new PublicarResultado(false, null, $"HTTP {(int)resp.StatusCode}: {body}");
            }

            await _db.MarcarCanalSincronizadoAsync(item.Id, item.HashSync, canalUrl);
            await _cache.GravarAsync(
                item.HashSync, item.Id, item.CriadorId, null,
                new
                {
                    id = item.Id,
                    criador_id = item.CriadorId,
                    tipo = item.Tipo,
                    titulo = item.Titulo,
                    descricao = item.Descricao,
                    cidade = item.Cidade,
                    preco_sugerido = item.PrecoSugerido,
                    created_at = item.CreatedAtIso
                },
                item.Assinatura, canalUrl, "proprio", 720);

            return new PublicarResultado(true, item.HashSync, null);
        }
        catch (Exception ex)
        {
            return new PublicarResultado(false, null, ex.Message);
        }
    }

    public Task RegistrarPeerAsync(string peerId, string url, string? pubkey = null)
        => _db.RegistrarPeerAsync(peerId, url, pubkey);

    public async Task<(int Sucesso, int Falhas, List<string> Erros)> SincronizarPendentesAsync(
        string canalUrl, long usuarioId)
    {
        var ok = 0;
        var falhas = 0;
        var erros = new List<string>();

        try
        {
            var pendentes = await _db.ListarPendentesSyncAsync(usuarioId);
            foreach (var item in pendentes)
            {
                var r = await PublicarItemAsync(canalUrl, item);
                if (r.Ok)
                {
                    ok++;
                }
                else
                {
                    falhas++;
                    erros.Add($"{item.Titulo}: {r.Erro}");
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
