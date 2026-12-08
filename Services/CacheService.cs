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
        string hash,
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
            var json = JsonSerializer.Serialize(conteudo, _json);
            await _db.GravarCacheAsync(
                hash, publicacaoId, autorId, autorPubkey, json,
                assinatura, canalOrigem, origem, ttlHoras);

            var expira = ttlHoras > 0
                ? DateTime.UtcNow.AddHours(ttlHoras).ToString("O")
                : null;
            return new GravarResultado(true, hash, expira, null);
        }
        catch (Exception ex)
        {
            return new GravarResultado(false, null, null, ex.Message);
        }
    }

    public Task<List<CacheEntry>> ListarAsync(string? tipo = null, string? cidade = null)
        => _db.ListarCacheAsync(tipo, cidade);

    public Task<List<string>> HashesAsync()
        => _db.ListarHashesCacheAsync();

    public Task<int> ExpirarAsync()
        => _db.ExpirarCacheAsync();
}
