using PoPreyClip.Config;
using PoPreyClip.Games;

namespace PoPreyClip.Tests;

public class GameDetectionTests
{
    private const int Confirmation = GameDetector.FullscreenConfirmationMs;

    private static ForegroundApp Window(string path, string title = "Janela", bool fullscreen = false, int width = 1280, int height = 720) =>
        new(42, path, title, width, height, fullscreen);

    private static DetectedGame? Detect(ForegroundApp app, AppConfig? config = null) =>
        new GameDetector(() => new AppConfig()).Detect(config ?? new AppConfig(), app, 0);

    [Theory]
    [InlineData(@"C:\Roblox\RobloxPlayerBeta.exe", "Roblox", "Roblox")]
    [InlineData(@"C:\XboxGames\Minecraft\Minecraft.Windows.exe", "Minecraft", "Minecraft")]
    [InlineData(@"C:\Java\bin\javaw.exe", "Minecraft* 1.21.4 - Multiplayer", "Minecraft")]
    public void Known_games_count_in_a_window(string path, string title, string expected) =>
        Assert.Equal(expected, Detect(Window(path, title))?.DisplayName);

    [Fact]
    public void Other_java_programs_are_not_minecraft() =>
        Assert.Null(Detect(Window(@"C:\Java\bin\javaw.exe", "Editor de texto")));

    [Theory]
    [InlineData(@"D:\SteamLibrary\steamapps\common\Terraria\Terraria.exe", true)]
    [InlineData(@"C:\Program Files\Epic Games\RocketLeague\Binaries\RocketLeague.exe", true)]
    [InlineData(@"D:\SteamLibrary\steamapps\common\wallpaper_engine\wallpaper64.exe", false)]
    [InlineData(@"D:\SteamLibrary\steamapps\common\Terraria\UnityCrashHandler64.exe", false)]
    [InlineData(@"C:\Program Files\Epic Games\Launcher\Portal\EpicGamesLauncher.exe", false)]
    [InlineData(@"C:\Program Files\Epic Games\UE_5.4\Engine\UnrealEditor.exe", false)]
    public void Store_games_count_in_a_window_but_tools_do_not(string path, bool isGame) =>
        Assert.Equal(isGame, Detect(Window(path)) is not null);

    [Fact]
    public void Small_window_of_a_store_game_does_not_count() =>
        Assert.Null(Detect(Window(@"D:\steamapps\common\Terraria\Terraria.exe", width: 400, height: 200)));

    [Fact]
    public void Ignore_list_wins_over_known_and_store_games()
    {
        var config = new AppConfig { IgnoredProcesses = ["RobloxPlayerBeta.exe"] };

        Assert.Null(Detect(Window(@"C:\Roblox\RobloxPlayerBeta.exe"), config));
    }

    [Fact]
    public void Unknown_app_must_stay_fullscreen_to_count()
    {
        var detector = new GameDetector(() => new AppConfig());
        var config = new AppConfig();
        var app = Window(@"D:\Jogos\Indie.exe", "Indie", fullscreen: true);

        Assert.Null(detector.Detect(config, app, 1000));
        Assert.Null(detector.Detect(config, app, 1000 + Confirmation - 1));
        Assert.Equal("Indie", detector.Detect(config, app, 1000 + Confirmation)?.DisplayName);
    }

    [Fact]
    public void Leaving_fullscreen_restarts_the_confirmation()
    {
        var detector = new GameDetector(() => new AppConfig());
        var config = new AppConfig();
        var app = Window(@"D:\Jogos\Indie.exe", fullscreen: true);

        Assert.Null(detector.Detect(config, app, 0));
        Assert.Null(detector.Detect(config, app with { IsFullscreen = false }, 2000));
        Assert.Null(detector.Detect(config, app, Confirmation));
    }

    [Fact]
    public void Claude_app_never_counts_as_a_game()
    {
        var detector = new GameDetector(() => new AppConfig());
        var config = new AppConfig();
        var app = Window(@"C:\Program Files\WindowsApps\Claude\app\Claude.exe", fullscreen: true);

        Assert.Null(detector.Detect(config, app, 0));
        Assert.Null(detector.Detect(config, app, Confirmation));
    }
}
