using System.Diagnostics;
using PoPreyClip.Clips;
using PoPreyClip.Config;
using PoPreyClip.Native;

namespace PoPreyClip.Games;

public sealed record DetectedGame(int ProcessId, string ExeName, string DisplayName);

/// <summary>What detection needs to know about the window in the foreground.</summary>
internal sealed record ForegroundApp(int ProcessId, string Path, string Title, int Width, int Height, bool IsFullscreen);

/// <summary>
/// Tracks the active game. A foreground app counts as a game when its executable is listed in the config,
/// when it is a well known game or one installed by a game store (in any window mode), or, with fullscreen
/// detection enabled, when it keeps covering the whole monitor for a few seconds. The last game stays active
/// while the player alt-tabs, until its process exits.
/// </summary>
public sealed class GameDetector(Func<AppConfig> config)
{
    /// <summary>How long an unknown app must stay fullscreen to count: a passing moment is not a game.</summary>
    internal const int FullscreenConfirmationMs = 5000;

    /// <summary>Smaller windows of a store game are splash screens, error boxes and the like.</summary>
    private const int MinStoreWindowWidth = 640;
    private const int MinStoreWindowHeight = 360;

    /// <summary>Games often played in a window, which fullscreen detection alone would miss.</summary>
    private static readonly Dictionary<string, string> KnownGames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RobloxPlayerBeta.exe"] = "Roblox",
        ["Minecraft.Windows.exe"] = "Minecraft",
    };

    /// <summary>Tools sold on Steam: folders under steamapps\common that are not games.</summary>
    private static readonly HashSet<string> SteamTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "wallpaper_engine", "SteamVR", "Blender", "OBS Studio", "Soundpad", "Lossless Scaling", "Aseprite",
        "VTube Studio", "Steamworks Shared", "Steam Controller Configs",
    };

    /// <summary>
    /// Windows overlays that cover the whole screen for a moment but are never games, whatever the user's ignore
    /// list says: the Snipping Tool overlay (Windows+Shift+S) and the Xbox Game Bar (Windows+G). The Claude app
    /// is here too: it was mistaken for a game.
    /// </summary>
    private static readonly HashSet<string> SystemOverlays = new(StringComparer.OrdinalIgnoreCase)
    {
        "SnippingTool.exe", "ScreenClippingHost.exe", "ScreenSketch.exe", "GameBar.exe", "GameBarFTServer.exe",
        "claude.exe",
    };

    private readonly object _gate = new();
    private DetectedGame? _current;
    private int _fullscreenPid;
    private long _fullscreenSince;

    public DetectedGame? CurrentGame
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public event Action<DetectedGame?>? GameChanged;

    public string ClipGameName => CurrentGame?.DisplayName ?? ClipPathBuilder.UnknownGame;

    public void Poll()
    {
        var cfg = config();
        DetectedGame? next = CurrentGame;
        if (next is not null && !Win32.IsProcessAlive(next.ProcessId))
        {
            next = null;
        }

        if (ReadForegroundApp() is { } app && app.ProcessId != Environment.ProcessId && app.ProcessId != next?.ProcessId)
        {
            next = Detect(cfg, app, Environment.TickCount64) ?? next;
        }
        else
        {
            _fullscreenPid = 0;
        }

        // Games and watched apps from the list count as soon as they are running, even in the background.
        if (next is null && cfg.Games.Count > 0)
        {
            next = FindWatchedProcess(cfg, Win32.GetProcesses());
        }

        DetectedGame? previous;
        lock (_gate)
        {
            previous = _current;
            _current = next;
        }

        if (!Equals(previous, next))
        {
            if (next is null)
            {
                Log.Info($"Jogo encerrado: {previous?.DisplayName}");
            }
            else
            {
                Log.Info($"Jogo detectado: {next.DisplayName} ({next.ExeName}, PID {next.ProcessId})");
            }

            GameChanged?.Invoke(next);
        }
    }

    /// <summary>First running process whose executable is in the games / watched apps list (its root process).</summary>
    internal static DetectedGame? FindWatchedProcess(AppConfig cfg, IReadOnlyList<Win32.ProcessInfo> processes)
    {
        foreach (var (exe, name) in cfg.Games)
        {
            if (Win32.FindRootProcess(processes, exe) is { } pid && pid != Environment.ProcessId)
            {
                return new DetectedGame(pid, exe, name);
            }
        }

        return null;
    }

    private static ForegroundApp? ReadForegroundApp()
    {
        var hwnd = Win32.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        Win32.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0 || Win32.GetProcessPath((int)pid) is not { } path || !Win32.GetWindowRect(hwnd, out var rect))
        {
            return null;
        }

        return new ForegroundApp((int)pid, path, Win32.GetWindowTitle(hwnd),
            rect.Right - rect.Left, rect.Bottom - rect.Top, Win32.IsFullscreen(hwnd));
    }

    /// <summary>Whether the foreground app is a game. <paramref name="now"/> is in milliseconds.</summary>
    internal DetectedGame? Detect(AppConfig cfg, ForegroundApp app, long now)
    {
        var fullscreenPid = _fullscreenPid;
        _fullscreenPid = 0;

        var exe = Path.GetFileName(app.Path);
        if (cfg.Games.TryGetValue(exe, out var listedName))
        {
            return new DetectedGame(app.ProcessId, exe, listedName);
        }

        if (IsIgnored(cfg, exe))
        {
            return null;
        }

        if (KnownGameName(exe, app.Title) is { } knownName)
        {
            return new DetectedGame(app.ProcessId, exe, knownName);
        }

        if (app.Path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (app.Width >= MinStoreWindowWidth && app.Height >= MinStoreWindowHeight && IsStoreGame(app.Path))
        {
            return new DetectedGame(app.ProcessId, exe, ResolveDisplayName(app.Title, app.Path));
        }

        if (!cfg.DetectFullscreenApps || !app.IsFullscreen)
        {
            return null;
        }

        _fullscreenPid = app.ProcessId;
        if (fullscreenPid != app.ProcessId)
        {
            _fullscreenSince = now;
        }

        return now - _fullscreenSince >= FullscreenConfirmationMs
            ? new DetectedGame(app.ProcessId, exe, ResolveDisplayName(app.Title, app.Path))
            : null;
    }

    private static string? KnownGameName(string exe, string title)
    {
        if (KnownGames.TryGetValue(exe, out var name))
        {
            return name;
        }

        // Minecraft Java runs on the generic Java launcher, so the window title has to confirm it.
        var isJava = exe.Equals("javaw.exe", StringComparison.OrdinalIgnoreCase) ||
                     exe.Equals("java.exe", StringComparison.OrdinalIgnoreCase);
        return isJava && title.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase) ? "Minecraft" : null;
    }

    /// <summary>Installed in a Steam library or in the Epic Games folder, leaving out tools and crash reporters.</summary>
    internal static bool IsStoreGame(string path)
    {
        if (Path.GetFileName(path).Contains("crash", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (FolderAfter(path, @"\steamapps\common\") is { } steamFolder)
        {
            return !SteamTools.Contains(steamFolder);
        }

        // The Epic folder also holds the store itself and the Unreal Engine editor.
        return FolderAfter(path, @"\Epic Games\") is { } epicFolder &&
               !epicFolder.Equals("Launcher", StringComparison.OrdinalIgnoreCase) &&
               !epicFolder.Equals("DirectXRedist", StringComparison.OrdinalIgnoreCase) &&
               !epicFolder.StartsWith("UE_", StringComparison.OrdinalIgnoreCase);
    }

    private static string? FolderAfter(string path, string marker)
    {
        var start = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return null;
        }

        start += marker.Length;
        var end = path.IndexOf('\\', start);
        return end < 0 ? null : path[start..end];
    }

    /// <summary>Never counted as a game by fullscreen detection: the user's ignore list and Windows' own overlays.</summary>
    internal static bool IsIgnored(AppConfig cfg, string exe) =>
        SystemOverlays.Contains(exe) || cfg.IgnoredProcesses.Contains(exe, StringComparer.OrdinalIgnoreCase);

    /// <summary>Window title first (usually the game name), then file metadata, then the executable name.</summary>
    internal static string ResolveDisplayName(string windowTitle, string path)
    {
        var title = CleanName(windowTitle);
        if (title.Length is > 0 and <= 60)
        {
            return title;
        }

        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            var product = CleanName(info.ProductName);
            if (product.Length > 0 && !product.Contains("Unreal", StringComparison.OrdinalIgnoreCase))
            {
                return product;
            }

            var description = CleanName(info.FileDescription);
            if (description.Length > 0)
            {
                return description;
            }
        }
        catch (FileNotFoundException)
        {
        }

        return CleanName(Path.GetFileNameWithoutExtension(path).Replace("-Win64-Shipping", "", StringComparison.OrdinalIgnoreCase));
    }

    internal static string CleanName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var cleaned = value.Replace("™", "").Replace("®", "").Replace("©", "");
        return string.Join(' ', cleaned.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
