using System;
using Il2CppSCI.Undisputed.Minigames.Getup;
using UndisputedAccess.Audio;
using UndisputedAccess.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// The get-up minigame after a knockdown. On screen: two vertical bars (left and right), each with a
    /// moving target zone and an indicator the player raises by holding the left or right trigger
    /// (LT and RT; Left Shift and Space on the keyboard controller); the top bar fills while indicators overlap
    /// their zones. Audio: each marker ticks on its own, the left marker with a low tone, the right one
    /// with a high tone. The tick's stereo position is the marker's position relative to its zone:
    /// centre = on target (soft, slow), left of centre = below the zone (hold), right of centre = above
    /// (let go); the further off, the further out and the faster the ticks.
    /// Progress is spoken every quarter. The game also offers a simulated get-up (accessibility options
    /// and the "Getup (Override)" fight rule), which removes the minigame entirely.
    /// </summary>
    internal static class Getup
    {
        private static readonly float[] LeftTone = Synth.Tone(500, 500, 30, Synth.Wave.Triangle, 2, 15, 0.45f);
        private static readonly float[] RightTone = Synth.Tone(1000, 1000, 30, Synth.Wave.Triangle, 2, 15, 0.45f);
        private static readonly float[] LeftOn = Synth.Tone(500, 500, 25, Synth.Wave.Sine, 2, 12, 0.25f);
        private static readonly float[] RightOn = Synth.Tone(1000, 1000, 25, Synth.Wave.Sine, 2, 12, 0.25f);

        private static float _nextLeft, _nextRight;
        private static int _progressStep;
        private static bool _wasActive;
        private static float _nextLog;

        internal static void Update(GetupMinigame g, Il2CppSCI.Undisputed.Fight.Boxer.BoxerCore me)
        {
            bool active = g != null && g.active && g.controlling && !g.simulated && g.boxer != null && g.boxer.Pointer == me.Pointer;
            if (active && !_wasActive)
            {
                _progressStep = 0;
                _nextLeft = 0; _nextRight = Time.unscaledTime + 0.06f;
                Speech.Say(Loc.L("Get up! ", "¡Levántate! ") + Prompts.ButtonWords("LT") + Loc.L(" raises the left marker, ", " sube el marcador izquierdo y ") + Prompts.ButtonWords("RT") +
                           Loc.L(" the right one; they sink when you let go. Low click, left marker; high click, right marker. Tick in the centre: on target. Tick to the left: too low, hold. Tick to the right: too high, let go. Faster the further off.",
                                 " el derecho; bajan al soltar. Clic grave, marcador izquierdo; clic agudo, marcador derecho. Tic en el centro: en la zona. Tic a la izquierda: demasiado bajo, mantén. Tic a la derecha: demasiado alto, suelta. Más rápido cuanto más lejos."));
            }
            _wasActive = active;
            Input.VirtualPad.AnalogTriggers = active;
            if (!active) { Input.VirtualPad.BotLT = null; Input.VirtualPad.BotRT = null; }
            if (!active) return;

            var p = g.activePlayer;
            if (p == null) return;
            float now = Time.unscaledTime;
            int l = Tick(p.leftOverlap, p.leftBar, false, now, ref _nextLeft);
            int r = Tick(p.rightOverlap, p.rightBar, true, now, ref _nextRight);
            // Debug playtest: a bot that acts only on what the cues say.
            if (Config.Debug && Bot)
            {
                Input.VirtualPad.BotLT = l < 0 ? true : l > 0 ? false : Input.VirtualPad.BotLT ?? false;
                Input.VirtualPad.BotRT = r < 0 ? true : r > 0 ? false : Input.VirtualPad.BotRT ?? false;
            }
            try
            {
                float prog = p.topBar != null ? p.topBar.barVal : 0f;
                int step = (int)(Mathf.Clamp01(prog) * 4);
                if (step > _progressStep && step < 4)
                {
                    _progressStep = step;
                    Speech.Say(step * 25 + Loc.L(" percent up", " por ciento levantado"));
                }
                if (Config.Debug && now >= _nextLog)
                {
                    _nextLog = now + 0.25f;
                    var li = p.leftOverlap; var lb = p.leftBar;
                    Log.Event($"getup L off={Offset(li, lb):F2} bar={li.barPos:F3} newY={li.newY:F1} zone={lb.pointerZonePosition:F1}/{lb.pointerZoneSize:F1} ov={li.overlapping} " +
                              $"R off={Offset(p.rightOverlap, p.rightBar):F2} bar={p.rightOverlap.barPos:F3} ov={p.rightOverlap.overlapping} top={prog:F2} count={g.count:F1} pad={Input.VirtualPad.Current.LT}/{Input.VirtualPad.Current.RT}");
                }
            }
            catch (Exception ex) { Log.Debug("Getup read failed: " + ex.Message); }
        }

        /// <summary>
        /// Plays the side's tick when it is due: panned by the marker's offset from its zone (centre = on target),
        /// faster the further off. Returns -1 hold, +1 let go, 0 on target.
        /// </summary>
        private static int Tick(GetupMinigamePlayerIndicator ind, GetupPlayerSideBar bar, bool right, float now, ref float next)
        {
            if (ind == null || bar == null) return 0;
            float d = Offset(ind, bar);
            bool on = ind.overlapping;
            int where = on ? 0 : d < 0 ? -1 : 1;
            if (now < next) return where;
            // Off target: 120 ms just outside the zone, 50 ms two zone heights away. On target: a slow soft tick.
            float off = Mathf.Clamp01((Mathf.Abs(d) - 1f) / 3f);
            next = now + (on ? 0.25f : Mathf.Lerp(0.12f, 0.05f, off));
            float pan = Mathf.Clamp(d / 4f, -1f, 1f);
            string cue = "getup_" + (right ? "right" : "left") + (on ? "_on" : "");
            if (Cues.Has(cue)) Cues.Play(cue, pan, 1f);
            else AudioEngine.Play(on ? (right ? RightOn : LeftOn) : (right ? RightTone : LeftTone), 1f, pan);
            return where;
        }

        /// <summary>Debug: Control+Shift+G toggles the cue-following bot.</summary>
        internal static bool Bot;

        private static readonly Il2CppStructArray<Vector3> Corners = new Il2CppStructArray<Vector3>(4);

        /// <summary>
        /// The marker's offset from the centre of its target zone in zone half-heights, in screen space (what a
        /// sighted player sees): negative below, |d| &lt; 1 inside, positive above.
        /// </summary>
        private static float Offset(GetupMinigamePlayerIndicator ind, GetupPlayerSideBar bar)
        {
            try
            {
                var zone = bar.sideVariables != null ? bar.sideVariables.pointerZone : null;
                if (zone != null)
                {
                    zone.GetWorldCorners(Corners);
                    float lo = Mathf.Min(Corners[0].y, Corners[1].y), hi = Mathf.Max(Corners[0].y, Corners[1].y);
                    float half = Mathf.Max(0.001f, (hi - lo) * 0.5f);
                    return (ind.transform.position.y - (lo + hi) * 0.5f) / half;
                }
            }
            catch { }
            return ind.newY < bar.pointerZoneVec.y ? -4f : 4f;
        }
    }
}
