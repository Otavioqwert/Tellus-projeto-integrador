using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Models;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class FeedViewModel : ViewModelBase, IAtualizavel
{
    private readonly DbService _db = new();

    private List<Publicacao> _todas = new();
    private string _filtro = "";
    private string _tipoFiltro = "";
    private bool _carregando;
    private string _erro = "";

    public ObservableCollection<Publicacao> Publicacoes { get; } = new();

    public string Filtro
    {
        get => _filtro;
        set
        {
            if (SetProperty(ref _filtro, value)) AplicarFiltro();
        }
    }

    public string TipoFiltro
    {
        get => _tipoFiltro;
        set
        {
            if (SetProperty(ref _tipoFiltro, value)) _ = CarregarAsync();
        }
    }

    public bool Carregando
    {
        get => _carregando;
        set
        {
            if (SetProperty(ref _carregando, value))
                CommandManager.InvalidateRequerySuggested();
        }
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
    public bool ListaVazia => !Carregando && Publicacoes.Count == 0;

    public string ContagemTexto => Publicacoes.Count == 1
        ? "1 publicação"
        : $"{Publicacoes.Count} publicações";

    public ICommand AtualizarCommand { get; }
    public ICommand FiltroTodosCommand { get; }
    public ICommand FiltroOrdensCommand { get; }
    public ICommand FiltroServicosCommand { get; }
    public ICommand ProporCommand { get; }

    public FeedViewModel()
    {
        AtualizarCommand      = new RelayCommand(async _ => await CarregarAsync(), _ => !Carregando);
        FiltroTodosCommand    = new RelayCommand(_ => TipoFiltro = "", _ => !Carregando);
        FiltroOrdensCommand   = new RelayCommand(_ => TipoFiltro = "ordem", _ => !Carregando);
        FiltroServicosCommand = new RelayCommand(_ => TipoFiltro = "servico", _ => !Carregando);
        ProporCommand         = new RelayCommand(async p => await ProporAsync(p as Publicacao), p => !Carregando && p is Publicacao pub && pub.PodePropor);

        _ = CarregarAsync();
    }

    public async Task CarregarAsync()
    {
        if (Carregando) return;
        Carregando = true;
        Erro = "";
        try
        {
            var userId = Session.UsuarioAtual?.Id ?? 0;
            var tipo = string.IsNullOrWhiteSpace(TipoFiltro) ? null : TipoFiltro;
            _todas = await _db.ListarFeedAsync(tipo, userId);
            AplicarFiltro();
        }
        catch (Exception ex)
        {
            Erro = $"Falha ao carregar o feed: {ex.Message}";
        }
        finally
        {
            Carregando = false;
            OnPropertyChanged(nameof(ListaVazia));
        }
    }

    public void Atualizar() => _ = CarregarAsync();

    private void AplicarFiltro()
    {
        var termo = (_filtro ?? "").Trim().ToLowerInvariant();
        var meuId = Session.UsuarioAtual?.Id ?? 0;

        Publicacoes.Clear();
        foreach (var p in _todas)
        {
            if (p.CriadorId == meuId) continue;

            if (termo.Length == 0 ||
                p.Titulo.ToLowerInvariant().Contains(termo) ||
                p.Descricao.ToLowerInvariant().Contains(termo) ||
                p.Cidade.ToLowerInvariant().Contains(termo))
            {
                Publicacoes.Add(p);
            }
        }

        OnPropertyChanged(nameof(ContagemTexto));
        OnPropertyChanged(nameof(ListaVazia));
    }

    private async Task ProporAsync(Publicacao? p)
    {
        if (p is null || Session.UsuarioAtual is null) return;
        if (!p.PodePropor)
        {
            Erro = "Você já enviou uma proposta para esta publicação.";
            return;
        }

        var (confirmado, valor, mensagem) = AbrirDialogoProposta(p);
        if (!confirmado) return;

        try
        {
            await _db.ProporAcordoAsync(p.Id, Session.UsuarioAtual.Id, valor, mensagem);

            MessageBox.Show(
                "🤝 Proposta enviada!",
                "Tellus",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            await CarregarAsync();
        }
        catch (Exception ex)
        {
            if (ex.Message.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase) ||
                ex.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
            {
                Erro = "Você já propôs nesta publicação.";
                return;
            }
            Erro = $"Falha: {ex.Message}";
        }
    }

    private static (bool confirmado, decimal? valor, string? mensagem) AbrirDialogoProposta(Publicacao p)
    {
        var bg = Application.Current.TryFindResource("MainBgColor") as Brush ?? Brushes.Black;
        var fg = Application.Current.TryFindResource("TextPrimaryColor") as Brush ?? Brushes.White;
        var fgSec = Application.Current.TryFindResource("TextSecondaryColor") as Brush ?? Brushes.Gray;
        var primaryStyle = Application.Current.TryFindResource("PrimaryButtonStyle") as Style;
        var secondaryStyle = Application.Current.TryFindResource("SecondaryButtonStyle") as Style;

        var win = new Window
        {
            Title = $"Propor em: {p.Titulo}",
            Width = 430,
            Height = 305,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Application.Current.MainWindow,
            Background = bg,
            Foreground = fg
        };

        var painel = new StackPanel { Margin = new Thickness(18) };
        painel.Children.Add(new TextBlock { Text = "Valor proposto (R$, opcional):", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var txtValor = new TextBox
        {
            Text = p.PrecoSugerido.HasValue ? p.PrecoSugerido.Value.ToString("0.00", CultureInfo.GetCultureInfo("pt-BR")) : "",
            Margin = new Thickness(0, 0, 0, 12),
            Padding = new Thickness(8, 6, 8, 6)
        };
        painel.Children.Add(txtValor);

        painel.Children.Add(new TextBlock { Text = "Mensagem (opcional):", Foreground = fgSec, FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        var txtMsg = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 76,
            Margin = new Thickness(0, 0, 0, 14),
            Padding = new Thickness(8, 6, 8, 6)
        };
        painel.Children.Add(txtMsg);

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancelar = new Button { Content = "Cancelar", Style = secondaryStyle, Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        var btnEnviar = new Button { Content = "Enviar proposta", Style = primaryStyle, IsDefault = true };
        botoes.Children.Add(btnCancelar);
        botoes.Children.Add(btnEnviar);
        painel.Children.Add(botoes);

        win.Content = painel;

        decimal? valorFinal = null;
        btnEnviar.Click += (_, _) =>
        {
            var bruto = txtValor.Text.Replace("R$", "").Replace(".", "").Replace(",", ".").Trim();
            if (!string.IsNullOrWhiteSpace(bruto))
            {
                if (!decimal.TryParse(bruto, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) || parsed < 0)
                {
                    MessageBox.Show("Valor inválido.", "Tellus", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                valorFinal = parsed;
            }
            win.DialogResult = true;
            win.Close();
        };

        var ok = win.ShowDialog() == true;
        return ok
            ? (true, valorFinal, string.IsNullOrWhiteSpace(txtMsg.Text) ? null : txtMsg.Text.Trim())
            : (false, null, null);
    }
}
