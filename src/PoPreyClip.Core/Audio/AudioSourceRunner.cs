using System.Runtime.InteropServices;
using PoPreyClip.Config;
using PoPreyClip.Games;
using PoPreyClip.Native;

namespace PoPreyClip.Audio;

/// <summary>What a source should capture right now: one process tree, or one microphone.</summary>
internal abstract record CaptureTarget(string Description)
{
    public sealed record Process(int ProcessId, string Description) : CaptureTarget(Description);

    public sealed record Device(string DeviceId, string Description) : CaptureTarget(Description);
}

/// <summary>
/// Keeps one configured audio source alive. On every tick it resolves the current targets
/// (game PID, every open copy of an app, or microphone) and restarts capture when a target changes or fails,
/// so capture follows a relevant process when it starts or exits.
/// </summary>
/// <param name="quiet">Logs only failures; used by the level preview, which starts and stops with the Audio page.</param>
internal sealed class AudioSourceRunner(AudioSourceConfig source, GameDetector games, bool quiet = false) : IDisposable
{
    /// <summary>Copies of one app captured at the same time. More than two is already unusual.</summary>
    private const int MaxTargets = 8;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);
    private readonly Dictionary<CaptureTarget, (WasapiCapture Capture, PcmFifo Input)> _captures = [];
    private readonly Dictionary<CaptureTarget, DateTime> _failures = [];

    public string Id { get; } = source.Id;

    public string Name { get; } = source.Name;

    /// <summary>The captured audio; the pacer drains it every 10 ms.</summary>
    public SourceBuffer Audio { get; } = new();

    public void Tick(IReadOnlyList<Win32.ProcessInfo> processes)
    {
        IReadOnlyList<CaptureTarget> desired;
        try
        {
            desired = Resolve(processes);
        }
        catch (COMException ex)
        {
            Log.Warn($"[{Name}] Não foi possível listar dispositivos: {ex.Message}");
            return;
        }

        foreach (var (target, running) in _captures.ToList())
        {
            if (running.Capture.Faulted || !desired.Contains(target))
            {
                Stop(target);
            }
        }

        foreach (var target in _failures.Keys.Where(t => !desired.Contains(t)).ToList())
        {
            _failures.Remove(target);
        }

        foreach (var target in desired)
        {
            if (!_captures.ContainsKey(target) &&
                (!_failures.TryGetValue(target, out var failedAt) || DateTime.UtcNow - failedAt >= RetryDelay))
            {
                Start(target);
            }
        }
    }

    private IReadOnlyList<CaptureTarget> Resolve(IReadOnlyList<Win32.ProcessInfo> processes)
    {
        if (Id.Equals(AudioSourceIds.GameAudio, StringComparison.OrdinalIgnoreCase))
        {
            var game = games.CurrentGame;
            return game is null ? [] : [new CaptureTarget.Process(game.ProcessId, $"{game.DisplayName} (PID {game.ProcessId})")];
        }

        if (Id.Equals(AudioSourceIds.Microphone, StringComparison.OrdinalIgnoreCase))
        {
            var device = AudioDevices.ResolveMicrophone(source.Device);
            return device is null ? [] : [new CaptureTarget.Device(device.Id, device.Name)];
        }

        return Win32.FindRootProcesses(processes, Id)
            .Take(MaxTargets)
            .Select(pid => new CaptureTarget.Process(pid, $"{Id} (PID {pid})"))
            .ToList();
    }

    private void Start(CaptureTarget target)
    {
        var input = Audio.AddInput();
        WasapiCapture? capture = null;
        try
        {
            capture = target switch
            {
                CaptureTarget.Process p => AudioDevices.CreateProcessCapture(p.ProcessId, input, target.Description),
                CaptureTarget.Device d => AudioDevices.CreateMicrophoneCapture(d.DeviceId, input, target.Description),
                _ => throw new InvalidOperationException(),
            };
            capture.Start();
            _captures[target] = (capture, input);
            _failures.Remove(target);
            if (!quiet)
            {
                Log.Info($"[{Name}] Capturando: {target.Description}");
            }
        }
        catch (Exception ex) when (ex is COMException or TimeoutException or InvalidCastException or AggregateException)
        {
            capture?.Dispose();
            Audio.RemoveInput(input);
            _failures[target] = DateTime.UtcNow;
            Log.Warn($"[{Name}] Falha ao iniciar captura de {target.Description}: {ex.GetBaseException().Message}");
        }
    }

    private void Stop(CaptureTarget target)
    {
        if (!_captures.Remove(target, out var running))
        {
            return;
        }

        running.Capture.Dispose();
        Audio.RemoveInput(running.Input);
        if (!quiet)
        {
            Log.Info($"[{Name}] Captura parada.");
        }
    }

    public void Dispose()
    {
        foreach (var target in _captures.Keys.ToList())
        {
            Stop(target);
        }
    }
}
