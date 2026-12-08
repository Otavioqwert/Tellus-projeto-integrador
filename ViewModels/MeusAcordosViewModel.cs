using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Models;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class MeusAcordosViewModel : ViewModelBase, IAtualizavel
{
    private readonly DbService _db = new();
    private bool _carregando;
    private string _erro = "";

    public ObservableCollection<Acordo> Acordos { get; } = new();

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
    public bool ListaVazia => !Carregando && Acordos.Count == 0;

    public ICommand AtualizarCommand { get; }
    public ICommand AceitarCommand { get; }
    public ICommand RecusarCommand { get; }
    public ICommand ConcluirCommand { get; }
    public ICommand CancelarCommand { get; }

    public MeusAcordosViewModel()
    {
        AtualizarCommand = new RelayCommand(async _ => await CarregarAsync(), _ => !Carregando);
        AceitarCommand   = new RelayCommand(async p => await MudarStatusAsync(p as Acordo, "aceito"), p => !Carregando && p is Acordo a && a.PodeAceitar);
        RecusarCommand   = new RelayCommand(async p => await MudarStatusAsync(p as Acordo, "recusado"), p => !Carregando && p is Acordo a && a.PodeRecusar);
        ConcluirCommand  = new RelayCommand(async p => await MudarStatusAsync(p as Acordo, "concluido"), p => !Carregando && p is Acordo a && a.PodeConcluir);
        CancelarCommand  = new RelayCommand(async p => await MudarStatusAsync(p as Acordo, "cancelado"), p => !Carregando && p is Acordo a && a.PodeCancelar);

        _ = CarregarAsync();
    }

    public async Task CarregarAsync()
    {
        if (Carregando) return;
        Carregando = true;
        Erro = "";
        try
        {
            var userId = Session.UsuarioAtual!.Id;
            var itens = await _db.ListarMeusAcordosAsync(userId);
            Acordos.Clear();
            foreach (var a in itens) Acordos.Add(a);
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
        if (a is null || Session.UsuarioAtual is null) return;

        var r = MessageBox.Show(
            $"Mudar status para \"{novoStatus}\"?",
            "Tellus",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (r != MessageBoxResult.Yes) return;

        try
        {
            await _db.MudarStatusAcordoAsync(a.Id, novoStatus, Session.UsuarioAtual.Id);
            await CarregarAsync();
        }
        catch (Exception ex)
        {
            Erro = $"Falha: {ex.Message}";
        }
    }
}
