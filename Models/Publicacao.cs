using System.Globalization;
using System.Text.Json.Serialization;
using Tellus.Desktop.Infrastructure;

namespace Tellus.Desktop.Models;

public sealed class Publicacao
{
    public long Id { get; set; }
    public long CriadorId { get; set; }
    public string Tipo { get; set; } = "";       // "ordem" | "servico"
    public string Titulo { get; set; } = "";
    public string Descricao { get; set; } = "";
    public long? CategoriaId { get; set; }
    public string Cidade { get; set; } = "";
    public string? Cep { get; set; }
    public string? Prazo { get; set; }
    public decimal? PrecoSugerido { get; set; }
    public string Status { get; set; } = "aberta";
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";

    // Extras vindos de JOIN
    public string? CategoriaNome { get; set; }
    public string? CategoriaIcone { get; set; }
    public string? CriadorNome { get; set; }
    public string? CriadorCidade { get; set; }
    public decimal? CriadorMedia { get; set; }
    public int? CriadorTotalAval { get; set; }

    // bool NÃO-nulável — o converter precisa disso pra ser aplicado
    [JsonConverter(typeof(JsonIntBoolConverter))]
    public bool CriadorVerificado { get; set; }

    public int? TotalPropostas { get; set; }
    public int? TemContratacao { get; set; }
    public int JaPropos { get; set; }

    // ---- propriedades de bind ----

    public bool EhOrdem => Tipo == "ordem";
    public bool PodePropor => JaPropos == 0;
    public bool JaProposto => JaPropos > 0;
    public bool PodeCancelar => Status is "aberta" or "em_negociacao";
    public bool EhServico => Tipo == "servico";

    public string TipoLabel => EhOrdem ? "🔎 Ordem" : "🛠️ Serviço";

    public string CategoriaInfo => string.IsNullOrWhiteSpace(CategoriaNome)
        ? "Sem categoria"
        : $"{CategoriaIcone} {CategoriaNome}";

    public string PrecoFmt => PrecoSugerido.HasValue
        ? $"R$ {PrecoSugerido.Value:0.00}"
        : "A combinar";

    public string PrazoFmt
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Prazo)) return "";
            if (DateTime.TryParse(Prazo, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var d))
                return d.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"));
            return Prazo;
        }
    }

    public string LocalInfo => string.IsNullOrWhiteSpace(Cidade) ? "" : $"📍 {Cidade}";

    public string CriadorInfo
    {
        get
        {
            if (string.IsNullOrWhiteSpace(CriadorNome)) return "";
            var nota = CriadorMedia.HasValue && CriadorMedia > 0
                ? $"  ⭐ {CriadorMedia:0.0} ({CriadorTotalAval})"
                : "";
            var ver = CriadorVerificado ? "  ✓" : "";
            return $"{CriadorNome}{nota}{ver}";
        }
    }

    public string StatusLabel => Status switch
    {
        "aberta"        => "🟢 Aberta",
        "em_negociacao" => "🟡 Em negociação",
        "contratada"    => "🔵 Contratada",
        "concluida"     => "✅ Concluída",
        "cancelada"     => "⚫ Cancelada",
        "arquivada"     => "📦 Arquivada",
        _               => Status
    };
}