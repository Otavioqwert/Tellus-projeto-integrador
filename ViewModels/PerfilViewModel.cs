
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class PerfilViewModel : ViewModelBase, IAtualizavel
{
    public string Nome => Session.UsuarioAtual?.Nome ?? "";

    public string CpfCnpj => Session.UsuarioAtual?.CpfCnpj ?? "";

    public string Papel => Session.UsuarioAtual?.Papel ?? "";

    public string Cidade => Session.UsuarioAtual?.Cidade ?? "";

    public string Telefone => Session.UsuarioAtual?.Telefone ?? "";

    public string Email => Session.UsuarioAtual?.Email ?? "—";

    public string Cep => Session.UsuarioAtual?.Cep ?? "";

    public string Status => Session.UsuarioAtual?.StatusConta ?? "ativo";

    public string Iniciais
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Nome))
                return "?";

            var partes = Nome.Trim()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (partes.Length == 1)
                return partes[0][0].ToString().ToUpperInvariant();

            return $"{partes[0][0]}{partes[^1][0]}".ToUpperInvariant();
        }
    }

    public string PapelLabel => Papel switch
    {
        "user" => "👤 Usuário",
        "vendedor" => "🛠️ Vendedor",
        "ambos" => "👤🛠️ Usuário & Vendedor",
        _ => Papel
    };

    public string ReputacaoFmt
    {
        get
        {
            var u = Session.UsuarioAtual;

            if (u is null || u.TotalAvaliacoes == 0)
                return "Sem avaliações ainda";

            return $"⭐ {u.MediaAvaliacao:0.0} ({u.TotalAvaliacoes} avaliações)";
        }
    }

    public void Atualizar() => _ = AtualizarAsync();

    public async Task AtualizarAsync()
    {
        if (Session.UsuarioAtual is not null)
        {
            var atualizado = await new DbService().ObterUsuarioPorIdAsync(Session.UsuarioAtual.Id);
            if (atualizado is not null)
                Session.Iniciar(atualizado, Session.LogKey);
        }
        OnPropertyChanged(nameof(Nome));
        OnPropertyChanged(nameof(CpfCnpj));
        OnPropertyChanged(nameof(Papel));
        OnPropertyChanged(nameof(PapelLabel));
        OnPropertyChanged(nameof(Cidade));
        OnPropertyChanged(nameof(Telefone));
        OnPropertyChanged(nameof(Email));
        OnPropertyChanged(nameof(Cep));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Iniciais));
        OnPropertyChanged(nameof(ReputacaoFmt));
    }
}
    