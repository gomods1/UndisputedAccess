using System.Collections.Generic;
using System.Text;
using UndisputedAccess.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// F9: the game's own fight controls, read from its Input System action maps (so remapped controls
    /// are read as they are), each gamepad binding given with the keyboard key of the virtual controller.
    /// The full list goes to the Screen review buffer.
    /// </summary>
    internal static class Controls
    {
        internal static void Speak()
        {
            var lines = Collect();
            if (lines.Count == 0) { Speech.Say(Loc.L("No control list found", "No se encontró la lista de controles")); return; }
            Buffers.Screen.Set(lines);
            Buffers.Select(Buffers.Screen);
            Speech.Say(Loc.L("Controls, ", "Controles, ") + lines.Count + Loc.L(" lines in the review buffer. ", " líneas en el búfer de revisión. ") + lines[0]);
        }

        internal static List<string> Collect()
        {
            var lines = new List<string>();
            var seen = new HashSet<string>();
            foreach (var asset in Resources.FindObjectsOfTypeAll<InputActionAsset>())
            {
                foreach (var map in asset.actionMaps)
                {
                    string mapName = map.name;
                    // Six fight control schemes exist; only the one the game enabled is the player's.
                    if (mapName.StartsWith("fight-") && !map.enabled) continue;
                    string lower = mapName.ToLowerInvariant();
                    if (!(lower.StartsWith("fight") || lower.StartsWith("get-up") || lower == "pause" || lower == "timeline" || lower == "replay"))
                        continue;
                    foreach (var action in map.actions)
                    {
                        string an = action.name.ToLowerInvariant();
                        // Developer toggles and debug actions are not player controls.
                        if (an.Contains("toggle") || an.Contains("debug") || an.Contains("force-cut") || an.EndsWith("-stick")) continue;
                        string binding = Describe(action);
                        if (binding.Length == 0) continue;
                        string line = Pretty(action.name) + ": " + binding;
                        if (seen.Add(mapName + line)) lines.Add(mapName + ", " + line);
                    }
                }
            }
            return lines;
        }

        private static string Describe(InputAction action)
        {
            var parts = new List<string>();
            var sb = new StringBuilder();
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                var b = bindings[i];
                string path = b.effectivePath ?? b.path ?? "";
                if (b.isComposite)
                {
                    if (sb.Length > 0) { parts.Add(sb.ToString()); sb.Clear(); }
                    continue;
                }
                if (!path.StartsWith("<Gamepad>") && !path.StartsWith("<XInputController>")) continue;
                string control = path.Substring(path.IndexOf('/') + 1);
                string words = Prompts.ButtonWords(control);
                if (b.isPartOfComposite)
                {
                    if (sb.Length > 0) sb.Append(" + ");
                    sb.Append(words);
                }
                else parts.Add(words);
            }
            if (sb.Length > 0) parts.Add(sb.ToString());
            return string.Join(Loc.L(" or ", " o "), parts);
        }

        private static string Pretty(string n)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(n[i - 1])) sb.Append(' ');
                sb.Append(c == '_' || c == '-' ? ' ' : c);
            }
            return sb.ToString();
        }
    }
}
