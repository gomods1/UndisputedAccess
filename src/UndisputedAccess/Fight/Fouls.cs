using System;
using System.Collections.Generic;
using Il2CppSCI.Undisputed;
using Il2CppSCI.Undisputed.Fight;
using Il2CppSCI.Undisputed.Fight.Boxer;
using UndisputedAccess.Audio;
using UndisputedAccess.Core;
using UndisputedAccess.Input;
using UnityEngine;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// Fouls and the referee, as a sighted player follows them from the referee's gestures, the stoppage
    /// and the scorecard. The game's referee keeps one PenaltyTracker per boxer (FightManager.penaltyManager):
    /// warnings and point deductions for illegal blows (headbutt, low blow), for clinching too much, and
    /// for taking a knee too often, plus the fouls it failed to see. Those counters are polled; every change
    /// is a cue and a sentence. Also: the clinch time limit as rising ticks, the take-a-knee limit for the
    /// foul guard, and the speech for presses the foul guard held back.
    /// </summary>
    internal static class Fouls
    {
        private struct Counts
        {
            public int BlowWarn, BlowPen, BlowMissed, ClinchWarn, ClinchPen, ClinchMissed, KneePen, Clinches;
        }

        private static FightManager _fm;
        private static BoxerCore _me, _opp;
        private static string _oppName = "";
        private static Counts _mine, _theirs;
        private static bool _haveCounts;
        private static float _nextPoll, _nextKnee;
        private static int _clinchStep;
        private static bool _clinchSpoken;
        private static float _clinchLog;

        internal static void Reset(FightManager fm, BoxerCore me, BoxerCore opp, string oppName)
        {
            _fm = fm; _me = me; _opp = opp; _oppName = oppName;
            _haveCounts = false;
            _clinchStep = 0;
            _clinchSpoken = false;
            FoulGuard.Reset();
            FoulGuard.KneeAtLimit = false;
            if (fm == null) return;
            try
            {
                var pm = fm.penaltyManager;
                var rs = fm.fightRules?.RuleSet;
                Log.Info($"Referee rules: max warnings {pm?.maxWarnings}, max penalties {pm?.maxPenalties}, warning chance {pm?.warningPercentage:F2}, " +
                         $"foul punishments {rs?.foulPunishments}, rule set max penalties {rs?.maxPenalties}");
            }
            catch (Exception ex) { Log.Debug("Referee rules read failed: " + ex.Message); }
        }

        internal static void Gone()
        {
            _fm = null; _me = null; _opp = null;
            FoulGuard.Armed = false;
            FoulGuard.KneeAtLimit = false;
        }

        private static PenaltyTracker Tracker(BoxerCore b)
        {
            try
            {
                var pm = _fm?.penaltyManager;
                if (pm == null || b == null) return null;
                return b.boxerID == BoxerID.BoxerOne ? pm.BoxerOnePenaltyTracker : pm.BoxerTwoPenaltyTracker;
            }
            catch { return null; }
        }

        private static bool Read(BoxerCore b, out Counts c)
        {
            c = default;
            var t = Tracker(b);
            if (t == null) return false;
            try
            {
                c.BlowWarn = t.illegalBlowWarnings;
                c.BlowPen = t.illegalShotPenalties;
                c.BlowMissed = t.failedIllegalBlowWarnings;
                c.ClinchWarn = t.clinchWarnings;
                c.ClinchPen = t.clinchPenalties;
                c.ClinchMissed = t.failedClinchWarnings;
                c.KneePen = t.takeAKneePenalties;
                c.Clinches = t.clinchCount;
                return true;
            }
            catch { return false; }
        }

        internal static int MaxPenalties()
        {
            try { return _fm.penaltyManager.maxPenalties; } catch { return 0; }
        }

        internal static int MaxWarnings()
        {
            try { return _fm.penaltyManager.maxWarnings; } catch { return 0; }
        }

        /// <summary>Main thread, every frame of a fight (any state: deductions happen outside the fight loop).</summary>
        internal static void Update(float now, bool live, bool clinch, bool online)
        {
            // The foul guard works in live fights while the player's fight controls are enabled (not paused).
            bool controls = FoulGuard.FightControlsEnabled(now);
            bool getup = VirtualPad.AnalogTriggers;
            FoulGuard.Armed = live && !online && controls && !getup && Time.timeScale > 0.01f;
            Guarded();
            if (_fm == null || online) return;

            if (now >= _nextKnee)
            {
                _nextKnee = now + 0.25f;
                try { FoulGuard.KneeAtLimit = _me != null && _fm.penaltyManager != null && _fm.penaltyManager.AtKneeCountLimit(_me.boxerID); }
                catch { FoulGuard.KneeAtLimit = false; }
            }

            if (now >= _nextPoll)
            {
                _nextPoll = now + 0.1f;
                Poll();
            }
            ClinchTimer(now, live && clinch);
        }

        /// <summary>The foul guard held a press back: say why and how to throw it anyway.</summary>
        private static void Guarded()
        {
            int k = FoulGuard.Blocked;
            if (k == 0) return;
            FoulGuard.Blocked = 0;
            var kind = (FoulGuard.Kind)k;
            Cues.Play("foul_guarded", 0f, 0.8f);
            string what = kind == FoulGuard.Kind.Headbutt ? Loc.L("Headbutt", "Cabezazo")
                        : kind == FoulGuard.Kind.LowBlow ? Loc.L("Low blow", "Golpe bajo")
                        : Loc.L("Take a knee", "Rodilla en la lona");
            string line;
            if (kind == FoulGuard.Kind.Knee)
                line = what + Loc.L(" held back: you are at the take-a-knee limit and another one can cost a point. Press again quickly to take it.",
                                    " retenida: estás en el límite de rodillas y otra puede costar un punto. Pulsa otra vez rápido para hacerlo.");
            else if (Config.FoulGuard == 1)
                line = what + Loc.L(" held back, it is a foul. Press again quickly to throw it.", " retenido, es una falta. Pulsa otra vez rápido para lanzarlo.");
            else
                line = what + Loc.L(" blocked by the foul guard.", " bloqueado por la protección contra faltas.");
            Log.Event("Foul guard: " + kind);
            // Always spoken: the player pressed something and nothing happened.
            Speech.Fight(line, "foulguard", 1, 3f, true);
        }

        private static void Poll()
        {
            if (!Read(_me, out var m) || !Read(_opp, out var o)) return;
            if (!_haveCounts)
            {
                _mine = m; _theirs = o; _haveCounts = true;
                return;
            }
            Compare(true, _mine, m);
            Compare(false, _theirs, o);
            _mine = m; _theirs = o;
        }

        private static void Compare(bool me, Counts a, Counts b)
        {
            int maxPen = MaxPenalties();
            int totalPen = b.BlowPen + b.ClinchPen + b.KneePen;
            int maxWarn = MaxWarnings();

            if (b.BlowPen > a.BlowPen) Deduction(me, Loc.L("illegal blows", "golpes ilegales"), totalPen, maxPen);
            else if (b.BlowWarn > a.BlowWarn) Warning(me, Loc.L("illegal blows", "golpes ilegales"), b.BlowWarn, maxWarn);
            if (b.ClinchPen > a.ClinchPen) Deduction(me, Loc.L("holding", "agarrar"), totalPen, maxPen);
            else if (b.ClinchWarn > a.ClinchWarn) Warning(me, Loc.L("holding", "agarrar"), b.ClinchWarn, maxWarn);
            if (b.KneePen > a.KneePen) Deduction(me, Loc.L("taking a knee too often", "hincar la rodilla demasiado"), totalPen, maxPen);

            if (b.BlowMissed > a.BlowMissed || b.ClinchMissed > a.ClinchMissed)
            {
                Log.Event($"Referee missed a foul by {(me ? "player" : "opponent")}");
                string line = me ? Loc.L("The referee did not see your foul. Next time it is more likely.", "El árbitro no vio tu falta. La próxima es más probable que la vea.")
                                 : Loc.L("The referee missed a foul by ", "El árbitro no vio una falta de ") + _oppName;
                Buffers.FightLog.Add(line);
                if (Config.FoulSpeech) Speech.Fight(line, me ? "foul" : "oppfoul", 2, 3f);
            }

            if (me && b.Clinches != a.Clinches)
            {
                int per = 0;
                try { per = Tracker(_me).clinchesForWarning; } catch { }
                Log.Event($"Clinch count {b.Clinches}, warning at {per}");
                if (per > 0 && b.Clinches > 0 && b.Clinches >= per - 1 && Config.FoulSpeech)
                    Speech.Fight(Loc.L("Clinches: ", "Clinches: ") + b.Clinches + Loc.L(". The referee warns at ", ". El árbitro avisa a los ") + per, "clinchcount", 2, 3f);
            }
        }

        private static void Warning(bool me, string reason, int count, int max)
        {
            if (Config.FoulCues) Cues.Play("referee_warning", 0f, 0.9f);
            string line = (me ? Loc.L("Referee warns you for ", "El árbitro te avisa por ") : Loc.L("Referee warns ", "El árbitro avisa a ") + _oppName + Loc.L(" for ", " por ")) + reason +
                          ". " + Loc.L("Warning ", "Aviso ") + count + (max > 0 ? Loc.L(" of ", " de ") + max : "") + ".";
            Log.Event(line);
            Buffers.FightLog.Add(line);
            if (Config.FoulSpeech) Speech.Fight(line, me ? "foul" : "oppfoul", 1, 5f, true);
        }

        private static void Deduction(bool me, string reason, int total, int max)
        {
            if (Config.FoulCues) Cues.Play("point_deducted", 0f, 1f);
            string line = (me ? Loc.L("Point deducted from you for ", "Te quitan un punto por ") : Loc.L("Point deducted from ", "Le quitan un punto a ") + _oppName + Loc.L(" for ", " por ")) + reason + ". ";
            if (max > 0)
            {
                line += Loc.L("Deductions: ", "Puntos quitados: ") + total + Loc.L(" of ", " de ") + max + ".";
                if (total == max - 1)
                    line += " " + (me ? Loc.L("One more and you are disqualified.", "Una más y te descalifican.")
                                      : Loc.L("One more and they are disqualified.", "Una más y lo descalifican."));
            }
            Log.Event(line);
            Buffers.FightLog.Add(line);
            if (Config.FoulSpeech) Speech.Fight(line, me ? "foul" : "oppfoul", 1, 8f, true);
        }

        /// <summary>
        /// While the player is in a clinch: ticks at half, three quarters and nine tenths of the referee's
        /// clinch time (PenaltyTracker.clinchTimer against clinchWarnTime), each one higher, and one sentence.
        /// </summary>
        private static void ClinchTimer(float now, bool inClinch)
        {
            if (!inClinch) { _clinchStep = 0; _clinchSpoken = false; return; }
            var t = Tracker(_me);
            if (t == null) return;
            float timer, limit;
            try { timer = t.clinchTimer; limit = t.clinchWarnTime; } catch { return; }
            if (Config.Debug && now >= _clinchLog) { _clinchLog = now + 0.5f; Log.Event($"Clinch timer {timer:F2} of {limit:F2}"); }
            if (limit <= 0) return;
            float frac = timer / limit;
            int step = frac >= 0.9f ? 3 : frac >= 0.75f ? 2 : frac >= 0.5f ? 1 : 0;
            if (step > _clinchStep)
            {
                if (Config.ClinchTimer) Cues.Play("clinch_timer" + step, 0f, 0.8f);
                if (step >= 2 && !_clinchSpoken && Config.ClinchTimer)
                {
                    _clinchSpoken = true;
                    Speech.Fight(Loc.L("Break the clinch", "Suelta el clinch"), "clinchtimer", 2, 1.5f, true);
                }
            }
            _clinchStep = step;
        }

        /// <summary>The player threw an illegal blow (the foul guard let it through, or it is off).</summary>
        internal static void OwnIllegal(Punch p)
        {
            if (Config.FoulCues) Cues.Play("foul_mine", 0f, 0.9f);
            string line = Loc.L("You threw ", "Lanzaste ") + IllegalName(p);
            Buffers.FightLog.Add(line);
            if (Config.FoulSpeech) Speech.Fight(line, "foul", 2, 1.5f);
        }

        /// <summary>The opponent started an illegal blow: its own cue, panned, at the target's height.</summary>
        internal static void IncomingIllegal(Punch p, float pan)
        {
            if (!Config.FoulCues) { Cues.Play(p.target == Punch.Target.Body ? "punch_jab_body" : "punch_jab_head", pan, 0.8f); return; }
            Cues.Play(p.target == Punch.Target.Body ? "foul_incoming_body" : "foul_incoming_head", pan, 0.9f);
        }

        /// <summary>An illegal blow landed on the player.</summary>
        internal static void IllegalLandedOnMe(Punch p)
        {
            string line = IllegalName(p) + Loc.L(" from ", " de ") + _oppName;
            if (Config.FoulSpeech) Speech.Fight(line, "oppfoul", 2, 2f);
        }

        /// <summary>Headbutts go to the head, low blows to the body.</summary>
        internal static string IllegalName(Punch p)
        {
            try
            {
                if (p.target == Punch.Target.Head) return Loc.L("a headbutt", "un cabezazo");
                if (p.target == Punch.Target.Body) return Loc.L("a low blow", "un golpe bajo");
            }
            catch { }
            return Loc.L("an illegal blow", "un golpe ilegal");
        }

        /// <summary>"Fouls: you 1 warning; Ali 1 deduction." Empty when nobody has fouled.</summary>
        internal static string Text(bool always = false)
        {
            if (_fm == null) return "";
            if (!Read(_me, out var m) || !Read(_opp, out var o)) return "";
            string mine = Describe(m), theirs = Describe(o);
            int max = MaxPenalties();
            if (mine.Length == 0 && theirs.Length == 0)
                return always ? Loc.L("No fouls called.", "Ninguna falta señalada.") + (max > 0 ? " " + Loc.L("Disqualification after ", "Descalificación tras ") + max + Loc.L(" deductions.", " puntos quitados.") : "") : "";
            string s = Loc.L("Fouls: ", "Faltas: ") + Loc.L("you ", "tú ") + (mine.Length > 0 ? mine : Loc.L("none", "ninguna")) +
                       "; " + _oppName + " " + (theirs.Length > 0 ? theirs : Loc.L("none", "ninguna")) + ".";
            if (max > 0) s += " " + Loc.L("Disqualification after ", "Descalificación tras ") + max + Loc.L(" deductions.", " puntos quitados.");
            return s;
        }

        private static string Describe(Counts c)
        {
            var parts = new List<string>();
            int warn = c.BlowWarn + c.ClinchWarn, pen = c.BlowPen + c.ClinchPen + c.KneePen;
            if (warn > 0) parts.Add(warn + (warn == 1 ? Loc.L(" warning", " aviso") : Loc.L(" warnings", " avisos")));
            if (pen > 0) parts.Add(pen + (pen == 1 ? Loc.L(" deduction", " punto quitado") : Loc.L(" deductions", " puntos quitados")));
            return string.Join(", ", parts);
        }
    }
}
