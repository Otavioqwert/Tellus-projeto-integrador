using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Models;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class FeedViewModel : ViewModelBase, IAtualizavel
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonIntBoolConverter() }
    };

    private readonly DbService _db = new();

    private List<Publicacao> _todas = new();
    private string _filtro = "";
    private string _tipoFiltro = "";     // "" = todos | "ordem" | "servico"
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
        AtualizarCommand       = new RelayCommand(async _ => await CarregarAsync());
        FiltroTodosCommand     = new RelayCommand(_ => TipoFiltro = "");
        FiltroOrdensCommand    = new RelayCommand(_ => TipoFiltro = "ordem");
        FiltroServicosCommand  = new RelayCommand(_ => TipoFiltro = "servico");
        ProporCommand          = new RelayCommand(async p => await ProporAsync(p as Publicacao));

        _ = CarregarAsync();
    }

    public async Task CarregarAsync()
    {
        Carregando = true;
        Erro = "";
        try
        {
            var userId = Session.UsuarioAtual?.Id ?? 0;
var tipo = string.IsNullOrWhiteSpace(TipoFiltro) ? "-" : TipoFiltro;
var args = $"--feed {tipo} - {userId}";

            var saida = await _db.LerTabelaJsonAsync(args);

            var lista = new List<Publicacao>();
            if (saida.RootElement.TryGetProperty("publicacoes", out var arr))
            {
                foreach (var el in arr.EnumerateArray())
                {
                    var p = JsonSerializer.Deserialize<Publicacao>(el.GetRawText(), _json);
                    if (p is not null) lista.Add(p);
                }
            }

            _todas = lista;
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
            // Não mostra as minhas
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
        if (p is null) return;

        var mensagem = Microsoft.VisualBasic.Interaction.InputBox(
            "Mensagem (opcional):",
            $"Propor em: {p.Titulo}",
            "");

        // InputBox cancela com string vazia — vamos aceitar vazio como "sem mensagem"
        var dados = new Dictionary<string, object?>
        {
            ["publicacao_id"] = p.Id,
            ["proponente_id"] = Session.UsuarioAtual!.Id,
            ["valor_proposto"] = p.PrecoSugerido,
            ["mensagem"] = string.IsNullOrWhiteSpace(mensagem) ? null : mensagem.Trim(),
            ["status"] = "proposto"
        };

        try
        {
            var r = await _db.EscreverAsync("acordos", "insert", dados);
            if (!r.Ok)
            {
                Erro = "Não foi possível registrar a proposta.";
                return;
            }

            // Publicação vai pra em_negociacao
            await _db.EscreverAsync(
                "publicacoes", "update",
                new Dictionary<string, object?> { ["status"] = "em_negociacao", ["__autor_id"] = Session.UsuarioAtual!.Id },
                new Dictionary<string, object?> { ["id"] = p.Id });

            MessageBox.Show(
                "🤝 Proposta enviada!",
                "Tellus",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            await CarregarAsync();
        }
        catch (Exception ex)
        {
            // Se UNIQUE(publicacao_id, proponente_id) bater, cai aqui
            if (ex.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
            {
                Erro = "Você já propôs nesta publicação.";
                return;
            }
            Erro = $"Falha: {ex.Message}";
        }
    }
}