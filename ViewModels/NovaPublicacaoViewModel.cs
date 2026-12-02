using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Models;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class NovaPublicacaoViewModel : ViewModelBase
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonIntBoolConverter() }
    };

    private readonly DbService _db = new();
    private readonly CanalService _canalSvc = new();
    private readonly SyncService _sync = new();

    public ObservableCollection<Categoria> Categorias { get; } = new();

    private string _tipo = "ordem";
    private string _titulo = "";
    private string _descricao = "";
    private Categoria? _categoriaSelecionada;
    private string _cidade = "";
    private string _cep = "";
    private DateTime? _prazo;
    private string _precoTexto = "";
    private bool _salvando;
    private string _erro = "";

    public event EventHandler? Publicado;

    public string Tipo
    {
        get => _tipo;
        set
        {
            if (SetProperty(ref _tipo, value))
            {
                OnPropertyChanged(nameof(EhOrdem));
                OnPropertyChanged(nameof(EhServico));
                OnPropertyChanged(nameof(TituloJanela));
            }
        }
    }

    public bool EhOrdem   => Tipo == "ordem";
    public bool EhServico => Tipo == "servico";

    public string TituloJanela => EhOrdem
        ? "🔎 Nova Ordem — o que você precisa?"
        : "🛠️ Novo Serviço — o que você oferece?";

    public string Titulo
    {
        get => _titulo;
        set => SetProperty(ref _titulo, value);
    }

    public string Descricao
    {
        get => _descricao;
        set => SetProperty(ref _descricao, value);
    }

    public Categoria? CategoriaSelecionada
    {
        get => _categoriaSelecionada;
        set => SetProperty(ref _categoriaSelecionada, value);
    }

    public string Cidade
    {
        get => _cidade;
        set => SetProperty(ref _cidade, value);
    }

    public string Cep
    {
        get => _cep;
        set => SetProperty(ref _cep, value);
    }

    public DateTime? Prazo
    {
        get => _prazo;
        set => SetProperty(ref _prazo, value);
    }

    public string PrecoTexto
    {
        get => _precoTexto;
        set => SetProperty(ref _precoTexto, value);
    }

    public bool Salvando
    {
        get => _salvando;
        set
        {
            if (SetProperty(ref _salvando, value))
                OnPropertyChanged(nameof(PodeSalvar));
        }
    }

    public bool PodeSalvar => !Salvando;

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

    public ICommand SalvarCommand { get; }
    public ICommand MarcarOrdemCommand { get; }
    public ICommand MarcarServicoCommand { get; }

    public NovaPublicacaoViewModel()
    {
        SalvarCommand        = new RelayCommand(async _ => await SalvarAsync(), _ => PodeSalvar);
        MarcarOrdemCommand   = new RelayCommand(_ => Tipo = "ordem");
        MarcarServicoCommand = new RelayCommand(_ => Tipo = "servico");

        Cidade = Session.UsuarioAtual?.Cidade ?? "";
        Cep    = Session.UsuarioAtual?.Cep ?? "";

        _ = CarregarCategoriasAsync();
    }

    private async Task CarregarCategoriasAsync()
    {
        try
        {
            var saida = await _db.LerTabelaJsonAsync("--categorias");

            Categorias.Clear();
            if (saida.RootElement.TryGetProperty("categorias", out var arr))
            {
                foreach (var el in arr.EnumerateArray())
                {
                    var c = JsonSerializer.Deserialize<Categoria>(el.GetRawText(), _json);
                    if (c is not null) Categorias.Add(c);
                }
            }
        }
        catch (Exception ex)
        {
            Erro = $"Falha ao carregar categorias: {ex.Message}";
        }
    }

    private async Task SalvarAsync()
    {
        Erro = "";

        if (string.IsNullOrWhiteSpace(Titulo))
        {
            Erro = "Informe um título.";
            return;
        }
        if (string.IsNullOrWhiteSpace(Descricao))
        {
            Erro = "Descreva a publicação.";
            return;
        }
        if (string.IsNullOrWhiteSpace(Cidade))
        {
            Erro = "Informe a cidade.";
            return;
        }

        decimal? preco = null;
        if (!string.IsNullOrWhiteSpace(PrecoTexto))
        {
            var limpo = PrecoTexto.Replace("R$", "").Replace(".", "").Replace(",", ".").Trim();
            if (decimal.TryParse(limpo, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var p))
                preco = p;
            else
            {
                Erro = "Preço inválido. Use um número como 150 ou 150,50.";
                return;
            }
        }

        var dados = new Dictionary<string, object?>
        {
            ["criador_id"]     = Session.UsuarioAtual!.Id,
            ["tipo"]           = Tipo,
            ["titulo"]         = Titulo.Trim(),
            ["descricao"]      = Descricao.Trim(),
            ["categoria_id"]   = CategoriaSelecionada?.Id,
            ["cidade"]         = Cidade.Trim(),
            ["cep"]            = string.IsNullOrWhiteSpace(Cep) ? null : new string(Cep.Where(char.IsDigit).ToArray()),
            ["prazo"]          = Prazo?.ToString("yyyy-MM-dd"),
            ["preco_sugerido"] = preco,
            ["status"]         = "aberta"
        };

        Salvando = true;
        try
        {
            // 1. Salva local
            var r = await _db.EscreverAsync("publicacoes", "insert", dados);
            if (!r.Ok || r.Id is null)
            {
                Erro = "Não foi possível publicar.";
                return;
            }

            // 2. Publica no canal padrão (best-effort)
            var canalInfo = await PublicarNoCanalAsync(r.Id.Value);

            MessageBox.Show(
                $"Publicação criada (ID {r.Id}).{canalInfo}",
                "Tellus",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            Limpar();
            Publicado?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Erro = $"Falha ao publicar: {ex.Message}";
        }
        finally
        {
            Salvando = false;
        }
    }

    /// <summary>
    /// Publica no canal padrão. Não trava o fluxo se falhar.
    /// Devolve um texto pra anexar na mensagem de sucesso.
    /// </summary>
    private async Task<string> PublicarNoCanalAsync(long publicacaoId)
    {
        try
        {
            var canal = _canalSvc.LerCanais().FirstOrDefault(c => c.Ativo);
            if (canal is null)
                return "\n\n⚠️ Nenhum canal ativo — ficou só local.";

            var r = await _sync.PublicarAsync(canal.Url, publicacaoId);

            return r.Ok
                ? $"\n\n🌐 Publicado no canal \"{canal.Nome}\"."
                : $"\n\n⚠️ Canal \"{canal.Nome}\" não respondeu. Sincronize depois.";
        }
        catch
        {
            return "\n\n⚠️ Não foi possível publicar no canal agora.";
        }
    }

    private void Limpar()
    {
        Titulo = "";
        Descricao = "";
        CategoriaSelecionada = null;
        Prazo = null;
        PrecoTexto = "";
    }
}