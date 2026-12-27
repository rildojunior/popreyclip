using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using PoPreyClip.Config;
using PoPreyClip.Integration;
using PoPreyClip.Updates;

namespace PoPreyClip.App.ViewModels;

/// <summary>"Conexão com outros aplicativos" card: lets a Stream Deck plugin or another program talk to PoPreyClip.</summary>
public sealed class IntegrationViewModel : ObservableObject
{
    private readonly ConfigStore _store;
    private readonly IntegrationServer _server;
    private readonly Dispatcher _dispatcher;
    private string? _notice;

    public IntegrationViewModel(ConfigStore store, IntegrationServer server, Dispatcher dispatcher)
    {
        _store = store;
        _server = server;
        _dispatcher = dispatcher;
        CopyKeyCommand = new RelayCommand(CopyKey);
        NewKeyCommand = new RelayCommand(() =>
        {
            _store.Update(c => c.Integration.Key = IntegrationServer.NewKey());
            Notice = "Chave nova criada. Copie e cole de novo nos aplicativos que usavam a antiga.";
        });
        OpenGuideCommand = new RelayCommand(() =>
            Process.Start(new ProcessStartInfo($"{UpdateService.RepositoryPage}/blob/main/docs/INTEGRACAO.md") { UseShellExecute = true })?.Dispose());
        server.StatusChanged += () => _dispatcher.InvokeAsync(Refresh);
        store.Changed += _ => _dispatcher.InvokeAsync(Refresh);
    }

    private IntegrationConfig I => _store.Current.Integration;

    public ICommand CopyKeyCommand { get; }

    public ICommand NewKeyCommand { get; }

    public ICommand OpenGuideCommand { get; }

    public bool Enabled
    {
        get => I.Enabled;
        set
        {
            Notice = null;
            _store.Update(c => c.Integration.Enabled = value);
            OnPropertyChanged();
        }
    }

    public bool AllowCommands
    {
        get => I.AllowCommands;
        set
        {
            _store.Update(c => c.Integration.AllowCommands = value);
            OnPropertyChanged();
        }
    }

    public string PortText
    {
        get => I.Port.ToString(CultureInfo.InvariantCulture);
        set
        {
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
                && port is >= IntegrationConfig.MinPort and <= IntegrationConfig.MaxPort)
            {
                Notice = null;
                _store.Update(c => c.Integration.Port = port);
            }
            else
            {
                Notice = $"Use uma porta de {IntegrationConfig.MinPort} a {IntegrationConfig.MaxPort}.";
            }

            OnPropertyChanged();
        }
    }

    public string Address => $"ws://127.0.0.1:{I.Port}";

    /// <summary>"Conectado: Stream Deck", or that nobody is connected yet.</summary>
    public string? Status
    {
        get
        {
            if (!_server.IsListening)
            {
                return null;
            }

            var names = _server.ConnectedNames;
            return names.Count == 0 ? "Ligada. Nenhum aplicativo conectado agora." : $"Conectado: {string.Join(", ", names)}";
        }
    }

    public string? Error => I.Enabled ? _server.Error : null;

    /// <summary>Answer to the last button or field used in the card.</summary>
    public string? Notice
    {
        get => _notice;
        private set => SetProperty(ref _notice, value);
    }

    /// <summary>The key itself is never shown, so it can't leak in a stream or a screenshot.</summary>
    private void CopyKey()
    {
        try
        {
            Clipboard.SetText(I.Key);
            Notice = "Chave copiada. Cole no aplicativo que vai se conectar.";
        }
        catch (ExternalException)
        {
            Notice = "Não foi possível copiar agora. Tente de novo.";
        }
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(Enabled));
        OnPropertyChanged(nameof(AllowCommands));
        OnPropertyChanged(nameof(PortText));
        OnPropertyChanged(nameof(Address));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Error));
    }
}
