using System;
using System.Collections.Generic;
using System.IO;

namespace UndisputedAccess.Audio
{
    /// <summary>
    /// Every cue of the mod (see CUES.md): WAV files made with genny-reloaded (sounds/make_cues.py), embedded in the
    /// DLL as "Cues.&lt;name&gt;.wav". A file of the same name in UserData/UndisputedAccess/cues replaces the built-in one.
    /// One mapping everywhere: pan = where (left/right of the player's boxer), pitch = height on the body (head high,
    /// stomach low), family = what happened (snap = you landed, electric zap = you were hit, metal clang = you blocked,
    /// whoosh = a punch in the air or a dodge, knocks on wood = ropes). Nothing sounds like the game's own fight sounds
    /// (punches, grunts, crowd, bell) and nothing is musical.
    /// </summary>
    internal static class Cues
    {
        private static readonly Dictionary<string, float[]> Bank = new Dictionary<string, float[]>();

        internal const int LocatorSteps = 17;

        /// <summary>The body, top to bottom: the hit cues come in these five heights.</summary>
        internal static readonly string[] Zones = { "head", "face", "chest", "ribs", "stomach" };

        /// <summary>Locator cue name for the opponent's direction: <paramref name="dot"/> is forward·toOpponent (-1 behind .. +1 in front).</summary>
        internal static string Locator(float dot)
        {
            int i = (int)Math.Round((Math.Max(-1f, Math.Min(1f, dot)) + 1f) * 0.5f * (LocatorSteps - 1));
            return "locator" + i;
        }

        internal static void Build()
        {
            var asm = typeof(Cues).Assembly;
            foreach (string res in asm.GetManifestResourceNames())
            {
                if (!res.StartsWith("Cues.", StringComparison.Ordinal) || !res.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) continue;
                string name = res.Substring(5, res.Length - 9);
                try
                {
                    using var s = asm.GetManifestResourceStream(res);
                    var w = Wav.Read(s);
                    if (w != null) Bank[name] = w;
                }
                catch (Exception ex) { Core.Log.Warn("Cue " + name + " unreadable: " + ex.Message); }
            }
            int overrides = 0;
            try
            {
                string dir = Path.Combine(Core.Log.Dir, "cues");
                if (Directory.Exists(dir))
                    foreach (string f in Directory.GetFiles(dir, "*.wav"))
                    {
                        try
                        {
                            using var s = File.OpenRead(f);
                            var w = Wav.Read(s);
                            if (w == null) continue;
                            Bank[Path.GetFileNameWithoutExtension(f)] = w;
                            overrides++;
                        }
                        catch (Exception ex) { Core.Log.Warn("Cue file " + f + " unreadable: " + ex.Message); }
                    }
            }
            catch { }
            Core.Log.Info($"Cues loaded: {Bank.Count}" + (overrides > 0 ? $" ({overrides} from UserData/UndisputedAccess/cues)" : ""));
        }

        internal static bool Has(string name) => Bank.ContainsKey(name);

        /// <summary>Length of a cue in seconds (0 when unknown).</summary>
        internal static float Seconds(string name) => Bank.TryGetValue(name, out var s) ? s.Length / (float)AudioEngine.Rate : 0f;

        /// <summary>Plays a cue; <paramref name="delay"/> in seconds lays it a little after another one.</summary>
        internal static void Play(string name, float pan = 0f, float gain = 1f, float delay = 0f)
        {
            if (!Bank.TryGetValue(name, out var s)) { if (Core.Config.Debug) Core.Log.Cue("(missing) " + name); return; }
            AudioEngine.Play(s, gain, pan, delay);
            if (Core.Config.Debug) Core.Log.Cue($"{name} pan={pan:F2} gain={gain:F2}" + (delay > 0 ? $" +{delay * 1000:F0}ms" : ""));
        }

        internal static IEnumerable<string> Names => Bank.Keys;
    }

    /// <summary>Minimal RIFF WAVE reader: PCM 8/16/24/32-bit or float, any channels (mixed to mono), any rate (resampled to the engine's).</summary>
    internal static class Wav
    {
        internal static float[] Read(Stream stream)
        {
            using var r = new BinaryReader(stream);
            if (new string(r.ReadChars(4)) != "RIFF") return null;
            r.ReadInt32();
            if (new string(r.ReadChars(4)) != "WAVE") return null;
            int format = 1, channels = 1, rate = AudioEngine.Rate, bits = 16;
            byte[] data = null;
            while (r.BaseStream.Position + 8 <= r.BaseStream.Length)
            {
                string id = new string(r.ReadChars(4));
                int size = r.ReadInt32();
                if (id == "fmt ")
                {
                    format = r.ReadInt16(); channels = r.ReadInt16(); rate = r.ReadInt32();
                    r.ReadInt32(); r.ReadInt16(); bits = r.ReadInt16();
                    if (size > 16) r.ReadBytes(size - 16);
                    if (format == -2 /* 0xFFFE extensible */) format = bits == 32 ? 3 : 1;
                }
                else if (id == "data") { data = r.ReadBytes(size); break; }
                else r.ReadBytes(size + (size & 1));
            }
            if (data == null || channels < 1) return null;
            int bytes = bits / 8, frames = data.Length / (bytes * channels);
            var mono = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                float sum = 0;
                for (int c = 0; c < channels; c++)
                {
                    int o = (i * channels + c) * bytes;
                    float v;
                    if (format == 3 && bits == 32) v = BitConverter.ToSingle(data, o);
                    else if (bits == 16) v = BitConverter.ToInt16(data, o) / 32768f;
                    else if (bits == 24) v = ((data[o] << 8 | data[o + 1] << 16 | data[o + 2] << 24) >> 8) / 8388608f;
                    else if (bits == 32) v = BitConverter.ToInt32(data, o) / 2147483648f;
                    else v = (data[o] - 128) / 128f;
                    sum += v;
                }
                mono[i] = sum / channels;
            }
            if (rate == AudioEngine.Rate || rate <= 0) return mono;
            // Linear resampling to the engine's rate.
            int n = (int)((long)frames * AudioEngine.Rate / rate);
            var o2 = new float[n];
            double step = (double)rate / AudioEngine.Rate;
            for (int i = 0; i < n; i++)
            {
                double p = i * step;
                int a = (int)p;
                float t = (float)(p - a);
                float x0 = mono[Math.Min(a, frames - 1)], x1 = mono[Math.Min(a + 1, frames - 1)];
                o2[i] = x0 + (x1 - x0) * t;
            }
            return o2;
        }
    }
}
