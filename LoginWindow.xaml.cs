using System.Windows;
using Tellus.Desktop.ViewModels;

namespace Tellus.Desktop;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();

        if (DataContext is LoginViewModel vm)
            vm.LoginSucesso += OnLoginSucesso;
    }

    private void OnLoginSucesso(object? sender, EventArgs e)
    {
        var main = new MainWindow();
        Application.Current.MainWindow = main;
        main.Show();
        Close();
    }
}