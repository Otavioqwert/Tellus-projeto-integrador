using System.Text.Json;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Models;

namespace Tellus.Desktop.Services;

public sealed class AuthService
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonIntBoolConverter() }
    };

    private readonly DbService _db = new();

    public async Task<(Usuario? usuario, string? logKey, string? erro)> LoginAsync(
        string cpfCnpj, string pin)
    {
        var r = await _db.LoginAsync(cpfCnpj, pin);

        if (!r.Ok)
        {
            var msg = r.Motivo switch
            {
                "nao_encontrado" => "CPF/CNPJ não encontrado.",
                "pin_incorreto"  => "PIN incorreto.",
                "suspenso"       => "Esta conta está suspensa. Procure o suporte.",
                "banido"         => "Esta conta foi banida.",
                _                => "Não foi possível entrar."
            };
            return (null, null, msg);
        }

        if (r.UsuarioJson is null)
            return (null, null, "Resposta inválida do servidor.");

        try
        {
            var usuario = JsonSerializer.Deserialize<Usuario>(r.UsuarioJson, _json);
            if (usuario is null)
                return (null, null, "Não foi possível ler os dados do usuário.");

            return (usuario, r.LogKey, null);
        }
        catch (JsonException ex)
        {
            return (null, null, $"Erro ao interpretar dados do usuário: {ex.Message}");
        }
    }

    public async Task<(Usuario? usuario, string? erro)> CadastroAsync(
        string papel,
        string nome,
        string cpfCnpj,
        string pin,
        string telefone,
        string email,
        string cidade,
        string cep)
    {
        var dados = new Dictionary<string, object?>
        {
            ["papel"]        = papel,
            ["nome"]         = nome,
            ["cpf_cnpj"]     = new string(cpfCnpj.Where(char.IsDigit).ToArray()),
            ["pin"]          = pin,
            ["telefone"]     = telefone,
            ["email"]        = string.IsNullOrWhiteSpace(email) ? null : email,
            ["cidade"]       = cidade,
            ["cep"]          = new string(cep.Where(char.IsDigit).ToArray()),
            ["status_conta"] = "ativo"
        };

        try
        {
            var r = await _db.EscreverAsync("usuarios", "insert", dados);
            if (!r.Ok || r.Id is null)
                return (null, "Não foi possível criar a conta.");

            var doc = await _db.LerTabelaAsync("usuarios");
            foreach (var el in doc.RootElement.GetProperty("rows").EnumerateArray())
            {
                if (el.GetProperty("id").GetInt64() == r.Id.Value)
                {
                    var u = JsonSerializer.Deserialize<Usuario>(el.GetRawText(), _json);
                    if (u is null)
                        return (null, "Conta criada, mas não foi possível carregar os dados.");

                    return (u, null);
                }
            }

            return (null, "Conta criada, mas não foi possível carregar os dados.");
        }
        catch (Exception ex)
        {
            if (ex.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
                return (null, "Este CPF/CNPJ já está cadastrado.");

            return (null, $"Erro ao cadastrar: {ex.Message}");
        }
    }
}