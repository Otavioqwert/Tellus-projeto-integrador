
using System.Windows;
using Tellus.Desktop.Services;

namespace Tellus.Desktop;

public partial class App : Application
{
    public static SettingsService Configuracoes { get; private set; } = null!;

    public App()
    {
        InitializeComponent();

        Configuracoes = new SettingsService();

        // Carrega as preferências salvas.
        Configuracoes.Carregar();

        // Aplica o tema antes de abrir a janela de login.
        Configuracoes.AplicarTema();
    }
}
