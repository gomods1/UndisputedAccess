using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2CppTMPro;
using UndisputedAccess.Core;
using UnityEngine;

namespace UndisputedAccess.UI
{
    /// <summary>Visible text of a UI subtree, in reading order (top to bottom, left to right).</summary>
    internal static class UiText
    {
        internal struct Line
        {
            public string Text;
            public float X, Y;
            public Transform Owner;
        }

        /// <summary>True when the graphic is actually visible: active, enabled, not faded out by colour or a CanvasGroup.</summary>
        /// <summary>True when the rect is drawn inside the screen (pages that slide away stay active off screen).</summary>
        internal static bool OnScreen(RectTransform rt)
        {
            if (rt == null) return false;
            var canvas = rt.GetComponentInParent<Canvas>();
            if (canvas != null) canvas = canvas.rootCanvas;
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            // An Il2Cpp array: the game writes the corners into it (a managed array would stay zero).
            var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
            rt.GetWorldCorners(corners);
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var c in corners)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, c);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            // At least half of the rect inside the screen.
            float w = maxX - minX, h = maxY - minY;
            if (w < 1 || h < 1) return false;
            float ix = Mathf.Max(0, Mathf.Min(maxX, Screen.width) - Mathf.Max(minX, 0));
            float iy = Mathf.Max(0, Mathf.Min(maxY, Screen.height) - Mathf.Max(minY, 0));
            return ix * iy >= 0.5f * w * h;
        }

        internal static bool Visible(TMP_Text t)
        {
            if (t == null || !t.isActiveAndEnabled) return false;
            if (t.color.a < 0.05f || t.alpha < 0.05f) return false;
            Transform tr = t.transform;
            int guard = 0;
            while (tr != null && guard++ < 64)
            {
                var cg = tr.GetComponent<CanvasGroup>();
                if (cg != null && cg.enabled && cg.alpha < 0.05f) return false;
                tr = tr.parent;
            }
            return true;
        }

        /// <summary>
        /// Visible texts under root. Texts inside button prompts are left out unless includePrompts
        /// (prompts are announced separately by <see cref="Prompts.Describe"/>). With splitLines,
        /// a multi-line text becomes one line per paragraph (long documents in the review buffer).
        /// </summary>
        internal static List<Line> Collect(GameObject root, Func<Transform, bool> exclude = null, bool sort = true,
            bool includePrompts = false, bool splitLines = false)
        {
            var lines = new List<Line>();
            if (root == null) return lines;
            var texts = root.GetComponentsInChildren<TMP_Text>(false);
            foreach (var t in texts)
            {
                if (!Visible(t)) continue;
                if (exclude != null && exclude(t.transform)) continue;
                if (!includePrompts && t.GetComponentInParent<Il2CppSCI.Undisputed.UI.UIPrompt>() != null) continue;
                Vector3 p = t.transform.position;
                // The tutorial's coach lines and tips, told the mod's way (matched before icons become words).
                string mine = Fight.TutorialScript.RewriteRaw(t.text);
                string raw = mine ?? WithIcons(t, t.text ?? "");
                if (splitLines && raw.IndexOf((char)10) >= 0)
                {
                    float y = p.y;
                    foreach (var part in raw.Split((char)10))
                    {
                        string c = Speech.Clean(part);
                        if (c.Length == 0 || IsNoise(c)) continue;
                        lines.Add(new Line { Text = c, X = p.x, Y = y, Owner = t.transform });
                        y -= 0.001f; // keep paragraph order within the same text
                    }
                    continue;
                }
                string s = Speech.Clean(raw);
                if (s.Length == 0 || IsNoise(s)) continue;
                // A bar's value goes with its label; not with the mod's tutorial lines (a tip's countdown bar).
                if (mine == null) s += BarValue(t.transform);
                lines.Add(new Line { Text = s, X = p.x, Y = p.y, Owner = t.transform });
            }
            if (sort)
            {
                // Rows: texts whose centres are within 12 pixels vertically share a row.
                // Stable sort keeps paragraph order of split texts.
                var ordered = lines.Select((l, i) => (l, i)).OrderBy(x => x, Comparer<(Line l, int i)>.Create((a, b) =>
                {
                    if (a.l.Owner.Pointer == b.l.Owner.Pointer) return a.i.CompareTo(b.i);
                    if (Mathf.Abs(a.l.Y - b.l.Y) > 12f) return b.l.Y.CompareTo(a.l.Y);
                    int c = a.l.X.CompareTo(b.l.X);
                    return c != 0 ? c : a.i.CompareTo(b.i);
                })).Select(x => x.l).ToList();
                lines = ordered;
            }
            // Remove exact duplicates (shadow texts, outline copies).
            if (!splitLines)
            {
                var seen = new HashSet<string>();
                lines.RemoveAll(l => !seen.Add(l.Text));
            }
            return lines;
        }

        private static readonly System.Text.RegularExpressions.Regex OfTotal = new System.Text.RegularExpressions.Regex(@"\s*/\s*(\d+)");

        /// <summary>
        /// Table reading: visible texts in hierarchy order, one line per row object (texts sharing a parent,
        /// or a grandparent for cells wrapped in their own container). "1 /9" becomes "1 of 9".
        /// </summary>
        internal static List<string> Rows(GameObject root, string leftName = null, string rightName = null)
        {
            var result = new List<string>();
            if (root == null) return result;
            var texts = root.GetComponentsInChildren<TMP_Text>(false);
            Transform currentRow = null;
            var sb = new StringBuilder();
            var done = new HashSet<IntPtr>();
            foreach (var t in texts)
            {
                if (!Visible(t)) continue;
                string s = Speech.Clean(t.text);
                if (s.Length == 0 || s == "-") continue;
                Transform row = RowOf(t.transform);
                // Comparison rows (a title, then LeftStats and RightStats): one line per boxer.
                if (row.Find("LeftStats") != null && row.Find("RightStats") != null)
                {
                    if (done.Add(row.Pointer))
                    {
                        if (sb.Length > 0) { result.Add(Tidy(sb.ToString())); sb.Clear(); }
                        currentRow = null;
                        result.Add(Compare(row, leftName ?? Loc.L("red", "rojo"), rightName ?? Loc.L("blue", "azul")));
                    }
                    continue;
                }
                if (currentRow == null || row.Pointer != currentRow.Pointer)
                {
                    if (sb.Length > 0) result.Add(Tidy(sb.ToString()));
                    sb.Clear();
                    currentRow = row;
                }
                // First names before surnames, whatever the hierarchy order.
                string n = t.transform.name;
                bool first = n.StartsWith("Forename") || n.StartsWith("FirstName");
                if (first && sb.Length > 0) { sb.Insert(0, s + " "); continue; }
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(s).Append(BarValue(t.transform));
            }
            if (sb.Length > 0) result.Add(Tidy(sb.ToString()));
            return result;
        }

        private static string Compare(Transform row, string left, string right)
        {
            string title = Text(row.Find("Title"));
            var pct = new List<string>();
            for (int i = 0; i < row.childCount; i++)
                if (row.GetChild(i).name == "Percentage") pct.Add(Text(row.GetChild(i)));
            string Side(string stats, string name, int i)
            {
                string landed = Text(row.Find(stats + "/Landed"));
                string thrown = Text(row.Find(stats + "/Thrown")).TrimStart('/');
                string s = name + " " + landed;
                if (thrown.Length > 0) s += " " + Loc.L("of", "de") + " " + thrown;
                if (i < pct.Count && pct[i].Length > 0 && pct[i] != "-") s += ", " + pct[i];
                return s;
            }
            return title + ": " + Side("LeftStats", left, 0) + "; " + Side("RightStats", right, 1);
        }

        private static string Text(Transform t)
        {
            if (t == null) return "";
            var tmp = t.GetComponent<TMP_Text>();
            return tmp != null && Visible(tmp) ? Speech.Clean(tmp.text) : "";
        }

        private static string Tidy(string s) => OfTotal.Replace(s, " " + Loc.L("of", "de") + " $1");

        /// <summary>The row a cell belongs to: its parent, or the grandparent when the parent only wraps this cell.</summary>
        private static Transform RowOf(Transform t)
        {
            var p = t.parent;
            if (p == null) return t;
            // Stats cells like "LeftStats/Landed" and "LeftStats/Thrown" belong to the row above "LeftStats".
            var name = p.name;
            if (p.parent != null && (name.EndsWith("Stats") || name == "Number" || name == "Accuracy" || name == "Background" || p.childCount <= 1))
                return p.parent;
            return p;
        }

        /// <summary>Visible texts with markup and icons removed: a signature that ignores icon cycling.</summary>
        internal static string RawSignature(GameObject root)
        {
            var sb = new StringBuilder();
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
            {
                if (!Visible(t)) continue;
                sb.Append(System.Text.RegularExpressions.Regex.Replace(t.text ?? "", "<[^>]*>", "")).Append('|');
            }
            return sb.ToString();
        }

        /// <summary>A spoken line reduced to its words outside key descriptions "(…)" and button names, for comparisons.</summary>
        internal static string Words(string line) => System.Text.RegularExpressions.Regex.Replace(line, @"\([^)]*\)|(left|right) stick[^,.]*|[XYAB]", "").Trim();

        internal static string Join(List<Line> lines, string sep = ", ")
        {
            var sb = new StringBuilder();
            foreach (var l in lines)
            {
                if (sb.Length > 0) sb.Append(sep);
                sb.Append(l.Text);
            }
            return sb.ToString();
        }

        /// <summary>
        /// A bar drawn next to a label (damage, health, stamina bars): " 93%" from the filled image in the label's
        /// row (the label's parent or grandparent), preferring the one named "Bar". Empty when there is none.
        /// </summary>
        internal static string BarValue(Transform label)
        {
            try
            {
                var own = label.GetComponent<TMP_Text>();
                if (own != null && (own.text ?? "").Any(char.IsDigit)) return "";
                for (var row = label.parent; row != null && row != label.root; row = row.parent)
                {
                    // A row that prints its value already ("99%") needs no bar reading.
                    int texts = 0;
                    foreach (var tt in row.GetComponentsInChildren<TMP_Text>(false))
                    {
                        if (!Visible(tt)) continue;
                        if ((tt.text ?? "").Contains("%")) return "";
                        texts++;
                    }
                    // A bar belongs to a row with one label (and maybe a number), not to a header with several texts.
                    if (texts > 2) return "";
                    UnityEngine.UI.Image best = null;
                    foreach (var img in row.GetComponentsInChildren<UnityEngine.UI.Image>(false))
                    {
                        if (img.type != UnityEngine.UI.Image.Type.Filled || !img.isActiveAndEnabled) continue;
                        if (best == null || img.name == "Bar" || img.name.EndsWith("Bar")) best = img;
                        if (img.name == "Bar") break;
                    }
                    if (best != null) return " " + Mathf.RoundToInt(best.fillAmount * 100) + "%";
                    // Stop at the row level: a label's own container or the one above it.
                    if (row != label.parent) break;
                }
            }
            catch { }
            return "";
        }

        private static readonly System.Text.RegularExpressions.Regex IconGap = new System.Text.RegularExpressions.Regex(" {3,}");

        /// <summary>
        /// Controller icons drawn as images: inside a text (a gap of spaces reserved for the icon) they replace
        /// the gap in reading order; next to a label (a sibling image) they are appended: "Skip: B (Escape)".
        /// </summary>
        internal static string WithIcons(TMP_Text t, string raw)
        {
            try
            {
                if (IconGap.IsMatch(raw))
                {
                    var icons = new List<(float y, float x, string words)>();
                    foreach (var img in t.GetComponentsInChildren<UnityEngine.UI.Image>(false))
                    {
                        string n = IconName(img);
                        if (n == null) continue;
                        var ip = img.transform.position;
                        icons.Add((ip.y, ip.x, Prompts.ButtonWords(n)));
                    }
                    if (icons.Count > 0)
                    {
                        var ordered = icons.OrderByDescending(i => Mathf.Round(i.y / 10f)).ThenBy(i => i.x).Select(i => i.words).ToList();
                        int k = 0;
                        raw = IconGap.Replace(raw, m => k < ordered.Count ? " " + ordered[k++] + " " : m.Value);
                    }
                }
                var parent = t.transform.parent;
                // Dividers ("+", "/") are not labels: the icons around them are read by the item.
                if (parent != null && raw.Any(char.IsLetter))
                {
                    for (int i = 0; i < parent.childCount; i++)
                    {
                        var sib = parent.GetChild(i);
                        if (sib.Pointer == t.transform.Pointer || !sib.gameObject.activeInHierarchy) continue;
                        var img = sib.GetComponent<UnityEngine.UI.Image>();
                        string n = IconName(img);
                        if (n != null && t.GetComponentInParent<Il2CppSCI.Undisputed.UI.UIPrompt>() == null)
                            return raw.TrimEnd() + ": " + Prompts.ButtonWords(n);
                    }
                }
            }
            catch { }
            return raw;
        }

        /// <summary>Controller icons in a subtree that are not attached to a label, as "A (Enter) + X (U)".</summary>
        internal static string ItemIcons(GameObject root)
        {
            var words = new List<string>();
            try
            {
                foreach (var img in root.GetComponentsInChildren<UnityEngine.UI.Image>(false))
                {
                    string n = IconName(img);
                    if (n == null) continue;
                    // Icons next to a label are already spoken with it ("Skip: B").
                    var parent = img.transform.parent;
                    bool labelled = false;
                    if (parent != null)
                        for (int i = 0; i < parent.childCount && !labelled; i++)
                        {
                            var t = parent.GetChild(i).GetComponent<TMP_Text>();
                            labelled = t != null && Visible(t) && !string.IsNullOrWhiteSpace(t.text) && !IconGap.IsMatch(t.text) && t.text.Any(char.IsLetter);
                        }
                    if (labelled) continue;
                    string w = Prompts.ButtonWords(n);
                    if (!words.Contains(w)) words.Add(w);
                }
            }
            catch { }
            return string.Join(" + ", words);
        }

        /// <summary>The sprite name when the image is a controller button icon.</summary>
        private static string IconName(UnityEngine.UI.Image img)
        {
            if (img == null || !img.isActiveAndEnabled || img.sprite == null) return null;
            string n = img.sprite.name;
            return n.Contains("Controller -") ? n : null;
        }

        /// <summary>Texts that carry no meaning when spoken (lone punctuation, decorative numbers like "00").</summary>
        private static bool IsNoise(string s)
        {
            if (s.Length == 1 && !char.IsLetterOrDigit(s[0])) return true;
            return false;
        }

        internal static bool IsUnder(Transform t, Transform ancestor)
        {
            int guard = 0;
            while (t != null && guard++ < 64)
            {
                if (t == ancestor) return true;
                t = t.parent;
            }
            return false;
        }

        internal static string Path(Transform t)
        {
            var parts = new List<string>();
            int guard = 0;
            while (t != null && guard++ < 32) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts);
        }
    }
}
