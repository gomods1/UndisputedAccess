using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using UndisputedAccess.Core;

namespace UndisputedAccess.Audio
{
    /// <summary>
    /// The mod's own audio output (template 14.2): a winmm waveOut stream, separate from the game's FMOD
    /// mixer, so cues are never ducked, paused or filtered by the game. 48 kHz stereo 16-bit, four 10 ms
    /// buffers: about 30 to 40 ms from Play() to the speaker.
    /// A dedicated thread mixes voices; the game thread only enqueues voice requests (lock-free queue).
    /// </summary>
    internal static class AudioEngine
    {
        internal const int Rate = 48000;
        private const int BufferFrames = 480; // 10 ms
        private const int BufferCount = 4;

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag, nChannels;
            public uint nSamplesPerSec, nAvgBytesPerSec;
            public ushort nBlockAlign, wBitsPerSample, cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength, dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags, dwLoops;
            public IntPtr lpNext, reserved;
        }

        [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr h, uint dev, ref WAVEFORMATEX fmt, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr h, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr h);

        private const uint WAVE_MAPPER = 0xFFFFFFFF, CALLBACK_EVENT = 0x00050000, WHDR_DONE = 1;

        private sealed class Voice
        {
            public float[] Samples;
            public int Pos, Delay;
            public float Gain, Pan;
        }

        private static readonly ConcurrentQueue<Voice> Incoming = new ConcurrentQueue<Voice>();
        private static readonly List<Voice> Active = new List<Voice>();
        private static Thread _thread;
        private static volatile bool _run;
        private static IntPtr _wave;
        private static AutoResetEvent _event;

        internal static bool Running => _run;

        internal static void Start()
        {
            if (_run) return;
            _run = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "UndisputedAccess audio", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        internal static void Stop()
        {
            _run = false;
            try { _thread?.Join(500); } catch { }
        }

        /// <summary>Queue a sound. pan -1 left .. +1 right; gain 0..1 (times the cue volume setting); delay in seconds.</summary>
        internal static void Play(float[] samples, float gain = 1f, float pan = 0f, float delay = 0f)
        {
            if (!_run || samples == null || !Config.Cues) return;
            Incoming.Enqueue(new Voice
            {
                Samples = samples, Gain = gain * Config.CueVolume, Pan = Math.Max(-1f, Math.Min(1f, pan)),
                Delay = delay > 0 ? (int)(delay * Rate) : 0,
            });
        }

        private static void Loop()
        {
            var fmt = new WAVEFORMATEX
            {
                wFormatTag = 1, nChannels = 2, nSamplesPerSec = Rate, wBitsPerSample = 16,
                nBlockAlign = 4, nAvgBytesPerSec = Rate * 4, cbSize = 0
            };
            _event = new AutoResetEvent(false);
            int r = waveOutOpen(out _wave, WAVE_MAPPER, ref fmt, _event.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CALLBACK_EVENT);
            if (r != 0)
            {
                Log.Error("waveOutOpen failed: " + r + "; audio cues disabled.");
                _run = false;
                return;
            }
            int hdrSize = Marshal.SizeOf<WAVEHDR>();
            var headers = new IntPtr[BufferCount];
            var data = new IntPtr[BufferCount];
            var mix = new float[BufferFrames * 2];
            var pcm = new short[BufferFrames * 2];
            for (int i = 0; i < BufferCount; i++)
            {
                data[i] = Marshal.AllocHGlobal(BufferFrames * 4);
                headers[i] = Marshal.AllocHGlobal(hdrSize);
                var h = new WAVEHDR { lpData = data[i], dwBufferLength = (uint)(BufferFrames * 4) };
                Marshal.StructureToPtr(h, headers[i], false);
                waveOutPrepareHeader(_wave, headers[i], (uint)hdrSize);
                Fill(mix, pcm, data[i]);
                waveOutWrite(_wave, headers[i], (uint)hdrSize);
            }
            Log.Info("Audio engine started (waveOut, 48 kHz, 4 x 10 ms).");
            try
            {
                while (_run)
                {
                    _event.WaitOne(50);
                    for (int i = 0; i < BufferCount; i++)
                    {
                        var h = Marshal.PtrToStructure<WAVEHDR>(headers[i]);
                        if ((h.dwFlags & WHDR_DONE) == 0) continue;
                        Fill(mix, pcm, data[i]);
                        waveOutWrite(_wave, headers[i], (uint)hdrSize);
                    }
                }
            }
            catch (Exception ex) { Log.Error("Audio loop failed: " + ex.Message); }
            finally
            {
                waveOutReset(_wave);
                for (int i = 0; i < BufferCount; i++)
                {
                    waveOutUnprepareHeader(_wave, headers[i], (uint)hdrSize);
                    Marshal.FreeHGlobal(headers[i]);
                    Marshal.FreeHGlobal(data[i]);
                }
                waveOutClose(_wave);
            }
        }

        private static void Fill(float[] mix, short[] pcm, IntPtr dest)
        {
            Array.Clear(mix, 0, mix.Length);
            while (Incoming.TryDequeue(out var v)) { if (Active.Count < 24) Active.Add(v); }
            for (int vi = Active.Count - 1; vi >= 0; vi--)
            {
                var v = Active[vi];
                if (v.Delay >= BufferFrames) { v.Delay -= BufferFrames; continue; }
                int start = v.Delay;
                v.Delay = 0;
                // Equal-power pan.
                float angle = (v.Pan + 1f) * 0.25f * (float)Math.PI;
                float gl = (float)Math.Cos(angle) * v.Gain, gr = (float)Math.Sin(angle) * v.Gain;
                int n = Math.Min(BufferFrames - start, v.Samples.Length - v.Pos);
                for (int i = 0; i < n; i++)
                {
                    float s = v.Samples[v.Pos + i];
                    mix[(start + i) * 2] += s * gl;
                    mix[(start + i) * 2 + 1] += s * gr;
                }
                v.Pos += n;
                if (v.Pos >= v.Samples.Length) Active.RemoveAt(vi);
            }
            for (int i = 0; i < mix.Length; i++)
            {
                // Soft knee above 0.7: several cues at once bend instead of clipping.
                float s = mix[i], a = Math.Abs(s);
                if (a > 0.7f) s = Math.Sign(s) * (0.7f + 0.3f * (float)Math.Tanh((a - 0.7f) / 0.3f));
                pcm[i] = (short)(s * 32000);
            }
            Marshal.Copy(pcm, 0, dest, pcm.Length);
        }
    }

    /// <summary>Procedural synthesis, kept for fallbacks (the cues themselves are WAV files, see <see cref="Cues"/>).</summary>
    internal static class Synth
    {
        internal enum Wave { Sine, Triangle, Square, Noise }

        private static readonly Random Rng = new Random(7);

        /// <summary>A tone gliding from f0 to f1 Hz, with attack and release in ms.</summary>
        internal static float[] Tone(float f0, float f1, float ms, Wave wave = Wave.Sine, float attackMs = 4, float releaseMs = 30, float amp = 0.5f)
        {
            int n = (int)(AudioEngine.Rate * ms / 1000f);
            var buf = new float[n];
            int a = Math.Max(1, (int)(AudioEngine.Rate * attackMs / 1000f));
            int r = Math.Max(1, (int)(AudioEngine.Rate * releaseMs / 1000f));
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float f = f0 + (f1 - f0) * t;
                phase += 2 * Math.PI * f / AudioEngine.Rate;
                float s;
                switch (wave)
                {
                    case Wave.Triangle: s = (float)(2 / Math.PI * Math.Asin(Math.Sin(phase))); break;
                    case Wave.Square: s = Math.Sin(phase) >= 0 ? 0.6f : -0.6f; break;
                    case Wave.Noise: s = (float)(Rng.NextDouble() * 2 - 1); break;
                    default: s = (float)Math.Sin(phase); break;
                }
                float env = 1f;
                if (i < a) env = (float)i / a;
                if (i > n - r) env = Math.Min(env, (float)(n - i) / r);
                buf[i] = s * env * amp;
            }
            return buf;
        }

        internal static float[] Concat(params float[][] parts)
        {
            int len = 0;
            foreach (var p in parts) len += p.Length;
            var o = new float[len];
            int at = 0;
            foreach (var p in parts) { Array.Copy(p, 0, o, at, p.Length); at += p.Length; }
            return o;
        }

        internal static float[] Silence(float ms) => new float[(int)(AudioEngine.Rate * ms / 1000f)];

        internal static float[] Mix(float[] a, float[] b)
        {
            var o = new float[Math.Max(a.Length, b.Length)];
            for (int i = 0; i < a.Length; i++) o[i] += a[i];
            for (int i = 0; i < b.Length; i++) o[i] += b[i];
            return o;
        }
    }
}
