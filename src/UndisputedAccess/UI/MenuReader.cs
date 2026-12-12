using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppSCI.Undisputed.UI;
using UndisputedAccess.Core;
using UnityEngine;

namespace UndisputedAccess.UI
{
    /// <summary>
    /// Generic menu reader for the game's own UI framework: UIMenuBase (a screen or panel with
    /// isFocused), UIMenuWithItems.currentSelectedItem (the game's controller cursor) and
    /// UIGameMenuItem (a selectable entry). Tier B navigation: the virtual controller moves the
    /// game's own cursor, this class reads where it went.
    /// Screen-specific readers (<see cref="ScreenHandlers"/>) can replace the generic text.
    /// </summary>
    internal static class MenuReader
    {
        private static readonly List<UIMenuBase> Menus = new List<UIMenuBase>();
        private static readonly HashSet<IntPtr> PrevFocused = new HashSet<IntPtr>();
        private static float _nextScan;
        private static UIMenuBase _menu;
        private static IntPtr _menuPtr;
        private static IntPtr _itemPtr;
        private static string _itemText = "";
        private static float _nextItemCheck;
        private static float _nextScreenCheck;
        private static string _screenSig = "";
        private static float _announceAt;
        private static readonly HashSet<string> LastSetWords = new HashSet<string>();
        private static float _itemReadAt;
        private static string _probe;

        private static readonly Dictionary<string, float> SpokenLines = new Dictionary<string, float>();

        private static bool RecentlySpoken(string line, float now)
        {
            string key = UiText.Words(line);
            if (SpokenLines.TryGetValue(key, out float at) && now - at < 180f) return true;
            SpokenLines[key] = now;
            if (SpokenLines.Count > 500) SpokenLines.Clear();
            return false;
        }

        private static bool IsTypewriter(UIGameMenuItem item)
        {
            try { return item.GetIl2CppType().Name == "UITutorialDialogueItem"; } catch { return false; }
        }
        private static string _pendingText;
        private static string _lastScreenCheckSig = "";
        private static float _sigSince;
        private static bool _announceWhenStable;
        private static int _sigFrame;
        private static float _pendingSince;

        internal static UIMenuBase CurrentMenu => Alive(_menu) ? _menu : null;
        internal static string CurrentMenuType { get; private set; } = "";
        internal static UIGameMenuItem CurrentItem { get; private set; }

        /// <summary>True while a fight is live: the menu reader only watches pause and result menus then.</summary>
        internal static bool Quiet;

        private static readonly HashSet<string> LastSetNoDigits = new HashSet<string>();
        private static string NoDigits(string l) => System.Text.RegularExpressions.Regex.Replace(UiText.Words(l), @"[0-9.,%]+", "#");

        internal static bool Alive(UnityEngine.Object o)
        {
            try { return o != null && !o.WasCollected && o.Pointer != IntPtr.Zero; }
            catch { return false; }
        }

        internal static void Update()
        {
            float now = Time.unscaledTime;
            if (now >= _nextScan)
            {
                _nextScan = now + 0.2f;
                Rescan();
            }

            // While a loading screen covers the game, menus behind it (with placeholder texts) are not read.
            if (now >= _nextLoadingCheck) { _nextLoadingCheck = now + 0.25f; _loading = LoadingVisible(); }
            if (_loading) { _menuPtr = IntPtr.Zero; _menu = null; return; }

            var menu = PickFocused();
            if (menu == null)
            {
                if (_menuPtr != IntPtr.Zero) { _menuPtr = IntPtr.Zero; _menu = null; CurrentMenuType = ""; }
                return;
            }

            if (menu.Pointer != _menuPtr)
            {
                _menu = menu;
                _menuPtr = menu.Pointer;
                CurrentMenuType = menu.GetIl2CppType().Name;
                _itemPtr = IntPtr.Zero;
                _itemText = "";
                // Screens fade in: wait a moment so labels and prompts are visible when read.
                _announceAt = now + 0.3f;
                return;
            }
            if (_announceAt > 0)
            {
                if (now < _announceAt) return;
                _announceAt = 0;
                OnMenuChanged(menu);
                return;
            }
            ScreenHandlers.Update(menu, CurrentMenuType);

            var item = SelectedItem(menu);
            IntPtr ip = item != null ? item.Pointer : IntPtr.Zero;
            if (ip != _itemPtr)
            {
                _itemPtr = ip;
                CurrentItem = item;
                _itemReadAt = item != null ? now + ScreenHandlers.ItemDelay(item) : 0;
                _itemText = "";
                _nextItemCheck = now + 0.25f;
            }
            if (_itemReadAt > 0)
            {
                if (now < _itemReadAt) return;
                _itemReadAt = 0;
                if (item != null)
                {
                    string text = ItemText(menu, item);
                    // Typewriter texts: read once two probes 0.3 s apart agree.
                    if (IsTypewriter(item) && text != _probe) { _probe = text; _itemReadAt = now + 0.3f; return; }
                    _probe = null;
                    _itemText = text;
                    // The description panel that changed with the cursor is added to this first reading only.
                    string more = !IsTypewriter(item) && text.Length > 0 && ScreenHandlers.ItemText(menu, item) == null ? DetailText(menu) : "";
                    Speech.SayMenu(more.Length > 0 && more.Length < 600 && !text.Contains(more) ? text + ". " + more : text);
                }
                return;
            }

            // The same item's text can change in place (an option selector cycled with left and right,
            // a slider moved, a value that finished loading).
            if (item != null && now >= _nextItemCheck)
            {
                _nextItemCheck = now + 0.15f;
                string text = ItemText(menu, item);
                if (text != _itemText)
                {
                    // Typewriter texts and values that settle: speak once the text stopped changing.
                    if (text != _pendingText) { _pendingText = text; _pendingSince = now; }
                    else if (now - _pendingSince >= 0.4f)
                    {
                        string changed = Diff(_itemText, text);
                        _itemText = text;
                        _pendingText = null;
                        // What else changed with the value (points remaining, overall rating, a preview).
                        string more = IsTypewriter(item) || ScreenHandlers.ItemText(menu, item) != null ? "" : DetailText(menu);
                        Speech.SayMenu(more.Length > 0 && more.Length < 300 ? changed + ". " + more : changed);
                    }
                }
                else _pendingText = null;
            }

            // Screens without a cursor (start screen, loading, terms) announce when their text changes.
            if (item == null && now >= _nextScreenCheck)
            {
                _nextScreenCheck = now + 0.3f;
                var lines = ScreenLines(menu);
                // The signature ignores icons: some prompts cycle between button and stick icons.
                string sig = UiText.RawSignature(menu.gameObject);
                // Only act on text that stopped changing (fades; typewriter dialogue needs a full second).
                if (sig != _lastScreenCheckSig) { _lastScreenCheckSig = sig; _sigSince = now; _sigFrame = Time.frameCount; }
                bool typewriter = menu.GetComponentInChildren<Il2CppSCI.Undisputed.UI.Tutorial.UITutorialDialogueItem>() != null;
                // Time and frames: a loading hitch is one long frame, not a second of stable text.
                bool stable = now - _sigSince >= (typewriter ? 1.0f : 0.25f) && Time.frameCount - _sigFrame >= (typewriter ? 30 : 5);
                if (stable && sig != _screenSig)
                {
                    bool first = _screenSig.Length == 0;
                    _screenSig = sig;
                    Buffers.Screen.Set(lines);
                    if (_announceWhenStable)
                    {
                        // A typewriter screen's first reading, now that the text finished appearing.
                        _announceWhenStable = false;
                        first = true;
                        Announce(string.Join(". ", lines.Take(8).Select(a => Shorten(a))));
                    }
                    // A cursorless screen whose text changed (loading finished, a timed message): read the new lines.
                    if (!first && !Quiet)
                    {
                        // Lines that came back (rotating tips) are not repeated within three minutes.
                        // Lines whose only change is a number (a tutorial tip's live percentage) are not read again.
                        var added = lines.Where(l => !Buffers.LastSet.Contains(l) && !LastSetWords.Contains(UiText.Words(l)) && !LastSetNoDigits.Contains(NoDigits(l)) && !RecentlySpoken(l, now)).Take(4).ToList();
                        if (added.Count > 0) Announce(string.Join(". ", added.Select(a => Shorten(a))));
                    }
                    Buffers.LastSet.Clear();
                    LastSetWords.Clear();
                    LastSetNoDigits.Clear();
                    foreach (var l in lines) { Buffers.LastSet.Add(l); LastSetWords.Add(UiText.Words(l)); LastSetNoDigits.Add(NoDigits(l)); }
                }
            }
        }

        /// <summary>Roots (transform.root) of active menus that show something: their texts belong to the menu reader.</summary>
        internal static readonly HashSet<IntPtr> ActiveMenuRoots = new HashSet<IntPtr>();
        private static readonly HashSet<IntPtr> EmptyMenus = new HashSet<IntPtr>();

        private static float _nextLoadingCheck;
        private static bool _loading;
        internal static bool Loading => _loading;

        private static bool LoadingVisible()
        {
            try
            {
                foreach (var l in UnityEngine.Object.FindObjectsOfType<UILoadingScreen>())
                    if (l != null && l.isActiveAndEnabled) return true;
                foreach (var l in UnityEngine.Object.FindObjectsOfType<UIFightLoadingScreen>())
                    if (l != null && l.isActiveAndEnabled) return true;
            }
            catch { }
            return false;
        }

        private static void Rescan()
        {
            Menus.Clear();
            ActiveMenuRoots.Clear();
            EmptyMenus.Clear();
            try
            {
                foreach (var m in UnityEngine.Object.FindObjectsOfType<UIMenuBase>())
                {
                    if (m == null) continue;
                    Menus.Add(m);
                    if (!m.gameObject.activeInHierarchy) continue;
                    // Only a focused menu owns its screen; an unfocused panel with text (coach advice) is an overlay.
                    bool content = HasContent(m);
                    if (content && m.isFocused) ActiveMenuRoots.Add(RootCanvasKey(m.transform));
                    if (!content) EmptyMenus.Add(m.Pointer);
                }
            }
            catch (Exception ex) { Log.Debug("Menu scan failed: " + ex.Message); }
        }

        /// <summary>The screen a transform belongs to: its root canvas (falls back to the root object).</summary>
        internal static IntPtr RootCanvasKey(Transform t)
        {
            try
            {
                var c = t.GetComponentInParent<Canvas>();
                if (c != null && c.rootCanvas != null) return c.rootCanvas.transform.Pointer;
            }
            catch { }
            return t.root.Pointer;
        }

        /// <summary>A menu shows something: a selected item or at least one visible text.</summary>
        internal static bool HasContent(UIMenuBase m)
        {
            try
            {
                if (SelectedItem(m) != null) return true;
                foreach (var t in m.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(false))
                    if (UiText.Visible(t) && !string.IsNullOrWhiteSpace(t.text)) return true;
            }
            catch { }
            return false;
        }

        private static UIMenuBase PickFocused()
        {
            UIMenuBase keep = null, fresh = null;
            var focusedNow = new HashSet<IntPtr>();
            foreach (var m in Menus)
            {
                if (!Alive(m)) continue;
                bool focused;
                try { focused = m.isFocused && m.gameObject.activeInHierarchy && !EmptyMenus.Contains(m.Pointer); }
                catch { continue; }
                if (!focused) continue;
                focusedNow.Add(m.Pointer);
                if (m.Pointer == _menuPtr) keep = m;
                else if (!PrevFocused.Contains(m.Pointer)) fresh = m;
                else if (keep == null && _menuPtr == IntPtr.Zero) keep = m;
            }
            PrevFocused.Clear();
            foreach (var p in focusedNow) PrevFocused.Add(p);
            // A menu that just gained focus wins (a popup over a screen, the next screen of a flow).
            if (fresh != null && (SelectedItem(fresh) != null || !AnyFocusedWithItem(focusedNow))) return fresh;
            // A focused container without a cursor (a tab selector) yields to the focused menu that has one.
            if (keep != null && SelectedItem(keep) == null)
            {
                foreach (var m in Menus)
                    if (Alive(m) && focusedNow.Contains(m.Pointer) && m.Pointer != keep.Pointer && SelectedItem(m) != null) return m;
            }
            if (fresh != null) return fresh;
            if (keep != null) return keep;
            // Several focused, none tracked: prefer one with a selected item.
            foreach (var m in Menus)
                if (Alive(m) && focusedNow.Contains(m.Pointer) && SelectedItem(m) != null) return m;
            foreach (var m in Menus)
                if (Alive(m) && focusedNow.Contains(m.Pointer)) return m;
            return null;
        }

        private static bool AnyFocusedWithItem(HashSet<IntPtr> focused)
        {
            foreach (var m in Menus)
                if (Alive(m) && focused.Contains(m.Pointer) && SelectedItem(m) != null) return true;
            return false;
        }

        internal static UIGameMenuItem SelectedItem(UIMenuBase menu)
        {
            try
            {
                var withItems = menu.TryCast<UIMenuWithItems>();
                if (withItems != null)
                {
                    var cur = withItems.currentSelectedItem;
                    if (Alive(cur) && cur.gameObject.activeInHierarchy) return cur;
                }
            }
            catch { }
            return null;
        }

        private static string _lastAnnouncement = "";
        private static float _lastAnnouncementAt;

        /// <summary>Lines for the Screen review buffer: every paragraph, then the prompts.</summary>
        internal static List<string> ScreenLines(UIMenuBase menu)
        {
            var list = ScreenHandlers.ScreenLines(menu, menu.GetIl2CppType().Name) ??
                       UiText.Collect(menu.gameObject, t => UiText.Path(t).Contains("/TutorialTasks/"), splitLines: true).Select(l => l.Text).ToList();
            // The tutorial's dialogue and tips, told the mod's way.
            list = Fight.TutorialScript.Apply(list);
            string prompts = MenuPrompts(menu);
            if (prompts.Length > 0) list.Add(prompts);
            return list;
        }

        private static void Announce(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            float now = Time.unscaledTime;
            // Several instances of the same boot screen, or a screen re-focused by a popup closing: say it once.
            if (text == _lastAnnouncement && now - _lastAnnouncementAt < 8f) return;
            _lastAnnouncement = text;
            _lastAnnouncementAt = now;
            Speech.SayMenu(text);
        }

        private static void OnMenuChanged(UIMenuBase menu)
        {
            Speech.ClearQueue();
            _screenSig = "";
            var item = SelectedItem(menu);
            CurrentItem = item;
            var lines = UiText.Collect(menu.gameObject);
            var screenLines = ScreenLines(menu);
            Buffers.Screen.Set(screenLines);
            Buffers.Select(Buffers.Screen);
            Buffers.LastSet.Clear();
            foreach (var l in screenLines) Buffers.LastSet.Add(l);
            DetailSnapshot.Clear();
            DetailText(menu, true);
            string prompts = MenuPrompts(menu);
            string context = Context(menu);
            string extra = ScreenHandlers.Context(menu, CurrentMenuType);
            if (extra.Length > 0) context = context.Length > 0 ? context + ". " + extra : extra;
            Log.Debug($"Menu focused: {CurrentMenuType} '{menu.name}' item={(item != null ? item.name : "none")}");

            // Coach dialogue types itself letter by letter: read it once it is complete (the change path does it).
            if (item == null && menu.GetComponentInChildren<Il2CppSCI.Undisputed.UI.Tutorial.UITutorialDialogueItem>() != null)
            {
                _announceWhenStable = true;
                _screenSig = "";
                _lastScreenCheckSig = "";
                return;
            }

            string special = ScreenHandlers.OnScreen(menu, CurrentMenuType, lines);
            if (special != null)
            {
                if (item != null) { _itemPtr = item.Pointer; _itemText = ItemText(menu, item); }
                Announce(special);
                return;
            }

            string text;
            if (item != null)
            {
                string title = Title(menu, lines);
                _itemPtr = item.Pointer;
                _itemText = ItemText(menu, item);
                text = string.IsNullOrEmpty(title) || _itemText.StartsWith(title) ? _itemText : title + ". " + _itemText;
                // Popups and small dialogs: their instructions are part of the announcement.
                string popup = SmallMenuText(menu, lines, title);
                if (popup.Length > 0) text = (string.IsNullOrEmpty(title) ? "" : title + ". ") + popup + ". " + _itemText;
                if (context.Length > 0) text = context + ". " + text;
            }
            else
            {
                // No cursor: read the screen. Long screens read the first lines; the rest is in the buffer.
                var first = lines.Take(8).Select(l => Shorten(l.Text)).ToList();
                text = string.Join(". ", first);
                if (lines.Count > 8) text += ". " + Loc.L("Control down arrow reads more.", "Control flecha abajo lee más.");
                if (context.Length > 0) text = context + ". " + text;
            }
            // Prompts are spoken when they differ from the last screen's (tabs share one prompt bar).
            if (prompts.Length > 0 && prompts != _lastPrompts) text += ". " + prompts;
            _lastPrompts = prompts;
            Announce(text);
        }

        /// <summary>The prompts of the menu itself when it has its own (a popup), else the whole screen's.</summary>
        internal static string MenuPrompts(UIMenuBase menu)
        {
            string own = Prompts.Describe(menu.gameObject);
            return own.Length > 0 ? own : Prompts.Describe(ScreenRoot(menu));
        }

        /// <summary>Non-item text of a menu with at most three items (popups): instructions and warnings.</summary>
        private static string SmallMenuText(UIMenuBase menu, List<UiText.Line> lines, string title)
        {
            try
            {
                int items = 0;
                foreach (var it in menu.GetComponentsInChildren<UIGameMenuItem>(false)) items++;
                if (items > 3) return "";
                var parts = lines.Where(l => l.Text != title && l.Owner.GetComponentInParent<UIGameMenuItem>() == null)
                                 .Select(l => l.Text).Take(4).ToList();
                string s = string.Join(". ", parts);
                return s.Length < 400 ? s : "";
            }
            catch { return ""; }
        }

        /// <summary>Very long texts (documents) speak their start; the full text is in the Screen buffer.</summary>
        internal static string Shorten(string text, int max = 300)
        {
            if (text.Length <= max || Fight.TutorialScript.IsMine(text)) return text;
            int cut = text.LastIndexOf(' ', max);
            if (cut < 100) cut = max;
            return text.Substring(0, cut) + "... " + Loc.L("Control down arrow reads the rest.", "Control flecha abajo lee el resto.");
        }

        /// <summary>Top-most visible text of the menu that is not part of an item: usually the heading.</summary>
        internal static string Title(UIMenuBase menu, List<UiText.Line> lines)
        {
            // An object named like a title wins, even inside an item (some screens are one big item).
            foreach (var l in lines)
            {
                string n = l.Owner.name;
                if ((n.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0)
                    && l.Text.Length >= 2 && l.Text.Length <= 60) return l.Text;
            }
            foreach (var l in lines)
            {
                if (l.Owner.GetComponentInParent<UIGameMenuItem>() != null) continue;
                if (l.Text.Length < 2 || l.Text.Length > 60) continue;
                return l.Text;
            }
            return "";
        }

        internal static string ItemText(UIMenuBase menu, UIGameMenuItem item)
        {
            string custom = ScreenHandlers.ItemText(menu, item);
            if (custom != null) return custom;
            var lines = UiText.Collect(item.gameObject);
            // Names and titles first, then descriptions and values.
            lines = lines.OrderBy(l => IsTitleName(l.Owner.name) ? 0 : 1).ToList();
            string text = Shorten(UiText.Join(lines));
            // Big items (a whole summary screen as one button): hierarchy rows read better than screen positions.
            if (lines.Count > 6) text = Shorten(string.Join(". ", UiText.Rows(item.gameObject)), 500);
            // Button icons inside the item (control bindings) that no label already names.
            string icons = UiText.ItemIcons(item.gameObject);
            if (icons.Length > 0 && !text.Contains(icons)) text = text.Length > 0 ? text + ": " + icons : icons;
            // Icon-only items (venue logos, portraits): the details panel that changed with the cursor names them.
            if (text.Length == 0)
            {
                string detail = DetailText(menu);
                text = detail.Length > 0 ? detail : _lastDetail.Length > 0 && _lastDetailItem == item.Pointer ? _lastDetail : CleanName(item.name);
                if (detail.Length > 0) { _lastDetail = detail; _lastDetailItem = item.Pointer; }
            }
            try { if (item.locked) text += ", " + Loc.Get("locked"); } catch { }
            string pos = Position(item);
            if (pos != null) text += ", " + pos;
            return text;
        }

        private static readonly Dictionary<IntPtr, string> DetailSnapshot = new Dictionary<IntPtr, string>();
        private static string _lastDetail = "";
        private static IntPtr _lastDetailItem;

        /// <summary>
        /// Texts of the menu outside any item that changed since the last call: the detail panel that
        /// follows the cursor (venue name and description, boxer info). Empty when nothing changed.
        /// </summary>
        internal static string DetailText(UIMenuBase menu, bool resetOnly = false)
        {
            var changed = new List<string>();
            try
            {
                // The whole screen: detail panels are often siblings of the menu, not children.
                var lines = UiText.Collect(ScreenRoot(menu), t => t.GetComponentInParent<UIGameMenuItem>() != null || t.GetComponentInParent<Il2CppSCI.Undisputed.UI.UIPrompt>() != null, sort: false);
                var seen = new HashSet<IntPtr>();
                foreach (var l in lines)
                {
                    IntPtr k = l.Owner.Pointer;
                    seen.Add(k);
                    if (!DetailSnapshot.TryGetValue(k, out var old) || old != l.Text)
                    {
                        if (!resetOnly) changed.Add(WithLabel(l));
                        DetailSnapshot[k] = l.Text;
                    }
                }
            }
            catch { }
            return resetOnly ? "" : string.Join(", ", changed.Distinct().Take(12));
        }

        /// <summary>A value with the label beside it ("Record 14W"), when the value's parent holds a short label.</summary>
        private static string WithLabel(UiText.Line l)
        {
            try
            {
                var parent = l.Owner.parent;
                if (parent == null || l.Text.Contains(":")) return l.Text;
                for (int i = 0; i < parent.childCount; i++)
                {
                    var c = parent.GetChild(i);
                    if (c.Pointer == l.Owner.Pointer) continue;
                    var t = c.GetComponent<Il2CppTMPro.TMP_Text>();
                    if (t == null || !UiText.Visible(t)) continue;
                    string label = Speech.Clean(t.text);
                    if (label.Length > 0 && label.Length < 30 && label != l.Text && !label.Any(char.IsDigit) && !DetailSnapshotChanged(t)) return label + " " + l.Text;
                }
            }
            catch { }
            return l.Text;
        }

        /// <summary>True when this text is itself one of the values that change with the cursor.</summary>
        private static bool DetailSnapshotChanged(Il2CppTMPro.TMP_Text t) =>
            DetailSnapshot.TryGetValue(t.transform.Pointer, out var v) && v != Speech.Clean(t.text);

        private static bool IsTitleName(string n) =>
            n.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Name", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Label", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>The object holding the whole screen (its root canvas): prompts and page titles live there.</summary>
        internal static GameObject ScreenRoot(UIMenuBase menu)
        {
            try
            {
                var canvas = menu.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.rootCanvas != null) return canvas.rootCanvas.gameObject;
            }
            catch { }
            return menu.gameObject;
        }

        private static string _lastTab = "";
        private static string _lastPrompts = "";
        private static string _lastPage = "";

        /// <summary>Tab and page context, spoken only when it changed: "Local, tab 2 of 6".</summary>
        private static string Context(UIMenuBase menu)
        {
            var parts = new List<string>();
            try
            {
                var root = ScreenRoot(menu);
                string page = "";
                foreach (var l in UiText.Collect(root, sort: false))
                {
                    string path = UiText.Path(l.Owner);
                    if (path.IndexOf("PageTitle", StringComparison.OrdinalIgnoreCase) >= 0 || path.EndsWith("Anchors/Title/CategoryText")) { page = l.Text; break; }
                }
                if (page.Length > 0 && page != _lastPage) parts.Add(page);
                _lastPage = page;

                string tab = TabText(menu);
                if (tab.Length > 0 && tab != _lastTab) parts.Add(tab);
                _lastTab = tab;
            }
            catch (Exception ex) { Log.Debug("Context failed: " + ex.Message); }
            return string.Join(". ", parts);
        }

        internal static string TabText(UIMenuBase menu)
        {
            var tabbed = menu.TryCast<UITabbedMenuWithItems>();
            if (tabbed == null || tabbed.tabSelect == null) return "";
            var ts = tabbed.tabSelect;
            int count = ts.GetTabCount();
            int idx = ts.currentIndex;
            if (count < 2 || idx < 0 || idx >= count) return "";
            string name = "";
            try
            {
                var lt = ts.GetTabLocalisationText(idx);
                if (lt != null)
                {
                    var tmp = lt.GetComponent<Il2CppTMPro.TMP_Text>();
                    if (tmp != null) name = Speech.Clean(tmp.text);
                }
            }
            catch { }
            if (name.Length == 0)
            {
                try { name = Speech.Clean(ts.tabs[idx].text.text); } catch { }
            }
            return name + ", " + Loc.L("tab", "pestaña") + " " + Loc.Get("of", idx + 1, count);
        }

        /// <summary>"3 of 7" among the active selectable siblings for lists; "column 2, row 1" for grids of columns.</summary>
        private static string Position(UIGameMenuItem item)
        {
            try
            {
                string grid = GridPosition(item);
                if (grid != null) return grid;
                var parent = item.transform.parent;
                if (parent == null) return null;
                int count = 0, index = -1;
                for (int i = 0; i < parent.childCount; i++)
                {
                    var c = parent.GetChild(i);
                    if (!c.gameObject.activeInHierarchy) continue;
                    var gi = c.GetComponent<UIGameMenuItem>();
                    if (gi == null) continue;
                    if (gi.Pointer == item.Pointer) index = count;
                    count++;
                }
                if (count < 2 || count > 60 || index < 0) return null;
                return Loc.Get("of", index + 1, count);
            }
            catch { return null; }
        }

        private static string GridPosition(UIGameMenuItem item)
        {
            var parent = item.transform.parent;
            var grand = parent != null ? parent.parent : null;
            if (grand == null) return null;
            int columns = 0, column = -1;
            for (int i = 0; i < grand.childCount; i++)
            {
                var c = grand.GetChild(i);
                if (!c.gameObject.activeInHierarchy) continue;
                bool hasItems = false;
                for (int j = 0; j < c.childCount && !hasItems; j++)
                    hasItems = c.GetChild(j).gameObject.activeInHierarchy && c.GetChild(j).GetComponent<UIGameMenuItem>() != null;
                if (!hasItems) continue;
                if (c.Pointer == parent.Pointer) column = columns;
                columns++;
            }
            if (columns < 2 || column < 0) return null;
            if (!parent.name.StartsWith("Column", StringComparison.OrdinalIgnoreCase) && !parent.name.StartsWith("Col", StringComparison.OrdinalIgnoreCase)) return null;
            int row = 0, idx = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (!c.gameObject.activeInHierarchy || c.GetComponent<UIGameMenuItem>() == null) continue;
                idx++;
                if (c.Pointer == item.transform.Pointer) row = idx;
            }
            return Loc.L("column", "columna") + " " + (column + 1) + ", " + Loc.L("row", "fila") + " " + row;
        }

        /// <summary>When an item's text changes in place, speak only what changed (the new value).</summary>
        private static string Diff(string before, string after)
        {
            var a = before.Split(new[] { ", " }, StringSplitOptions.None);
            var b = after.Split(new[] { ", " }, StringSplitOptions.None);
            if (a.Length == b.Length)
            {
                var changed = new List<string>();
                for (int i = 0; i < b.Length; i++) if (a[i] != b[i]) changed.Add(b[i]);
                if (changed.Count > 0 && changed.Count < b.Length) return string.Join(", ", changed);
            }
            return after;
        }

        internal static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            name = name.Replace("(Clone)", "").Replace("_", " ").Replace("Button", "").Replace("Btn", "");
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(name[i - 1])) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        /// <summary>F6: the whole focused screen, also placed in the Screen buffer.</summary>
        /// <summary>Reads the focused screen again as if it had just opened (a page inside it changed).</summary>
        internal static void Reannounce() => _menuPtr = IntPtr.Zero;

        internal static void ReadScreen()
        {
            var menu = CurrentMenu;
            if (menu == null) { Speech.Say(Loc.Get("nothing")); return; }
            var lines = ScreenLines(menu);
            Buffers.Screen.Set(lines);
            Buffers.Select(Buffers.Screen);
            Speech.Say(lines.Count == 0 ? Loc.Get("nothing") : string.Join(". ", lines));
        }

        internal static void RepeatItem()
        {
            if (!string.IsNullOrEmpty(_itemText)) Speech.Say(_itemText);
            else ReadScreen();
        }

        internal static IEnumerable<UIMenuBase> AllMenus => Menus.Where(Alive);
    }
}
