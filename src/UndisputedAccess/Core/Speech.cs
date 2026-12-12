using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace UndisputedAccess.Core
{
    /// <summary>
    /// The only entry point for speech. Everything is queued and sent from Unity's main thread
    /// (a Prism backend is not thread safe). Never interrupts by default.
    ///
    /// Two paths:
    /// - <see cref="Say"/>: menus and on-demand reads, sent on the next frame.
    /// - <see cref="Fight"/>: fight messages with a channel key (a newer message replaces an unsent
    ///   older one on the same channel) and a time to live.
    /// - <see cref="Comment"/>: fight commentary.
    /// Everything is sent as soon as it is known; the screen reader queues it.
    /// </summary>
    internal static class Speech
    {
        private static readonly PrismSpeech Prism = new PrismSpeech();
        private static readonly object Gate = new object();
        private static readonly List<Pending> Queue = new List<Pending>();
        private static string _last = "";

        private sealed class Pending
        {
            public string Text;
            public string Channel;
            public bool Fight;
            public bool Interrupt;
            public bool Menu;
            public float Expires;
        }

        private static float _busyUntil;

        /// <summary>
        /// When the screen reader should be done with everything sent so far (an estimate from the text length and
        /// Config.SpeechCharSeconds): the sound lessons lay each sound after its words.
        /// </summary>
        internal static float BusyUntil => _busyUntil;

        private static readonly List<(float at, string text)> Sent = new List<(float, string)>();

        /// <summary>True when a message containing <paramref name="fragment"/> was sent in the last <paramref name="seconds"/>.</summary>
        internal static bool SentRecently(string fragment, float seconds)
        {
            if (string.IsNullOrEmpty(fragment)) return false;
            float now = Time.unscaledTime;
            for (int i = Sent.Count - 1; i >= 0; i--)
            {
                if (now - Sent[i].at > seconds) break;
                if (Sent[i].text.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        internal static bool Ready => Prism.Ready;
        internal static string BackendName => Prism.BackendName;
        internal static string LastSpoken => _last;

        internal static void Init()
        {
            string dir = Path.GetDirectoryName(typeof(Speech).Assembly.Location) ?? "";
            string gameDir = MelonLoader.Utils.MelonEnvironment.GameRootDirectory;
            // prism.dll ships in the game folder; fall back to the Mods folder.
            string where = File.Exists(Path.Combine(gameDir, "prism.dll")) ? gameDir : dir;
            if (Prism.Initialize(where, Config.SpeechBackend))
                Log.Info("Speech ready: " + Prism.BackendName);
        }

        /// <summary>On-demand speech (keys) and events outside the fight.</summary>
        internal static void Say(string text, bool interrupt = false)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            lock (Gate) Queue.Add(new Pending { Text = text, Interrupt = interrupt, Expires = float.MaxValue });
        }

        /// <summary>
        /// Menu focus speech: interrupts (a screen reader only cuts speech on its own key presses, and the
        /// game is driven by a gamepad) and is dropped by <see cref="ClearQueue"/> when the screen changes
        /// before it was sent.
        /// </summary>
        internal static void SayMenu(string text)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            lock (Gate) Queue.Add(new Pending { Text = text, Menu = true, Interrupt = true, Expires = float.MaxValue });
        }

        /// <summary>
        /// Fight speech. <paramref name="level"/> is the verbosity needed (1 results, 2 standard, 3 verbose).
        /// <paramref name="ttl"/> in seconds: a stale message is dropped, never spoken late.
        /// </summary>
        internal static void Fight(string text, string channel, int level = 2, float ttl = 1.5f, bool urgent = false)
        {
            if (Config.FightVerbosity < level) { Log.Event("(muted) " + text); return; }
            text = Clean(text);
            if (text.Length == 0) return;
            Log.Event(text);
            lock (Gate)
            {
                if (channel != null) Queue.RemoveAll(p => p.Channel == channel);
                Queue.Add(new Pending
                {
                    Text = text, Channel = channel, Fight = !urgent, Expires = Time.unscaledTime + ttl
                });
            }
        }

        /// <summary>
        /// Fight commentary: sent on the next frame, never interrupting; the screen reader queues it.
        /// Not held back during exchanges.
        /// </summary>
        internal static void Comment(string text)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            Log.Event("(commentary) " + text);
            lock (Gate) Queue.Add(new Pending { Text = text, Expires = float.MaxValue });
        }

        /// <summary>Main thread, once per frame.</summary>
        internal static void Pump()
        {
            Prism.Poll();
            float now = Time.unscaledTime;
            List<Pending> send = null;
            lock (Gate)
            {
                for (int i = 0; i < Queue.Count; i++)
                {
                    var p = Queue[i];
                    if (p.Expires < now) { Queue.RemoveAt(i--); continue; }
                    (send ??= new List<Pending>()).Add(p);
                    Queue.RemoveAt(i--);
                }
            }
            if (send == null) return;
            foreach (var p in send)
            {
                // Joined lines that already end in a question or exclamation mark: "fight?." reads as "fight?".
                string text = System.Text.RegularExpressions.Regex.Replace(p.Text.Replace("?.", "?").Replace("!.", "!").Replace(":.", ":"), @"(?<!\.)\.\.(?!\.)", ".");
                _last = text;
                float est = 0.2f + text.Length * Config.SpeechCharSeconds;
                _busyUntil = (p.Interrupt ? now : Math.Max(now, _busyUntil)) + est;
                Sent.Add((now, text));
                if (Sent.Count > 30) Sent.RemoveAt(0);
                Log.Speech(text, p.Interrupt);
                Prism.Speak(text, p.Interrupt, true);
            }
        }

        /// <summary>Drops queued, unsent menu messages (a screen changed before its announcement was sent).</summary>
        internal static void ClearQueue()
        {
            lock (Gate) Queue.RemoveAll(p => p.Menu);
        }

        internal static void Stop() => Prism.Stop();

        internal static void Shutdown() => Prism.Shutdown();

        private static readonly Regex Tags = new Regex("<[^>]{1,80}>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);

        /// <summary>Text pipeline: strip rich text tags and sprite tags, collapse whitespace.</summary>
        internal static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = Prompts.ReplaceSpriteTags(text);
            text = Tags.Replace(text, " ");
            text = text.Replace(' ', ' ').Replace("​", "").Replace("→", ", " + Loc.L("then", "luego") + ",");
            return Spaces.Replace(text, " ").Trim();
        }
    }
}
