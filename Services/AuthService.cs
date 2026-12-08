using Tellus.Desktop.Models;

namespace Tellus.Desktop.Services;

public sealed class AuthService
{
    private readonly DbService _db = new();
    private readonly GovValidacaoService _gov = new();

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

        if (r.Usuario is null)
            return (null, null, "Resposta inválida do servidor.");

        return (r.Usuario, r.LogKey, null);
    }

    public async Task<(Usuario? usuario, string? logKey, string? erro)> CadastroAsync(
        string papel,
        string nome,
        string cpfCnpj,
        string dataNascimento,
        string pin,
        string telefone,
        string? email,
        string cidade,
        string cep,
        string? logradouro = null,
        string? numero = null,
        string? bairro = null,
        string? uf = null,
        string? complemento = null)
    {
        var val = await _gov.ValidarDadosMinimosAsync(cpfCnpj, dataNascimento, nome);
        if (!val.Ok)
            return (null, null, val.Mensagem);

        var (vSalt, vHash) = GovValidacaoService.GerarHashVerificacao(
            val.CpfCnpjLimpo, val.DataNascimentoIso, val.NomeNormalizado);

        try
        {
            var (u, logKey) = await _db.CadastrarUsuarioAsync(
                papel, nome, val.CpfCnpjLimpo, pin, telefone, email, cidade, cep,
                vSalt, vHash, logradouro, numero, bairro, uf, complemento);
            return (u, logKey, null);
        }
        catch (Exception ex)
        {
            if (ex.Message.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
                return (null, null, "Este CPF/CNPJ já está cadastrado.");

            return (null, null, $"Erro ao cadastrar: {ex.Message}");
        }
    }
}
