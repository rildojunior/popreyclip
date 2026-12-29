using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;
using PoPreyClip.App.ViewModels;
using PoPreyClip.Config;

namespace PoPreyClip.App;

public partial class MainWindow : Window
{
    private readonly ConfigStore _store;
    private bool _fullscreen;
    private WindowState _stateBeforeFullscreen;
    private WindowChrome? _chrome;

    public MainWindow(MainViewModel viewModel, ConfigStore store)
    {
        InitializeComponent();
        WindowLook.Apply(this, Root);
        Sheets.Attach(Page, Notices);
        DataContext = viewModel;
        _store = store;
        // Opening the window from the tray shows a new version right away instead of at the next hourly check.
        Activated += (_, _) => viewModel.Updates.CheckIfStale();
        StateChanged += (_, _) => OnStateChanged();
    }

    /// <summary>Set before closing for real (exit from the tray menu).</summary>
    public bool AllowClose { get; set; }

    public event Action? ExitRequested;

    public event Action? HiddenToTray;

    /// <summary>Takes the whole monitor for the player, or goes back to how the window was.</summary>
    public void SetFullscreen(bool fullscreen)
    {
        _fullscreen = fullscreen;
        if (fullscreen)
        {
            _stateBeforeFullscreen = WindowState;
            _chrome = WindowChrome.GetWindowChrome(this);
            WindowChrome.SetWindowChrome(this, null);
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            // Already maximized, the window would keep leaving room for the taskbar.
            WindowState = WindowState.Normal;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowState = WindowState.Normal;
            ResizeMode = ResizeMode.CanResize;
            WindowStyle = WindowStyle.SingleBorderWindow;
            WindowChrome.SetWindowChrome(this, _chrome);
            WindowState = _stateBeforeFullscreen;
        }

        CaptionButtons.Visibility = fullscreen ? Visibility.Collapsed : Visibility.Visible;
        Notices.Opacity = fullscreen ? 0 : 1;
        Notices.IsHitTestVisible = !fullscreen;
        Sheets.SetFullscreen(fullscreen);
        OnStateChanged();
    }

    private void OnStateChanged()
    {
        // A maximized window without the system frame hangs a few pixels off the screen.
        Root.Margin = new Thickness(WindowState == WindowState.Maximized && !_fullscreen ? 7 : 0);
        MaximizeButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        if (WindowState == WindowState.Minimized)
        {
            Sheets.Pause();
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!e.Handled && Sheets.IsOpen)
        {
            Sheets.HandleKey(e);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Sheets.CloseAll();
    }

    /// <summary>Darkens the window behind a message of the app.</summary>
    public void Dim(bool dim) => DialogScrim.Visibility = dim ? Visibility.Visible : Visibility.Collapsed;

    public void BringToFront()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose && _store.Current.MinimizeToTray)
        {
            e.Cancel = true;
            // The player ends here; an edit waits, paused, for the window to come back.
            Sheets.ClosePlayer();
            Sheets.Pause();
            Hide();
            HiddenToTray?.Invoke();
            return;
        }

        base.OnClosing(e);
        if (!AllowClose)
        {
            // Closing without the tray option exits the app.
            AllowClose = true;
            Dispatcher.InvokeAsync(() => ExitRequested?.Invoke());
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
