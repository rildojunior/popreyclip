using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using PoPreyClip.App.Views;

namespace PoPreyClip.App;

/// <summary>
/// The panel inside the main window where the clip player and the editor open. The page behind is replaced by one
/// blurred picture of itself, taken when the panel opens, so the blur costs nothing while a video plays. The player
/// opens over the editor without discarding what is being edited.
/// </summary>
public sealed class SheetLayer : Grid
{
    private const double Radius = 20;
    private static readonly Thickness PlayerMargin = new(60, 44, 60, 32);
    private static readonly Thickness EditorMargin = new(14, 42, 14, 14);

    private readonly Image _backdrop = new() { Stretch = Stretch.Fill };
    private readonly Border _scrim = new();
    private readonly Grid _frame = new() { RenderTransformOrigin = new Point(0.5, 0.5) };
    private readonly Grid _shadow = new() { IsHitTestVisible = false };
    private readonly Border _panel = new() { CornerRadius = new CornerRadius(Radius), BorderThickness = new Thickness(1) };
    private readonly Grid _content = new();
    private FrameworkElement? _page;
    private FrameworkElement? _notices;
    private bool _fullscreen;

    public SheetLayer()
    {
        Visibility = Visibility.Collapsed;
        _scrim.SetResourceReference(Border.BackgroundProperty, "ScrimBrush");
        _scrim.MouseLeftButtonDown += (_, _) => ClosePlayer();

        // Kept in its own element and cut out around the panel: the video never redraws it, and it does not darken a
        // see-through panel from behind.
        _shadow.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(Radius),
            Background = Brushes.Black,
            CacheMode = new BitmapCache(),
            Effect = new DropShadowEffect { BlurRadius = 60, ShadowDepth = 18, Direction = 270, Opacity = 0.6, Color = Colors.Black },
        });
        _shadow.SizeChanged += (_, e) =>
        {
            var size = e.NewSize;
            var outside = new RectangleGeometry(new Rect(-100, -100, size.Width + 200, size.Height + 200));
            var panel = new RectangleGeometry(new Rect(size), Radius, Radius);
            _shadow.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, outside, panel);
        };

        _panel.SetResourceReference(Border.BackgroundProperty, "SheetBrush");
        _panel.SetResourceReference(Border.BorderBrushProperty, "SheetBorderBrush");
        _panel.Child = _content;
        _frame.Children.Add(_shadow);
        _frame.Children.Add(_panel);

        Children.Add(_backdrop);
        Children.Add(_scrim);
        Children.Add(_frame);
    }

    /// <summary>The layer of the main window.</summary>
    public static SheetLayer? Current { get; private set; }

    public PlayerView? Player { get; private set; }

    public EditorView? Editor { get; private set; }

    public bool IsOpen => Player is not null || Editor is not null;

    /// <summary><paramref name="page"/> is what the panel covers; <paramref name="notices"/> stays above the editor.</summary>
    public void Attach(FrameworkElement page, FrameworkElement notices)
    {
        _page = page;
        _notices = notices;
        Current = this;
    }

    public void ShowPlayer(PlayerView player)
    {
        Player = player;
        _content.Children.Add(player);
        Refresh(player);
    }

    /// <summary>Shows the editor, in place of the player and of an editor on another clip.</summary>
    public void ShowEditor(EditorView editor)
    {
        RemovePlayer();
        RemoveEditor();
        Editor = editor;
        _content.Children.Add(editor);
        Refresh(editor);
    }

    public void ClosePlayer()
    {
        if (Player is not null)
        {
            RemovePlayer();
            Refresh(Editor);
        }
    }

    public void Close(EditorView editor)
    {
        if (Editor == editor)
        {
            RemoveEditor();
            Refresh(Player);
        }
    }

    public void CloseAll()
    {
        RemovePlayer();
        RemoveEditor();
        Refresh(null);
    }

    public void HandleKey(KeyEventArgs e)
    {
        if (Player is { } player)
        {
            player.HandleKey(e);
        }
        else
        {
            Editor?.HandleKey(e);
        }
    }

    /// <summary>The window was minimized or sent to the tray: nothing keeps playing out of sight.</summary>
    public void Pause()
    {
        Player?.Pause();
        Editor?.Pause();
    }

    /// <summary>Full screen: the panel takes the whole window, without frame or rounded corners.</summary>
    public void SetFullscreen(bool fullscreen)
    {
        _fullscreen = fullscreen;
        _shadow.Visibility = fullscreen ? Visibility.Collapsed : Visibility.Visible;
        _panel.CornerRadius = new CornerRadius(fullscreen ? 0 : Radius);
        _panel.BorderThickness = new Thickness(fullscreen ? 0 : 1);
        if (fullscreen)
        {
            _panel.Background = Brushes.Black;
        }
        else
        {
            _panel.SetResourceReference(Border.BackgroundProperty, "SheetBrush");
        }

        _frame.Margin = fullscreen ? new Thickness(0) : PlayerMargin;
    }

    private void RemovePlayer()
    {
        if (Player is not { } player)
        {
            return;
        }

        player.Shut();
        _content.Children.Remove(player);
        Player = null;
    }

    private void RemoveEditor()
    {
        if (Editor is not { } editor)
        {
            return;
        }

        editor.Shut();
        _content.Children.Remove(editor);
        Editor = null;
    }

    private void Refresh(FrameworkElement? front)
    {
        if (_page is null || _notices is null)
        {
            return;
        }

        // The player has its own notices over the video.
        _notices.Visibility = Player is null ? Visibility.Visible : Visibility.Collapsed;
        if (front is null)
        {
            Visibility = Visibility.Collapsed;
            _backdrop.Source = null;
            _page.Visibility = Visibility.Visible;
            return;
        }

        if (Editor is { } editor)
        {
            editor.Visibility = Player is null ? Visibility.Visible : Visibility.Collapsed;
        }

        if (!_fullscreen)
        {
            _frame.Margin = Player is null ? EditorMargin : PlayerMargin;
        }

        if (Visibility != Visibility.Visible)
        {
            _backdrop.Source = BlurredPicture(_page);
            _page.Visibility = Visibility.Hidden;
            Visibility = Visibility.Visible;
        }

        Enter();
        Dispatcher.InvokeAsync(() => front.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void Enter()
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            return;
        }

        var time = TimeSpan.FromMilliseconds(200);
        var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
        var scale = new ScaleTransform(1, 1);
        _frame.RenderTransform = scale;
        var grow = new DoubleAnimation(0.96, 1, time) { EasingFunction = ease };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        _frame.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease });
    }

    /// <summary>A quarter-size blurred picture of the page: cheap to make once, and stretched it stays soft.</summary>
    private static BitmapSource? BlurredPicture(FrameworkElement page)
    {
        const double Scale = 0.25;
        const double Blur = 5;
        var width = (int)(page.ActualWidth * Scale);
        var height = (int)(page.ActualHeight * Scale);
        if (width < 1 || height < 1)
        {
            return null;
        }

        var sharp = Draw(new VisualBrush(page)
        {
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, page.ActualWidth, page.ActualHeight),
        }, new Rect(0, 0, width, height), null);
        // Drawn a little larger than the picture so the blur does not fade out along the edges.
        return Draw(new ImageBrush(sharp), new Rect(-Blur, -Blur, width + (2 * Blur), height + (2 * Blur)), new BlurEffect { Radius = Blur });

        RenderTargetBitmap Draw(Brush brush, Rect area, Effect? effect)
        {
            var visual = new DrawingVisual { Effect = effect };
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(brush, null, area);
            }

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            return bitmap;
        }
    }
}
