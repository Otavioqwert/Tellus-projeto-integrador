
using System.Text.Json.Serialization;
using Tellus.Desktop.Infrastructure;

namespace Tellus.Desktop.Models;

public sealed class Usuario
{
    public long Id { get; set; }

    public string Papel { get; set; } = "";
    public string Nome { get; set; } = "";
    public string CpfCnpj { get; set; } = "";
    public string Telefone { get; set; } = "";
    public string? Email { get; set; }
    public string Cidade { get; set; } = "";
    public string Cep { get; set; } = "";
    public string? Bio { get; set; }

    [JsonPropertyName("foto_perfil")]
    public string? FotoPerfil { get; set; }

    public decimal MediaAvaliacao { get; set; }
    public int TotalAvaliacoes { get; set; }

    public bool Verificado { get; set; }

    public string StatusConta { get; set; } = "ativo";
    public string? MotivoStatus { get; set; }

    public bool EhUser => Papel is "user" or "ambos";
    public bool EhVendedor => Papel is "vendedor" or "ambos";
    public bool ContaAtiva => StatusConta == "ativo";
}
