using System;
using System.Collections.Generic;
using UndisputedAccess.Core;
using UnityEngine.InputSystem;

namespace UndisputedAccess.Input
{
    /// <summary>
    /// Stops accidental fouls at the controller. In the default fight controls d-pad down alone is a headbutt
    /// and LB + d-pad down a low blow (LB is also the body-shot modifier, held all the time), and the keyboard's
    /// Down arrow is d-pad down: a blind player throws fouls without knowing it.
    ///
    /// While a fight is live, the filter (run inside the virtual controller's state update) takes the foul's
    /// button away from the game. Mode 1 lets a second press within <see cref="DoubleTapWindow"/> through,
    /// mode 2 always blocks. Take a knee (RB + d-pad down) is legal; once the player is at the referee's
    /// take-a-knee limit it is held back the same way (double tap), since another one costs a point.
    ///
    /// The bindings are read from the player's enabled fight action map, so other control schemes and
    /// remapped controls are guarded too; the default competitor bindings are the fallback.
    /// </summary>
    internal static class FoulGuard
    {
        internal enum Kind { None = 0, Legal = 1, Headbutt = 2, LowBlow = 3, Knee = 4 }

        private struct Combo
        {
            public Kind Kind;
            public uint Mod;     // all of these must be held (0 = none)
            public uint Button;  // the button that triggers the action
        }

        // Masks: low 16 bits are XInput buttons, then the triggers.
        private const uint LT = 1u << 16, RT = 1u << 17;
        private const float DoubleTapWindow = 0.6f;

        private static readonly List<Combo> Combos = new List<Combo>();
        private static uint _tauntOn;

        /// <summary>Set by the fight reader every frame: a fight is live and the player's fight controls are enabled.</summary>
        internal static volatile bool Armed;
        /// <summary>Set by the fight reader: the player is at the take-a-knee limit.</summary>
        internal static volatile bool KneeAtLimit;

        /// <summary>A foul press the guard held back (read and cleared on the main thread).</summary>
        internal static volatile int Blocked;

        private static Kind _prevKind, _authorised, _lastBlocked;
        private static double _lastBlockedAt = -10;
        private static uint _authorisedButton;

        private static InputActionMap _map;
        private static IntPtr _mapPtr;
        private static float _nextRefresh;

        static FoulGuard() => Defaults();

        /// <summary>Default competitor scheme: headbutt d-pad down, low blow LB + down, take a knee RB + down, taunts on d-pad left.</summary>
        private static void Defaults()
        {
            Combos.Clear();
            Combos.Add(new Combo { Kind = Kind.LowBlow, Mod = VirtualPad.LB, Button = VirtualPad.DpadDown });
            Combos.Add(new Combo { Kind = Kind.Knee, Mod = VirtualPad.RB, Button = VirtualPad.DpadDown });
            Combos.Add(new Combo { Kind = Kind.Headbutt, Mod = 0, Button = VirtualPad.DpadDown });
            _tauntOn = VirtualPad.DpadLeft;
        }

        /// <summary>A new fight: forget the previous scheme and presses.</summary>
        internal static void Reset()
        {
            Armed = false;
            _map = null;
            _mapPtr = IntPtr.Zero;
            _nextRefresh = 0;
            _prevKind = _authorised = _lastBlocked = Kind.None;
            Blocked = 0;
        }

        /// <summary>Main thread: whether the player's fight controls are enabled (the pause menu disables them), refreshing the bindings now and then.</summary>
        internal static bool FightControlsEnabled(float now)
        {
            if (now >= _nextRefresh)
            {
                _nextRefresh = now + 2f;
                try { Refresh(); } catch (Exception ex) { Log.Debug("Foul guard refresh failed: " + ex.Message); }
            }
            try { return _map != null ? _map.enabled : true; } catch { return false; }
        }

        private static void Refresh()
        {
            InputActionMap found = null;
            foreach (var asset in UnityEngine.Resources.FindObjectsOfTypeAll<InputActionAsset>())
            {
                foreach (var map in asset.actionMaps)
                    if (map.name.StartsWith("fight-") && map.enabled) { found = map; break; }
                if (found != null) break;
            }
            if (found == null) return; // keep the last map (disabled while paused)
            if (found.Pointer == _mapPtr) return;
            _map = found;
            _mapPtr = found.Pointer;
            var combos = new List<Combo>();
            uint taunt = 0;
            foreach (var action in found.actions)
            {
                string n = action.name.ToLowerInvariant();
                Kind k = n == "headbutt" ? Kind.Headbutt : n == "low-blow" ? Kind.LowBlow : n == "take-knee" ? Kind.Knee : Kind.None;
                if (n == "taunt-on") { foreach (var c in Read(action)) taunt |= c.Button | c.Mod; continue; }
                if (k == Kind.None) continue;
                foreach (var c in Read(action)) { var cc = c; cc.Kind = k; combos.Add(cc); }
            }
            if (combos.Count == 0) { Defaults(); Log.Info("Foul guard: no foul bindings in " + found.name + ", using the defaults"); return; }
            // Combinations with modifiers first: LB + down is a low blow, not a headbutt.
            combos.Sort((a, b) => (b.Mod != 0 ? 1 : 0).CompareTo(a.Mod != 0 ? 1 : 0));
            Combos.Clear();
            Combos.AddRange(combos);
            _tauntOn = taunt;
            var desc = new List<string>();
            foreach (var c in combos) desc.Add($"{c.Kind}={c.Mod:X}+{c.Button:X}");
            Log.Info($"Foul guard bindings from {found.name}: {string.Join(", ", desc)}, taunt {taunt:X}");
        }

        /// <summary>The gamepad bindings of an action as (modifiers, button) pairs; bindings on sticks are skipped.</summary>
        private static IEnumerable<Combo> Read(InputAction action)
        {
            var list = new List<Combo>();
            var bindings = action.bindings;
            Combo cur = default;
            bool inComposite = false, valid = false;
            for (int i = 0; i < bindings.Count; i++)
            {
                var b = bindings[i];
                if (b.isComposite)
                {
                    if (inComposite && valid && cur.Button != 0) list.Add(cur);
                    cur = default; inComposite = true; valid = true;
                    continue;
                }
                string path = b.effectivePath ?? b.path ?? "";
                uint m = Mask(path);
                if (b.isPartOfComposite)
                {
                    if (m == 0) { valid = false; continue; }
                    string part = (b.name ?? "").ToLowerInvariant();
                    if (part.StartsWith("modifier")) cur.Mod |= m; else cur.Button |= m;
                    continue;
                }
                if (inComposite && valid && cur.Button != 0) list.Add(cur);
                inComposite = false;
                if (m != 0) list.Add(new Combo { Button = m });
            }
            if (inComposite && valid && cur.Button != 0) list.Add(cur);
            return list;
        }

        private static uint Mask(string path)
        {
            if (!(path.StartsWith("<Gamepad>") || path.StartsWith("<XInputController>"))) return 0;
            string c = path.Substring(path.IndexOf('/') + 1);
            return c switch
            {
                "dpad/up" => VirtualPad.DpadUp,
                "dpad/down" => VirtualPad.DpadDown,
                "dpad/left" => VirtualPad.DpadLeft,
                "dpad/right" => VirtualPad.DpadRight,
                "buttonSouth" => VirtualPad.A,
                "buttonEast" => VirtualPad.B,
                "buttonWest" => VirtualPad.X,
                "buttonNorth" => VirtualPad.Y,
                "leftShoulder" => VirtualPad.LB,
                "rightShoulder" => VirtualPad.RB,
                "leftStickPress" => VirtualPad.LThumb,
                "rightStickPress" => VirtualPad.RThumb,
                "start" => VirtualPad.Start,
                "select" => VirtualPad.Back,
                "leftTrigger" => LT,
                "rightTrigger" => RT,
                _ => 0u,
            };
        }

        private static uint Held(in VirtualPad.PadState s)
        {
            uint h = s.Buttons;
            if (s.LT > 128) h |= LT;
            if (s.RT > 128) h |= RT;
            return h;
        }

        /// <summary>What the held buttons do in the fight, and the button that triggers it.</summary>
        private static Kind Classify(uint held, out uint button)
        {
            button = 0;
            foreach (var c in Combos)
            {
                if ((held & c.Button) == 0) continue;
                if (c.Mod != 0)
                {
                    if ((held & c.Mod) != c.Mod) continue;
                    button = c.Button;
                    return c.Kind;
                }
                // Taunt mode (d-pad left held) turns the d-pad into taunts.
                if (_tauntOn != 0 && (held & _tauntOn) != 0 && (c.Button & _tauntOn) == 0) { button = c.Button; return Kind.Legal; }
                button = c.Button;
                return c.Kind;
            }
            return Kind.None;
        }

        private static bool Guarded(Kind k)
        {
            if (k == Kind.Headbutt || k == Kind.LowBlow) return Config.FoulGuard != 0;
            if (k == Kind.Knee) return Config.KneeGuard && KneeAtLimit;
            return false;
        }

        /// <summary>Inside the controller update: takes a guarded foul's button away from the game.</summary>
        internal static void Filter(ref VirtualPad.PadState s)
        {
            if (!Armed) { _prevKind = Kind.None; _authorised = Kind.None; return; }
            uint held = Held(s);
            Kind k = Classify(held, out uint button);
            if (_authorised != Kind.None && (held & _authorisedButton) == 0) _authorised = Kind.None;
            Kind prev = _prevKind;
            _prevKind = k;
            if (!Guarded(k)) return;
            if (_authorised == k) return;

            if (k != prev)
            {
                double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
                // The knee is a legal move: at the limit it is only ever held back for a confirming second press.
                bool doubleTap = k == Kind.Knee || Config.FoulGuard == 1;
                // A taunt that turned into a foul because d-pad left was let go first: hold it back silently.
                bool fromTaunt = prev == Kind.Legal;
                if (doubleTap && _lastBlocked == k && now - _lastBlockedAt < DoubleTapWindow)
                {
                    _authorised = k;
                    _authorisedButton = button;
                    _lastBlocked = Kind.None;
                    return;
                }
                if (!fromTaunt)
                {
                    _lastBlocked = k;
                    _lastBlockedAt = now;
                    Blocked = (int)k;
                }
            }
            Strip(ref s, button);
        }

        private static void Strip(ref VirtualPad.PadState s, uint button)
        {
            s.Buttons &= (ushort)~(button & 0xFFFF);
            if ((button & LT) != 0) s.LT = 0;
            if ((button & RT) != 0) s.RT = 0;
        }

        /// <summary>"d-pad down", "LB + d-pad down": the buttons of a foul in the player's scheme, as words.</summary>
        internal static string Buttons(Kind k)
        {
            foreach (var c in Combos)
                if (c.Kind == k) return (c.Mod != 0 ? Words(c.Mod) + " + " : "") + Words(c.Button);
            return "";
        }

        private static string Words(uint m)
        {
            var parts = new List<string>();
            void Add(uint bit, string control) { if ((m & bit) != 0) parts.Add(Prompts.ButtonWords(control)); }
            Add(VirtualPad.DpadUp, "dpad/up"); Add(VirtualPad.DpadDown, "dpad/down"); Add(VirtualPad.DpadLeft, "dpad/left"); Add(VirtualPad.DpadRight, "dpad/right");
            Add(VirtualPad.A, "buttonSouth"); Add(VirtualPad.B, "buttonEast"); Add(VirtualPad.X, "buttonWest"); Add(VirtualPad.Y, "buttonNorth");
            Add(VirtualPad.LB, "leftShoulder"); Add(VirtualPad.RB, "rightShoulder"); Add(VirtualPad.LThumb, "leftStickPress"); Add(VirtualPad.RThumb, "rightStickPress");
            Add(VirtualPad.Start, "start"); Add(VirtualPad.Back, "select"); Add(LT, "leftTrigger"); Add(RT, "rightTrigger");
            return string.Join(" + ", parts);
        }
    }
}
