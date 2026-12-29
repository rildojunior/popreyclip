using System.Runtime;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PoPreyClip.App.ViewModels;
using PoPreyClip.Config;

namespace PoPreyClip.App.Views;

/// <summary>
/// Clip editor, in a panel of the main window. Created only when the user opens it and destroyed (not hidden) when closed, so it costs nothing the
/// rest of the time. Video frames come from <see cref="Playback.ClipPlayer"/> and are drawn into one bitmap; the render
/// loop only runs while playing or while waiting for a frame.
/// </summary>
public partial class EditorView : UserControl
{
    private readonly EditorViewModel _viewModel;
    private WriteableBitmap? _bitmap;
    private bool _ticking;
    private bool _resumeAfterSeek;
    private DateTime _awaitFrameUntil;
    private bool _started;

    private EditorView(AppConfig config, string path)
    {
        InitializeComponent();
        _viewModel = new EditorViewModel(config, path);
        DataContext = _viewModel;
        Timeline.Seek += OnSeek;
        _viewModel.PropertyChanged += (_, e) =>
        {
            // The player must let go of a file that is about to be replaced.
            if (e.PropertyName == nameof(EditorViewModel.IsSaving) && _viewModel.IsSaving && _viewModel.Overwrite)
            {
                PlayerView.CloseIfShowing(ClipPath);
            }
        };
        Loaded += async (_, _) =>
        {
            if (!_started)
            {
                _started = true;
                await LoadAsync();
            }
        };
    }

    public string ClipPath => _viewModel.Path;

    /// <summary>Opens the editor for a clip, or goes back to it if it is already open.</summary>
    public static void Open(AppConfig config, string path, Action<string, bool> saved)
    {
        if (SheetLayer.Current is not { } layer)
        {
            return;
        }

        if (layer.Editor is { } open && (open._viewModel.IsSaving || string.Equals(open.ClipPath, path, StringComparison.OrdinalIgnoreCase)))
        {
            layer.ClosePlayer();
            return;
        }

        if (layer.Editor is { _viewModel.HasChanges: true } edited)
        {
            // The edit being left is brought to the front before asking about it.
            layer.ClosePlayer();
            if (!edited.ConfirmLeave())
            {
                return;
            }
        }

        var view = new EditorView(config, path);
        view._viewModel.Saved += (savedPath, overwrote) =>
        {
            saved(savedPath, overwrote);
            layer.Close(view);
        };
        layer.ShowEditor(view);
    }

    /// <summary>Stops the editor's preview, so it does not play over the clip player.</summary>
    public static void PausePlayback() => SheetLayer.Current?.Editor?.Pause();

    private async Task LoadAsync()
    {
        // Decoding at the size the video is shown keeps the preview cheap; bigger frames would only be scaled down again.
        var dpi = VisualTreeHelper.GetDpi(this);
        await _viewModel.LoadAsync((int)(VideoHost.ActualWidth * dpi.DpiScaleX), (int)(VideoHost.ActualHeight * dpi.DpiScaleY));
        if (_viewModel.Player is not { } player)
        {
            return;
        }

        _bitmap = new WriteableBitmap(player.FrameWidth, player.FrameHeight, 96, 96, PixelFormats.Bgr32, null);
        VideoImage.Source = _bitmap;
        ShowFrame(0);
    }

    public void HandleKey(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            // While saving, Esc does nothing: a stray key must not cancel it.
            if (!e.IsRepeat && !_viewModel.IsSaving)
            {
                RequestClose();
            }

            return;
        }

        if (e.Key == Key.Space && !_viewModel.IsSaving && _viewModel.Player is not null)
        {
            TogglePlayback();
            e.Handled = true;
        }
    }

    /// <summary>Releases everything; called by the panel when the editor leaves it.</summary>
    public void Shut()
    {
        StopTicking();
        _viewModel.Dispose();
        VideoImage.Source = null;
        _bitmap = null;

        // The frame bitmap and the panel's graphics resources are native memory freed by finalizers, which could take
        // minutes to run on their own. A full collection right after closing gives everything back at once (a few ms).
        Dispatcher.InvokeAsync(() =>
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e) => TogglePlayback();

    private void TogglePlayback()
    {
        if (_viewModel.Player is not { } player)
        {
            return;
        }

        if (player.IsPlaying)
        {
            Pause();
            return;
        }

        var from = _viewModel.Position;
        if (from < _viewModel.Start - 0.01 || from >= _viewModel.End - 0.05)
        {
            from = _viewModel.Start;
        }

        player.Play(from);
        PlayIcon.Text = "";
        StartTicking();
    }

    public void Pause()
    {
        if (_viewModel.Player is not { } player)
        {
            return;
        }

        player.Pause();
        _viewModel.Position = player.Position;
        PlayIcon.Text = "";
    }

    private void OnSeek(double seconds, bool final)
    {
        if (_viewModel.Player is not { } player)
        {
            return;
        }

        if (player.IsPlaying)
        {
            _resumeAfterSeek = true;
            Pause();
        }

        if (final && _resumeAfterSeek)
        {
            _resumeAfterSeek = false;
            _viewModel.Position = seconds;
            player.Play(seconds);
            PlayIcon.Text = "";
            StartTicking();
            return;
        }

        ShowFrame(seconds);
    }

    private void ShowFrame(double seconds)
    {
        _viewModel.Position = seconds;
        _viewModel.Player?.ShowFrameAt(seconds);
        _awaitFrameUntil = DateTime.UtcNow.AddSeconds(3);
        StartTicking();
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
        if (_viewModel.Player is not { } player || _bitmap is not { } bitmap)
        {
            StopTicking();
            return;
        }

        player.PresentFrame(data =>
            bitmap.WritePixels(new Int32Rect(0, 0, player.FrameWidth, player.FrameHeight), data, player.FrameWidth * 4, 0));
        if (player.IsPlaying)
        {
            var position = player.Position;
            if (position >= _viewModel.End || player.ReachedEnd)
            {
                Pause();
                _viewModel.Position = Math.Min(position, _viewModel.End);
            }
            else
            {
                _viewModel.Position = position;
            }

            return;
        }

        if (!player.HasPendingFrame || DateTime.UtcNow > _awaitFrameUntil)
        {
            StopTicking();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => RequestClose();

    private void RequestClose()
    {
        if (ConfirmLeave())
        {
            SheetLayer.Current?.Close(this);
        }
    }

    /// <summary>
    /// True when the editor can be closed now. With changes not saved it asks first; choosing to save keeps the editor
    /// open until the save ends, which closes it.
    /// </summary>
    private bool ConfirmLeave()
    {
        if (_viewModel.IsSaving || !_viewModel.HasChanges)
        {
            return true;
        }

        Pause();
        var how = _viewModel.Overwrite ? "o original será substituído" : "vai ser salvo como um novo vídeo";
        switch (AppDialog.AskToSave("Salvar a edição?", $"Este clipe tem mudanças que ainda não foram salvas.\n\nSe salvar, {how}."))
        {
            case SaveAnswer.Discard:
                return true;
            case SaveAnswer.Save:
                _viewModel.SaveCommand.Execute(null);
                return false;
            default:
                return false;
        }
    }
}
