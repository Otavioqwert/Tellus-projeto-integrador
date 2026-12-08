using System.Windows.Controls;
using System.Windows.Input;

namespace Tellus.Desktop.Views;

public partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
    }

    private void TxtPin_PasswordChanged(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is ViewModels.LoginViewModel vm)
            vm.Pin = TxtPin.Password;
    }

    private void TxtPin_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is ViewModels.LoginViewModel vm)
        {
            vm.EntrarCommand.Execute(null);
            e.Handled = true;
        }
    }
}