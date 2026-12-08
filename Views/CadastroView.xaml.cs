using System.Windows.Controls;
using System.Windows.Input;

namespace Tellus.Desktop.Views;

public partial class CadastroView : UserControl
{
    public CadastroView()
    {
        InitializeComponent();
    }

    private void TxtPin_PasswordChanged(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is ViewModels.CadastroViewModel vm)
            vm.Pin = TxtPin.Password;
    }

    private void TxtPin2_PasswordChanged(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is ViewModels.CadastroViewModel vm)
            vm.ConfirmarPin = TxtPin2.Password;
    }

    private void TxtPin2_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is ViewModels.CadastroViewModel vm)
        {
            if (vm.CadastrarCommand.CanExecute(null))
                vm.CadastrarCommand.Execute(null);
            e.Handled = true;
        }
    }
}
