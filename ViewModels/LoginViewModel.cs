using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class LoginViewModel : ViewModelBase
{
    private readonly AuthService _auth = new();

    private string _cpfCnpj = "";
    private string _pin = "";
    private string _erro = "";
    private bool _carregando;

    public event EventHandler? LoginSucesso;
    public event EventHandler? IrParaCadastro;

    public string CpfCnpj
    {
        get => _cpfCnpj;
        set => SetProperty(ref _cpfCnpj, value);
    }

    public string Pin
    {
        get => _pin;
        set => SetProperty(ref _pin, value);
    }

    public string Erro
    {
        get => _erro;
        set
        {
            if (SetProperty(ref _erro, value))
                OnPropertyChanged(nameof(TemErro));
        }
    }

    public bool TemErro => !string.IsNullOrWhiteSpace(Erro);

    public bool Carregando
    {
        get => _carregando;
        set
        {
            if (SetProperty(ref _carregando, value))
                OnPropertyChanged(nameof(PodeEntrar));
        }
    }

    public bool PodeEntrar => !Carregando;

    public ICommand EntrarCommand { get; }
    public ICommand IrParaCadastroCommand { get; }

    public LoginViewModel()
    {
        EntrarCommand = new RelayCommand(async _ => await ExecutarLoginAsync(), _ => PodeEntrar);
        IrParaCadastroCommand = new RelayCommand(_ => IrParaCadastro?.Invoke(this, EventArgs.Empty), _ => PodeEntrar);
    }

    private async Task ExecutarLoginAsync()
    {
        Erro = "";

        if (string.IsNullOrWhiteSpace(CpfCnpj) || string.IsNullOrWhiteSpace(Pin))
        {
            Erro = "Informe CPF/CNPJ e PIN.";
            return;
        }

        Carregando = true;
        try
        {
            var (usuario, logKey, erro) = await _auth.LoginAsync(CpfCnpj, Pin);

            if (usuario is null)
            {
                Erro = erro ?? "Falha no login.";
                return;
            }

            Session.Iniciar(usuario, logKey);
            LoginSucesso?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Erro = $"Falha ao entrar: {ex.Message}";
        }
        finally
        {
            Carregando = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }
}