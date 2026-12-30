using System.Runtime.InteropServices;

namespace PoPreyClip.Audio;

/// <summary>
/// Audio of one source waiting to be read. Normally there is a single capture behind it; when several copies of the
/// same app are open, each has its own <see cref="PcmFifo"/> and reading mixes them.
/// </summary>
internal sealed class SourceBuffer
{
    private readonly object _gate = new();
    private volatile PcmFifo[] _inputs = [];
    private byte[] _scratch = [];

    /// <summary>Bytes waiting in the fullest input.</summary>
    public int Available
    {
        get
        {
            var most = 0;
            foreach (var input in _inputs)
            {
                most = Math.Max(most, input.Available);
            }

            return most;
        }
    }

    /// <summary>Adds an input with room for about two seconds of audio.</summary>
    public PcmFifo AddInput()
    {
        var input = new PcmFifo(AudioFormat.SampleRate * AudioFormat.BytesPerFrame * 2);
        lock (_gate)
        {
            _inputs = [.. _inputs, input];
        }

        return input;
    }

    public void RemoveInput(PcmFifo input)
    {
        lock (_gate)
        {
            _inputs = _inputs.Where(i => i != input).ToArray();
        }
    }

    /// <summary>Drops the oldest audio of every input that holds more than <paramref name="maxBytes"/>.</summary>
    public void TrimTo(int maxBytes)
    {
        foreach (var input in _inputs)
        {
            var excess = input.Available - maxBytes;
            if (excess > 0)
            {
                input.Drop(excess - excess % AudioFormat.BytesPerFrame);
            }
        }
    }

    /// <summary>Fills <paramref name="destination"/> with the mixed inputs; what is missing becomes silence.</summary>
    public void Read(Span<byte> destination)
    {
        var inputs = _inputs;
        var read = inputs.Length > 0 ? inputs[0].Read(destination) : 0;
        destination[read..].Clear();
        for (var i = 1; i < inputs.Length; i++)
        {
            if (_scratch.Length < destination.Length)
            {
                _scratch = new byte[destination.Length];
            }

            read = inputs[i].Read(_scratch.AsSpan(0, destination.Length));
            var mixed = MemoryMarshal.Cast<byte, short>(destination[..read]);
            var added = MemoryMarshal.Cast<byte, short>(_scratch.AsSpan(0, read));
            for (var s = 0; s < mixed.Length; s++)
            {
                mixed[s] = (short)Math.Clamp(mixed[s] + added[s], short.MinValue, short.MaxValue);
            }
        }
    }
}
