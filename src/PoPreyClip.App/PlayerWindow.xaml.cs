using System.Runtime;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using PoPreyClip.App.ViewModels;
using PoPreyClip.Editing;
using PoPreyClip.Playback;

namespace PoPreyClip.App;

/// <summary>
/// Watches clips (and looks at screenshots) inside the app. Like the editor, it exists only while open: closing it
/// stops the decoders and gives the memory back. Video comes from <see cref="ClipPlayer"/>.
/// </summary>
public partial class PlayerWindow : Window
{
    /// <summary>Largest decoded frame: full screen stays sharp without moving more pixels than a 1080p video.</summary>
    private const int MaxFrameWidth = 1920;
    private const int MaxFrameHeight = 1080;
    private const double SeekStepSeconds = 5;

    private static PlayerWindow? _current;

    // Remembered while the app runs.
    private static double _volume = 100;
    private static bool _muted;

    private readonly ClipsViewModel _clips;
    private readonly DispatcherTimer _noticeTimer;
    private readonly DispatcherTimer _resizeTimer;
    private readonly DispatcherTimer _idleTimer;
    private IReadOnlyList<ClipItemViewModel> _playlist;
    private ClipItemViewModel _item;
    private ClipMedia? _media;
    private ClipPlayer? _player;
    private WriteableBitmap? _bitmap;
    private int _loadId;
    private bool _ticking;
    private bool _ended;
    private bool _resumeAfterSeek;
    private DateTime _awaitFrameUntil;
    private bool _fullscreen;
    private WindowState _stateBeforeFullscreen;
    private WindowChrome? _chrome;
    private Point _lastMouse;

    private PlayerWindow(ClipsViewModel clips, ClipItemViewModel item, IReadOnlyList<ClipItemViewModel> playlist)
    {
        InitializeComponent();
        _clips = clips;
        _item = item;
        _playlist = playlist;
        _noticeTimer = new DispatcherTimer(TimeSpan.FromSeconds(5), DispatcherPriority.Normal, (_, _) => HideNotice(), Dispatcher);
        _resizeTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(350), DispatcherPriority.Background, (_, _) => MatchFrameSize(), Dispatcher);
        _idleTimer = new DispatcherTimer(TimeSpan.FromSeconds(2.5), DispatcherPriority.Background, (_, _) => HideControls(), Dispatcher);
        _noticeTimer.Stop();
        _resizeTimer.Stop();
        _idleTimer.Stop();

        VolumeSlider.Value = _volume;
        UpdateVolume();
        _clips.Notice += ShowNotice;
        Timeline.Seek += OnSeek;
        VideoHost.SizeChanged += (_, _) => Restart(_resizeTimer);
        PreviewMouseMove += OnAnyMouseMove;
        StateChanged += (_, _) => OnStateChanged();
        Loaded += async (_, _) => await ShowAsync(_item);
    }

    /// <summary>Opens the player on a clip or screenshot; an open player switches to it.</summary>
    public static void Open(ClipsViewModel clips, ClipItemViewModel item, IReadOnlyList<ClipItemViewModel> playlist)
    {
        EditorWindow.PausePlayback();
        if (_current is { } open)
        {
            open._playlist = playlist;
            if (open.WindowState == WindowState.Minimized)
            {
                open.WindowState = WindowState.Normal;
            }

            open.Activate();
            if (!SamePath(open._item.Path, item.Path))
            {
                _ = open.ShowAsync(item);
            }

            return;
        }

        _current = new PlayerWindow(clips, item, playlist);
        _current.Show();
        _current.Activate();
    }

    /// <summary>Closes the player if it has this file open, before the file is deleted or replaced.</summary>
    public static void CloseIfShowing(string path)
    {
        if (_current is { } open && SamePath(open._item.Path, path))
        {
            open.Close();
        }
    }

    private static bool SamePath(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private async Task ShowAsync(ClipItemViewModel item)
    {
        var loadId = ++_loadId;
        _item = item;
        ReleaseVideo();

        var screenshot = item.IsScreenshot;
        Title = screenshot ? "Ver captura - PoPreyClip" : "Assistir clipe - PoPreyClip";
        TitleLabel.Text = screenshot ? "Ver captura" : "Assistir clipe";
        TitleIcon.Text = screenshot ? "\uE722" : "\uE768";
        FileLabel.Text = $"{item.Game} · {item.FileName} · {item.DateText}";
        ShareButton.DataContext = item;

        var videoOnly = screenshot ? Visibility.Collapsed : Visibility.Visible;
        Timeline.Visibility = videoOnly;
        PlayButton.Visibility = videoOnly;
        TimeText.Visibility = videoOnly;
        VolumePanel.Visibility = videoOnly;
        EditButton.Visibility = videoOnly;
        PlayButton.IsEnabled = false;
        Timeline.Duration = 0;
        Timeline.Position = 0;
        TimeText.Text = "";
        UpdateNavigation();
        ShowMessage(screenshot ? "Abrindo a captura..." : "Abrindo o clipe...");

        if (screenshot)
        {
            var image = await Task.Run(() => LoadImage(item.Path));
            if (loadId != _loadId)
            {
                return;
            }

            VideoImage.Source = image;
            ShowMessage(image is null ? "Não foi possível abrir esta captura." : null);
            return;
        }

        ClipMedia media;
        try
        {
            media = await ClipMedia.ProbeAsync(_clips.Config, item.Path);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
        {
            Log.Error($"Player: não foi possível ler o clipe: {ex.Message}");
            if (loadId == _loadId)
            {
                ShowMessage("Não foi possível abrir este clipe.");
            }

            return;
        }

        // Another clip was chosen, or the window closed, while this one was being read.
        if (loadId != _loadId)
        {
            return;
        }

        _media = media;
        Timeline.Duration = media.Duration;
        PlayButton.IsEnabled = true;
        CreatePlayer();
        ShowPosition(0);
        Play(0);
    }

    private static BitmapSource? LoadImage(string path)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException)
        {
            Log.Warn($"Player: não foi possível abrir a captura: {ex.Message}");
            return null;
        }
    }

    /// <summary>Size of the video area in physical pixels, within the limits of the decoder.</summary>
    private (int Width, int Height) WantedFrameSize()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        return (Math.Clamp((int)(VideoHost.ActualWidth * dpi.DpiScaleX), 480, MaxFrameWidth),
            Math.Clamp((int)(VideoHost.ActualHeight * dpi.DpiScaleY), 270, MaxFrameHeight));
    }

    private void CreatePlayer()
    {
        var (width, height) = WantedFrameSize();
        _player = new ClipPlayer(_clips.Config, _media!, width, height);
        _bitmap = new WriteableBitmap(_player.FrameWidth, _player.FrameHeight, 96, 96, PixelFormats.Bgr32, null);
        UpdateVolume();
    }

    /// <summary>After resizing (or going full screen), decodes at the new size if it changed enough to matter.</summary>
    private void MatchFrameSize()
    {
        _resizeTimer.Stop();
        if (WindowState == WindowState.Minimized || _player is not { } player || _media is not { } media)
        {
            return;
        }

        var (width, height) = WantedFrameSize();
        var scale = Math.Min(1, Math.Min(width / (double)Math.Max(1, media.Width), height / (double)Math.Max(1, media.Height)));
        var ratio = media.Width * scale / player.FrameWidth;
        if (ratio is > 0.75 and < 1.15)
        {
            return;
        }

        var playing = player.IsPlaying;
        var position = player.Position;
        player.Dispose();
        // The old picture stays on screen until the first frame of the new size arrives.
        CreatePlayer();
        if (playing)
        {
            Play(position);
        }
        else
        {
            ShowFrame(position);
        }
    }

    private void ReleaseVideo()
    {
        StopTicking();
        _resizeTimer.Stop();
        _player?.Dispose();
        _player = null;
        _media = null;
        _bitmap = null;
        _ended = false;
        _resumeAfterSeek = false;
        VideoImage.Source = null;
        PlayIcon.Text = "\uE768";
    }

    private void Play(double from)
    {
        if (_player is not { } player)
        {
            return;
        }

        _ended = false;
        player.Play(from);
        PlayIcon.Text = "\uE769";
        StartTicking();
    }

    private void Pause()
    {
        if (_player is not { IsPlaying: true } player)
        {
            return;
        }

        player.Pause();
        ShowPosition(player.Position);
        PlayIcon.Text = "\uE768";
    }

    private void TogglePlayback()
    {
        if (_player is not { } player)
        {
            return;
        }

        if (player.IsPlaying)
        {
            Pause();
        }
        else
        {
            Play(_ended || Timeline.Position >= Timeline.Duration - 0.05 ? 0 : Timeline.Position);
        }
    }

    private void OnSeek(double seconds, bool final)
    {
        if (_player is not { } player)
        {
            return;
        }

        if (player.IsPlaying)
        {
            _resumeAfterSeek = true;
            Pause();
        }

        _ended = false;
        PlayIcon.Text = "\uE768";
        if (final && _resumeAfterSeek)
        {
            _resumeAfterSeek = false;
            ShowPosition(seconds);
            Play(seconds);
            return;
        }

        ShowFrame(seconds);
    }

    private void Skip(double seconds)
    {
        if (_player is not { } player)
        {
            return;
        }

        var playing = player.IsPlaying;
        var target = Math.Clamp((playing ? player.Position : Timeline.Position) + seconds, 0, Timeline.Duration);
        ShowPosition(target);
        if (playing && target < Timeline.Duration - 0.05)
        {
            Play(target);
        }
        else
        {
            Pause();
            _ended = false;
            ShowPosition(target);
            PlayIcon.Text = "\uE768";
            ShowFrame(target);
        }
    }

    private void ShowFrame(double seconds)
    {
        ShowPosition(seconds);
        _player?.ShowFrameAt(seconds);
        _awaitFrameUntil = DateTime.UtcNow.AddSeconds(3);
        StartTicking();
    }

    private void ShowPosition(double seconds)
    {
        Timeline.Position = seconds;
        TimeText.Text = $"{EditorViewModel.FormatTime(seconds)} / {EditorViewModel.FormatTime(Timeline.Duration)}";
    }

    private void StartTicking()
    {
        if (!_ticking)
        {
            _ticking = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void StopTicking()
    {
        if (_ticking)
        {
            _ticking = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_player is not { } player || _bitmap is not { } bitmap)
        {
            StopTicking();
            return;
        }

        var presented = player.PresentFrame(data =>
            bitmap.WritePixels(new Int32Rect(0, 0, player.FrameWidth, player.FrameHeight), data, player.FrameWidth * 4, 0));
        if (presented && VideoImage.Source != bitmap)
        {
            VideoImage.Source = bitmap;
            ShowMessage(null);
        }

        if (player.IsPlaying)
        {
            var position = player.Position;
            if (position >= Timeline.Duration || player.ReachedEnd)
            {
                Pause();
                _ended = true;
                ShowPosition(Timeline.Duration);
                PlayIcon.Text = "\uE72C";
                ShowControls();
            }
            else if (!Timeline.IsDragging)
            {
                ShowPosition(position);
            }

            return;
        }

        if (!player.HasPendingFrame || DateTime.UtcNow > _awaitFrameUntil)
        {
            StopTicking();
        }
    }

    /// <summary>The clip or screenshot before (-1) or after (+1) this one that still exists, or null.</summary>
    private ClipItemViewModel? Neighbor(int step)
    {
        var index = _playlist.ToList().FindIndex(c => SamePath(c.Path, _item.Path));
        if (index < 0)
        {
            return null;
        }

        for (var i = index + step; i >= 0 && i < _playlist.Count; i += step)
        {
            if (File.Exists(_playlist[i].Path))
            {
                return _playlist[i];
            }
        }

        return null;
    }

    private void UpdateNavigation()
    {
        PreviousButton.IsEnabled = Neighbor(-1) is not null;
        NextButton.IsEnabled = Neighbor(1) is not null;
    }

    private void Go(int step)
    {
        if (Neighbor(step) is { } item)
        {
            _ = ShowAsync(item);
        }
    }

    private void ShowMessage(string? text)
    {
        MessageText.Text = text ?? "";
        Message.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ShowNotice(string message, bool warning)
    {
        NoticeText.Text = message;
        NoticeIcon.Text = warning ? "\uE7BA" : "\uE73E";
        NoticeIcon.Foreground = (Brush)FindResource(warning ? "WarningBrush" : "SuccessBrush");
        NoticeBox.Visibility = Visibility.Visible;
        Restart(_noticeTimer);
    }

    private void HideNotice()
    {
        _noticeTimer.Stop();
        NoticeBox.Visibility = Visibility.Collapsed;
    }

    private static void Restart(DispatcherTimer timer)
    {
        timer.Stop();
        timer.Start();
    }

    private void UpdateVolume()
    {
        _player?.SetMasterVolume(_muted ? 0 : (int)Math.Round(_volume));
        MuteButton.Content = _muted || _volume < 1 ? "\uE74F" : _volume < 34 ? "\uE993" : _volume < 67 ? "\uE994" : "\uE995";
    }

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Raised once while the window is still being built.
        if (MuteButton is null || _noticeTimer is null)
        {
            return;
        }

        _volume = e.NewValue;
        _muted = false;
        UpdateVolume();
    }

    private void ToggleMute()
    {
        _muted = !_muted;
        UpdateVolume();
    }

    // ---- Full screen: the picture takes the whole monitor and the controls float over it, hiding while idle. ----

    private void ToggleFullscreen()
    {
        _fullscreen = !_fullscreen;
        if (_fullscreen)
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

        TitleRow.Height = new GridLength(_fullscreen ? 0 : 44);
        TitleBar.Visibility = _fullscreen ? Visibility.Collapsed : Visibility.Visible;
        Body.Margin = _fullscreen ? new Thickness(0) : new Thickness(20, 4, 20, 16);
        Stage.CornerRadius = new CornerRadius(_fullscreen ? 0 : 12);
        Grid.SetRow(Controls, _fullscreen ? 0 : 1);
        Controls.VerticalAlignment = _fullscreen ? VerticalAlignment.Bottom : VerticalAlignment.Stretch;
        Controls.Padding = _fullscreen ? new Thickness(24, 12, 24, 16) : new Thickness(0, 10, 0, 0);
        Controls.Background = _fullscreen ? new SolidColorBrush(Color.FromArgb(0xD9, 0x0E, 0x10, 0x16)) : null;
        FullscreenButton.Content = _fullscreen ? "\uE73F" : "\uE740";
        FullscreenButton.ToolTip = _fullscreen ? "Sair da tela cheia (Esc)" : "Tela cheia (F)";
        OnStateChanged();
        ShowControls();
    }

    private void OnStateChanged()
    {
        // A maximized window without the system frame hangs a few pixels off the screen.
        Root.Margin = new Thickness(WindowState == WindowState.Maximized && !_fullscreen ? 7 : 0);
        MaximizeButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        if (WindowState == WindowState.Minimized)
        {
            Pause();
        }
    }

    private void OnAnyMouseMove(object sender, MouseEventArgs e)
    {
        // WPF also raises this when the layout changes under a still mouse; only real movement counts.
        var position = e.GetPosition(this);
        if (position != _lastMouse)
        {
            _lastMouse = position;
            ShowControls();
        }
    }

    private void ShowControls()
    {
        Controls.Visibility = Visibility.Visible;
        Cursor = null;
        _idleTimer.Stop();
        if (_fullscreen)
        {
            _idleTimer.Start();
        }
    }

    private void HideControls()
    {
        _idleTimer.Stop();
        if (!_fullscreen || Controls.IsMouseOver || Timeline.IsDragging || _player is not { IsPlaying: true })
        {
            return;
        }

        Controls.Visibility = Visibility.Collapsed;
        Cursor = Cursors.None;
    }

    // ---- Input ----

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        var video = !_item.IsScreenshot;
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C)
        {
            _item.CopyCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Space when video:
                TogglePlayback();
                break;
            case Key.Left when video:
                Skip(-SeekStepSeconds);
                break;
            case Key.Right when video:
                Skip(SeekStepSeconds);
                break;
            case Key.Left:
            case Key.PageUp:
                Go(-1);
                break;
            case Key.Right:
            case Key.PageDown:
                Go(1);
                break;
            case Key.Up when video:
                VolumeSlider.Value += 5;
                break;
            case Key.Down when video:
                VolumeSlider.Value -= 5;
                break;
            case Key.M when video:
                ToggleMute();
                break;
            case Key.F:
                ToggleFullscreen();
                break;
            case Key.Escape when _fullscreen:
                ToggleFullscreen();
                break;
            case Key.Escape:
                Close();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void Video_MouseDown(object sender, MouseButtonEventArgs e)
    {
        // A double click first counted as a click, so this second toggle also undoes that play/pause.
        TogglePlayback();
        if (e.ClickCount == 2)
        {
            ToggleFullscreen();
        }
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e) => TogglePlayback();

    private void Previous_Click(object sender, RoutedEventArgs e) => Go(-1);

    private void Next_Click(object sender, RoutedEventArgs e) => Go(1);

    private void Mute_Click(object sender, RoutedEventArgs e) => ToggleMute();

    private void Fullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    /// <summary>The same share menu as the clip cards, above the button.</summary>
    private void Share_Click(object sender, RoutedEventArgs e)
    {
        if (ShareButton.ContextMenu is { } menu)
        {
            menu.DataContext = _item;
            menu.PlacementTarget = ShareButton;
            menu.Placement = PlacementMode.Top;
            menu.IsOpen = true;
        }
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var item = _item;
        Close();
        item.EditCommand.Execute(null);
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _loadId++;
        _clips.Notice -= ShowNotice;
        _noticeTimer.Stop();
        _idleTimer.Stop();
        ReleaseVideo();
        if (_current == this)
        {
            _current = null;
        }

        // Same as the editor: frames and bitmaps are native memory that finalizers could take minutes to free.
        Dispatcher.InvokeAsync(() =>
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }, DispatcherPriority.ApplicationIdle);
    }
}
