using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Tellus.Desktop.Models;

namespace Tellus.Desktop.Services;

public sealed class CanalService
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _dataDir;
    private readonly string _canaisPath;
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };

    public CanalService()
    {
        _dataDir = Path.Combine(AppContext.BaseDirectory, "Data");
        _canaisPath = Path.Combine(_dataDir, "canais.json");
    }

    // =========================================================
    // LISTA DE CANAIS (canais.json)
    // =========================================================

    public sealed class CanaisArquivo
    {
        public List<Canal> Canais { get; set; } = new();
    }

    public List<Canal> LerCanais()
    {
        if (!File.Exists(_canaisPath))
        {
            var padrao = new CanaisArquivo
            {
                Canais = new List<Canal>
                {
                    new()
                    {
                        Id = "local",
                        Nome = "Tellus Local",
                        Url = "http://127.0.0.1:3407",
                        Tipo = "publico",
                        Descricao = "Canal local para testes",
                        Ativo = false
                    }
                }
            };
            SalvarCanais(padrao.Canais);
            return padrao.Canais;
        }

        try
        {
            var texto = File.ReadAllText(_canaisPath);
            var arq = JsonSerializer.Deserialize<CanaisArquivo>(texto, _json);
            return arq?.Canais ?? new List<Canal>();
        }
        catch
        {
            return new List<Canal>();
        }
    }

    public void SalvarCanais(List<Canal> canais)
    {
        Directory.CreateDirectory(_dataDir);
        var arq = new CanaisArquivo { Canais = canais };
        File.WriteAllText(_canaisPath, JsonSerializer.Serialize(arq, _json));
    }

    public void AdicionarCanal(Canal canal)
    {
        var canais = LerCanais();
        if (canais.Any(c => c.Id == canal.Id)) return;
        canais.Add(canal);
        SalvarCanais(canais);
    }

    public void RemoverCanal(string id)
    {
        var canais = LerCanais();
        canais.RemoveAll(c => c.Id == id);
        SalvarCanais(canais);
    }

    // =========================================================
    // HTTP
    // =========================================================

    public async Task<bool> PingAsync(string urlBase)
    {
        try
        {
            var r = await _http.GetAsync($"{urlBase.TrimEnd('/')}/health");
            return r.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<(bool ok, int totalPubs, int totalPeers)> InfoAsync(string urlBase)
    {
        try
        {
            var r = await _http.GetAsync($"{urlBase.TrimEnd('/')}/info");
            if (!r.IsSuccessStatusCode) return (false, 0, 0);

            var doc = await JsonDocument.ParseAsync(await r.Content.ReadAsStreamAsync());
            var totalPubs = doc.RootElement.TryGetProperty("total_publicacoes", out var p)
                ? p.GetInt32() : 0;
            var totalPeers = doc.RootElement.TryGetProperty("total_peers", out var pr)
                ? pr.GetInt32() : 0;

            return (true, totalPubs, totalPeers);
        }
        catch { return (false, 0, 0); }
    }

    public async Task<List<CanalPublicacao>> ListarPublicacoesAsync(
        string urlBase, string? tipo = null, string? cidade = null)
    {
        try
        {
            var qs = new List<string>();
            if (!string.IsNullOrWhiteSpace(tipo))   qs.Add($"tipo={Uri.EscapeDataString(tipo)}");
            if (!string.IsNullOrWhiteSpace(cidade)) qs.Add($"cidade={Uri.EscapeDataString(cidade)}");
            qs.Add("limite=100");

            var url = $"{urlBase.TrimEnd('/')}/publicacoes?{string.Join("&", qs)}";
            var r = await _http.GetAsync(url);
            if (!r.IsSuccessStatusCode) return new List<CanalPublicacao>();

            var doc = await JsonDocument.ParseAsync(await r.Content.ReadAsStreamAsync());
            var lista = new List<CanalPublicacao>();

            if (doc.RootElement.TryGetProperty("publicacoes", out var arr))
            {
                foreach (var el in arr.EnumerateArray())
                {
                    var pub = JsonSerializer.Deserialize<CanalPublicacao>(
                        el.GetRawText(), _json);
                    if (pub is not null) lista.Add(pub);
                }
            }
            return lista;
        }
        catch { return new List<CanalPublicacao>(); }
    }

    public async Task RegistrarPeerAsync(string urlBase, string peerId, string peerUrl, string? pubkey = null)
    {
        try
        {
            await _http.PostAsJsonAsync($"{urlBase.TrimEnd('/')}/peers", new
            {
                peer_id = peerId,
                url = peerUrl,
                public_key = pubkey
            }, _json);
        }
        catch { }
    }

    public async Task RegistrarHashesAsync(string urlBase, string peerId, IEnumerable<string> hashes)
    {
        try
        {
            await _http.PostAsJsonAsync(
                $"{urlBase.TrimEnd('/')}/peers/{peerId}/publicacoes",
                new { hashes = hashes.ToArray() },
                _json);
        }
        catch { }
    }
}