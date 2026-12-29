using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

namespace PoPreyClip.App;

/// <summary>
/// The look of the window, in two versions. With Windows transparency on (Windows 11 22H2 or newer) the desktop shows
/// blurred behind the window and the panels are see-through; otherwise everything is solid. Chosen when the app
/// starts. POPREYCLIP_VISUAL ("vidro" or "solido") forces one of them, for testing.
/// </summary>
public static class WindowLook
{
    private static readonly bool Glass = Environment.GetEnvironmentVariable("POPREYCLIP_VISUAL") switch
    {
        "vidro" => true,
        "solido" => false,
        _ => SystemTransparency(),
    };

    /// <summary>Changes the shared colors for the see-through version. Call before any window is created.</summary>
    public static void PrepareResources(ResourceDictionary resources)
    {
        if (!Glass)
        {
            return;
        }

        Recolor("BackgroundBrush", "#9E12131E");
        Recolor("SidebarBrush", "#13FFFFFF");
        Recolor("SurfaceBrush", "#13FFFFFF");
        Recolor("Surface2Brush", "#1AFFFFFF");
        Recolor("Surface3Brush", "#2EFFFFFF");
        Recolor("BorderBrush", "#1CFFFFFF");
        Recolor("TextMutedBrush", "#C3C7D6");
        Recolor("TextFaintBrush", "#8E94AA");
        Recolor("ScrimBrush", "#2E080810");

        var sheet = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        sheet.GradientStops.Add(new GradientStop(Parse("#A85C5296"), 0));
        sheet.GradientStops.Add(new GradientStop(Parse("#C2262840"), 0.45));
        sheet.GradientStops.Add(new GradientStop(Parse("#BD183A4A"), 1));
        resources["SheetBrush"] = sheet;
        var rim = new LinearGradientBrush(Parse("#57FFFFFF"), Parse("#2BFFFFFF"), 90);
        resources["SheetBorderBrush"] = rim;

        // The brushes in the app resources are frozen, so each one is replaced. Styles and pages are only built
        // later (styles with DynamicResource), and they pick up the new ones.
        void Recolor(string key, string color) => resources[key] = new SolidColorBrush(Parse(color));
    }

    /// <summary>Call right after InitializeComponent.</summary>
    public static void Apply(Window window, Panel root)
    {
        var chrome = WindowChrome.GetWindowChrome(window);
        // Without any frame Windows draws no shadow; the blur behind needs the frame over the whole window.
        chrome.GlassFrameThickness = Glass ? new Thickness(-1) : new Thickness(0, 0, 0, 1);
        if (Glass)
        {
            root.Background = null;
        }

        window.SourceInitialized += (_, _) => ApplyFrame(window);
        // Leaving full screen puts the window style back, so the frame settings are applied again.
        window.StateChanged += (_, _) => window.Dispatcher.InvokeAsync(() => ApplyFrame(window));
    }

    private static bool SystemTransparency()
    {
        if (Environment.OSVersion.Version.Build < 22621 || SystemParameters.HighContrast)
        {
            return false;
        }

        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("EnableTransparency") is not 0;
    }

    private static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    private static void ApplyFrame(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        Set(handle, DwmwaUseImmersiveDarkMode, 1);
        Set(handle, DwmwaWindowCornerPreference, DwmwcpRound);
        // COLORREF is 0x00BBGGRR.
        Set(handle, DwmwaBorderColor, Glass ? 0x005A4A48 : 0x0042312C);
        if (!Glass)
        {
            return;
        }

        if (HwndSource.FromHwnd(handle)?.CompositionTarget is { } target)
        {
            target.BackgroundColor = Colors.Transparent;
        }

        // The app draws its own caption buttons; without this Windows' buttons show through the glass.
        SetWindowLongPtr(handle, GwlStyle, GetWindowLongPtr(handle, GwlStyle) & ~WsSysMenu);
        var result = Set(handle, DwmwaSystemBackdropType, DwmsbtTransientWindow);
        if (result != 0)
        {
            Log.Warn($"Visual: o Windows não aceitou a transparência (0x{result:X8}).");
        }
    }

    private static int Set(IntPtr handle, int attribute, int value) => DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));

    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaSystemBackdropType = 38;
    private const int DwmwcpRound = 2;
    private const int DwmsbtTransientWindow = 3;
    private const int GwlStyle = -16;
    private const nint WsSysMenu = 0x80000;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(IntPtr hwnd, int index, nint value);
}
