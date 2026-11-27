using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Models;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class MeusAcordosViewModel : ViewModelBase, IAtualizavel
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

    public ObservableCollection<Acordo> Acordos { get; } = new();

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
    public bool ListaVazia => !Carregando && Acordos.Count == 0;

    public ICommand AtualizarCommand { get; }
    public ICommand AceitarCommand { get; }
    public ICommand RecusarCommand { get; }
    public ICommand ConcluirCommand { get; }
    public ICommand CancelarCommand { get; }

    public MeusAcordosViewModel()
    {
        AtualizarCommand = new RelayCommand(async _ => await CarregarAsync());
        AceitarCommand   = new RelayCommand(async p => await MudarStatusAsync(p as Acordo, "aceito"));
        RecusarCommand   = new RelayCommand(async p => await MudarStatusAsync(p as Acordo, "recusado"));
        ConcluirCommand  = new RelayCommand(async p => await MudarStatusAsync(p as Acordo, "concluido"));
        CancelarCommand  = new RelayCommand(async p => await MudarStatusAsync(p as Acordo, "cancelado"));

        _ = CarregarAsync();
    }

    public async Task CarregarAsync()
    {
        Carregando = true;
        Erro = "";
        try
        {
            var userId = Session.UsuarioAtual!.Id;
            var saida = await _db.LerTabelaJsonAsync($"--meus-acordos {userId}");

            Acordos.Clear();
            if (saida.RootElement.TryGetProperty("acordos", out var arr))
            {
                foreach (var el in arr.EnumerateArray())
                {
                    var a = JsonSerializer.Deserialize<Acordo>(el.GetRawText(), _json);
                    if (a is not null) Acordos.Add(a);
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

    private async Task MudarStatusAsync(Acordo? a, string novoStatus)
    {
        if (a is null) return;

        var r = MessageBox.Show(
            $"Mudar status para \"{novoStatus}\"?",
            "Tellus",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (r != MessageBoxResult.Yes) return;

        try
        {
            await _db.EscreverAsync(
                "acordos", "update",
                new Dictionary<string, object?> { ["status"] = novoStatus },
                new Dictionary<string, object?> { ["id"] = a.Id });

            // Se aceito, marca a publicação como contratada
            if (novoStatus == "aceito")
            {
                await _db.EscreverAsync(
                    "publicacoes", "update",
                    new Dictionary<string, object?> { ["status"] = "contratada" },
                    new Dictionary<string, object?> { ["id"] = a.PublicacaoId });
            }
            else if (novoStatus == "concluido")
            {
                await _db.EscreverAsync(
                    "publicacoes", "update",
                    new Dictionary<string, object?> { ["status"] = "concluida" },
                    new Dictionary<string, object?> { ["id"] = a.PublicacaoId });
            }

            await CarregarAsync();
        }
        catch (Exception ex)
        {
            Erro = $"Falha: {ex.Message}";
        }
    }
}