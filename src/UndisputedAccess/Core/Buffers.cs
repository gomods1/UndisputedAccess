using System.Collections.Generic;

namespace UndisputedAccess.Core
{
    /// <summary>
    /// Review buffers (template 11.2): named lists with a cursor. Control+Up/Down moves within a buffer,
    /// Control+Left/Right switches buffers, skipping empty ones. Reading never changes game state.
    /// </summary>
    internal sealed class Buffer
    {
        internal readonly string Key;
        internal readonly List<string> Lines = new List<string>();
        internal int Cursor = -1;
        internal readonly int Max;
        /// <summary>Newest first (events) or document order (screen text).</summary>
        internal readonly bool NewestFirst;

        internal Buffer(string key, bool newestFirst, int max = 500)
        {
            Key = key; NewestFirst = newestFirst; Max = max;
        }

        internal string Title => Loc.Get(Key);

        internal void Add(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            if (NewestFirst)
            {
                Lines.Insert(0, line);
                if (Cursor >= 0) Cursor++;
                if (Lines.Count > Max) Lines.RemoveAt(Lines.Count - 1);
            }
            else
            {
                Lines.Add(line);
                if (Lines.Count > Max) Lines.RemoveAt(0);
            }
        }

        internal void Set(IEnumerable<string> lines)
        {
            var list = new List<string>(lines);
            if (list.Count == Lines.Count)
            {
                bool same = true;
                for (int i = 0; i < list.Count && same; i++) same = list[i] == Lines[i];
                if (same) return; // content unchanged: keep the cursor
            }
            Lines.Clear();
            Lines.AddRange(list);
            Cursor = -1;
        }

        internal void Clear() { Lines.Clear(); Cursor = -1; }
    }

    internal static class Buffers
    {
        internal static readonly Buffer Screen = new Buffer("screen_text", false, 2000);
        internal static readonly Buffer Events = new Buffer("events", true);
        internal static readonly Buffer FightLog = new Buffer("fight_log", true, 1000);
        private static readonly Buffer[] All = { Screen, Events, FightLog };
        private static int _current;
        /// <summary>The previous screen text, to find lines that appeared.</summary>
        internal static readonly HashSet<string> LastSet = new HashSet<string>();

        internal static Buffer Current => All[_current];

        internal static void Move(int delta)
        {
            var b = Current;
            if (b.Lines.Count == 0) { Speech.Say(b.Title + ", " + Loc.Get("buffer_empty")); return; }
            int next = b.Cursor + delta;
            if (next < 0) { b.Cursor = 0; Speech.Say(Loc.Get("top") + ". " + b.Lines[0]); return; }
            if (next >= b.Lines.Count) { b.Cursor = b.Lines.Count - 1; Speech.Say(Loc.Get("bottom") + ". " + b.Lines[b.Cursor]); return; }
            b.Cursor = next;
            Speech.Say(b.Lines[next]);
        }

        internal static void Home()
        {
            var b = Current;
            if (b.Lines.Count == 0) { Speech.Say(b.Title + ", " + Loc.Get("buffer_empty")); return; }
            b.Cursor = 0;
            Speech.Say(b.Lines[0]);
        }

        internal static void Switch(int delta)
        {
            for (int i = 1; i <= All.Length; i++)
            {
                int idx = ((_current + delta * i) % All.Length + All.Length) % All.Length;
                if (All[idx].Lines.Count > 0 || i == All.Length)
                {
                    _current = idx;
                    var b = All[idx];
                    Speech.Say(b.Title + ", " + (b.Lines.Count == 0 ? Loc.Get("buffer_empty") : b.Lines.Count.ToString()));
                    return;
                }
            }
        }

        internal static void Select(Buffer b)
        {
            for (int i = 0; i < All.Length; i++) if (All[i] == b) _current = i;
        }
    }
}
