using System.Collections.Generic;
using System.Linq;
using UndisputedAccess.Core;
using UnityEngine;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// Boxer traits as the fight HUD shows them: a row of icons above each health bar
    /// (HUDAnchors/LeftSide/LeftPlayerHUD/PlayerTraits/Trait1_Passive/TraitImageFill, sprite "Passive Trait Icon - Granite Chin").
    /// Passive traits are always on. Active traits ("Active Trait Icon - Tireless - Positive" or "- Negative") fill up while
    /// they are in effect: a sighted player sees the icon light up, so the mod says when one starts ("Usyk: Tireless on").
    /// Shift+F2 lists them all.
    /// </summary>
    internal static class Traits
    {
        private sealed class Icon
        {
            public string Name;
            public bool Active, Negative;
            public float Fill;
        }

        private static readonly Dictionary<string, bool> On = new Dictionary<string, bool>();
        private static float _next;

        internal static void Reset() => On.Clear();

        private static List<Icon> Read(bool left)
        {
            var list = new List<Icon>();
            var hud = GameObject.Find("GUI/InGame - Fight Overlay/InGame - HUDPrefab/HUDCanvas/HUDAnchors/" +
                                      (left ? "LeftSide/LeftPlayerHUD/PlayerTraits" : "RightSide/RightPlayerHUD/PlayerTraits"));
            if (hud == null) return list;
            foreach (var img in hud.GetComponentsInChildren<UnityEngine.UI.Image>(false))
            {
                if (img.name != "TraitImageFill" || !img.isActiveAndEnabled || img.sprite == null) continue;
                string s = img.sprite.name ?? "";
                var ic = new Icon { Fill = img.type == UnityEngine.UI.Image.Type.Filled ? img.fillAmount : 1f };
                if (s.StartsWith("Passive Trait Icon - ")) s = s.Substring(21);
                else if (s.StartsWith("Active Trait Icon - ")) { s = s.Substring(20); ic.Active = true; }
                else continue;
                if (s.EndsWith(" - Positive")) s = s.Substring(0, s.Length - 11);
                else if (s.EndsWith(" - Negative")) { s = s.Substring(0, s.Length - 11); ic.Negative = true; }
                ic.Name = Localised(s.Replace("(Clone)", "").Trim());
                if (ic.Name.Length > 0) list.Add(ic);
            }
            return list;
        }

        private static Dictionary<string, string> _names;
        private static string _namesLang = "";
        private static float _namesBuilt = -100f;

        private static string Key(string s) => new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        /// <summary>
        /// A trait named as its icon is ("Granite Chin") in the game's language: the loaded Trait assets carry an id and a
        /// display-name key the game translates. Falls back to the icon's English name.
        /// </summary>
        internal static string Localised(string iconName)
        {
            try
            {
                string want = Key(iconName);
                // Trait assets load with the boxers: a name not found yet is looked up again after a while.
                bool stale = _names != null && !_names.ContainsKey(want) && Time.unscaledTime - _namesBuilt > 10f;
                if (_names == null || _namesLang != Loc.Lang || stale)
                {
                    _namesBuilt = Time.unscaledTime;
                    _names = new Dictionary<string, string>();
                    _namesLang = Loc.Lang;
                    var lm = Il2CppSCI.Undisputed.Localisation.LocalisationManager.instance;
                    foreach (var tr in Resources.FindObjectsOfTypeAll<Il2CppSCI.Undisputed.Trait>())
                    {
                        string key = tr.displayName, text = key;
                        // The loaded string table (GetTranslation's optional tuple array cannot be marshalled).
                        var table = lm != null ? lm.currentLocale : null;
                        if (table != null && !string.IsNullOrEmpty(key) && table.ContainsKey(key)) text = table[key];
                        if (string.IsNullOrEmpty(text) || text == key) continue;
                        text = Speech.Clean(text);
                        foreach (var k in new[] { Key(tr.traitID), Key(tr.name), Key(key) })
                            if (k.Length > 0 && !_names.ContainsKey(k)) _names[k] = text;
                        if (Config.Debug) Log.Debug($"Trait '{tr.name}' id={tr.traitID} key={key} -> {text}");
                    }
                }
                if (_names.TryGetValue(want, out var n)) return n;
                foreach (var kv in _names) if (kv.Key.EndsWith(want) || want.EndsWith(kv.Key)) return kv.Value;
            }
            catch (System.Exception ex) { Log.Debug("Trait name lookup failed: " + ex.Message); }
            return iconName;
        }

        /// <summary>A few times a second in a fight: an active trait that lights up is announced.</summary>
        internal static void Update(bool playerIsLeft, string playerName, string opponentName)
        {
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + 0.3f;
            foreach (bool left in new[] { true, false })
            {
                bool mine = left == playerIsLeft;
                foreach (var ic in Read(left).Where(i => i.Active))
                {
                    string key = (left ? "L" : "R") + ic.Name + ic.Negative;
                    bool on = ic.Fill > 0.05f;
                    On.TryGetValue(key, out bool was);
                    On[key] = on;
                    if (on == was) continue;
                    string who = mine ? Loc.L("You", "Tú") : opponentName;
                    string line = on
                        ? who + ": " + ic.Name + (ic.Negative ? Loc.L(" (negative) on", " (negativo) activo") : Loc.L(" on", " activo"))
                        : who + ": " + ic.Name + Loc.L(" off", " terminado");
                    Buffers.FightLog.Add(line);
                    Log.Event("Trait " + line);
                    if (on) Speech.Fight(line, "trait" + key, 2, 3f);
                }
            }
        }

        private static string Side(List<Icon> icons)
        {
            if (icons.Count == 0) return Loc.L("none shown", "ninguno visible");
            return string.Join(", ", icons.Select(i =>
                i.Active ? i.Name + (i.Negative ? Loc.L(" negative", " negativo") : "") + (i.Fill > 0.05f ? Loc.L(" on ", " activo ") + Mathf.RoundToInt(i.Fill * 100) + "%" : Loc.L(" off", " inactivo"))
                         : i.Name));
        }

        /// <summary>Shift+F2: both boxers' traits, active ones with their state.</summary>
        internal static string Text(bool playerIsLeft, string opponentName)
        {
            return Loc.L("Your traits: ", "Tus rasgos: ") + Side(Read(playerIsLeft)) + ". " +
                   opponentName + ": " + Side(Read(!playerIsLeft)) + ".";
        }
    }
}
