using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UndisputedAccess.Core;

namespace UndisputedAccess
{
    /// <summary>
    /// Button prompts. The game writes controller glyphs into text as TextMeshPro sprite tags
    /// and shows them as icons next to labels. Both become the controller button name here, followed by
    /// the player's keyboard key in parentheses while no real controller is connected.
    /// </summary>
    internal static class Prompts
    {
        private static readonly Regex Sprite = new Regex("<sprite[^>]*?(?:name=\"?([^\" >]+)\"?|index=(\\d+))[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly HashSet<string> Unknown = new HashSet<string>();

        internal static string ReplaceSpriteTags(string text)
        {
            if (text.IndexOf("<sprite", StringComparison.OrdinalIgnoreCase) < 0) return text;
            return Sprite.Replace(text, m =>
            {
                string name = m.Groups[1].Success ? m.Groups[1].Value : "index " + m.Groups[2].Value;
                return " " + ButtonWords(name) + " ";
            });
        }

        /// <summary>
        /// Words for a controller button identified by any of the names the game uses for it
        /// (sprite names, ControllerButtons enum names, action binding paths).
        /// </summary>
        internal static string ButtonWords(string name)
        {
            // Sprite names: "Xbox Controller - A Button", "Xbox Controller - LS Up and Down", "PS5 Controller - Cross".
            int dash = name.LastIndexOf(" - ", StringComparison.Ordinal);
            if (dash >= 0) name = name.Substring(dash + 3);
            if (name.EndsWith(" Button", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 7);
            else if (name.Length > 6 && name.EndsWith("Button", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 6);
            else if (name.Length > 6 && name.EndsWith("Prompt", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 6).Trim();
            // "RightStickUpLeft" → "Right Stick Up Left".
            name = System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
            string stick = StickWords(name);
            if (stick != null) return stick;
            string n = name.ToLowerInvariant().Replace("_", "").Replace("-", "").Replace(" ", "").Replace("/", "");
            // Strip platform prefixes seen in sprite sheets.
            foreach (var pre in new[] { "xbox", "xb", "ps5", "ps4", "ps", "steam", "switch", "button", "btn", "icon", "gamepad", "<gamepad>/" })
                if (n.StartsWith(pre) && n.Length > pre.Length) n = n.Substring(pre.Length);

            switch (n)
            {
                case "a": case "south": case "buttonsouth": case "cross": case "facedown": return Key("A", "Enter");
                case "b": case "east": case "buttoneast": case "circle": case "faceright": return Key("B", Loc.L("Escape", "Escape"));
                case "x": case "west": case "buttonwest": case "square": case "faceleft": return Key("X", "U");
                case "y": case "north": case "buttonnorth": case "triangle": case "faceup": return Key("Y", "I");
                case "lb": case "l1": case "leftshoulder": case "leftbumper": return Key("LB", "Q");
                case "rb": case "r1": case "rightshoulder": case "rightbumper": return Key("RB", "E");
                case "lt": case "l2": case "lefttrigger": return Key("LT", Loc.L("Left Shift", "Mayúscula izquierda"));
                case "rt": case "r2": case "righttrigger": return Key("RT", Loc.L("Space", "Espacio"));
                case "l3": case "leftstickpress": case "leftstickclick": case "leftstickbutton": return Key(Loc.L("left stick click", "clic stick izquierdo"), "C");
                case "r3": case "rightstickpress": case "rightstickclick": case "rightstickbutton": return Key(Loc.L("right stick click", "clic stick derecho"), "V");
                case "leftstick": case "lstick": case "l": return Key(Loc.L("left stick", "stick izquierdo"), "W A S D");
                case "rightstick": case "rstick": case "r": return Key(Loc.L("right stick", "stick derecho"), "T F G H");
                case "start": case "menu": case "options": case "plus": case "pause": case "hamburger": return Key("Start", Loc.L("Tab", "Tabulador"));
                case "back": case "select": case "view": case "share": case "create": case "minus": return Key(Loc.L("View", "Vista"), "O");
                case "dpad": return Key(Loc.L("D-pad", "cruceta"), Loc.L("arrows", "flechas"));
                case "dpadup": case "up": return Key(Loc.L("D-pad up", "cruceta arriba"), Loc.L("up arrow", "flecha arriba"));
                case "dpaddown": case "down": return Key(Loc.L("D-pad down", "cruceta abajo"), Loc.L("down arrow", "flecha abajo"));
                case "dpadleft": case "left": return Key(Loc.L("D-pad left", "cruceta izquierda"), Loc.L("left arrow", "flecha izquierda"));
                case "dpadright": case "right": return Key(Loc.L("D-pad right", "cruceta derecha"), Loc.L("right arrow", "flecha derecha"));
                case "dpadhorizontal": case "dpadleftright": return Key(Loc.L("D-pad left and right", "cruceta izquierda y derecha"), Loc.L("left and right arrows", "flechas izquierda y derecha"));
                case "dpadvertical": case "dpadupdown": return Key(Loc.L("D-pad up and down", "cruceta arriba y abajo"), Loc.L("up and down arrows", "flechas arriba y abajo"));
            }
            if (Unknown.Add(name)) Log.Info("Unmapped prompt glyph: " + name);
            return name;
        }

        /// <summary>Keyboard keys are added to button names only while no real controller is connected.</summary>
        internal static bool KeysShown => Input.XInputPads.Connected == 0;

        private static string Key(string button, string key) => KeysShown ? button + " (" + key + ")" : button;

        /// <summary>"LS Up and Down", "RS Left and Right", "LS", "RS Click": stick glyphs with their keys.</summary>
        private static string StickWords(string name)
        {
            string lower = name.ToLowerInvariant().Trim();
            bool left = lower.StartsWith("ls") || lower.StartsWith("left stick") || lower.StartsWith("l stick");
            bool right = lower.StartsWith("rs") || lower.StartsWith("right stick") || lower.StartsWith("r stick");
            if (!left && !right) return null;
            string rest = lower.StartsWith("ls") || lower.StartsWith("rs") ? lower.Substring(2).Trim() : lower.Substring(lower.IndexOf("stick") + 5).Trim();
            string stickName = left ? Loc.L("left stick", "stick izquierdo") : Loc.L("right stick", "stick derecho");
            string up = left ? "W" : "T", down = left ? "S" : "G", l = left ? "A" : "F", r = left ? "D" : "H";
            if (rest.Length == 0) return Key(stickName, up + " " + l + " " + down + " " + r);
            if (rest.Contains("click") || rest.Contains("press") || rest.Contains("push") || rest == "3") return Key(Loc.L("click ", "clic ") + stickName, left ? "C" : "V");
            bool ud = rest.Contains("up") || rest.Contains("down") || rest.Contains("vertical");
            bool lr = rest.Contains("left") || rest.Contains("right") || rest.Contains("horizontal");
            var keys = new List<string>();
            var words = new List<string>();
            if (rest.Contains("up") || rest.Contains("vertical")) { keys.Add(up); words.Add(Loc.L("up", "arriba")); }
            if (rest.Contains("down") || rest.Contains("vertical")) { keys.Add(down); words.Add(Loc.L("down", "abajo")); }
            if (rest.Contains("left") || rest.Contains("horizontal")) { keys.Add(l); words.Add(Loc.C("direction", "left", "izquierda")); }
            if (rest.Contains("right") || rest.Contains("horizontal")) { keys.Add(r); words.Add(Loc.C("direction", "right", "derecha")); }
            if (!ud && !lr) return Key(stickName + " " + rest, up + " " + l + " " + down + " " + r);
            return Key(stickName + " " + string.Join(Loc.L(" and ", " y "), words), string.Join(" ", keys));
        }

        /// <summary>
        /// The button prompts visible under root, as "Accept: A (Enter). Decline: B (Escape)".
        /// The button comes from the prompt's icon sprite, or from the prompt object's name ("A Prompt").
        /// </summary>
        internal static string Describe(UnityEngine.GameObject root)
        {
            if (root == null) return "";
            var parts = new List<string>();
            var seen = new HashSet<string>();
            foreach (var p in root.GetComponentsInChildren<Il2CppSCI.Undisputed.UI.UIPrompt>(false))
            {
                try
                {
                    if (!p.isActiveAndEnabled) continue;
                    if (p.canvasGroup != null && p.canvasGroup.alpha < 0.05f) continue;
                    string label = "";
                    foreach (var t in p.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(false))
                    {
                        if (!UI.UiText.Visible(t)) continue;
                        string c = Speech.Clean(t.text);
                        if (c.Length > 0) { label = c; break; }
                    }
                    string button = PromptButton(p);
                    string entry = label.Length > 0 ? label + ": " + button : button;
                    if (seen.Add(entry)) parts.Add(entry);
                }
                catch (Exception ex) { Log.Debug("Prompt read failed: " + ex.Message); }
            }
            return string.Join(". ", parts);
        }

        private static string PromptButton(Il2CppSCI.Undisputed.UI.UIPrompt p)
        {
            string a = SpriteName(p.promptImage);
            string b = p.promptDoubleImage != null && p.promptDoubleImage.isActiveAndEnabled ? SpriteName(p.promptDoubleImage) : null;
            string first = a != null ? ButtonWords(a) : null;
            if (first == null || first == a)
            {
                // Fall back to the object's name: "A Prompt", "LS Prompt".
                string n = p.gameObject.name.Replace("Prompt", "").Trim();
                if (n.Length > 0 && n.Length <= 12) first = ButtonWords(n);
            }
            if (b != null) first = first + " + " + ButtonWords(b);
            return first ?? "";
        }

        private static string SpriteName(UnityEngine.UI.Image img)
        {
            try
            {
                if (img == null || !img.isActiveAndEnabled || img.sprite == null) return null;
                string n = img.sprite.name;
                if (LoggedSprites.Add(n)) Log.Debug("Prompt sprite: " + n);
                return n;
            }
            catch { return null; }
        }

        private static readonly HashSet<string> LoggedSprites = new HashSet<string>();
    }
}
