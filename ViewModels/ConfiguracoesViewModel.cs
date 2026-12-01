
using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using System.Windows;
namespace Tellus.Desktop.ViewModels;

public class ConfiguracoesViewModel : ViewModelBase
{
    private string _temaAtual = "Escuro";
    private string _corDestaque = "#2E7D32";

    public string TemaAtual
    {
        get => _temaAtual;
        set => SetProperty(ref _temaAtual, value);
    }

    public string CorDestaque
    {
        get => _corDestaque;
        set => SetProperty(ref _corDestaque, value);
    }

    public ICommand AlterarTemaCommand { get; }

    public ICommand AlterarCorCommand { get; }

    public ICommand RestaurarPadraoCommand { get; }

    public ConfiguracoesViewModel()
    {
        TemaAtual = App.Configuracoes.TemaAtual;
        CorDestaque = App.Configuracoes.CorDestaque;

        AlterarTemaCommand = new RelayCommand(AlterarTema);
        AlterarCorCommand = new RelayCommand(AlterarCor);
        RestaurarPadraoCommand = new RelayCommand(_ => RestaurarPadrao());
    }

    private void AlterarTema(object? parametro)
    {
        if (parametro is not string tema)
            return;

        if (tema != "Claro" && tema != "Escuro")
            return;

        TemaAtual = tema;

        App.Configuracoes.SalvarTema(tema);
        App.Configuracoes.AplicarTema();
    }

    private void AlterarCor(object? parametro)
    {
        if (parametro is not string cor)
            return;

        if (cor.Length != 7 || !cor.StartsWith("#"))
            return;

        CorDestaque = cor.ToUpperInvariant();

        App.Configuracoes.SalvarCorDestaque(CorDestaque);
    }

    private void RestaurarPadrao()
    {
        var resultado = MessageBox.Show(
            "Deseja realmente restaurar as configurações padrão do Tellus?",
            "Restaurar configurações",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (resultado != MessageBoxResult.Yes)
            return;

        App.Configuracoes.RestaurarPadrao();

        TemaAtual = App.Configuracoes.TemaAtual;
        CorDestaque = App.Configuracoes.CorDestaque;
    }
}
