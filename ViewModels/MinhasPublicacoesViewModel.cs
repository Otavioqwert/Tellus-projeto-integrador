using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Models;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class MinhasPublicacoesViewModel : ViewModelBase, IAtualizavel
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonIntBoolConverter() }
    };

    private readonly DbService _db = new();
    private bool _carregando;
    private string _erro = "";

    public ObservableCollection<Publicacao> Publicacoes { get; } = new();

    public bool Carregando
    {
        get => _carregando;
        set => SetProperty(ref _carregando, value);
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

    public ICommand AtualizarCommand { get; }
    public ICommand CancelarCommand { get; }

    public MinhasPublicacoesViewModel()
    {
        AtualizarCommand = new RelayCommand(async _ => await CarregarAsync());
        CancelarCommand  = new RelayCommand(async p => await CancelarAsync(p as Publicacao));
        _ = CarregarAsync();
    }

    public async Task CarregarAsync()
    {
        Carregando = true;
        Erro = "";
        try
        {
            var userId = Session.UsuarioAtual!.Id;
            var saida = await _db.LerTabelaJsonAsync($"--minhas-publicacoes {userId}");

            Publicacoes.Clear();
            if (saida.RootElement.TryGetProperty("publicacoes", out var arr))
            {
                foreach (var el in arr.EnumerateArray())
                {
                    var p = JsonSerializer.Deserialize<Publicacao>(el.GetRawText(), _json);
                    if (p is not null) Publicacoes.Add(p);
                }
            }
        }
        catch (Exception ex)
        {
            Erro = $"Falha ao carregar: {ex.Message}";
        }
        finally
        {
            Carregando = false;
            OnPropertyChanged(nameof(ListaVazia));
        }
    }

    public void Atualizar() => _ = CarregarAsync();

    private async Task CancelarAsync(Publicacao? p)
    {
        if (p is null) return;

        var r = MessageBox.Show(
            $"Cancelar \"{p.Titulo}\"?",
            "Tellus",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (r != MessageBoxResult.Yes) return;

        try
        {
            await _db.EscreverAsync(
                "publicacoes", "update",
                new Dictionary<string, object?>
                {
                    ["status"] = "cancelada",
                    ["__autor_id"] = Session.UsuarioAtual!.Id
                },
                new Dictionary<string, object?> { ["id"] = p.Id });

            await CarregarAsync();
        }
        catch (Exception ex)
        {
            Erro = $"Falha ao cancelar: {ex.Message}";
        }
    }
}