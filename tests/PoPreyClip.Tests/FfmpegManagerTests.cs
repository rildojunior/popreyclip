using PoPreyClip.Config;
using PoPreyClip.Recording;
using PoPreyClip.Updates;

namespace PoPreyClip.Tests;

public class FfmpegManagerTests
{
    [Fact]
    public void Picks_the_essentials_zip_with_its_checksum()
    {
        const string json = """
            {
              "tag_name": "9.0.2",
              "assets": [
                { "name": "ffmpeg-9.0.2-essentials_build.7z", "size": 35430500, "browser_download_url": "https://x/ess.7z", "digest": "sha256:aaa" },
                { "name": "ffmpeg-9.0.2-essentials_build.zip", "size": 114768076, "browser_download_url": "https://x/ess.zip", "digest": "sha256:60f4" },
                { "name": "ffmpeg-9.0.2-full_build.zip", "size": 257736868, "browser_download_url": "https://x/full.zip" }
              ]
            }
            """;

        var release = FfmpegManager.ParseRelease(json);

        Assert.Equal(new Version(9, 0, 2), release.Version);
        Assert.Equal("https://x/ess.zip", release.DownloadUrl);
        Assert.Equal(114768076, release.Size);
        Assert.Equal("60f4", release.Sha256);
    }

    [Fact]
    public void Release_without_the_essentials_zip_is_rejected()
    {
        const string json = """{ "tag_name": "9.0.2", "assets": [ { "name": "ffmpeg-9.0.2-full_build.7z", "size": 1, "browser_download_url": "https://x" } ] }""";

        Assert.Throws<InvalidDataException>(() => FfmpegManager.ParseRelease(json));
    }

    [Fact]
    public void Newest_complete_copy_comes_first()
    {
        var root = Path.Combine(Path.GetTempPath(), $"popreyclip-ffmpeg-{Guid.NewGuid():N}");
        try
        {
            CreateCopy(root, "8.0.1", complete: true);
            CreateCopy(root, "9.0.2", complete: true);
            CreateCopy(root, "10.0", complete: false);
            Directory.CreateDirectory(Path.Combine(root, "9.1.0.tmp"));

            var versions = FfmpegManager.InstalledVersions(root);

            Assert.Equal([new Version(9, 0, 2), new Version(8, 0, 1)], versions.Select(v => v.Version));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("ok", "ok", "Install", 0)]
    [InlineData("fail,fail", "ok", "KeepCurrent", 1)]
    [InlineData("fail,ok", "ok", "Install", 1)]
    [InlineData("fail", "fail", "Install", 1)]
    [InlineData("fail", null, "NoAlternative", 0)]
    [InlineData("ok", null, "Install", 0)]
    public async Task A_new_version_is_refused_only_when_the_current_one_does_better(string candidate, string? current, string verdict, int currentRuns)
    {
        var results = new Queue<string>(candidate.Split(','));
        var runs = 0;

        var result = await FfmpegTrial.CompareAsync(
            () => Task.FromResult(results.Dequeue() == "ok" ? null : "erro"),
            current is null ? null : () =>
            {
                runs++;
                return Task.FromResult(current == "ok" ? null : "erro");
            });

        Assert.Equal(verdict, result.Verdict.ToString());
        Assert.Equal(currentRuns, runs);
        Assert.Empty(results);
    }

    [Theory]
    [InlineData("h264_nvenc")]
    [InlineData("h264_amf")]
    [InlineData("libx264")]
    public void The_trial_never_films_the_screen(string encoder)
    {
        var config = new AppConfig();
        config.Normalize();

        var args = ReplayRecorder.BuildVideoArguments(config, encoder, VideoSource.Test, DateTimeOffset.UtcNow);

        Assert.StartsWith("color=", args[args.IndexOf("-i") + 1]);
        Assert.DoesNotContain(args, a => a.Contains("ddagrab") || a.Contains("gfxcapture") || a.Contains("hwdownload"));
        Assert.Contains(encoder, args);
    }

    private static void CreateCopy(string root, string version, bool complete)
    {
        var directory = Directory.CreateDirectory(Path.Combine(root, version)).FullName;
        File.WriteAllText(Path.Combine(directory, "ffmpeg.exe"), "");
        if (complete)
        {
            File.WriteAllText(Path.Combine(directory, "ffprobe.exe"), "");
        }
    }
}
