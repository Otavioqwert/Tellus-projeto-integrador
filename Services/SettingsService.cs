
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Tellus.Desktop.Services;

public class SettingsService
{
    private readonly string _caminhoArquivo;

    private const string CorPadrao = "#2E7D32";

    public string TemaAtual { get; private set; } = "Escuro";

    public string CorDestaque { get; private set; } = CorPadrao;

    public SettingsService()
    {
        string pasta = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Tellus");

        Directory.CreateDirectory(pasta);

        _caminhoArquivo = Path.Combine(pasta, "configuracoes.json");
    }

    public void Carregar()
    {
        try
        {
            if (!File.Exists(_caminhoArquivo))
            {
                TemaAtual = "Escuro";
                CorDestaque = CorPadrao;
                return;
            }

            string json = File.ReadAllText(_caminhoArquivo);

            var preferencias = JsonSerializer.Deserialize<Preferencias>(json);

            TemaAtual = preferencias?.Tema == "Claro"
                ? "Claro"
                : "Escuro";

            CorDestaque = CorValida(preferencias?.CorDestaque)
                ? preferencias!.CorDestaque!
                : CorPadrao;
        }
        catch
        {
            TemaAtual = "Escuro";
            CorDestaque = CorPadrao;
        }
    }

    public void SalvarTema(string tema)
    {
        TemaAtual = tema == "Claro" ? "Claro" : "Escuro";

        SalvarPreferencias();
    }

    public void SalvarCorDestaque(string cor)
    {
        if (!CorValida(cor))
            return;

        CorDestaque = cor.ToUpperInvariant();

        SalvarPreferencias();
        AplicarCorDestaque();
    }

    private void SalvarPreferencias()
    {
        try
        {
            var preferencias = new Preferencias
            {
                Tema = TemaAtual,
                CorDestaque = CorDestaque
            };

            string json = JsonSerializer.Serialize(
                preferencias,
                new JsonSerializerOptions
                {
                    WriteIndented = true
                });

            File.WriteAllText(_caminhoArquivo, json);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Não foi possível salvar as configurações:\n\n{ex.Message}",
                "Tellus",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    // Aplica o tema com uma transição suave.
    public void AplicarTema()
    {
        var aplicacao = Application.Current;

        if (aplicacao == null)
            return;

        var janela = aplicacao.MainWindow;

        // Na inicialização, aplica o tema sem animação.
        if (janela == null || !janela.IsLoaded)
        {
            AplicarTemaImediatamente();
            return;
        }

        // Interrompe uma possível animação anterior.
        janela.BeginAnimation(Window.OpacityProperty, null);
        janela.Opacity = 1;

        // Primeira parte: reduz suavemente a opacidade.
        var animacaoSaida = new DoubleAnimation
        {
            From = 1,
            To = 0.86,
            Duration = TimeSpan.FromMilliseconds(80),
            EasingFunction = new CubicEase
            {
                EasingMode = EasingMode.EaseOut
            },
            FillBehavior = FillBehavior.HoldEnd
        };

        animacaoSaida.Completed += (sender, args) =>
        {
            // Troca o tema enquanto a janela está suavemente atenuada.
            AplicarTemaImediatamente();

            // Segunda parte: retorna à opacidade normal.
            var animacaoEntrada = new DoubleAnimation
            {
                From = 0.86,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(130),
                EasingFunction = new CubicEase
                {
                    EasingMode = EasingMode.EaseOut
                },
                FillBehavior = FillBehavior.Stop
            };

            janela.BeginAnimation(
                Window.OpacityProperty,
                animacaoEntrada);
        };

        janela.BeginAnimation(
            Window.OpacityProperty,
            animacaoSaida);
    }

    // Aplica os recursos do tema sem animação.
    private void AplicarTemaImediatamente()
    {
        var aplicacao = Application.Current;

        if (aplicacao == null)
            return;

        string arquivoTema = TemaAtual == "Claro"
            ? "TellusLight.xaml"
            : "TellusDark.xaml";

        var dicionarios = aplicacao.Resources.MergedDictionaries;

        for (int i = dicionarios.Count - 1; i >= 0; i--)
        {
            string? origem = dicionarios[i].Source?.OriginalString;

            if (origem != null &&
                (origem.Contains("TellusDark.xaml") ||
                 origem.Contains("TellusLight.xaml")))
            {
                dicionarios.RemoveAt(i);
            }
        }

        dicionarios.Insert(0, new ResourceDictionary
        {
            Source = new Uri(
                $"/Tellus.Desktop;component/Styles/{arquivoTema}",
                UriKind.Relative)
        });

        AplicarCorDestaque();
    }

    public void AplicarCorDestaque()
    {
        var aplicacao = Application.Current;

        if (aplicacao == null || !CorValida(CorDestaque))
            return;

        var cor = (Color)ColorConverter.ConvertFromString(CorDestaque);

        aplicacao.Resources["AccentColor"] =
            new SolidColorBrush(cor);

        aplicacao.Resources["AccentHoverColor"] =
            new SolidColorBrush(EscurecerCor(cor));
    }

    private static Color EscurecerCor(Color cor)
    {
        return Color.FromRgb(
            (byte)(cor.R * 0.8),
            (byte)(cor.G * 0.8),
            (byte)(cor.B * 0.8));
    }

    private static bool CorValida(string? cor)
    {
        if (string.IsNullOrWhiteSpace(cor))
            return false;

        try
        {
            if (cor.Length != 7 || !cor.StartsWith("#"))
                return false;

            ColorConverter.ConvertFromString(cor);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void RestaurarPadrao()
    {
        TemaAtual = "Escuro";
        CorDestaque = CorPadrao;

        SalvarPreferencias();
        AplicarTema();
    }

    private class Preferencias
    {
        public string Tema { get; set; } = "Escuro";

        public string CorDestaque { get; set; } = CorPadrao;
    }
}
