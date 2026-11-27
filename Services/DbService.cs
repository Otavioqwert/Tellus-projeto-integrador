using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Tellus.Desktop.Services;

public sealed class DbService
{
    private readonly string _dataDir;

    public DbService()
    {
        _dataDir = Path.Combine(AppContext.BaseDirectory, "Data");
    }

    // =========================================================
    // INFRA — execução de Node
    // =========================================================

    private async Task GarantirNodeModulesAsync()
    {
        var nodeModules = Path.Combine(_dataDir, "node_modules");
        if (Directory.Exists(nodeModules)) return;

        var packageJson = Path.Combine(_dataDir, "package.json");
        if (!File.Exists(packageJson))
            throw new FileNotFoundException(
                $"package.json não encontrado em: {_dataDir}");

        var ehWindows = OperatingSystem.IsWindows();

        var psi = new ProcessStartInfo
        {
            FileName = ehWindows ? "cmd.exe" : "npm",
            Arguments = ehWindows
                ? "/c npm install --no-audit --no-fund"
                : "install --no-audit --no-fund",
            WorkingDirectory = _dataDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var p = Process.Start(psi)
            ?? throw new InvalidOperationException(
                "Não foi possível iniciar o npm. Verifique se o Node.js está instalado e no PATH.");

        var saida = await p.StandardOutput.ReadToEndAsync();
        var erro  = await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();

        if (p.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Falha ao instalar dependências Node (exit {p.ExitCode}):\n{erro}\n\n{saida}");
        }
    }

    private async Task<string> ExecutarNodeAsync(string script, string argumentos = "")
    {
        if (!Directory.Exists(_dataDir))
            throw new DirectoryNotFoundException(
                $"Pasta Data não encontrada em: {_dataDir}");

        var scriptPath = Path.Combine(_dataDir, script);
        if (!File.Exists(scriptPath))
            throw new FileNotFoundException(
                $"Script não encontrado: {scriptPath}");

        await GarantirNodeModulesAsync();

        var psi = new ProcessStartInfo
        {
            FileName = "node",
            Arguments = string.IsNullOrWhiteSpace(argumentos)
                ? $"\"{script}\""
                : $"\"{script}\" {argumentos}",
            WorkingDirectory = _dataDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        using var processo = Process.Start(psi)
            ?? throw new InvalidOperationException(
                "Não foi possível iniciar o Node.js. Verifique se ele está no PATH.");

        var saida = await processo.StandardOutput.ReadToEndAsync();
        var erro  = await processo.StandardError.ReadToEndAsync();
        await processo.WaitForExitAsync();

        if (processo.ExitCode != 0)
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(erro) ? saida.Trim() : erro.Trim());

        return saida;
    }

    // =========================================================
    // MÉTODO PÚBLICO PARA OUTROS SERVICES
    // =========================================================

    /// <summary>
    /// Executa qualquer script Node na pasta Data (uso interno de outros services).
    /// </summary>
    public Task<string> ExecutarScriptAsync(string script, string argumentos = "")
        => ExecutarNodeAsync(script, argumentos);

    // =========================================================
    // LEITURA
    // =========================================================

    public async Task<JsonDocument> AtualizarAplicacaoAsync()
    {
        await ExecutarNodeAsync("read.js");

        var jsonPath = Path.Combine(_dataDir, "tellus-reverso.json");
        if (!File.Exists(jsonPath))
            throw new FileNotFoundException(
                "read.js terminou mas tellus-reverso.json não foi gerado.", jsonPath);

        var texto = await File.ReadAllTextAsync(jsonPath);
        return JsonDocument.Parse(texto);
    }

    public async Task<JsonDocument> LerTabelaAsync(string tabela)
    {
        var saida = await ExecutarNodeAsync("read.js", $"--tabela {tabela}");
        return JsonDocument.Parse(saida);
    }

    public async Task<JsonDocument> LerTabelaJsonAsync(string modo)
    {
        var saida = await ExecutarNodeAsync("read.js", modo);
        return JsonDocument.Parse(saida);
    }

    public async Task<LoginResultado> LoginAsync(string cpfCnpj, string pin)
    {
        var cpfLimpo = new string(cpfCnpj.Where(char.IsDigit).ToArray());
        var saida = await ExecutarNodeAsync("read.js", $"--login {cpfLimpo} {pin}");
        var doc = JsonDocument.Parse(saida);
        var raiz = doc.RootElement;

        var ok = raiz.TryGetProperty("ok", out var okEl) && okEl.GetBoolean();
        if (!ok)
        {
            var motivo = raiz.TryGetProperty("motivo", out var m)
                ? m.GetString() ?? "desconhecido"
                : "desconhecido";
            return new LoginResultado(false, motivo, null, null);
        }

        var usuarioJson = raiz.GetProperty("usuario").GetRawText();
        var logKey = raiz.TryGetProperty("log_key", out var lk) ? lk.GetString() : null;
        return new LoginResultado(true, null, usuarioJson, logKey);
    }

    // =========================================================
    // ESCRITA
    // =========================================================

    public async Task<WriteResultado> EscreverAsync(
        string tabela,
        string acao,
        Dictionary<string, object?> dados,
        Dictionary<string, object?>? where = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["tabela"] = tabela,
            ["acao"] = acao,
            ["dados"] = dados,
            ["where"] = where ?? new Dictionary<string, object?>()
        };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            WriteIndented = false,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never
        });

        var payloadPath = Path.Combine(_dataDir, "payload.json");
        await File.WriteAllTextAsync(payloadPath, json, Encoding.UTF8);

        var saida = await ExecutarNodeAsync("write.js");
        var doc = JsonDocument.Parse(saida);
        var raiz = doc.RootElement;

        return new WriteResultado(
            Ok: raiz.TryGetProperty("ok", out var okEl) && okEl.GetBoolean(),
            Id: raiz.TryGetProperty("id", out var idEl) ? idEl.GetInt64() : null,
            Changes: raiz.TryGetProperty("changes", out var chEl) ? chEl.GetInt32() : 0
        );
    }

    // =========================================================
    // EXPORT / IMPORT
    // =========================================================

    public async Task<string> ExportarAsync(string? caminhoDestino = null)
    {
        var args = string.IsNullOrWhiteSpace(caminhoDestino)
            ? ""
            : $"\"{caminhoDestino}\"";

        var saida = await ExecutarNodeAsync("export.js", args);
        var doc = JsonDocument.Parse(saida);

        return doc.RootElement.GetProperty("arquivo").GetString()
            ?? throw new InvalidOperationException("export.js não retornou caminho.");
    }

    public async Task<ImportResultado> ImportarAsync(string? caminhoOrigem = null)
    {
        var args = string.IsNullOrWhiteSpace(caminhoOrigem)
            ? ""
            : $"\"{caminhoOrigem}\"";

        var saida = await ExecutarNodeAsync("import.js", args);
        var doc = JsonDocument.Parse(saida);
        var raiz = doc.RootElement;

        var tabelas = new Dictionary<string, ImportTabelaStats>();
        if (raiz.TryGetProperty("tabelas", out var tabEl))
        {
            foreach (var prop in tabEl.EnumerateObject())
            {
                tabelas[prop.Name] = new ImportTabelaStats(
                    Inseridos: prop.Value.TryGetProperty("inseridos", out var i) ? i.GetInt32() : 0,
                    Atualizados: prop.Value.TryGetProperty("atualizados", out var u) ? u.GetInt32() : 0,
                    Ignorados: prop.Value.TryGetProperty("ignorados", out var g) ? g.GetInt32() : 0
                );
            }
        }

        return new ImportResultado(
            Ok: raiz.TryGetProperty("ok", out var okEl) && okEl.GetBoolean(),
            Origem: raiz.TryGetProperty("origem", out var oEl)
                ? oEl.GetString() ?? ""
                : "",
            Tabelas: tabelas
        );
    }
}

// =========================================================
// Tipos auxiliares
// =========================================================

public sealed record LoginResultado(bool Ok, string? Motivo, string? UsuarioJson, string? LogKey);

public sealed record WriteResultado(bool Ok, long? Id, int Changes);

public sealed record ImportTabelaStats(int Inseridos, int Atualizados, int Ignorados);

public sealed record ImportResultado(
    bool Ok,
    string Origem,
    Dictionary<string, ImportTabelaStats> Tabelas
);