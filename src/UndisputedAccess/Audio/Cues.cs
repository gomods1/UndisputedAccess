using System;
using System.Collections.Generic;

namespace UndisputedAccess.Audio
{
    /// <summary>
    /// Every cue of the mod, synthesized at startup (see CUES.md). One mapping everywhere (template 14.6):
    /// pan = where (left/right of the player's boxer), pitch = height (head high, body low),
    /// repetition = closeness, timbre = category. Cues sit between 500 Hz and 2.5 kHz, short and soft,
    /// so the game's punches, footsteps and crowd stay audible.
    /// </summary>
    internal static class Cues
    {
        private static readonly Dictionary<string, float[]> Bank = new Dictionary<string, float[]>();

        internal const float HeadHz = 1500f, BodyHz = 700f;
        internal const int LocatorSteps = 17;

        /// <summary>Locator cue name for the opponent's direction: <paramref name="dot"/> is forward·toOpponent (-1 behind .. +1 in front).</summary>
        internal static string Locator(float dot)
        {
            int i = (int)Math.Round((Math.Max(-1f, Math.Min(1f, dot)) + 1f) * 0.5f * (LocatorSteps - 1));
            return "locator" + i;
        }

        internal static void Build()
        {
            foreach (bool head in new[] { true, false })
            foreach (bool power in new[] { false, true })
            {
                float f = head ? HeadHz : BodyHz;
                string t = (head ? "head" : "body") + (power ? "_power" : "");
                var wave = power ? Synth.Wave.Square : Synth.Wave.Sine;
                float amp = power ? 0.45f : 0.5f;
                // Jab / straight: short and flat.
                Bank["punch_jab_" + t] = Synth.Tone(f, f, 55, wave, 2, 25, amp);
                // Hook: comes around, falling glide.
                Bank["punch_hook_" + t] = Synth.Tone(f * 1.3f, f * 0.9f, 95, wave, 3, 35, amp);
                // Uppercut: comes up, rising glide.
                Bank["punch_uppercut_" + t] = Synth.Tone(f * 0.75f, f * 1.25f, 95, wave, 3, 35, amp);
            }
            // Distance bands: a short tick, higher when closer.
            float[] bandHz = { 2200, 1700, 1300, 1000, 800 };
            for (int i = 0; i < bandHz.Length; i++)
                Bank["band" + i] = Synth.Tone(bandHz[i], bandHz[i], 25, Synth.Wave.Triangle, 1, 15, 0.35f);
            // Ropes behind or beside you: a soft low double knock. Corner: three knocks.
            var knock = Synth.Tone(520, 420, 45, Synth.Wave.Triangle, 2, 30, 0.45f);
            Bank["rope"] = Synth.Concat(knock, Synth.Silence(40), knock);
            Bank["corner"] = Synth.Concat(knock, Synth.Silence(35), knock, Synth.Silence(35), knock);
            // Opponent reached the ropes or a corner: brighter double knock.
            var hi = Synth.Tone(950, 800, 40, Synth.Wave.Triangle, 2, 25, 0.35f);
            Bank["opp_rope"] = Synth.Concat(hi, Synth.Silence(40), hi);
            Bank["opp_corner"] = Synth.Concat(hi, Synth.Silence(35), hi, Synth.Silence(35), hi);
            // Round live and round over.
            Bank["live"] = Synth.Concat(Synth.Tone(880, 880, 60, Synth.Wave.Sine, 3, 30, 0.35f), Synth.Tone(1320, 1320, 90, Synth.Wave.Sine, 3, 50, 0.35f));
            Bank["over"] = Synth.Concat(Synth.Tone(1320, 1320, 60, Synth.Wave.Sine, 3, 30, 0.35f), Synth.Tone(880, 880, 90, Synth.Wave.Sine, 3, 50, 0.35f));
            // Stamina and health thresholds: soft falling chime.
            Bank["stamina_low"] = Synth.Tone(1100, 700, 160, Synth.Wave.Sine, 5, 90, 0.35f);
            Bank["health_low"] = Synth.Concat(Synth.Tone(600, 600, 80, Synth.Wave.Triangle, 3, 40, 0.4f), Synth.Tone(450, 450, 120, Synth.Wave.Triangle, 3, 60, 0.4f));
            // Opponent hurt (dazed) or gassed: rising two-note, a chance.
            Bank["opp_hurt"] = Synth.Concat(Synth.Tone(1000, 1000, 70, Synth.Wave.Sine, 3, 30, 0.4f), Synth.Tone(1500, 1500, 110, Synth.Wave.Sine, 3, 60, 0.4f));
            // You are hurt: a wobble.
            Bank["self_hurt"] = Synth.Tone(500, 350, 220, Synth.Wave.Triangle, 5, 100, 0.45f);
            // Knockdown: long falling sweep.
            Bank["knockdown"] = Synth.Tone(1200, 300, 400, Synth.Wave.Triangle, 5, 150, 0.45f);
            // Clinch: noise burst.
            Bank["clinch"] = Synth.Tone(0, 0, 90, Synth.Wave.Noise, 3, 50, 0.2f);
            // Opponent locator (the "geiger counter" of Mortal Kombat 1, adapted to a ring): a soft sine tick
            // repeated faster and louder the closer the opponent is, panned to their side, pitched by whether
            // they are in front of you (high) or behind you (low). Steps span dot(forward, toOpponent) -1..+1.
            for (int i = 0; i < LocatorSteps; i++)
            {
                float dot = i / (float)(LocatorSteps - 1) * 2f - 1f;
                float f = 1000f * (float)Math.Pow(2, dot * 0.8);   // 574 Hz behind, 1000 beside, 1741 in front
                Bank["locator" + i] = Synth.Tone(f, f, 30, Synth.Wave.Sine, 2, 18, 0.32f);
            }
            // Opponent's guard (MK1 "blocking" cue): two muted notes at the height they cover, a falling note when it drops.
            var gHi = Synth.Tone(HeadHz, HeadHz, 35, Synth.Wave.Triangle, 2, 20, 0.3f);
            var gLo = Synth.Tone(BodyHz, BodyHz, 35, Synth.Wave.Triangle, 2, 20, 0.3f);
            Bank["opp_guard_high"] = Synth.Concat(gHi, Synth.Silence(30), gHi);
            Bank["opp_guard_low"] = Synth.Concat(gLo, Synth.Silence(30), gLo);
            Bank["opp_guard_down"] = Synth.Tone(1100, 600, 60, Synth.Wave.Triangle, 2, 30, 0.3f);
            // The opponent slips or weaves (MK1 "ducking"): a whoosh on the side they moved to.
            Bank["opp_dodge"] = Synth.Mix(Synth.Tone(0, 0, 110, Synth.Wave.Noise, 10, 70, 0.12f), Synth.Tone(1800, 900, 110, Synth.Wave.Sine, 10, 70, 0.2f));
            // The opponent feinted: a blip too short to be a punch, on the hand's side.
            Bank["feint"] = Synth.Tone(1100, 1100, 20, Synth.Wave.Sine, 2, 10, 0.22f);
            // Your punch: landed (bright click) or stopped by their guard (dull knock).
            Bank["hit"] = Synth.Tone(2400, 2400, 18, Synth.Wave.Square, 1, 8, 0.22f);
            Bank["blocked"] = Synth.Tone(420, 380, 45, Synth.Wave.Triangle, 2, 25, 0.4f);
            // Your guard is breaking (block health low): two low harsh notes.
            var gb = Synth.Tone(500, 500, 60, Synth.Wave.Square, 3, 30, 0.35f);
            Bank["guard_broken"] = Synth.Concat(gb, Synth.Silence(40), gb);
            // The opponent's health is critical: three rising notes, go and finish.
            Bank["opp_health_low"] = Synth.Concat(Synth.Tone(900, 900, 60, Synth.Wave.Sine, 3, 25, 0.4f), Synth.Tone(1200, 1200, 60, Synth.Wave.Sine, 3, 25, 0.4f), Synth.Tone(1600, 1600, 110, Synth.Wave.Sine, 3, 60, 0.4f));
            // A punch thrown from too far to land (tutorial learning aid): dull low double blip.
            Bank["too_far"] = Synth.Concat(Synth.Tone(330, 300, 50, Synth.Wave.Triangle, 2, 25, 0.35f), Synth.Silence(30), Synth.Tone(300, 270, 60, Synth.Wave.Triangle, 2, 30, 0.35f));
            // A counter punch landed: short bright double click.
            var click = Synth.Tone(2400, 2400, 18, Synth.Wave.Square, 1, 8, 0.25f);
            Bank["counter"] = Synth.Concat(click, Synth.Silence(25), click);
            // Fouls. The opponent starts a headbutt or low blow: two square tones a little apart in pitch (a
            // beating, alarm-like sound), at head or body height, so it is never mistaken for a clean punch.
            foreach (bool head in new[] { true, false })
            {
                float f = head ? HeadHz : BodyHz;
                Bank["foul_incoming_" + (head ? "head" : "body")] = Synth.Mix(Synth.Tone(f, f, 120, Synth.Wave.Square, 3, 40, 0.3f), Synth.Tone(f * 1.06f, f * 1.06f, 120, Synth.Wave.Square, 3, 40, 0.25f));
            }
            // You threw an illegal blow: a falling two-note square buzz.
            Bank["foul_mine"] = Synth.Concat(Synth.Tone(440, 440, 60, Synth.Wave.Square, 2, 20, 0.3f), Synth.Tone(330, 330, 100, Synth.Wave.Square, 2, 50, 0.3f));
            // The foul guard held a press back: a latch click and a low soft thud.
            Bank["foul_guarded"] = Synth.Concat(Synth.Tone(1800, 1800, 12, Synth.Wave.Square, 1, 6, 0.2f), Synth.Silence(25), Synth.Tone(260, 230, 90, Synth.Wave.Triangle, 3, 50, 0.4f));
            // A referee warning: two short whistle chirps.
            var chirp = Synth.Tone(1900, 2300, 90, Synth.Wave.Sine, 5, 35, 0.3f);
            Bank["referee_warning"] = Synth.Concat(chirp, Synth.Silence(50), chirp);
            // A point deducted: three falling low notes.
            Bank["point_deducted"] = Synth.Concat(Synth.Tone(620, 620, 110, Synth.Wave.Triangle, 3, 40, 0.4f), Synth.Tone(470, 470, 110, Synth.Wave.Triangle, 3, 40, 0.4f), Synth.Tone(330, 330, 260, Synth.Wave.Triangle, 3, 140, 0.4f));
            // The clinch runs toward the referee's time limit: half, three quarters, nine tenths, each higher.
            var ct = new[] { 0f, 900f, 1300f, 1800f };
            for (int i = 1; i <= 3; i++)
            {
                var t = Synth.Tone(ct[i], ct[i], 40, Synth.Wave.Triangle, 2, 20, 0.35f);
                Bank["clinch_timer" + i] = i < 3 ? t : Synth.Concat(t, Synth.Silence(40), t, Synth.Silence(40), t);
            }
            // Mod settings menu: the edges of the list.
            Bank["menu_edge"] = Synth.Tone(300, 300, 30, Synth.Wave.Triangle, 2, 15, 0.3f);
            // Glossary preview separator.
            Bank["tick"] = Synth.Tone(2000, 2000, 15, Synth.Wave.Sine, 1, 8, 0.25f);
        }

        internal static void Play(string name, float pan = 0f, float gain = 1f)
        {
            if (!Bank.TryGetValue(name, out var s)) return;
            AudioEngine.Play(s, gain, pan);
            if (Core.Config.Debug) Core.Log.Cue($"{name} pan={pan:F2} gain={gain:F2}");
        }

        internal static IEnumerable<string> Names => Bank.Keys;
    }
}
