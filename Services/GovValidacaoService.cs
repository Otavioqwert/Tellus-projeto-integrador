using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Tellus.Desktop.Services;

public sealed class GovValidacaoService
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };

    public sealed record ValidacaoResultado(
        bool Ok,
        bool ValidadoViaGovApi,
        int Idade,
        string Mensagem,
        string CpfCnpjLimpo,
        string DataNascimentoIso,
        string NomeNormalizado
    );

    public sealed record CepResultado(
        bool Ok,
        string? Logradouro,
        string? Bairro,
        string? Cidade,
        string? Uf,
        string? Erro
    );

    public sealed class GovApiConfig
    {
        public string SerproBearerToken { get; set; } = "";
    }

    public static (string saltHex, string hashHex) GerarHashVerificacao(
        string cpfCnpjLimpo, string dataNascimentoIso, string nomeNormalizado)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var saltHex = Convert.ToHexString(salt).ToLowerInvariant();
        var entrada = $"{cpfCnpjLimpo}|{dataNascimentoIso}|{nomeNormalizado}";

        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(entrada),
            salt,
            100_000,
            HashAlgorithmName.SHA256,
            32);

        return (saltHex, Convert.ToHexString(hash).ToLowerInvariant());
    }

    public static bool CpfValido(string cpf)
    {
        if (cpf.Length != 11 || cpf.Distinct().Count() == 1)
            return false;

        int CalcDigito(int len)
        {
            var soma = 0;
            for (int i = 0; i < len; i++)
                soma += (cpf[i] - '0') * (len + 1 - i);
            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }

        return (cpf[9] - '0') == CalcDigito(9) && (cpf[10] - '0') == CalcDigito(10);
    }

    public static bool CnpjValido(string cnpj)
    {
        if (cnpj.Length != 14 || cnpj.Distinct().Count() == 1)
            return false;

        int[] mult1 = { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
        int[] mult2 = { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };

        var soma = 0;
        for (int i = 0; i < 12; i++) soma += (cnpj[i] - '0') * mult1[i];
        var r = soma % 11;
        var d1 = r < 2 ? 0 : 11 - r;

        soma = 0;
        for (int i = 0; i < 13; i++) soma += (cnpj[i] - '0') * mult2[i];
        r = soma % 11;
        var d2 = r < 2 ? 0 : 11 - r;

        return (cnpj[12] - '0') == d1 && (cnpj[13] - '0') == d2;
    }

    public async Task<CepResultado> ConsultarCepAsync(string cep)
    {
        var cepLimpo = new string((cep ?? "").Where(char.IsDigit).ToArray());
        if (cepLimpo.Length != 8)
            return new CepResultado(false, null, null, null, null, "CEP deve ter 8 dígitos.");

        // 1. BrasilAPI
        try
        {
            var resp = await _http.GetAsync($"https://brasilapi.com.br/api/cep/v2/{cepLimpo}");
            if (resp.IsSuccessStatusCode)
            {
                using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
                var root = doc.RootElement;
                return new CepResultado(
                    true,
                    root.TryGetProperty("street", out var s) ? s.GetString() : null,
                    root.TryGetProperty("neighborhood", out var b) ? b.GetString() : null,
                    root.TryGetProperty("city", out var c) ? c.GetString() : null,
                    root.TryGetProperty("state", out var u) ? u.GetString() : null,
                    null);
            }
        }
        catch { }

        // 2. Fallback ViaCEP
        try
        {
            var resp = await _http.GetAsync($"https://viacep.com.br/ws/{cepLimpo}/json/");
            if (resp.IsSuccessStatusCode)
            {
                using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
                var root = doc.RootElement;
                if (root.TryGetProperty("erro", out var err) && err.ValueKind == JsonValueKind.True)
                    return new CepResultado(false, null, null, null, null, "CEP não encontrado.");

                return new CepResultado(
                    true,
                    root.TryGetProperty("logradouro", out var s) ? s.GetString() : null,
                    root.TryGetProperty("bairro", out var b) ? b.GetString() : null,
                    root.TryGetProperty("localidade", out var c) ? c.GetString() : null,
                    root.TryGetProperty("uf", out var u) ? u.GetString() : null,
                    null);
            }
        }
        catch { }

        return new CepResultado(false, null, null, null, null, "Não foi possível consultar o CEP online. Preencha manualmente.");
    }

    public async Task<ValidacaoResultado> ValidarDadosMinimosAsync(
        string cpfCnpj, string dataNascimentoTexto, string nome)
    {
        var doc = new string((cpfCnpj ?? "").Where(char.IsDigit).ToArray());
        var nomeLimpo = string.Join(" ", (nome ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (nomeLimpo.Length < 5 || !nomeLimpo.Contains(' '))
            return new ValidacaoResultado(false, false, 0, "Informe o nome completo (nome e sobrenome).", doc, "", "");

        if (!DateTime.TryParseExact(
                (dataNascimentoTexto ?? "").Trim(),
                new[] { "dd/MM/yyyy", "yyyy-MM-dd" },
                CultureInfo.GetCultureInfo("pt-BR"),
                DateTimeStyles.None,
                out var dtNasc))
        {
            return new ValidacaoResultado(false, false, 0, "Data de nascimento inválida. Use dd/MM/aaaa.", doc, "", "");
        }

        var hoje = DateTime.Today;
        var idade = hoje.Year - dtNasc.Year - (dtNasc.Date > hoje.AddYears(-(hoje.Year - dtNasc.Year)) ? 1 : 0);
        if (idade < 18)
            return new ValidacaoResultado(false, false, idade, $"Cadastro permitido apenas para maiores de 18 anos (idade calculada: {idade}).", doc, "", "");
        if (idade > 120)
            return new ValidacaoResultado(false, false, idade, "Data de nascimento inválida.", doc, "", "");

        var dataIso = dtNasc.ToString("yyyy-MM-dd");
        var nomeNorm = nomeLimpo.ToUpperInvariant();

        if (doc.Length == 11)
        {
            if (!CpfValido(doc))
                return new ValidacaoResultado(false, false, idade, "CPF inválido (dígitos verificadores não conferem).", doc, dataIso, nomeNorm);

            var token = LerTokenSerpro();
            if (!string.IsNullOrWhiteSpace(token))
            {
                try
                {
                    using var req = new HttpRequestMessage(
                        HttpMethod.Post,
                        "https://gateway.apiserpro.serpro.gov.br/consulta-cpf-df/v3");
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    req.Content = JsonContent.Create(new { cpf = doc, dataNascimento = dataIso });

                    var resp = await _http.SendAsync(req);
                    if (resp.IsSuccessStatusCode)
                    {
                        using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
                        var root = json.RootElement;
                        var nomeRf = root.TryGetProperty("nome", out var nEl) ? nEl.GetString() : null;
                        var sit = root.TryGetProperty("situacao", out var sEl) && sEl.TryGetProperty("descricao", out var dEl)
                            ? dEl.GetString()
                            : null;

                        if (!string.IsNullOrWhiteSpace(nomeRf) &&
                            !nomeRf.Trim().Equals(nomeLimpo, StringComparison.OrdinalIgnoreCase))
                        {
                            return new ValidacaoResultado(false, true, idade, "Nome informado diverge do cadastro na Receita Federal.", doc, dataIso, nomeNorm);
                        }

                        return new ValidacaoResultado(true, true, idade, $"✓ Maior de 18 ({idade} anos) · CPF validado na Receita ({sit ?? "OK"}).", doc, dataIso, nomeNorm);
                    }
                }
                catch { }
            }

            return new ValidacaoResultado(
                true, false, idade,
                $"✓ Maior de 18 ({idade} anos) · CPF e nome validados localmente.",
                doc, dataIso, nomeNorm);
        }

        if (doc.Length == 14)
        {
            if (!CnpjValido(doc))
                return new ValidacaoResultado(false, false, idade, "CNPJ inválido.", doc, dataIso, nomeNorm);

            try
            {
                var resp = await _http.GetAsync($"https://brasilapi.com.br/api/cnpj/v1/{doc}");
                if (resp.IsSuccessStatusCode)
                {
                    using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
                    var razao = json.RootElement.TryGetProperty("razao_social", out var rEl) ? rEl.GetString() : null;
                    return new ValidacaoResultado(true, true, idade, $"✓ Maior de 18 ({idade} anos) · CNPJ ativo via BrasilAPI ({razao ?? "OK"}).", doc, dataIso, nomeNorm);
                }
            }
            catch { }

            return new ValidacaoResultado(true, false, idade, $"✓ Maior de 18 ({idade} anos) · CNPJ válido localmente.", doc, dataIso, nomeNorm);
        }

        return new ValidacaoResultado(false, false, idade, "Informe um CPF (11 dígitos) ou CNPJ (14 dígitos).", doc, dataIso, nomeNorm);
    }

    private static string? LerTokenSerpro()
    {
        var env = Environment.GetEnvironmentVariable("TELLUS_SERPRO_TOKEN");
        if (!string.IsNullOrWhiteSpace(env)) return env;

        try
        {
            var cfgPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Tellus", "gov_api.json");
            if (!File.Exists(cfgPath)) return null;
            var cfg = JsonSerializer.Deserialize<GovApiConfig>(File.ReadAllText(cfgPath));
            return cfg?.SerproBearerToken;
        }
        catch
        {
            return null;
        }
    }
}
