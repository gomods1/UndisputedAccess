using System.Collections.Generic;
using System;
using System.Linq;
using Il2CppSCI.Undisputed.UI;
using UndisputedAccess.Core;
using UnityEngine;

namespace UndisputedAccess.UI
{
    /// <summary>
    /// Fighter select. Each side (Left = red corner, Right = blue corner) has its own tile grid and
    /// nameplate. A tile is a portrait: its readout is the boxer's name (from the tile) plus the
    /// nameplate of that side (overall rating, nickname, height, weight, reach). Weight class (LT/RT)
    /// and sort order (LB/RB) changes are announced.
    /// </summary>
    internal static class BoxerSelectHandler
    {
        private static string _weight = "", _sort = "";

        internal static bool IsTile(UIGameMenuItem item) => item.GetIl2CppType().Name == "UIBoxerSelectTile";

        private static Transform Anchors(Transform t)
        {
            int guard = 0;
            while (t != null && guard++ < 20)
            {
                if (t.name == "PlayerSelectAnchors") return t;
                t = t.parent;
            }
            return null;
        }

        private static string Side(Transform t)
        {
            string path = UiText.Path(t);
            return path.Contains("/Left/") ? "Left" : path.Contains("/Right/") ? "Right" : null;
        }

        internal static string TileText(UIMenuBase menu, UIGameMenuItem item)
        {
            string name = item.name.Replace("(Clone)", "").Trim();
            if (name.EndsWith(" Tile")) name = name.Substring(0, name.Length - 5);
            var parts = new System.Collections.Generic.List<string> { name };
            string pos = TilePosition(menu, item);
            if (pos != null) parts.Add(pos);
            var anchors = Anchors(item.transform);
            string side = Side(item.transform);
            if (anchors != null && side != null)
            {
                var plate = anchors.Find(side + "/Name Plate Anchors");
                if (plate != null)
                {
                    var lines = UiText.Collect(plate.gameObject, sort: false);
                    string overall = lines.FirstOrDefault(l => l.Owner.name == "OverallNumber").Text;
                    string nick = lines.FirstOrDefault(l => l.Owner.name == "Nickname").Text;
                    if (!string.IsNullOrEmpty(overall)) parts.Add(Loc.L("overall ", "general ") + overall);
                    if (!string.IsNullOrEmpty(nick)) parts.Add(nick);
                    foreach (var key in new[] { "Height", "Weight", "Reach" })
                    {
                        string v = lines.FirstOrDefault(l => l.Owner.name == key).Text;
                        if (!string.IsNullOrEmpty(v)) parts.Add(Stat(v));
                    }
                }
            }
            return string.Join(", ", parts);
        }

        /// <summary>"5 of 24" among the tiles of this weight class (the game's own tile list, in grid order).</summary>
        private static string TilePosition(UIMenuBase menu, UIGameMenuItem item)
        {
            try
            {
                var bs = menu.TryCast<UILocalBoxerSelect>();
                if (bs == null || bs.tiles == null) return null;
                int count = bs.tiles.Count;
                for (int i = 0; i < count; i++)
                    if (bs.tiles[i] != null && bs.tiles[i].Pointer == item.Pointer) return Loc.Get("of", i + 1, count);
            }
            catch { }
            return null;
        }

        /// <summary>"Heavyweight (M), weight class 3 of 12, 24 boxers. LT and RT change weight class, LB and RB sort."</summary>
        private static string RosterText(UIMenuBase menu)
        {
            try
            {
                var bs = menu.TryCast<UILocalBoxerSelect>();
                if (bs == null) return "";
                var parts = new List<string>();
                var classes = bs.activeWeightclasses;
                if (classes != null && classes.Count > 1)
                {
                    int idx = -1;
                    for (int i = 0; i < classes.Count; i++) if (classes[i] == bs.currentWeightClass) idx = i;
                    if (idx >= 0) parts.Add(Loc.L("weight class ", "categoría ") + Loc.Get("of", idx + 1, classes.Count));
                    if (!_classesLogged) { _classesLogged = true; Log.Info("Weight classes: " + string.Join(", ", Enumerable.Range(0, classes.Count).Select(i => classes[i].ToString()))); }
                }
                if (bs.tiles != null && bs.tiles.Count > 0) parts.Add(bs.tiles.Count + Loc.L(" boxers", " boxeadores"));
                string s = string.Join(", ", parts);
                if (bs.canChangeWeightClass && classes != null && classes.Count > 1)
                    s += ". " + Prompts.ButtonWords("LT") + Loc.L(" and ", " y ") + Prompts.ButtonWords("RT") + Loc.L(" change weight class", " cambian de categoría") +
                         ", " + Prompts.ButtonWords("LB") + Loc.L(" and ", " y ") + Prompts.ButtonWords("RB") + Loc.L(" sort", " ordenan");
                return s;
            }
            catch (Exception ex) { Log.Debug("Roster read failed: " + ex.Message); return ""; }
        }

        private static bool _classesLogged;

        /// <summary>"HT:6'3\"" → "height 6'3\"".</summary>
        private static string Stat(string v)
        {
            v = v.Replace("HT:", Loc.L("height ", "altura ")).Replace("WT:", Loc.L("weight ", "peso "))
                 .Replace("RCH:", Loc.L("reach ", "alcance "));
            return v;
        }

        internal static void Update(UIMenuBase menu)
        {
            var anchors = Anchors(menu.transform);
            if (anchors == null) return;
            string weight = Texts(anchors.Find("Weightclass"));
            string side = Side(menu.transform);
            string sort = side != null ? Texts(anchors.Find(side + "/SelectFadeContainer")?.GetChild(0)?.Find("Category")) : "";
            if (weight.Length > 0 && weight != _weight)
            {
                if (_weight.Length > 0) { string roster = RosterText(menu); Speech.Say(weight + (roster.Length > 0 ? ", " + roster : ""), true); }
                _weight = weight;
            }
            if (sort.Length > 0 && sort != _sort)
            {
                if (_sort.Length > 0) Speech.Say(Loc.L("Sort: ", "Orden: ") + SortWords(sort), true);
                _sort = sort;
            }
            if (side != null) StatsPopup(anchors, side);
        }

        private static string _popupSig = "", _popupPending = "";
        private static float _popupAt, _nextPopupCheck;

        /// <summary>
        /// X opens the boxer's stats panel beside the grid (Breakdown: style, rating, traits, stat bars; LB/RB page to the
        /// detailed stats). Read when it opens, when it pages and when another boxer is highlighted; kept in the Screen buffer.
        /// </summary>
        private static void StatsPopup(Transform anchors, string side)
        {
            float now = Time.unscaledTime;
            if (now < _nextPopupCheck) return;
            _nextPopupCheck = now + 0.2f;
            var bg = anchors.Find(side + "/" + side + "PlayerStatsPopUp/Background");
            var lines = bg != null && bg.gameObject.activeInHierarchy ? PopupLines(bg) : new List<string>();
            string sig = string.Join("|", lines);
            if (lines.Count == 0) { _popupSig = ""; _popupPending = ""; return; }
            if (sig == _popupSig) return;
            // Wait until the panel has settled (it fills in over a few frames and follows the cursor).
            if (sig != _popupPending) { _popupPending = sig; _popupAt = now + 0.5f; return; }
            if (now < _popupAt) return;
            _popupSig = sig;
            Buffers.Screen.Set(lines);
            Speech.Say(string.Join(". ", lines), true);
        }

        private static readonly Dictionary<string, string> Abbrev = new Dictionary<string, string>
        {
            { "VIT", "Vitality" }, { "STM", "Stamina" }, { "SPD", "Speed" }, { "STR", "Strength" }, { "DEF", "Defence" }, { "HRT", "Heart" }, { "OVR", "" },
        };

        /// <summary>The panel's texts in reading order, numbers joined to their labels ("Vitality 93"), trait icons by name.</summary>
        private static List<string> PopupLines(Transform bg)
        {
            var lines = new List<string>();
            var items = new List<(Transform t, string text, bool number)>();
            foreach (var c in bg.GetComponentsInChildren<Component>(false))
            {
                // The spider graph repeats the stat bars as a picture.
                if (UiText.Path(c.transform).Contains("/SpiderGraph")) continue;
                var tmp = c.TryCast<Il2CppTMPro.TMP_Text>();
                if (tmp != null)
                {
                    if (!UiText.Visible(tmp)) continue;
                    string v = Speech.Clean(tmp.text);
                    if (v.Length == 0) continue;
                    if (Abbrev.TryGetValue(v, out var full)) { if (full.Length == 0) continue; v = full; }
                    items.Add((c.transform, v, v.All(ch => char.IsDigit(ch) || ch == '%' || ch == '.' || ch == '+' || ch == '-')));
                    continue;
                }
                var img = c.TryCast<UnityEngine.UI.Image>();
                if (img != null && img.isActiveAndEnabled && img.sprite != null)
                {
                    string sp = img.sprite.name ?? "";
                    if (sp.StartsWith("Traits - Trait Icon - "))
                    {
                        sp = sp.Substring(22);
                        if (sp.EndsWith(" Small")) sp = sp.Substring(0, sp.Length - 6);
                        items.Add((c.transform, Fight.Traits.Localised(sp), false));
                    }
                }
            }
            // A closed panel keeps its icons active but hides its texts: no visible text, nothing to read.
            bool anyText = false;
            foreach (var tmp in bg.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(false))
                if (UiText.Visible(tmp) && Speech.Clean(tmp.text).Length > 0) { anyText = true; break; }
            if (!anyText || items.Count == 0 || items.All(i => i.number)) return lines;
            foreach (var it in items)
            {
                if (it.number && lines.Count > 0) lines[lines.Count - 1] += " " + it.text;
                else lines.Add(it.text);
            }
            return lines;
        }

        internal static string Context(UIMenuBase menu)
        {
            var anchors = Anchors(menu.transform);
            if (anchors == null) return "";
            _weight = Texts(anchors.Find("Weightclass"));
            string side = Side(menu.transform);
            string who = side == "Left" ? Loc.L("red corner", "esquina roja") : Loc.L("blue corner", "esquina azul");
            string roster = RosterText(menu);
            return who + ". " + _weight + (roster.Length > 0 ? ", " + roster : "");
        }

        private static string SortWords(string s) =>
            s.Replace("DESC", Loc.L("descending", "descendente")).Replace("ASC", Loc.L("ascending", "ascendente"));

        private static string Texts(Transform t)
        {
            if (t == null) return "";
            return UiText.Join(UiText.Collect(t.gameObject), " ");
        }
    }
}
