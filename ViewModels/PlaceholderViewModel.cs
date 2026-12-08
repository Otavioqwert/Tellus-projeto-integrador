using Tellus.Desktop.Infrastructure;

namespace Tellus.Desktop.ViewModels;

public class PlaceholderViewModel : ViewModelBase
{
    public string Mensagem { get; }

    public PlaceholderViewModel(string nome)
    {
        Mensagem = $"{nome} — em construção (Bloco 2)";
    }
}