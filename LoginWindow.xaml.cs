using System.Windows;
using Tellus.Desktop.ViewModels;

namespace Tellus.Desktop;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        MostrarLogin();
    }

    private void MostrarLogin()
    {
        Title = "Tellus — Entrar";
        var vm = new LoginViewModel();
        vm.LoginSucesso += OnAuthSucesso;
        vm.IrParaCadastro += (_, _) => MostrarCadastro();
        DataContext = vm;
    }

    private void MostrarCadastro()
    {
        Title = "Tellus — Criar conta";
        var vm = new CadastroViewModel();
        vm.CadastroSucesso += OnAuthSucesso;
        vm.VoltarLogin += (_, _) => MostrarLogin();
        DataContext = vm;
    }

    private void OnAuthSucesso(object? sender, EventArgs e)
    {
        var main = new MainWindow();
        Application.Current.MainWindow = main;
        main.Show();
        Close();
    }
}
