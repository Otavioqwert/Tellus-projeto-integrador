using System.Windows;
using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class MainViewModel : ViewModelBase
{
    private readonly DbService _db = new();
    private readonly CanalService _canalSvc = new();
    private readonly SyncService _sync = new();

    private ViewModelBase? _currentViewModel;
    private string _tituloAtual = "Feed";
    private bool _ocupado;

    public ViewModelBase? CurrentViewModel
    {
        get => _currentViewModel;
        set => SetProperty(ref _currentViewModel, value);
    }

    public string TituloAtual
    {
        get => _tituloAtual;
        set => SetProperty(ref _tituloAtual, value);
    }

    public bool Ocupado
    {
        get => _ocupado;
        set
        {
            if (SetProperty(ref _ocupado, value))
                OnPropertyChanged(nameof(NaoOcupado));
        }
    }

    public bool NaoOcupado => !Ocupado;

    public string NomeUsuario => Session.UsuarioAtual?.Nome ?? "";
    public bool EhUser     => Session.UsuarioAtual?.EhUser ?? false;
    public bool EhVendedor => Session.UsuarioAtual?.EhVendedor ?? false;

    public ICommand NavigateCommand { get; }
    public ICommand AtualizarCommand { get; }
    public ICommand ExportarCommand { get; }
    public ICommand ImportarCommand { get; }
    public ICommand SincronizarCommand { get; }
    public ICommand LogoutCommand { get; }

    public MainViewModel()
    {
        NavigateCommand    = new RelayCommand(ExecutarNavegacao);
        AtualizarCommand   = new RelayCommand(async _ => await ExecutarAtualizacaoAsync(), _ => NaoOcupado);
        ExportarCommand    = new RelayCommand(async _ => await ExecutarExportacaoAsync(), _ => NaoOcupado);
        ImportarCommand    = new RelayCommand(async _ => await ExecutarImportacaoAsync(), _ => NaoOcupado);
        SincronizarCommand = new RelayCommand(async _ => await ExecutarSincronizacaoAsync(), _ => NaoOcupado);
        LogoutCommand      = new RelayCommand(_ => ExecutarLogout());

        Navegar("Feed");
    }

    private void ExecutarNavegacao(object? parameter)
    {
        if (parameter is string destino)
            Navegar(destino);
    }

    private void Navegar(string destino)
    {
        CurrentViewModel = destino switch
        {
            "Perfil"            => new PerfilViewModel(),
            "Feed"              => new FeedViewModel(),
            "MinhasPublicacoes" => new MinhasPublicacoesViewModel(),
            "NovaPublicacao"    => new NovaPublicacaoViewModel(),
            "MeusAcordos"       => new MeusAcordosViewModel(),
            _                   => new PlaceholderViewModel(destino)
        };

        TituloAtual = destino switch
        {
            "Feed"              => "📋 Feed",
            "MinhasPublicacoes" => "📦 Minhas Publicações",
            "NovaPublicacao"    => "➕ Nova Publicação",
            "MeusAcordos"       => "🤝 Meus Acordos",
            "Perfil"            => "👤 Perfil",
            _                   => destino
        };
    }

    private async Task ExecutarAtualizacaoAsync()
    {
        Ocupado = true;
        try
        {
            await _db.AtualizarAplicacaoAsync();
            if (CurrentViewModel is IAtualizavel at) at.Atualizar();

            MessageBox.Show("Dados atualizados com sucesso.", "Tellus",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Falha ao atualizar:\n\n{ex.Message}", "Tellus",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { Ocupado = false; }
    }

    // ---------------------------------------------------------
    // 📡 SINCRONIZAR — publica todas as publicações pendentes no canal
    // ---------------------------------------------------------
    private async Task ExecutarSincronizacaoAsync()
    {
        var usuario = Session.UsuarioAtual;
        if (usuario is null) return;

        var canal = _canalSvc.LerCanais().FirstOrDefault(c => c.Ativo);
        if (canal is null)
        {
            MessageBox.Show(
                "Nenhum canal ativo. Verifique sua configuração.",
                "Sincronizar", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Ocupado = true;
        try
        {
            var (ok, falhas, erros) = await _sync.SincronizarPendentesAsync(
                canal.Url, usuario.Id);

            if (ok == 0 && falhas == 0)
            {
                MessageBox.Show(
                    "Tudo já está sincronizado. Nada pra publicar.",
                    "Sincronizar",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var msg = $"Canal: {canal.Nome}\n\n";
            msg += $"✅ {ok} publicações enviadas";
            if (falhas > 0) msg += $"\n❌ {falhas} falharam";

            if (erros.Count > 0)
            {
                msg += "\n\nErros:";
                foreach (var e in erros.Take(5))
                    msg += $"\n• {e}";
                if (erros.Count > 5)
                    msg += $"\n... e mais {erros.Count - 5}.";
            }

            MessageBox.Show(msg, "Sincronizar",
                MessageBoxButton.OK,
                falhas > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);

            if (CurrentViewModel is IAtualizavel at) at.Atualizar();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Falha na sincronização:\n\n{ex.Message}",
                "Sincronizar", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { Ocupado = false; }
    }

    private async Task ExecutarExportacaoAsync()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JSON (*.json)|*.json",
            FileName = $"tellus-export-{DateTime.Now:yyyyMMdd-HHmmss}.json"
        };
        if (dlg.ShowDialog() != true) return;

        Ocupado = true;
        try
        {
            var caminho = await _db.ExportarAsync(dlg.FileName);
            MessageBox.Show($"Exportação concluída.\n\n{caminho}", "Exportar",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Falha na exportação:\n\n{ex.Message}", "Exportar",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { Ocupado = false; }
    }

    private async Task ExecutarImportacaoAsync()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "JSON (*.json)|*.json",
            FileName = "tellus-export.json"
        };
        if (dlg.ShowDialog() != true) return;

        Ocupado = true;
        try
        {
            var r = await _db.ImportarAsync(dlg.FileName);

            var linhas = r.Tabelas
                .Select(kv => $"{kv.Key}:  +{kv.Value.Inseridos}  ~{kv.Value.Atualizados}  ={kv.Value.Ignorados}")
                .ToArray();

            MessageBox.Show(
                $"Importado de: {r.Origem}\n\n" +
                $"(+ inseridos, ~ atualizados, = ignorados)\n\n" +
                string.Join("\n", linhas),
                "Importar", MessageBoxButton.OK, MessageBoxImage.Information);

            if (CurrentViewModel is IAtualizavel at) at.Atualizar();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Falha na importação:\n\n{ex.Message}", "Importar",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { Ocupado = false; }
    }

    private void ExecutarLogout()
    {
        var r = MessageBox.Show("Deseja sair da conta?", "Tellus",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (r != MessageBoxResult.Yes) return;

        Session.Encerrar();

        var login = new LoginWindow();
        Application.Current.MainWindow = login;
        login.Show();

        foreach (Window w in Application.Current.Windows)
        {
            if (w is MainWindow main) { main.Close(); break; }
        }
    }
}

public interface IAtualizavel
{
    void Atualizar();
}