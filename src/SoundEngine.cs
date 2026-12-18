using System.Runtime.InteropServices;

namespace Arkanoid.Game;

public enum Sfx { Paddle, Wall, BrickHit, BrickBreak, Launch, PowerUp, LoseLife, LevelClear, GameOver, Firework, Pause }

/// <summary>
/// Маленький микшер поверх winmm waveOut: несколько звуков одновременно, низкая задержка,
/// без внешних файлов и пакетов. Все эффекты синтезируются в <see cref="Synth"/>.
/// </summary>
public sealed class SoundEngine : IDisposable
{
    public const int Rate = 44100;
    const int BufferSamples = 512, BufferCount = 4, MaxVoices = 24;

    readonly float[][] _sfx;
    readonly List<Voice> _voices = new();
    readonly object _lock = new();
    readonly AutoResetEvent _event = new(false);
    readonly IntPtr[] _headers = new IntPtr[BufferCount];
    readonly IntPtr[] _data = new IntPtr[BufferCount];
    readonly float[] _mix = new float[BufferSamples];
    readonly short[] _pcm = new short[BufferSamples];
    IntPtr _hwo;
    Thread? _thread;
    volatile bool _running;
    bool _disposed;

    public bool Muted { get; set; }
    public float Volume { get; set; } = 0.7f;

    sealed class Voice
    {
        public float[] Data = null!;
        public double Pos, Step;
        public float Vol;
    }

    public SoundEngine()
    {
        _sfx = Synth.BuildAll();
        try { Open(); }
        catch { _hwo = IntPtr.Zero; } // нет аудиоустройства — играем молча
    }

    public void Play(Sfx sfx, double volume = 1, double pitch = 1)
    {
        if (_hwo == IntPtr.Zero || Muted) return;
        var v = new Voice { Data = _sfx[(int)sfx], Step = pitch, Vol = (float)volume };
        lock (_lock)
        {
            if (_voices.Count >= MaxVoices) _voices.RemoveAt(0);
            _voices.Add(v);
        }
    }

    void Open()
    {
        var fmt = new WAVEFORMATEX
        {
            wFormatTag = 1, nChannels = 1, nSamplesPerSec = Rate,
            wBitsPerSample = 16, nBlockAlign = 2, nAvgBytesPerSec = Rate * 2,
        };
        if (waveOutOpen(out _hwo, WAVE_MAPPER, ref fmt, _event.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CALLBACK_EVENT) != 0)
        {
            _hwo = IntPtr.Zero;
            return;
        }

        int hdrSize = Marshal.SizeOf<WAVEHDR>();
        for (int i = 0; i < BufferCount; i++)
        {
            _data[i] = Marshal.AllocHGlobal(BufferSamples * 2);
            _headers[i] = Marshal.AllocHGlobal(hdrSize);
            Marshal.StructureToPtr(new WAVEHDR { lpData = _data[i], dwBufferLength = BufferSamples * 2 }, _headers[i], false);
            waveOutPrepareHeader(_hwo, _headers[i], hdrSize);
        }

        _running = true;
        _thread = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Audio" };
        _thread.Start();
    }

    void Loop()
    {
        int hdrSize = Marshal.SizeOf<WAVEHDR>();
        int flagsOffset = (int)Marshal.OffsetOf<WAVEHDR>(nameof(WAVEHDR.dwFlags));

        for (int i = 0; i < BufferCount; i++)
        {
            Fill(i);
            waveOutWrite(_hwo, _headers[i], hdrSize);
        }

        while (_running)
        {
            _event.WaitOne(50);
            for (int i = 0; i < BufferCount && _running; i++)
            {
                if ((Marshal.ReadInt32(_headers[i], flagsOffset) & WHDR_DONE) == 0) continue;
                Fill(i);
                waveOutWrite(_hwo, _headers[i], hdrSize);
            }
        }
    }

    void Fill(int buffer)
    {
        Array.Clear(_mix);
        lock (_lock)
        {
            for (int v = _voices.Count - 1; v >= 0; v--)
            {
                var voice = _voices[v];
                var d = voice.Data;
                bool finished = false;
                for (int s = 0; s < BufferSamples; s++)
                {
                    int idx = (int)voice.Pos;
                    if (idx + 1 >= d.Length) { finished = true; break; }
                    double frac = voice.Pos - idx;
                    _mix[s] += (float)(d[idx] + (d[idx + 1] - d[idx]) * frac) * voice.Vol;
                    voice.Pos += voice.Step;
                }
                if (finished) _voices.RemoveAt(v);
            }
        }

        float master = Muted ? 0 : Volume;
        for (int s = 0; s < BufferSamples; s++)
            _pcm[s] = (short)(Math.Tanh(_mix[s] * master) * 32767 * 0.95); // мягкое ограничение

        Marshal.Copy(_pcm, 0, _data[buffer], BufferSamples);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _running = false;
        _event.Set();
        _thread?.Join(300);
        if (_hwo != IntPtr.Zero)
        {
            waveOutReset(_hwo);
            int hdrSize = Marshal.SizeOf<WAVEHDR>();
            for (int i = 0; i < BufferCount; i++)
            {
                waveOutUnprepareHeader(_hwo, _headers[i], hdrSize);
                Marshal.FreeHGlobal(_headers[i]);
                Marshal.FreeHGlobal(_data[i]);
            }
            waveOutClose(_hwo);
            _hwo = IntPtr.Zero;
        }
        _event.Dispose();
    }

    // ───────────── winmm ─────────────

    const uint WAVE_MAPPER = 0xFFFFFFFF, CALLBACK_EVENT = 0x00050000;
    const int WHDR_DONE = 0x1;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct WAVEFORMATEX
    {
        public ushort wFormatTag, nChannels;
        public uint nSamplesPerSec, nAvgBytesPerSec;
        public ushort nBlockAlign, wBitsPerSample, cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WAVEHDR
    {
        public IntPtr lpData;
        public uint dwBufferLength, dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags, dwLoops;
        public IntPtr lpNext, reserved;
    }

    [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr hwo, uint deviceId, ref WAVEFORMATEX fmt, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr hwo, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr hwo);
    [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr hwo);
}

/// <summary>Процедурный синтез ретро-эффектов.</summary>
static class Synth
{
    const int Rate = SoundEngine.Rate;
    enum Wave { Sine, Square, Triangle, Saw }

    static readonly Random Rng = new(1);

    public static float[][] BuildAll()
    {
        var all = new float[Enum.GetValues<Sfx>().Length][];

        all[(int)Sfx.Paddle] = Mix(
            Tone(0.13, 330, 210, Wave.Sine, 0.7, decay: 1.6),
            Tone(0.07, 660, 420, Wave.Triangle, 0.25, decay: 2));

        all[(int)Sfx.Wall] = Tone(0.04, 1800, 1500, Wave.Sine, 0.22, decay: 3);

        all[(int)Sfx.BrickHit] = Mix(
            LowPass(Tone(0.07, 1250, 1000, Wave.Square, 0.16, decay: 3, duty: 0.3), 0.35),
            Noise(0.03, 0.2, 0.5, 3));

        all[(int)Sfx.BrickBreak] = Mix(
            LowPass(Tone(0.17, 1046.5, 1046.5, Wave.Square, 0.15, decay: 2, duty: 0.25), 0.4),
            Tone(0.17, 2093, 2093, Wave.Sine, 0.12, decay: 2.5),
            Noise(0.09, 0.22, 0.25, 2));

        all[(int)Sfx.Launch] = Mix(
            LowPass(Tone(0.2, 280, 1100, Wave.Square, 0.14, decay: 1), 0.3),
            Tone(0.2, 560, 2200, Wave.Sine, 0.12, decay: 1.2));

        all[(int)Sfx.PowerUp] = Seq(0.055, 0.14, Wave.Square, 0.13, 72, 76, 79, 84, 88);

        all[(int)Sfx.LoseLife] = Mix(
            LowPass(Tone(0.75, 700, 55, Wave.Saw, 0.32, decay: 1), 0.15),
            Noise(0.55, 0.3, 0.08, 1.5));

        all[(int)Sfx.LevelClear] = Mix(
            Seq(0.1, 0.22, Wave.Square, 0.12, 72, 76, 79, 84, 79),
            Shift(Tone(0.7, Freq(84), Freq(84), Wave.Square, 0.12, decay: 1.2, duty: 0.25), 0.5),
            Shift(Tone(0.7, Freq(88), Freq(88), Wave.Triangle, 0.2, decay: 1.2), 0.5));

        all[(int)Sfx.GameOver] = Mix(
            Seq(0.3, 0.35, Wave.Triangle, 0.3, 67, 63),
            Seq(0.3, 0.35, Wave.Square, 0.07, 55, 51),
            Shift(Tone(1.0, Freq(60), Freq(58), Wave.Triangle, 0.3, decay: 1.2), 0.6),
            Shift(Tone(1.0, Freq(48), Freq(46), Wave.Square, 0.07, decay: 1.2), 0.6));

        all[(int)Sfx.Firework] = Mix(
            Noise(0.5, 0.35, 0.12, 2.5),
            Tone(0.09, 2200, 400, Wave.Sine, 0.15, decay: 2));

        all[(int)Sfx.Pause] = Tone(0.09, 880, 660, Wave.Triangle, 0.3, decay: 2);

        return all;
    }

    /// <summary>Частота MIDI-ноты (69 = A4).</summary>
    static double Freq(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);

    static float[] Tone(double dur, double f0, double f1, Wave wave, double vol,
        double attack = 0.004, double decay = 2, double duty = 0.5)
    {
        int n = (int)(dur * Rate);
        var buf = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / n;
            double f = f0 * Math.Pow(f1 / f0, t); // экспоненциальный свип
            phase += f / Rate;
            phase -= Math.Floor(phase);
            double s = wave switch
            {
                Wave.Sine => Math.Sin(2 * Math.PI * phase),
                Wave.Square => phase < duty ? 1 : -1,
                Wave.Triangle => 4 * Math.Abs(phase - 0.5) - 1,
                _ => 2 * phase - 1,
            };
            double env = Math.Min(1, i / (attack * Rate)) * Math.Pow(1 - t, decay);
            buf[i] = (float)(s * env * vol);
        }
        return buf;
    }

    static float[] Noise(double dur, double vol, double smoothing, double decay)
    {
        int n = (int)(dur * Rate);
        var buf = new float[n];
        double y = 0;
        for (int i = 0; i < n; i++)
        {
            y += smoothing * (Rng.NextDouble() * 2 - 1 - y);
            buf[i] = (float)(y * vol * Math.Pow(1 - (double)i / n, decay));
        }
        return buf;
    }

    static float[] LowPass(float[] buf, double a)
    {
        double y = 0;
        for (int i = 0; i < buf.Length; i++)
        {
            y += a * (buf[i] - y);
            buf[i] = (float)y;
        }
        return buf;
    }

    static float[] Shift(float[] buf, double seconds)
    {
        int off = (int)(seconds * Rate);
        var res = new float[buf.Length + off];
        Array.Copy(buf, 0, res, off, buf.Length);
        return res;
    }

    static float[] Seq(double step, double noteDur, Wave wave, double vol, params int[] notes) =>
        Mix(notes.Select((m, i) => Shift(Tone(noteDur, Freq(m), Freq(m), wave, vol, decay: 1.5, duty: 0.25), i * step)).ToArray());

    static float[] Mix(params float[][] parts)
    {
        var res = new float[parts.Max(p => p.Length)];
        foreach (var p in parts)
            for (int i = 0; i < p.Length; i++) res[i] += p[i];
        return res;
    }
}
