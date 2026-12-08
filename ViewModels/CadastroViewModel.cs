using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class CadastroViewModel : ViewModelBase
{
    private readonly AuthService _auth = new();
    private readonly GovValidacaoService _gov = new();

    private string _cpfCnpj = "";
    private string _dataNascimento = "";
    private string _nome = "";
    private string _telefone = "";
    private string _cep = "";
    private string _logradouro = "";
    private string _numero = "";
    private string _bairro = "";
    private string _cidade = "";
    private string _uf = "";
    private string _complemento = "";
    private string _papel = "ambos";
    private string _pin = "";
    private string _confirmarPin = "";
    private string _statusValidacao = "";
    private string _erro = "";
    private bool _ocupado;

    public event EventHandler? CadastroSucesso;
    public event EventHandler? VoltarLogin;

    public string CpfCnpj { get => _cpfCnpj; set => SetProperty(ref _cpfCnpj, value); }
    public string DataNascimento { get => _dataNascimento; set => SetProperty(ref _dataNascimento, value); }
    public string Nome { get => _nome; set => SetProperty(ref _nome, value); }
    public string Telefone { get => _telefone; set => SetProperty(ref _telefone, value); }
    public string Papel { get => _papel; set => SetProperty(ref _papel, value); }
    public string Pin { get => _pin; set => SetProperty(ref _pin, value); }
    public string ConfirmarPin { get => _confirmarPin; set => SetProperty(ref _confirmarPin, value); }

    public string EnderecoResumo
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_cidade) && string.IsNullOrWhiteSpace(_cep))
                return "Nenhum endereço informado";
            var rua = string.IsNullOrWhiteSpace(_logradouro)
                ? ""
                : string.IsNullOrWhiteSpace(_numero) ? $"{_logradouro}, " : $"{_logradouro}, {_numero} — ";
            var ufTxt = string.IsNullOrWhiteSpace(_uf) ? "" : $"/{_uf}";
            var cepTxt = string.IsNullOrWhiteSpace(_cep) ? "" : $" (CEP {_cep})";
            return $"📍 {rua}{_cidade}{ufTxt}{cepTxt}";
        }
    }

    public string StatusValidacao
    {
        get => _statusValidacao;
        set
        {
            if (SetProperty(ref _statusValidacao, value))
                OnPropertyChanged(nameof(TemStatusValidacao));
        }
    }

    public bool TemStatusValidacao => !string.IsNullOrWhiteSpace(StatusValidacao);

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

    public bool Ocupado
    {
        get => _ocupado;
        set
        {
            if (SetProperty(ref _ocupado, value))
            {
                OnPropertyChanged(nameof(PodeAgir));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool PodeAgir => !Ocupado;

    public ICommand ValidarCommand { get; }
    public ICommand AbrirEnderecoCommand { get; }
    public ICommand CadastrarCommand { get; }
    public ICommand VoltarLoginCommand { get; }

    public CadastroViewModel()
    {
        ValidarCommand       = new RelayCommand(async _ => await ValidarAsync(), _ => PodeAgir);
        AbrirEnderecoCommand = new RelayCommand(_ => AbrirDialogoEndereco(), _ => PodeAgir);
        CadastrarCommand     = new RelayCommand(async _ => await CadastrarAsync(), _ => PodeAgir);
        VoltarLoginCommand   = new RelayCommand(_ => VoltarLogin?.Invoke(this, EventArgs.Empty), _ => PodeAgir);
    }

    private async Task ValidarAsync()
    {
        Erro = "";
        StatusValidacao = "";
        Ocupado = true;
        try
        {
            var r = await _gov.ValidarDadosMinimosAsync(CpfCnpj, DataNascimento, Nome);
            if (!r.Ok)
                Erro = r.Mensagem;
            else
                StatusValidacao = r.Mensagem;
        }
        finally
        {
            Ocupado = false;
        }
    }

    private void AbrirDialogoEndereco()
    {
        var bg = Application.Current.TryFindResource("MainBgColor") as Brush ?? Brushes.Black;
        var fg = Application.Current.TryFindResource("TextPrimaryColor") as Brush ?? Brushes.White;
        var fgSec = Application.Current.TryFindResource("TextSecondaryColor") as Brush ?? Brushes.Gray;
        var primaryStyle = Application.Current.TryFindResource("PrimaryButtonStyle") as Style;
        var secondaryStyle = Application.Current.TryFindResource("SecondaryButtonStyle") as Style;

        var win = new Window
        {
            Title = "Informar endereço",
            Width = 460,
            Height = 470,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Application.Current.MainWindow,
            Background = bg,
            Foreground = fg
        };

        var root = new StackPanel { Margin = new Thickness(20) };

        root.Children.Add(new TextBlock { Text = "CEP", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var cepGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        cepGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cepGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var txtCep = new TextBox { Text = _cep, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetColumn(txtCep, 0);
        var btnCep = new Button { Content = "Buscar CEP", Style = secondaryStyle };
        Grid.SetColumn(btnCep, 1);
        cepGrid.Children.Add(txtCep);
        cepGrid.Children.Add(btnCep);
        root.Children.Add(cepGrid);

        var lblCepStatus = new TextBlock { Foreground = fgSec, FontSize = 11, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        root.Children.Add(lblCepStatus);

        root.Children.Add(new TextBlock { Text = "Logradouro (Rua / Av.)", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var txtLogradouro = new TextBox { Text = _logradouro, Margin = new Thickness(0, 0, 0, 10) };
        root.Children.Add(txtLogradouro);

        var numBairro = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        numBairro.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        numBairro.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var pNum = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        pNum.Children.Add(new TextBlock { Text = "Número", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var txtNumero = new TextBox { Text = _numero };
        pNum.Children.Add(txtNumero);
        Grid.SetColumn(pNum, 0);

        var pBai = new StackPanel();
        pBai.Children.Add(new TextBlock { Text = "Bairro", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var txtBairro = new TextBox { Text = _bairro };
        pBai.Children.Add(txtBairro);
        Grid.SetColumn(pBai, 1);
        numBairro.Children.Add(pNum);
        numBairro.Children.Add(pBai);
        root.Children.Add(numBairro);

        var cidUf = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        cidUf.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cidUf.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
        var pCid = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        pCid.Children.Add(new TextBlock { Text = "Cidade", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var txtCidade = new TextBox { Text = _cidade };
        pCid.Children.Add(txtCidade);
        Grid.SetColumn(pCid, 0);

        var pUf = new StackPanel();
        pUf.Children.Add(new TextBlock { Text = "UF", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var txtUf = new TextBox { Text = _uf, MaxLength = 2 };
        pUf.Children.Add(txtUf);
        Grid.SetColumn(pUf, 1);
        cidUf.Children.Add(pCid);
        cidUf.Children.Add(pUf);
        root.Children.Add(cidUf);

        root.Children.Add(new TextBlock { Text = "Complemento (opcional)", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var txtComp = new TextBox { Text = _complemento, Margin = new Thickness(0, 0, 0, 16) };
        root.Children.Add(txtComp);

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancelar = new Button { Content = "Cancelar", Style = secondaryStyle, Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        var btnSalvar = new Button { Content = "Salvar endereço", Style = primaryStyle, IsDefault = true };
        botoes.Children.Add(btnCancelar);
        botoes.Children.Add(btnSalvar);
        root.Children.Add(botoes);

        win.Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };

        btnCep.Click += async (_, _) =>
        {
            btnCep.IsEnabled = false;
            lblCepStatus.Text = "Consultando CEP...";
            try
            {
                var res = await _gov.ConsultarCepAsync(txtCep.Text);
                if (!res.Ok)
                {
                    lblCepStatus.Text = res.Erro ?? "CEP não encontrado.";
                    return;
                }
                if (!string.IsNullOrWhiteSpace(res.Logradouro)) txtLogradouro.Text = res.Logradouro;
                if (!string.IsNullOrWhiteSpace(res.Bairro)) txtBairro.Text = res.Bairro;
                if (!string.IsNullOrWhiteSpace(res.Cidade)) txtCidade.Text = res.Cidade;
                if (!string.IsNullOrWhiteSpace(res.Uf)) txtUf.Text = res.Uf;
                lblCepStatus.Text = "✓ Endereço preenchido pelo CEP.";
            }
            finally
            {
                btnCep.IsEnabled = true;
            }
        };

        btnSalvar.Click += (_, _) =>
        {
            var cepDig = new string((txtCep.Text ?? "").Where(char.IsDigit).ToArray());
            if (cepDig.Length != 8)
            {
                lblCepStatus.Text = "Informe um CEP válido com 8 dígitos.";
                return;
            }
            if (string.IsNullOrWhiteSpace(txtCidade.Text))
            {
                lblCepStatus.Text = "Informe a cidade.";
                return;
            }

            _cep = cepDig;
            _logradouro = txtLogradouro.Text.Trim();
            _numero = txtNumero.Text.Trim();
            _bairro = txtBairro.Text.Trim();
            _cidade = txtCidade.Text.Trim();
            _uf = txtUf.Text.Trim().ToUpperInvariant();
            _complemento = txtComp.Text.Trim();
            OnPropertyChanged(nameof(EnderecoResumo));
            win.DialogResult = true;
            win.Close();
        };

        win.ShowDialog();
    }

    private async Task CadastrarAsync()
    {
        Erro = "";
        StatusValidacao = "";

        if (string.IsNullOrWhiteSpace(Telefone))
        {
            Erro = "Informe o telefone.";
            return;
        }
        if (string.IsNullOrWhiteSpace(_cidade) || string.IsNullOrWhiteSpace(_cep))
        {
            Erro = "Informe seu endereço clicando em \"📍 Informar endereço\".";
            return;
        }
        if (Pin.Length < 4 || Pin.Length > 6 || !Pin.All(char.IsDigit))
        {
            Erro = "O PIN deve ter de 4 a 6 dígitos numéricos.";
            return;
        }
        if (Pin != ConfirmarPin)
        {
            Erro = "Os PINs não conferem.";
            return;
        }

        Ocupado = true;
        try
        {
            var (usuario, logKey, erro) = await _auth.CadastroAsync(
                Papel, Nome, CpfCnpj, DataNascimento, Pin, Telefone, null,
                _cidade, _cep, _logradouro, _numero, _bairro, _uf, _complemento);

            if (usuario is null)
            {
                Erro = erro ?? "Não foi possível criar a conta.";
                return;
            }

            Session.Iniciar(usuario, logKey);
            CadastroSucesso?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Erro = $"Falha ao cadastrar: {ex.Message}";
        }
        finally
        {
            Ocupado = false;
        }
    }
}
