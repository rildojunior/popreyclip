using System.Diagnostics;
using PoPreyClip.Audio;
using PoPreyClip.Config;

namespace PoPreyClip.Recording;

internal enum TrialVerdict
{
    /// <summary>The new FFmpeg works, or the current one is no better.</summary>
    Install,

    /// <summary>The new FFmpeg fails where the current one works.</summary>
    KeepCurrent,

    /// <summary>The new FFmpeg fails and there is no other one on this PC.</summary>
    NoAlternative,
}

/// <summary>
/// Proves that a downloaded FFmpeg can record before PoPreyClip switches to it: a few seconds of a black picture and
/// silence go through the same recorder and exporter as a real clip (the screen and the microphone are not touched).
/// Any FFmpeg version can drop an option the app uses, or need a newer video driver, and then nothing would record.
/// </summary>
internal static class FfmpegTrial
{
    private static readonly string[] TrackTitles = ["Mix", "Teste"];
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Options of the capture filters the recorder uses. They are only looked up, not run.</summary>
    private static readonly (string Filter, string[] Options)[] CaptureFilters =
    [
        ("ddagrab", ["output_idx", "framerate", "draw_mouse"]),
        ("gfxcapture", ["hwnd", "max_framerate", "capture_cursor", "width", "height", "resize_mode", "scale_aspect"]),
    ];

    /// <summary>
    /// Compares a new FFmpeg with the one in use. A failure only counts against the new one when the current one
    /// passes right after and the new one fails again, so a busy PC is not mistaken for a bad FFmpeg.
    /// </summary>
    /// <param name="current">Trial of the FFmpeg in use, or null when there is none.</param>
    public static async Task<(TrialVerdict Verdict, string? Problem)> CompareAsync(Func<Task<string?>> candidate, Func<Task<string?>>? current)
    {
        var problem = await candidate();
        if (problem is null)
        {
            return (TrialVerdict.Install, null);
        }

        if (current is null)
        {
            return (TrialVerdict.NoAlternative, problem);
        }

        if (await current() is not null)
        {
            return (TrialVerdict.Install, problem);
        }

        problem = await candidate();
        return (problem is null ? TrialVerdict.Install : TrialVerdict.KeepCurrent, problem);
    }

    /// <summary>Records and saves a tiny clip in a temporary folder. Returns what went wrong, or null when it worked.</summary>
    public static async Task<string?> RunAsync(string ffmpeg, string ffprobe, AppConfig settings, string encoder)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"popreyclip-teste-{Guid.NewGuid():N}");
        try
        {
            if (await FindMissingOptionAsync(ffmpeg) is { } missing)
            {
                return missing;
            }

            var config = ConfigStore.Clone(settings);
            config.FfmpegPath = ffmpeg;
            config.FfprobePath = ffprobe;
            config.ClipFolder = folder;
            config.ClipSeconds = 2;
            config.Video.Encoder = encoder;
            config.Video.Fps = 30;
            config.Video.SegmentSeconds = 1;
            var clip = await Task.Run(() => RecordAsync(config));
            return await CheckClipAsync(ffprobe, clip);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return ex.Message;
        }
        finally
        {
            try
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static async Task<string?> FindMissingOptionAsync(string ffmpeg)
    {
        foreach (var (filter, options) in CaptureFilters)
        {
            var help = await Ffmpeg.RunAsync(ffmpeg, ["-hide_banner", "-h", "filter=" + filter]);
            var words = help.StandardOutput.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
            if (options.FirstOrDefault(o => !words.Contains(o)) is { } option)
            {
                return $"A captura {filter} não tem mais a opção {option}.";
            }
        }

        return null;
    }

    private static async Task<string> RecordAsync(AppConfig config)
    {
        using var stop = new CancellationTokenSource();
        var sinks = TrackTitles.Select((title, i) => new PipeAudioSink($"popreyclip-teste-{Guid.NewGuid():N}-{i}", title)).ToList();
        var recorder = new ReplayRecorder(config, VideoSource.Test);
        var feeding = Task.CompletedTask;
        try
        {
            recorder.Start(sinks, () => feeding = Task.Run(() => FeedSilenceAsync(sinks, stop.Token)));
            var clock = Stopwatch.StartNew();
            while (recorder.GetRecentSegments(ReplayRecorder.VideoSegmentPrefix, 4).Count < 4
                || recorder.GetRecentSegments(ReplayRecorder.AudioSegmentPrefix, 4).Count < 4)
            {
                if (recorder.HasExited || clock.Elapsed > RecordTimeout)
                {
                    throw new InvalidOperationException($"A gravação de teste não funcionou: {recorder.ReadFfmpegLogTail()}");
                }

                await Task.Delay(100);
            }

            return await new ClipExporter(() => config, recorder, TrackTitles).SaveAsync("Teste");
        }
        finally
        {
            stop.Cancel();
            await feeding;
            sinks.ForEach(s => s.Dispose());
            recorder.Dispose();
        }
    }

    /// <summary>Silence at the speed of real audio, like the mixer sends it.</summary>
    private static async Task FeedSilenceAsync(List<PipeAudioSink> sinks, CancellationToken stop)
    {
        var chunk = new byte[AudioFormat.SampleRate / 100 * AudioFormat.BytesPerFrame];
        var clock = Stopwatch.StartNew();
        for (long sent = 0; !stop.IsCancellationRequested;)
        {
            for (; sent < clock.ElapsedMilliseconds / 10; sent++)
            {
                sinks.ForEach(s => s.Write(chunk));
            }

            await Task.Delay(10, CancellationToken.None);
        }
    }

    private static async Task<string?> CheckClipAsync(string ffprobe, string clip)
    {
        var streams = await Ffmpeg.RunCheckedAsync(ffprobe,
            ["-v", "error", "-show_entries", "stream=codec_type", "-of", "csv=p=0", clip], "ffprobe");
        var types = streams.StandardOutput.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var seconds = await Ffmpeg.ProbeDurationAsync(ffprobe, clip);
        return types.Count(t => t == "video") == 1 && types.Count(t => t == "audio") == TrackTitles.Length && seconds >= 1.5
            ? null
            : $"O clipe de teste saiu incompleto ({string.Join(", ", types)}; {Ffmpeg.Format(seconds)} s).";
    }
}
