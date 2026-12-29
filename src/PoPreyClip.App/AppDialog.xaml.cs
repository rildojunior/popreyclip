using System.Windows;
using System.Windows.Media;

namespace PoPreyClip.App;

public enum SaveAnswer
{
    KeepEditing,
    Save,
    Discard,
}

/// <summary>
/// The app's own questions and error messages, in place of the Windows message box. Modal: it darkens the main window
/// and returns only when answered. Enter confirms; Esc or closing cancels.
/// </summary>
public partial class AppDialog : Window
{
    private static bool _showing;
    private bool _discard;

    private AppDialog(string title, string message, string glyph, string color)
    {
        InitializeComponent();
        WindowLook.Apply(this, Root);
        Title = title;
        Heading.Text = title;
        Message.Text = message;
        Glyph.Text = glyph;
        Glyph.Foreground = (Brush)FindResource($"{color}Brush");
        Badge.Background = (Brush)FindResource($"{color}SoftBrush");
        Loaded += (_, _) => ConfirmButton.Focus();
        // With a custom frame, the first measurement of a window sized to its content leaves a gap.
        ContentRendered += (_, _) => InvalidateMeasure();
    }

    /// <summary>Asks before something that removes or replaces a file. True when the player confirmed.</summary>
    public static bool Confirm(string title, string message, string confirm, bool delete = false)
    {
        var dialog = new AppDialog(title, message, delete ? "\uE74D" : "\uE7BA", delete ? "Danger" : "Warning");
        dialog.ConfirmButton.Content = confirm;
        dialog.ConfirmButton.Style = (Style)dialog.FindResource("DangerButton");
        return dialog.Ask();
    }

    /// <summary>Asks what to do with changes not saved. Enter saves; Esc or closing goes back to editing.</summary>
    public static SaveAnswer AskToSave(string title, string message)
    {
        var dialog = new AppDialog(title, message, "\uE74E", "Warning");
        dialog.CancelButton.Content = "Continuar editando";
        dialog.DiscardButton.Visibility = Visibility.Visible;
        dialog.ConfirmButton.Content = "Salvar";
        dialog.ConfirmButton.Style = (Style)dialog.FindResource("PrimaryButton");
        if (!dialog.Ask())
        {
            return SaveAnswer.KeepEditing;
        }

        return dialog._discard ? SaveAnswer.Discard : SaveAnswer.Save;
    }

    /// <summary>Tells the player something went wrong. Falls back to the Windows box if ours cannot be shown.</summary>
    public static void Error(string title, string message)
    {
        // An error raised while a message is being shown must not open messages without end.
        if (!_showing)
        {
            try
            {
                var dialog = new AppDialog(title, message, "\uE783", "Danger");
                dialog.CancelButton.Visibility = Visibility.Collapsed;
                dialog.ConfirmButton.Content = "Entendi";
                dialog.ConfirmButton.Style = (Style)dialog.FindResource("PrimaryButton");
                dialog.Ask();
                return;
            }
            catch (Exception ex)
            {
                Log.Error($"Não foi possível mostrar o aviso: {ex.Message}");
            }
        }

        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private bool Ask()
    {
        var owner = Application.Current?.MainWindow as MainWindow;
        if (owner is { IsVisible: true, WindowState: not WindowState.Minimized })
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
        }
        else
        {
            owner = null;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
        }

        _showing = true;
        owner?.Dim(true);
        try
        {
            return ShowDialog() == true;
        }
        finally
        {
            owner?.Dim(false);
            _showing = false;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Discard_Click(object sender, RoutedEventArgs e)
    {
        _discard = true;
        DialogResult = true;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
