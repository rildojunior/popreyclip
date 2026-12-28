using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PoPreyClip.App.Controls;

/// <summary>
/// The player's timeline: click or drag to go to a moment. Looks like the app's sliders, but reports while dragging
/// and again on release, and can be dragged from anywhere on the bar. Drawn in <see cref="OnRender"/>.
/// </summary>
public sealed class SeekBar : FrameworkElement
{
    public static readonly DependencyProperty DurationProperty = Register(nameof(Duration));
    public static readonly DependencyProperty PositionProperty = Register(nameof(Position));

    private const double ThumbRadius = 9;
    private const double TrackHeight = 5;

    private static readonly Brush TrackBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x27, 0x2C, 0x3C)));
    private static readonly Brush AccentBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x4F, 0x46, 0xE5)));

    private bool _dragging;

    public SeekBar()
    {
        Cursor = Cursors.Hand;
        Focusable = false;
        Height = 22;
    }

    /// <summary>Raised while the user drags (final = false) and when they let go (final = true).</summary>
    public event Action<double, bool>? Seek;

    public double Duration
    {
        get => (double)GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    public bool IsDragging => _dragging;

    private double TrackWidth => Math.Max(1, ActualWidth - 2 * ThumbRadius);

    protected override void OnRender(DrawingContext dc)
    {
        var middle = ActualHeight / 2;
        var x = ThumbRadius + (Duration > 0 ? Math.Clamp(Position / Duration, 0, 1) : 0) * TrackWidth;

        // The transparent rectangle makes the whole height clickable, not only the thin track.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var top = middle - TrackHeight / 2;
        dc.DrawRoundedRectangle(TrackBrush, null, new Rect(ThumbRadius, top, TrackWidth, TrackHeight), 3, 3);
        dc.DrawRoundedRectangle(AccentBrush, null, new Rect(ThumbRadius, top, Math.Max(0, x - ThumbRadius), TrackHeight), 3, 3);
        dc.DrawEllipse(Brushes.White, null, new Point(x, middle), ThumbRadius, ThumbRadius);
        dc.DrawEllipse(AccentBrush, null, new Point(x, middle), 4, 4);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Duration <= 0)
        {
            return;
        }

        _dragging = true;
        CaptureMouse();
        Report(e, final: false);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging && e.LeftButton == MouseButtonState.Pressed)
        {
            Report(e, final: false);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        Report(e, final: true);
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_dragging)
        {
            _dragging = false;
            Seek?.Invoke(Position, true);
        }
    }

    private void Report(MouseEventArgs e, bool final) =>
        Seek?.Invoke(Math.Clamp((e.GetPosition(this).X - ThumbRadius) / TrackWidth, 0, 1) * Duration, final);

    private static DependencyProperty Register(string name) =>
        DependencyProperty.Register(name, typeof(double), typeof(SeekBar),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
