using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using UndisputedAccess.Core;
using UnityEngine;

namespace UndisputedAccess.UI
{
    /// <summary>
    /// Text that appears outside menus: the tale of the tape, fight intros, round and result cards,
    /// coach advice, notifications, "A skip" overlays. Scans visible TextMeshPro texts a few times a
    /// second, speaks lines that appeared (once they have been stable for one scan), and ignores texts
    /// that change constantly (clocks, counters) and texts belonging to the focused menu, which the
    /// menu reader already speaks.
    /// </summary>
    internal static class OverlayReader
    {
        private sealed class Seen
        {
            public string Text;
            public float FirstChange;
            public int Changes;
            public bool Visible;
        }

        private static readonly Dictionary<IntPtr, Seen> Texts = new Dictionary<IntPtr, Seen>();
        private static readonly List<(string order, Transform t, string text)> Pending = new List<(string, Transform, string)>();
        private static float _next;
        private static int _pendingScans;
        private static readonly Dictionary<string, float> LastSpoken = new Dictionary<string, float>();
        private static Transform _excludeRoot;

        internal static void Update()
        {
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + 0.35f;

            var menu = MenuReader.CurrentMenu;
            _excludeRoot = menu != null ? MenuReader.ScreenRoot(menu).transform : null;

            TMP_Text[] all;
            try { all = UnityEngine.Object.FindObjectsOfType<TMP_Text>(); }
            catch { return; }

            var visibleNow = new HashSet<IntPtr>();
            bool added = false;
            foreach (var t in all)
            {
                if (t == null) continue;
                IntPtr key = t.Pointer;
                bool vis = UiText.Visible(t);
                string text = vis ? Speech.Clean(Fight.TutorialScript.RewriteRaw(t.text) ?? t.text) : "";
                if (text.Length == 0) vis = false;
                if (!Texts.TryGetValue(key, out var s))
                {
                    s = new Seen { Text = "", FirstChange = now };
                    Texts[key] = s;
                }
                if (!vis) { s.Visible = false; continue; }
                visibleNow.Add(key);
                // Change detection ignores icons (some prompts cycle between button and stick icons).
                string raw = System.Text.RegularExpressions.Regex.Replace(t.text ?? "", "<[^>]*>", "");
                bool appeared = !s.Visible || s.Text != raw;
                if (s.Text != raw)
                {
                    if (now - s.FirstChange > 4f) { s.FirstChange = now; s.Changes = 0; }
                    s.Changes++;
                }
                s.Text = raw;
                s.Visible = true;
                if (!appeared) continue;
                // Live values (timers, counters) change several times in a few seconds: never spoken.
                if (s.Changes > 3) continue;
                if (IsExcluded(t.transform)) continue;
                if (IsNumeric(text)) continue;
                Pending.Add((HierarchyKey(t.transform), t.transform, text));
                added = true;
            }

            // Forget texts that were destroyed.
            if (Texts.Count > 4000) Texts.Clear();

            if (added) { _pendingScans = 0; return; }
            if (Pending.Count == 0) return;
            if (++_pendingScans < 1) return;
            Flush();
        }

        private static void Flush()
        {
            if (Config.Debug) foreach (var p in Pending) Log.Debug("overlay line '" + p.text + "' at " + (MenuReader.Alive(p.t) ? UiText.Path(p.t) : "?"));
            // Hierarchy order keeps grouped texts together (first and last names of one boxer). Re-check each
            // line: a menu may have taken over the screen since the line appeared.
            var sorted = Pending.Where(p => MenuReader.Alive(p.t) && !IsExcluded(p.t)).OrderBy(p => p.order, StringComparer.Ordinal).ToList();
            // The tale of the tape is a comparison table: one line per row, both boxers named.
            int tape = sorted.FindIndex(p => UiText.Path(p.t).Contains("/TaleoftheTapeStats/"));
            if (tape >= 0)
            {
                var first = sorted[tape];
                var stats = first.t;
                while (stats != null && stats.name != "TaleoftheTapeStats") stats = stats.parent;
                sorted.RemoveAll(p => UiText.Path(p.t).Contains("/TaleoftheTapeStats/"));
                var rows = stats != null ? TapeRows(stats) : new List<string>();
                for (int r = rows.Count - 1; r >= 0; r--) sorted.Insert(Math.Min(tape, sorted.Count), (first.order, first.t, rows[r]));
            }
            // A first name and a last name drawn in separate boxes of one boxer panel become one line where the first name is.
            for (int i = 0; i < sorted.Count; i++)
            {
                if (!IsFirstName(sorted[i].t.name)) continue;
                for (int j = 0; j < sorted.Count; j++)
                {
                    if (j == i || !IsLastName(sorted[j].t.name) || !SamePanel(sorted[i].t, sorted[j].t)) continue;
                    sorted[i] = (sorted[i].order, sorted[i].t, sorted[i].text + " " + sorted[j].text);
                    sorted.RemoveAt(j);
                    if (j < i) i--;
                    break;
                }
            }
            // First and last name drawn as two texts side by side ("Oleksandr", "Usyk"): one line, not two sentences.
            var ordered = new List<string>();
            Transform lastParent = null;
            bool lastWord = false;
            foreach (var p in sorted)
            {
                // The mod's tutorial lines are read as written (a tip's countdown value is not added).
                string line = Fight.TutorialScript.IsMine(p.text) ? p.text : Spoken(WithValue(p.t, p.text));
                // The tutorial's tips, told the mod's way ("" drops a line).
                string mine = Fight.TutorialScript.Rewrite(line);
                if (mine != null) { if (mine.Length == 0) continue; line = mine; }
                bool word = line.IndexOf(' ') < 0 && line.Length > 1 && char.IsUpper(line[0]) && line.Skip(1).Any(char.IsLower);
                if (word && lastWord && ordered.Count > 0 && p.t.parent == lastParent && p.t.name.IndexOf("name", StringComparison.OrdinalIgnoreCase) >= 0) ordered[ordered.Count - 1] += " " + line;
                else ordered.Add(line);
                lastParent = p.t.parent;
                lastWord = word;
            }
            ordered = ordered.Distinct().ToList();
            Pending.Clear();
            // The same line again soon (hit location labels, repeated notifications) is logged, not spoken.
            float now = Time.unscaledTime;
            bool live = Fight.FightReader.Live;
            ordered = ordered.Where(l =>
            {
                // In a live round, one-word flashes (Head, Body) are HUD hit markers: the game's sounds carry them.
                if (live && l.IndexOf(' ') < 0 && l.Length < 12) { Log.Event("Overlay (flash): " + l); return false; }
                return true;
            }).ToList();
            if (ordered.Count == 0) return;
            string whole = string.Join("|", ordered);
            if (LastSpoken.TryGetValue(whole, out float at) && now - at < 180f) { Log.Event("Overlay (repeat): " + whole); return; }
            LastSpoken[whole] = now;
            foreach (var l in ordered) Buffers.Events.Add(l);
            string text = string.Join(". ", ordered.Take(12).Select(l => MenuReader.Shorten(l, 200)));
            if (ordered.Count > 12) text += ". " + Loc.L("More in the events buffer.", "Más en el búfer de eventos.");
            Log.Event("Overlay: " + text);
            // In a live round, overlay text waits for a pause in the exchange.
            if (Fight.FightReader.Live) Speech.Fight(text, "overlay", 2, 4f);
            else Speech.Say(text);
        }

        /// <summary>
        /// A label whose number is drawn by a twin text elsewhere (the ring walk record: "Titles/Record/WinsText" = Wins,
        /// "Info/Record/WinsText" = 56). Numbers alone are never spoken, so they are read with their label: "Wins 56".
        /// </summary>
        private static string WithValue(Transform label, string text)
        {
            if (IsNumeric(text)) return text;
            try
            {
                var up = label.parent;
                for (int i = 0; i < 4 && up != null; i++, up = up.parent)
                {
                    foreach (var o in up.GetComponentsInChildren<TMP_Text>(false))
                    {
                        if (o.transform == label || o.name != label.name || !UiText.Visible(o)) continue;
                        string v = Speech.Clean(o.text);
                        if (v.Length > 0 && IsNumeric(v)) return text + " " + v;
                    }
                }
            }
            catch { }
            return text;
        }

        private static string FirstText(Transform t)
        {
            if (t == null) return "";
            foreach (var tmp in t.GetComponentsInChildren<TMP_Text>(false))
                if (UiText.Visible(tmp)) { string v = Speech.Clean(tmp.text); if (v.Length > 0) return v; }
            return "";
        }

        /// <summary>"Age: Ali 32, Usyk 26" for each row of the tale of the tape (title in the middle, a value on each side).</summary>
        private static List<string> TapeRows(Transform stats)
        {
            var rows = new List<string>();
            for (int i = 0; i < stats.childCount; i++)
            {
                var row = stats.GetChild(i);
                if (!row.gameObject.activeInHierarchy) continue;
                var bg = row.Find("Background") ?? row;
                string title = FirstText(bg.Find("Title")), left = FirstText(bg.Find("LeftInfo")), right = FirstText(bg.Find("RightInfo"));
                if (title.Length == 0) continue;
                rows.Add(title + ": " + Fight.FightReader.RedName + " " + left + ", " + Fight.FightReader.BlueName + " " + right);
            }
            return rows;
        }

        private static bool IsFirstName(string n) => n == "FirstName" || n == "FirstNameText" || n == "ForenameText" || n == "Forename";
        private static bool IsLastName(string n) => n == "LastName" || n == "LastNameText" || n == "SurnameText" || n == "Surname" || n == "SurameText";

        private static bool SamePanel(Transform a, Transform b)
        {
            var pa = a.parent; var pb = b.parent;
            if (pa == pb) return true;
            return pa != null && pb != null && pa.parent != null && pa.parent == pb.parent;
        }

        private static readonly System.Text.RegularExpressions.Regex Record =
            new System.Text.RegularExpressions.Regex(@"^(\d+)W \((\d+)\) - (\d+)L - (\d+)D$");

        /// <summary>Screen shorthand said as words.</summary>
        internal static string Spoken(string line)
        {
            string compact = line.Replace(".", "").Replace(" ", "");
            if (compact == "KO") return Loc.L("Knockout", "Nocaut");
            if (compact == "TKO") return Loc.L("Technical knockout", "Nocaut técnico");
            var m = Record.Match(line);
            if (m.Success)
                return string.Format(Loc.L("{0} wins ({1} by knockout), {2} losses, {3} draws", "{0} victorias ({1} por nocaut), {2} derrotas, {3} empates"),
                                     m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value);
            return line;
        }

        private static bool IsExcluded(Transform t)
        {
            if (_excludeRoot != null && UiText.IsUnder(t, _excludeRoot)) return true;
            if (MenuReader.ActiveMenuRoots.Contains(MenuReader.RootCanvasKey(t))) return true;
            // "Skip" under intros: the fight state announcement already says "A skips".
            if (UiText.Path(t).Contains("SkipTimelineOverlay/")) return true;
            // The corner between rounds has its own reader (Recovery).
            if (UiText.Path(t).Contains("InGame - Recovery/")) return true;
            // The judges' scorecard has its own reader.
            if (UiText.Path(t).Contains("ScorecardPrefab/")) return true;
            // While loading, screens being built behind the loading screen flash their template texts: only the
            // loading screen's own tips count.
            if (MenuReader.Loading && !UiText.Path(t).StartsWith("Loading Screen/")) return true;
            // Damage bar labels (Head, Body, Cuts, Swell): the values are spoken by the round summary and F2.
            if (UiText.Path(t).Contains("PlayerDamage/")) return true;
            // The tutorial task line and counter are voiced by the tutorial coach (chimes, F4).
            if (UiText.Path(t).Contains("/TutorialTasks/")) return true;
            // The fight HUD (clock, names, heart rate, damage labels) is read on demand with F2 to F4.
            // The round number is announced by the fight reader when the round starts.
            if (UiText.Path(t).Contains("InGame - HUDPrefab/")) return true;
            // Texts inside a selectable item belong to menus.
            if (t.GetComponentInParent<Il2CppSCI.Undisputed.UI.UIGameMenuItem>() != null) return true;
            return false;
        }

        /// <summary>Sibling indices from the root, zero padded, as a sortable key.</summary>
        private static string HierarchyKey(Transform t)
        {
            var parts = new List<string>();
            int guard = 0;
            while (t != null && guard++ < 40)
            {
                parts.Insert(0, t.GetSiblingIndex().ToString("D4"));
                t = t.parent;
            }
            return string.Join(".", parts);
        }

        private static bool IsNumeric(string s)
        {
            foreach (char c in s) if (char.IsLetter(c)) return false;
            return true;
        }
    }
}
