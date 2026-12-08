using System.Globalization;

namespace Tellus.Desktop.Models;

public sealed class Acordo
{
    public long Id { get; set; }
    public long PublicacaoId { get; set; }
    public long ProponenteId { get; set; }
    public decimal? ValorProposto { get; set; }
    public string? Mensagem { get; set; }
    public string Status { get; set; } = "proposto";
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";

    // Extras do JOIN
    public string? PublicacaoTitulo { get; set; }
    public string? PublicacaoTipo { get; set; }
    public string? PublicacaoCidade { get; set; }
    public long? DonoId { get; set; }
    public string? DonoNome { get; set; }
    public string? ProponenteNome { get; set; }
    public string? Direcao { get; set; }   // "enviado" | "recebido"

    public bool Enviado  => Direcao == "enviado";
    public bool Recebido => Direcao == "recebido";

    public bool PodeAceitar  => Recebido && Status == "proposto";
    public bool PodeRecusar  => Recebido && Status == "proposto";
    public bool PodeConcluir => Status is "aceito" or "em_andamento";
    public bool PodeCancelar => (Enviado && Status == "proposto") || Status is "aceito" or "em_andamento";

    public string ValorFmt => ValorProposto.HasValue
        ? $"R$ {ValorProposto.Value:0.00}"
        : "A combinar";

    public string StatusLabel => Status switch
    {
        "proposto"     => "Proposta enviada",
        "aceito"       => "Aceito",
        "recusado"     => "Recusado",
        "em_andamento" => "Em andamento",
        "concluido"    => "Concluído",
        "cancelado"    => "Cancelado",
        "disputado"    => "Em disputa",
        _              => Status
    };
}