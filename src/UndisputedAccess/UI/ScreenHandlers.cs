using UnityEngine;
using System.Linq;
using System;
using System.Collections.Generic;
using UndisputedAccess.Input;
using Il2CppSCI.Undisputed.UI;
using UndisputedAccess.Core;

namespace UndisputedAccess.UI
{
    /// <summary>
    /// Screen-specific readers. OnScreen returns the announcement for a newly focused screen, or null
    /// to use the generic reading. ItemText returns an item's readout, or null for the generic one.
    /// </summary>
    internal static class ScreenHandlers
    {
        internal static string OnScreen(UIMenuBase menu, string type, List<UiText.Line> lines)
        {
            switch (type)
            {
                case "UITermsScreen":
                case "UIAnalyticsConsentScreen":
                case "UITermsDisplay":
                    return Document(menu, lines);
                case "UISideSelect":
                    return SideSelectHandler.OnScreen(menu);
                case "UIFightResultManager":
                    return Results(menu);
                case "UIEndResults":
                    return EndResults(menu);
            }
            return null;
        }

        private static bool _wasAtBottom;
        private static IntPtr _scrollPtr;

        /// <summary>Every frame for the focused screen: state changes a sighted player sees (scroll limits).</summary>
        internal static void Update(UIMenuBase menu, string type)
        {
            if (type == "UISideSelect") SideSelectHandler.Update(menu);
            else if (type == "UILocalBoxerSelect") BoxerSelectHandler.Update(menu);
            else if (type == "UIFightResultManager") ResultsPage(menu);
            var item = MenuReader.CurrentItem;
            UISmoothScrollItem scroll = null;
            try { scroll = item != null && MenuReader.Alive(item) ? item.TryCast<UISmoothScrollItem>() : null; } catch { }
            if (scroll == null) { _scrollPtr = IntPtr.Zero; ScrollHelper.Stop(); return; }
            bool bottom = scroll.HasReachedBottom;
            if (scroll.Pointer != _scrollPtr) { _scrollPtr = scroll.Pointer; _wasAtBottom = bottom; }
            if (bottom && !_wasAtBottom)
            {
                ScrollHelper.Stop();
                string prompts = Prompts.Describe(menu.gameObject);
                Speech.Say(Loc.L("End of the text. ", "Final del texto. ") + prompts);
            }
            _wasAtBottom = bottom;
            ScrollHelper.Update(scroll);
        }

        /// <summary>Seconds to wait after the cursor moves before reading an item whose details load late.</summary>
        internal static float ItemDelay(UIGameMenuItem item)
        {
            try
            {
                if (BoxerSelectHandler.IsTile(item)) return 0.2f;
                // Items without text of their own are named by a details panel that updates a moment later.
                foreach (var t in item.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(false))
                    if (UiText.Visible(t) && !string.IsNullOrWhiteSpace(t.text)) return 0f;
                return 0.15f;
            }
            catch { return 0f; }
        }

        /// <summary>Review-buffer lines for screens that are tables; null for the generic reading.</summary>
        internal static List<string> ScreenLines(UIMenuBase menu, string type)
        {
            if (type == "UIFightResultManager") return UiText.Rows(menu.gameObject, ResultName(menu, "Left"), ResultName(menu, "Right"));
            return null;
        }

        /// <summary>Fight results: winner and method first, then the table is in the review buffer.</summary>
        private static string Results(UIMenuBase menu)
        {
            var rows = UiText.Rows(menu.gameObject, ResultName(menu, "Left"), ResultName(menu, "Right"));
            var sb = new System.Text.StringBuilder();
            int winnerRow = rows.FindIndex(r => r.StartsWith("Winner") || r.StartsWith("Ganador"));
            if (winnerRow >= 0 && !_resultsPaged)
            {
                // The winner's name is the row after the winner banner.
                sb.Append(rows[winnerRow]);
                if (winnerRow + 1 < rows.Count) sb.Append(": ").Append(rows[winnerRow + 1]);
                sb.Append(". ");
            }
            // The judges' card covers the stats first: it is what the screen shows.
            var card = Fight.Scorecard.Card();
            if (card != null)
            {
                var lines = Fight.Scorecard.Build(card);
                Buffers.Screen.Set(lines);
                sb.Append(string.Join(". ", lines)).Append(". ");
                sb.Append(Prompts.Describe(MenuReader.ScreenRoot(menu)));
                return sb.ToString();
            }
            foreach (var r in rows)
            {
                if (sb.Length > 700) break;
                // The headline numbers; every row is in the Screen buffer.
                if (r.StartsWith("Total") || r.StartsWith("Punch Stats") || r.StartsWith("Scorecard") || r.StartsWith("Fight Total") || r.StartsWith("Round") ||
                    r.StartsWith("Power"))
                    sb.Append(r).Append(". ");
            }
            // Knockdowns are drawn once per side panel, red first: named here.
            var kd = rows.Where(r => r.StartsWith("Knockdown") || r.StartsWith("Derribo")).Select(r => r.Split(' ').Last()).ToList();
            if (kd.Count == 2)
                sb.Append(Loc.L("Knockdowns: ", "Derribos: ")).Append(ResultName(menu, "Left")).Append(' ').Append(kd[0]).Append(", ")
                  .Append(ResultName(menu, "Right")).Append(' ').Append(kd[1]).Append(". ");
            if (!_resultsPaged)
            {
                string dmg = Fight.FightReader.DamageSummary();
                if (dmg.Length > 0) { sb.Append(dmg).Append(' '); Buffers.Screen.Add(dmg); }
            }
            sb.Append(_resultsPaged ? Loc.L("Control down arrow for the table. ", "Control flecha abajo para la tabla. ")
                                    : Loc.L("LB and RB change the round. Control down arrow reads the full table. ", "LB y RB cambian de asalto. Control flecha abajo lee la tabla completa. "));
            sb.Append(Prompts.Describe(MenuReader.ScreenRoot(menu)));
            return sb.ToString();
        }

        /// <summary>
        /// The end-of-fight card: the result, then each corner (boxer and who controlled them), the winner named first.
        /// "Oleksandr Usyk wins. Surrender, round 1, 2:26. Red: Muhammad Ali, oriolgomez. Blue: Oleksandr Usyk, Intermediate - CPU."
        /// </summary>
        private static string EndResults(UIMenuBase menu)
        {
            var info = menu.transform.Find("Background/MatchInformation");
            if (info == null) return null;
            string T(Transform root, string path)
            {
                var t = root != null ? root.Find(path) : null;
                var tmp = t != null ? t.GetComponent<Il2CppTMPro.TMP_Text>() : null;
                return tmp != null && UiText.Visible(tmp) ? Speech.Clean(tmp.text) : "";
            }
            string Side(string side, out bool won, out string result)
            {
                var p = info.Find(side + "Player");
                won = false; result = "";
                if (p == null) return "";
                string first = "", last = "", who = T(p, "CPU/TitleText");
                foreach (var tmp in p.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(false))
                {
                    if (!UiText.Visible(tmp)) continue;
                    string n = tmp.name, v = Speech.Clean(tmp.text);
                    if (n == "ForenameText" || n == "FirstNameText") first = v;
                    else if (n == "SurnameText" || n == "SurameText") last = v;
                    else if (n.EndsWith("ResultText")) { result = v; won = true; }
                }
                string name = (first + " " + last).Trim();
                return who.Length > 0 ? name + ", " + who : name;
            }
            string red = Side("Left", out bool redWon, out string redRes), blue = Side("Right", out bool blueWon, out string blueRes);
            var parts = new List<string>();
            string winnerLabel = redWon ? redRes : blueWon ? blueRes : "";
            string winner = redWon ? red : blueWon ? blue : "";
            if (winner.Length > 0) parts.Add(winnerLabel + ": " + winner.Split(',')[0]);
            var how = new[] { OverlayReader.Spoken(T(info, "Results/Reason")), T(info, "Results/Round"), T(info, "Results/Time") }.Where(x => x.Length > 0);
            string title = T(info, "Results/ResultsText");
            parts.Add((title.Length > 0 ? title + ": " : "") + string.Join(", ", how));
            parts.Add(Loc.L("Red corner: ", "Esquina roja: ") + red);
            parts.Add(Loc.L("Blue corner: ", "Esquina azul: ") + blue);
            Buffers.Screen.Set(parts);
            string prompts = Prompts.Describe(MenuReader.ScreenRoot(menu));
            return string.Join(". ", parts) + (prompts.Length > 0 ? ". " + prompts : "");
        }

        private static string _resultsTab = "";
        private static IntPtr _resultsMenu;
        private static bool _resultsPaged;
        private static float _nextTabCheck;

        /// <summary>LB and RB page the punch stats by round ("Fight Total", "Round 1"): each page is read like a new screen.</summary>
        private static void ResultsPage(UIMenuBase menu)
        {
            float now = UnityEngine.Time.unscaledTime;
            if (now < _nextTabCheck) return;
            _nextTabCheck = now + 0.3f;
            var t = menu.transform.Find("FightResultsCanvas/FightResultsAnchors/TransitionContainer/PunchStats/Centre/Tabs/TabTitle");
            var tmp = t != null ? t.GetComponent<Il2CppTMPro.TMP_Text>() : null;
            string tab = tmp != null ? tmp.text ?? "" : "";
            if (menu.Pointer != _resultsMenu) { _resultsMenu = menu.Pointer; _resultsTab = tab; _resultsPaged = false; return; }
            if (tab == _resultsTab) return;
            _resultsTab = tab;
            _resultsPaged = true;
            MenuReader.Reannounce();
        }

        /// <summary>Surname of the boxer on one side of the results screen.</summary>
        private static string ResultName(UIMenuBase menu, string side)
        {
            try
            {
                foreach (var t in menu.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(true))
                    if (t.name == "SurnameText" && UiText.Path(t.transform).Contains("/" + side + "Boxer/"))
                    {
                        string s = Speech.Clean(t.text);
                        if (s.Length > 0) return s;
                    }
            }
            catch { }
            return null;
        }

        /// <summary>Extra context spoken before the first item when a screen opens.</summary>
        internal static string Context(UIMenuBase menu, string type)
        {
            if (type == "UILocalBoxerSelect") return BoxerSelectHandler.Context(menu);
            return "";
        }

        internal static string ItemText(UIMenuBase menu, UIGameMenuItem item)
        {
            string type = item.GetIl2CppType().Name;
            if (type == "UIBoxerSelectTile") return BoxerSelectHandler.TileText(menu, item);
            if (type == "UITermsScrollItem" || type == "UIAgreementScrollItem")
                return Loc.L("Document, {0} paragraphs", "Documento, {0} párrafos").Replace("{0}", Buffers.Screen.Lines.Count.ToString());
            return null;
        }

        /// <summary>Legal documents: title, how to read, and the prompts (accept, decline). The text is in the Screen buffer.</summary>
        private static string Document(UIMenuBase menu, List<UiText.Line> lines)
        {
            string title = "";
            foreach (var l in lines)
            {
                if (l.Text.Length < 60) { title = l.Text; break; }
            }
            string prompts = Prompts.Describe(menu.gameObject);
            string scroll = "";
            try
            {
                var item = MenuReader.SelectedItem(menu);
                var s = item != null ? item.TryCast<UISmoothScrollItem>() : null;
                if (s != null && !s.HasReachedBottom)
                    scroll = Loc.L("The game enables accepting after scrolling to the end: hold S, or press End to scroll to the end automatically. ",
                                   "El juego permite aceptar tras desplazarse hasta el final: mantén S, o pulsa Fin para desplazarte al final automáticamente. ");
            }
            catch { }
            return title + ". " +
                   Loc.L("The full text is in the review buffer: Control down arrow reads it paragraph by paragraph, F6 reads it all. ",
                         "El texto completo está en el búfer de revisión: Control flecha abajo lo lee párrafo a párrafo, F6 lo lee entero. ") +
                   scroll + prompts;
        }
    }
}

namespace UndisputedAccess.UI
{
    /// <summary>
    /// End and Home on a scrolling text: holds the virtual left stick down (or up) until the game says the
    /// text reached its end. This is exactly what the player would do by holding the stick; the game's own
    /// rules (accept only after reaching the end) are unchanged.
    /// </summary>
    internal static class ScrollHelper
    {
        private static int _dir;
        private static float _until;

        internal static void Start(int dir)
        {
            _dir = dir;
            _until = UnityEngine.Time.unscaledTime + 60f;
            VirtualPad.HoldLeftStickY = dir > 0 ? (short)-32767 : (short)32767;
            Speech.Say(dir > 0 ? Loc.L("Scrolling to the end", "Desplazando al final") : Loc.L("Scrolling to the top", "Desplazando al principio"));
        }

        internal static void Stop()
        {
            if (_dir == 0) return;
            _dir = 0;
            VirtualPad.HoldLeftStickY = 0;
        }

        internal static void Update(Il2CppSCI.Undisputed.UI.UISmoothScrollItem s)
        {
            if (Keys.Pressed(Keys.VK_END)) Start(1);
            else if (Keys.Pressed(Keys.VK_HOME) && !Keys.Ctrl) Start(-1);
            if (_dir == 0) return;
            if (UnityEngine.Time.unscaledTime > _until) Stop();
            else if (_dir > 0 && s.HasReachedBottom) Stop();
            else if (_dir < 0 && s.HasReachedTop) { Stop(); Speech.Say(Loc.Get("top")); }
        }
    }
}
