using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Tellus.Desktop.Infrastructure;
using Tellus.Desktop.Models;
using Tellus.Desktop.Services;

namespace Tellus.Desktop.ViewModels;

public class MinhasPublicacoesViewModel : ViewModelBase, IAtualizavel
{
    private readonly DbService _db = new();
    private bool _carregando;
    private string _erro = "";

    public ObservableCollection<Publicacao> Publicacoes { get; } = new();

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

    public ICommand AtualizarCommand { get; }
    public ICommand CancelarCommand { get; }

    public MinhasPublicacoesViewModel()
    {
        AtualizarCommand = new RelayCommand(async _ => await CarregarAsync(), _ => !Carregando);
        CancelarCommand  = new RelayCommand(async p => await CancelarAsync(p as Publicacao), p => !Carregando && p is Publicacao pub && pub.PodeCancelar);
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
            var itens = await _db.ListarMinhasPublicacoesAsync(userId);
            Publicacoes.Clear();
            foreach (var p in itens) Publicacoes.Add(p);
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
        if (p is null || Session.UsuarioAtual is null) return;

        var r = MessageBox.Show(
            $"Cancelar \"{p.Titulo}\"?",
            "Tellus",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (r != MessageBoxResult.Yes) return;

        try
        {
            await _db.CancelarPublicacaoAsync(p.Id, Session.UsuarioAtual.Id);
            await CarregarAsync();
        }
        catch (Exception ex)
        {
            Erro = $"Falha ao cancelar: {ex.Message}";
        }
    }
}
