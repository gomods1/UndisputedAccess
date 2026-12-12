using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Il2CppSCI.Undisputed;
using Il2CppSCI.Undisputed.Fight;
using Il2CppSCI.Undisputed.Fight.Boxer;
using UndisputedAccess.Audio;
using UndisputedAccess.Core;
using UnityEngine;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// The fight: reads FightManager and both BoxerCores once per frame (the game's own objects, not the
    /// HUD), derives events by comparing with the previous frame, plays cues and speaks between exchanges.
    /// Player = the boxer not controlled by the AI (red when both are human or both AI).
    /// Inert in online game modes.
    /// </summary>
    internal static class FightReader
    {
        private static FightManager _fm;
        private static float _nextFind;
        private static BoxerCore _me, _opp;
        private static bool _online;

        // Previous-frame values.
        private static FightState _state = FightState.None;
        private static int _round = -1;
        private static int _lastTimeAnnounced = -1;
        private static int _band = -1;
        private static int _myRope, _oppRope; // 0 none, 1 rope, 2 corner
        private static ushort _oppPunchId, _myPunchId;
        private static bool _meDown, _oppDown, _meDazed, _oppDazed, _meGassed, _oppGassed, _clinch;
        private static int _myStaminaStep = 4, _myHealthStep = 4, _oppHealthStep = 4;
        private static float _nextLocator;
        private static int _oppGuard, _oppGuardSeen; // 0 open, 1 high, 2 low
        private static float _oppGuardSince;
        private static bool _guardArmed = true, _oppHealthArmed = true;
        private static float _guardWarnAt, _oppHealthWarnAt;
        private static int _myLanded, _myThrown, _oppLanded, _oppThrown;

        // Ring model from the corner positions.
        private static Vector3 _center, _axisA, _axisB;
        private static float _half;
        private static bool _ringKnown;

        private static StreamWriter _frameLog;
        private static float _nextFrameLog;

        /// <summary>The tutorial has no FightManager: its controller supplies the boxers and the get-up minigame.</summary>
        private static Il2CppSCI.Undisputed.Tutorial.TutorialController _tut;

        internal static bool PlayerSouthpaw { get { try { return _me != null && _me.isSouthpaw; } catch { return false; } } }

        internal static bool InFight => (_fm != null && MenuReaderAlive(_fm)) || (_tut != null && MenuReaderAlive(_tut) && _me != null);
        /// <summary>The player is the red corner, drawn on the left of the HUD.</summary>
        internal static bool PlayerIsLeft => _me == null || _me.boxerID == BoxerID.BoxerOne;

        internal static bool Live => InFight && !_online && _state == FightState.FightLoop;

        private static bool MenuReaderAlive(UnityEngine.Object o) => UI.MenuReader.Alive(o);

        internal static void Init()
        {
            Cues.Build();
            AudioEngine.Start();
        }

        internal static void Update()
        {
            float now = Time.unscaledTime;
            bool fmOk = _fm != null && MenuReaderAlive(_fm), tutOk = _tut != null && MenuReaderAlive(_tut);
            if (!fmOk && !tutOk)
            {
                if (_fm != null || _tut != null || _me != null) OnFightGone();
                if (now < _nextFind) return;
                _nextFind = now + 1f;
                _fm = FindManager();
                if (_fm == null) _tut = FindTutorial();
                if (_fm == null && _tut == null) return;
            }
            try
            {
                if (_me == null || !MenuReaderAlive(_me))
                {
                    if (!PickBoxers())
                    {
                        if (now > _nextPickLog)
                        {
                            _nextPickLog = now + 10f;
                            var r = _tut?.references;
                            Log.Debug($"Boxers not ready: fm={(_fm != null)} tut={(_tut != null)} refs={(r != null)} player={(r?.playerBoxer != null)} ai={(r?.aiBoxer != null)}");
                        }
                        return;
                    }
                    OnFightFound();
                }
                Tick(now);
            }
            catch (Exception ex)
            {
                Log.Debug("Fight tick failed: " + ex.Message);
            }
        }

        /// <summary>The live fight manager: active, or (tutorial) any loaded one whose boxers are set.</summary>
        private static FightManager FindManager()
        {
            try
            {
                var fm = UnityEngine.Object.FindObjectOfType<FightManager>();
                // The tutorial scene has a FightManager whose boxers are never set: skip it.
                if (fm != null && fm.boxerOne != null && fm.boxerTwo != null) return fm;
                var all = Resources.FindObjectsOfTypeAll<FightManager>();
                if (Time.unscaledTime > _nextFindLog)
                {
                    _nextFindLog = Time.unscaledTime + 15f;
                    foreach (var m in all)
                        Log.Debug($"FightManager candidate '{m.name}' scene={m.gameObject.scene.name} loaded={m.gameObject.scene.isLoaded} active={m.gameObject.activeInHierarchy} b1={(m.boxerOne != null)} b2={(m.boxerTwo != null)}");
                    if (all.Length == 0) Log.Debug("No FightManager objects at all");
                }
                foreach (var m in all)
                {
                    if (m == null || !m.gameObject.scene.IsValid() || !m.gameObject.scene.isLoaded) continue;
                    if (m.boxerOne != null && m.boxerTwo != null) return m;
                }
            }
            catch (Exception ex) { Log.Debug("FightManager search failed: " + ex.Message); }
            return null;
        }

        private static float _nextFindLog, _nextPickLog, _nextTutLog;

        private static Il2CppSCI.Undisputed.Tutorial.TutorialController FindTutorial()
        {
            try
            {
                var t = UnityEngine.Object.FindObjectOfType<Il2CppSCI.Undisputed.Tutorial.TutorialController>();
                if (t == null) return null;
                var r = t.references;
                if (r != null && r.playerBoxer != null && r.aiBoxer != null) return t;
                if (Time.unscaledTime > _nextFindLog) { _nextFindLog = Time.unscaledTime + 15f; Log.Debug($"Tutorial references: {(r != null)} player={(r?.playerBoxer != null)} ai={(r?.aiBoxer != null)}"); }
            }
            catch { }
            return null;
        }

        private static bool PickBoxers()
        {
            if (_fm == null)
            {
                _me = _tut.references.playerBoxer;
                _opp = _tut.references.aiBoxer;
                return _me != null && _opp != null;
            }
            var b1 = _fm.boxerOne;
            var b2 = _fm.boxerTwo;
            if (b1 == null || b2 == null) return false;
            bool ai1 = b1.isAI, ai2 = b2.isAI;
            if (!ai1 || ai2) { _me = b1; _opp = b2; }
            else { _me = b2; _opp = b1; }
            return true;
        }

        private static void OnFightFound()
        {
            try
            {
                var mode = _fm == null ? "Tutorial" : _fm.fightRules != null ? _fm.fightRules.GameMode.ToString() : "None";
                _online = mode.StartsWith("Online");
                Log.Info($"Fight found: mode {mode}, me {Name(_me)} ({_me.boxerID}, AI {_me.isAI}), opponent {Name(_opp)} ({_opp.boxerID}, AI {_opp.isAI})");
                if (_online) { Log.Info("Online fight: the mod stays silent in the fight."); return; }
            }
            catch (Exception ex) { Log.Debug("Fight mode read failed: " + ex.Message); }
            _state = FightState.None;
            _round = -1;
            _band = -1;
            _oppGuard = _oppGuardSeen = 0;
            _guardArmed = _oppHealthArmed = true;
            _myRope = _oppRope = 0;
            _myStaminaStep = _myHealthStep = _oppHealthStep = 4;
            _myLanded = _myThrown = _oppLanded = _oppThrown = 0;
            BuildRing();
            ResetThresholds();
            _summarisedRound = -99;
            try
            {
                var red = _me.boxerID == BoxerID.BoxerOne ? _me : _opp;
                var blue = red == _me ? _opp : _me;
                RedName = Surname(red); BlueName = Surname(blue);
            }
            catch { }
            MeFemale = ReadFemale(_me);
            OppFemale = ReadFemale(_opp);
            Commentator.Reset(_me, _opp, _tut == null && !_online, Surname(_me), Surname(_opp));
            HitCues.Reset(_me, _opp);
            Subscribe();
            Fouls.Reset(_fm, _me, _opp, Name(_opp));
            Buffers.FightLog.Clear();
            CutsAnnounced.Clear();
            Traits.Reset();
            if (Config.Debug)
            {
                try
                {
                    _frameLog = new StreamWriter(Path.Combine(Log.Dir, "frames.csv"), false) { AutoFlush = true };
                    _frameLog.WriteLine("t,state,round,rt,rti,mx,mz,ox,oz,dist,range,mhp,msta,mblk,ohp,osta,oblk,mstate,ostate,mrope,orope");
                }
                catch { _frameLog = null; }
            }
        }

        private static void OnFightGone()
        {
            _fm = null; _tut = null; _me = null; _opp = null;
            Fouls.Gone();
            Input.VirtualPad.RelativeMove = false;
            Input.VirtualPad.AnalogTriggers = false;
            _state = FightState.None;
            Commentator.Gone();
            _frameLog?.Dispose();
            _frameLog = null;
            UI.MenuReader.Quiet = false;
        }

        internal static bool RingKnown => _ringKnown;

        /// <summary>Each boxer's sex from the game's boxer profile (FightRules.boxerOne/TwoInformation.boxer), for pronouns and agreement.</summary>
        internal static bool MeFemale, OppFemale;

        private static bool ReadFemale(BoxerCore b)
        {
            try
            {
                var rules = _fm?.fightRules;
                if (rules == null) return false;
                var info = b.boxerID == BoxerID.BoxerOne ? rules.boxerOneInformation : rules.boxerTwoInformation;
                var bx = info?.boxer;
                string sex = bx?.sex ?? "";
                string wc = bx != null ? bx.weightclass.ToString() : "";
                bool female = sex.StartsWith("F", StringComparison.OrdinalIgnoreCase) || sex.StartsWith("W", StringComparison.OrdinalIgnoreCase) || wc.StartsWith("Female");
                Log.Info($"Boxer {Name(b)}: sex '{sex}', weight class {wc} -> {(female ? "female" : "male")}");
                return female;
            }
            catch (Exception ex) { Log.Debug("Boxer sex read failed: " + ex.Message); return false; }
        }
        internal static int RopeStateAt(Vector3 p, int previous) => RopeState(p, previous);
        /// <summary>Within a metre and a half of the centre of the ring.</summary>
        internal static bool NearCentre(Vector3 p) => _ringKnown && (Flat(p) - _center).magnitude < 1.5f;
        internal static int MyLandedThisRound => _myLanded;
        internal static int OppLandedThisRound => _oppLanded;

        private static string Surname(BoxerCore b)
        {
            string n = Name(b);
            int sp = n.LastIndexOf(' ');
            return sp > 0 ? n.Substring(sp + 1) : n;
        }

        internal static string Name(BoxerCore b)
        {
            try
            {
                string n = b.boxerValues?.fullNameUnescaped;
                if (!string.IsNullOrEmpty(n)) return n;
            }
            catch { }
            return b != null && b.boxerID == BoxerID.BoxerOne ? Loc.L("Red", "Rojo") : Loc.L("Blue", "Azul");
        }

        // ---------------------------------------------------------------- per frame

        private static void Tick(float now)
        {
            if (_online) { Fouls.Update(now, false, false, true); return; }
            FightState state = _fm != null ? _fm.currentFightState
                : (_me.knockedDown || _opp.knockedDown ? FightState.KnockedDown : FightState.FightLoop);
            if (state != _state) OnStateChanged(_state, state);
            _state = state;

            int round = _fm != null ? _fm.roundNumber : 0;
            if (round != _round) { _round = round; _lastTimeAnnounced = -1; }
            // The game increments its round counter a moment after the bell: announce from the HUD's own
            // round text shortly after the round goes live.
            if (_announceRound && state == FightState.FightLoop && now >= _announceRoundAt)
            {
                _announceRound = false;
                Speech.Fight(RoundText() + ". " + Loc.L("Fight!", "¡A pelear!"), "state", 1, 4f, true);
            }

            Vector3 mp = _me.GetPosition(), op = _opp.GetPosition();
            float dist = Flat(op - mp).magnitude;

            Getup.Update(_fm != null ? _fm.GetupMinigame : _tut.getupMinigame, _me);
            if (_tut != null && now > _nextTutLog)
            {
                _nextTutLog = now + 2f;
                // The tutorial reads the player's boxer from a controller slot that may hold no gamepad (or an
                // idle, hidden one): give empty slots the keyboard controller.
                try
                {
                    if (Input.VirtualPad.Ready && Config.PadEnabled)
                    {
                        var pad = Input.VirtualPad.Device.TryCast<UnityEngine.InputSystem.Gamepad>();
                        foreach (var vc in UnityEngine.Object.FindObjectsOfType<Il2CppSCI.Core.Input.VirtualController>())
                            if (pad != null && (vc.gamepad == null || !vc.gamepad.enabled))
                            {
                                vc.gamepad = pad;
                                Log.Info("Tutorial: controller slot '" + vc.name + "' given the keyboard controller");
                            }
                    }
                }
                catch (Exception ex) { Log.Debug("slot fix: " + ex.Message); }
                if (!Config.Debug) goto skipLog;
                try
                {
                    var tim = _me.tutorialInputManager;
                    Log.Debug($"Tutorial input: stage={(tim != null ? tim.currentStageState.ToString() : "-")} controlled={_me.isControlled} canPunch={_me.canPunch} state={_me.boxerState} pad={Input.VirtualPad.Current.Buttons:X}");
                }
                catch (Exception ex) { Log.Debug("tut log: " + ex.Message); }
            skipLog:;
            }

            bool live = state == FightState.FightLoop;
            UpdateMoveBasis(live, mp, op);
            // The tutorial is "live" while its coach talks through dialogue boxes: those must still be read.
            UI.MenuReader.Quiet = live && _tut == null;
            Fouls.Update(now, live, _clinch, false);

            if (live)
            {
                HitCues.Tick(now);
                IncomingPunch();
                OwnPunch();
                Distance(dist, mp, op);
                Ropes(mp, op);
                Locator(now, dist);
                OpponentGuard();
                Conditions();
                RoundTime();
                if (_tut == null) Traits.Update(_me.boxerID == BoxerID.BoxerOne, Name(_me), Name(_opp));
            }
            Commentator.Tick(now, live, _clinch);

            if (_frameLog != null && now >= _nextFrameLog)
            {
                _nextFrameLog = now + 0.1f;
                var sb = new StringBuilder();
                sb.Append($"{now:F2},{state},{round},{(_fm != null ? _fm.roundTime : 0):F1},{(_fm != null ? _fm.roundTimeInt : 0)},{mp.x:F2},{mp.z:F2},{op.x:F2},{op.z:F2},{dist:F2},{_me.range},");
                sb.Append($"{HealthPct(_me):F0},{Pct(_me.boxerStamina):F0},{Pct(_me.blockHealth):F0},{HealthPct(_opp):F0},{Pct(_opp.boxerStamina):F0},{Pct(_opp.blockHealth):F0},");
                sb.Append($"{_me.boxerState},{_opp.boxerState},{RopeText(mp)},{RopeText(op)}");
                _frameLog.WriteLine(sb.ToString());
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>Feeds the controller emulator the camera-to-boxer rotation for opponent-relative movement.</summary>
        private static void UpdateMoveBasis(bool live, Vector3 mp, Vector3 op)
        {
            var cam = Camera.main;
            if (!live || !Config.RelativeMovement || cam == null || Input.VirtualPad.AnalogTriggers)
            {
                Input.VirtualPad.RelativeMove = false;
                return;
            }
            Vector3 camF = Flat(cam.transform.forward).normalized, camR = Flat(cam.transform.right).normalized;
            Vector3 f = Flat(op - mp).normalized;
            if (f.sqrMagnitude < 0.5f || camF.sqrMagnitude < 0.5f) { Input.VirtualPad.RelativeMove = false; return; }
            Vector3 r = new Vector3(f.z, 0, -f.x);
            Input.VirtualPad.RxX = Vector3.Dot(r, camR);
            Input.VirtualPad.RxY = Vector3.Dot(r, camF);
            Input.VirtualPad.FwX = Vector3.Dot(f, camR);
            Input.VirtualPad.FwY = Vector3.Dot(f, camF);
            Input.VirtualPad.RelativeMove = true;
        }

        internal static float Pct(Il2CppSCI.Undisputed.Fight.Boxer.Stats.BoxerStat s)
        {
            try
            {
                if (s == null) return 0;
                float max = s.GetMaxValue();
                if (max <= 0) return 0;
                return Mathf.Clamp(s.GetCurrentValue() / max * 100f, 0, 100);
            }
            catch { return 0; }
        }

        /// <summary>A stat as a share of its starting maximum.</summary>
        internal static float InitialPct(Il2CppSCI.Undisputed.Fight.Boxer.Stats.BoxerStat s)
        {
            try
            {
                float init = s.GetInitialMaxValue();
                if (init <= 0) init = s.GetMaxValue();
                return init > 0 ? Mathf.Clamp(s.GetCurrentValue() / init * 100f, 0, 100) : 0;
            }
            catch { return 0; }
        }

        /// <summary>Health as a share of the starting maximum (the maximum itself shrinks with damage in some modes).</summary>
        internal static float HealthPct(BoxerCore b)
        {
            try
            {
                var s = b.boxerHealth;
                float init = s.GetInitialMaxValue();
                if (init <= 0) init = s.GetMaxValue();
                return init > 0 ? Mathf.Clamp(s.GetCurrentValue() / init * 100f, 0, 100) : 0;
            }
            catch { return 0; }
        }

        // ---------------------------------------------------------------- state flow

        private static void OnStateChanged(FightState from, FightState to)
        {
            Log.Event($"Fight state {from} -> {to}");
            switch (to)
            {
                case FightState.TaleOfTheTape:
                    Speech.Say(Loc.L("Tale of the tape. ", "Presentación. ") + Name(_me) + Loc.L(" versus ", " contra ") + Name(_opp) +
                               ". " + Loc.L("You are in the ", "Estás en la ") + Corner(_me) + ". " + Loc.L("A skips.", "A salta."));
                    break;
                case FightState.Ringwalk:
                    Speech.Say(Loc.L("Ring walk. A skips.", "Entrada al ring. A salta."));
                    break;
                case FightState.Announcer:
                    Speech.Say(Loc.L("Ring announcer. A skips.", "Presentador. A salta."));
                    break;
                case FightState.FightLoop:
                    if (from == FightState.KnockedDown || from == FightState.DamageCheck || from == FightState.Deduction)
                    {
                        if (from == FightState.KnockedDown) Cues.Play("getup");
                        Speech.Fight(Loc.L("Fight on", "Continúa el combate"), "state", 1, 3f, true);
                    }
                    else if (_fm != null)
                    {
                        // The game rings its own bell: no cue of ours.
                        _announceRound = true;
                        _announceRoundAt = Time.unscaledTime + 0.7f;
                        _roundLiveAt = Time.unscaledTime;
                        _myLanded = _myThrown = _oppLanded = _oppThrown = 0;
                        ResetThresholds();
                        Commentator.RoundStart();
                    }
                    break;
                case FightState.KnockedDown:
                    Cues.Play("knockdown");
                    bool meDown = _me.knockedDown;
                    string kd = Commentator.KnockdownLine(meDown);
                    Speech.Fight(kd.Length > 0 ? kd : meDown ? Loc.L("You are down! ", "¡Estás en la lona! ") + GetupHint()
                                        : Name(_opp) + Loc.L(" is down!", " está en la lona!"), "state", 1, 5f, true);
                    break;
                case FightState.KnockedOut:
                    Speech.Fight(Loc.L("Knockout!", "¡Nocaut!"), "state", 1, 5f, true);
                    break;
                case FightState.PreRecovery:
                case FightState.Recovery:
                    // Once per round, whatever came before the break (a knockdown at the bell goes straight to it).
                    if (_summarisedRound != _fm?.roundNumber)
                    {
                        _summarisedRound = _fm?.roundNumber ?? -1;
                        Speech.Fight(RoundSummary(), "state", 1, 8f, true);
                    }
                    break;
                case FightState.Deduction:
                    Speech.Fight(Loc.L("Point deduction", "Deducción de punto"), "state", 1, 4f, true);
                    break;
                case FightState.DamageCheck:
                    Speech.Fight(Loc.L("Doctor checks the damage", "El médico revisa el daño"), "state", 1, 4f, true);
                    break;
                case FightState.TakeAKnee:
                    Speech.Fight(Loc.L("Taking a knee", "Rodilla en la lona"), "state", 1, 4f, true);
                    break;
                case FightState.Result:
                    Speech.Fight(Loc.L("Fight over. Waiting for the result.", "Fin del combate. Esperando el resultado."), "state", 1, 6f, true);
                    break;
                case FightState.Disqualification:
                    Speech.Fight(Loc.L("Disqualification", "Descalificación"), "state", 1, 5f, true);
                    break;
                case FightState.Surrender:
                    Speech.Fight(Loc.L("Surrender", "Rendición"), "state", 1, 5f, true);
                    break;
                case FightState.Replay:
                    Speech.Fight(Loc.L("Replay. A skips.", "Repetición. A salta."), "state", 1, 4f, true);
                    break;
            }
        }

        private static string GetupHint()
        {
            return "";
        }

        /// <summary>The game counts rounds from 0; players count from 1.</summary>
        internal static int RoundNo() => _fm == null ? 1 : Math.Max(1, _fm.roundNumber + 1);

        private static bool _announceRound;
        private static int? _summarisedRound = -99;
        internal static string RedName = "red", BlueName = "blue";
        private static float _announceRoundAt;
        private static float _roundLiveAt = -100f;

        /// <summary>"Round 2 of 8", as the HUD shows it (falls back to the game's counter).</summary>
        internal static string RoundText()
        {
            string hud = HudText("Timer/Round");
            if (hud.Length > 0 && hud.IndexOfAny("0123456789".ToCharArray()) >= 0) return hud;
            int rounds = TotalRounds();
            return Loc.L("Round ", "Asalto ") + RoundNo() + (rounds > 0 ? Loc.L(" of ", " de ") + rounds : "");
        }

        private static void ResetThresholds()
        {
            _myHealthStep = Step(MaxHealthPct(_me));
            _oppHealthStep = Step(MaxHealthPct(_opp));
            _myRope = RopeState(_me.GetPosition(), 0);
            _oppRope = RopeState(_opp.GetPosition(), 0);
        }

        private static int TotalRounds()
        {
            try { return _fm.fightRules.RuleSet.numberOfRounds; } catch { return 0; }
        }

        private static string Corner(BoxerCore b) =>
            b.boxerID == BoxerID.BoxerOne ? Loc.L("red corner", "esquina roja") : Loc.L("blue corner", "esquina azul");

        /// <summary>
        /// The end-of-round line, kept short: verdict and punches landed. The full version
        /// (damage, heart rate, fouls) goes to the fight log buffer; F2 tells it at any time.
        /// </summary>
        private static string RoundSummary()
        {
            string full = RoundSummaryFull();
            Buffers.FightLog.Add(full);
            if (Config.FightVerbosity >= 3) return full;
            var sb = new StringBuilder();
            sb.Append(Loc.L("End of round ", "Fin del asalto ")).Append(RoundNo()).Append(". ");
            string verdict = Commentator.RoundVerdict();
            if (verdict.Length > 0) sb.Append(verdict).Append(' ');
            // Health and stamina follow on the recovery screen, read right after.
            sb.Append(Loc.F("Landed: you {0} of {1}, {2} {3} of {4}.", "Conectados: tú {0} de {1}, {2} {3} de {4}.", _myLanded, _myThrown, Surname(_opp), _oppLanded, _oppThrown));
            string fouls = Fouls.Text();
            if (fouls.Length > 0) sb.Append(' ').Append(fouls);
            return sb.ToString();
        }

        private static string RoundSummaryFull()
        {
            var sb = new StringBuilder();
            sb.Append(Loc.L("End of round ", "Fin del asalto ")).Append(RoundNo()).Append(". ");
            string verdict = Commentator.RoundVerdict();
            if (verdict.Length > 0) sb.Append(verdict).Append(' ');
            sb.Append(Loc.L("You landed ", "Conectaste ")).Append(_myLanded).Append(Loc.L(" of ", " de ")).Append(_myThrown).Append(". ");
            sb.Append(Name(_opp)).Append(Loc.L(" landed ", " conectó ")).Append(_oppLanded).Append(Loc.L(" of ", " de ")).Append(_oppThrown).Append(". ");
            sb.Append(StatusText(false)).Append(' ');
            sb.Append(Loc.L("Your damage: ", "Tu daño: ")).Append(DamageText(_me)).Append(". ");
            sb.Append(Name(_opp)).Append(": ").Append(Loc.L("health ", "salud ")).Append((int)HealthPct(_opp))
              .Append(Loc.L(" of maximum ", " de máximo ")).Append((int)MaxHealthPct(_opp)).Append(", ")
              .Append(Loc.L("stamina ", "resistencia ")).Append((int)Pct(_opp.boxerStamina)).Append(", ").Append(DamageText(_opp)).Append('.');
            string fouls = Fouls.Text();
            if (fouls.Length > 0) sb.Append(' ').Append(fouls);
            return sb.ToString();
        }

        // ---------------------------------------------------------------- events from the game

        private static bool _subscribed;

        private static void Subscribe()
        {
            _subscribed = false;
            try
            {
                var me = _me.boxerEvents;
                var opp = _opp.boxerEvents;
                me.onPunchLanded = me.onPunchLanded + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => OnLanded(true, p)));
                opp.onPunchLanded = opp.onPunchLanded + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => OnLanded(false, p)));
                me.onPunchThrown = me.onPunchThrown + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => _myThrown++));
                opp.onPunchThrown = opp.onPunchThrown + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => _oppThrown++));
                me.onPunchDodged = me.onPunchDodged + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => Buffers.FightLog.Add(Loc.L("You dodged ", "Esquivaste ") + PunchWords(p))));
                me.onClinch = me.onClinch + (Il2CppSystem.Action<ClinchState>)(System.Action<ClinchState>)(c => Safe(() => OnClinch(c)));
                me.onPunchBlocked = me.onPunchBlocked + (Il2CppSystem.Action<Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData>)(System.Action<Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData>)(c => Safe(() => OnBlocked(true)));
                opp.onPunchBlocked = opp.onPunchBlocked + (Il2CppSystem.Action<Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData>)(System.Action<Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData>)(c => Safe(() => OnBlocked(false)));
                me.onCounterLanded = me.onCounterLanded + (Il2CppSystem.Action<Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData>)(System.Action<Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData>)(c => Safe(() => OnCounter(true)));
                opp.onCounterLanded = opp.onCounterLanded + (Il2CppSystem.Action<Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData>)(System.Action<Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData>)(c => Safe(() => OnCounter(false)));
                opp.onDodge = opp.onDodge + (Il2CppSystem.Action<Il2CppSCI.Undisputed.Fight.Input.DodgeDirection>)(System.Action<Il2CppSCI.Undisputed.Fight.Input.DodgeDirection>)(d => Safe(() => OnOpponentDodge(d)));
                opp.onSlip = opp.onSlip + (Il2CppSystem.Action<Il2CppSCI.Undisputed.Fight.Input.DodgeDirection>)(System.Action<Il2CppSCI.Undisputed.Fight.Input.DodgeDirection>)(d => Safe(() => OnOpponentDodge(d)));
                opp.onSouthpaw = opp.onSouthpaw + (Il2CppSystem.Action<bool>)(System.Action<bool>)(s => Safe(() => OnOpponentStance(s)));
                me.onCut = me.onCut + (Il2CppSystem.Action<Il2CppSCI.Undisputed.Fight.Boxer.DamagePoint, Il2CppSCI.Undisputed.Fight.Boxer.Stats.BoxerCutData>)(System.Action<Il2CppSCI.Undisputed.Fight.Boxer.DamagePoint, Il2CppSCI.Undisputed.Fight.Boxer.Stats.BoxerCutData>)((d, c) => Safe(() => OnCut(true, d)));
                opp.onCut = opp.onCut + (Il2CppSystem.Action<Il2CppSCI.Undisputed.Fight.Boxer.DamagePoint, Il2CppSCI.Undisputed.Fight.Boxer.Stats.BoxerCutData>)(System.Action<Il2CppSCI.Undisputed.Fight.Boxer.DamagePoint, Il2CppSCI.Undisputed.Fight.Boxer.Stats.BoxerCutData>)((d, c) => Safe(() => OnCut(false, d)));
                _subscribed = true;
                Log.Info("Subscribed to boxer events.");
            }
            catch (Exception ex) { Log.Warn("Boxer event subscription failed, using polling only: " + ex.Message); }
            HitCues.Subscribe(_me, _opp);
            if (Commentator.Active) Commentator.Subscribe(_me, _opp);
        }

        private static void Safe(Action a)
        {
            try { a(); } catch (Exception ex) { Log.Debug("Fight event handler failed: " + ex.Message); }
        }

        private static void OnLanded(bool mine, Punch p)
        {
            if (mine) _myLanded++; else _oppLanded++;
            string w = PunchWords(p);
            string line = mine ? Loc.L("You landed ", "Conectaste ") + w : Name(_opp) + Loc.L(" landed ", " conectó ") + w;
            if (p.counter) line += Loc.L(", counter", ", contragolpe");
            Buffers.FightLog.Add(line);
            if (!mine && p.punchType == Punch.PunchType.Illegal) Fouls.IllegalLandedOnMe(p);
            if (Config.FightVerbosity >= 3 && !Commentator.Active) Speech.Fight(line, "landed", 3, 0.8f);
        }

        /// <summary>A counter punch landed (onCounterLanded fires on the boxer who received it, to be verified in the log).</summary>
        private static void OnCounter(bool onMe)
        {
            // Which boxer countered: the one whose current punch carries the game's counter flag.
            bool mine = false, theirs = false;
            try { mine = _me.punchThrown != null && _me.punchThrown.counter; theirs = _opp.punchThrown != null && _opp.punchThrown.counter; } catch { }
            Log.Event($"Counter landed event on {(onMe ? "player" : "opponent")}; counter flags: player {mine}, opponent {theirs}");
            if (mine != theirs) onMe = theirs;
            if (Time.unscaledTime - _counterAt < 0.5f) return;
            _counterAt = Time.unscaledTime;
            HitCues.Counter(onMe);
            string line = onMe ? Name(_opp) + Loc.L(" countered you", " te contragolpeó") : Loc.L("Counter!", "¡Contragolpe!");
            Buffers.FightLog.Add(line);
            if (!onMe && !Commentator.Active) Speech.Fight(line, "counter", Cued(2), 1f);
        }

        /// <summary>A new cut: a sighted player sees the blood and the cut marker on the damage display.</summary>
        private static float _counterAt = -10f;
        private static readonly HashSet<string> CutsAnnounced = new HashSet<string>();

        private static void OnCut(bool onMe, Il2CppSCI.Undisputed.Fight.Boxer.DamagePoint where)
        {
            // The game also fires it while setting up the fight with no cut at all: only real cuts count.
            var b = onMe ? _me : _opp;
            try
            {
                var head = b.boxerHealth.headHealth;
                var cut = where.ToString() switch { "LeftHead" => head.leftCut, "RightHead" => head.rightCut, "CenterHead" => head.centerCut, _ => null };
                if (cut != null && cut.CutLevel <= 0) return;
            }
            catch { }
            // The event repeats as a cut worsens: each cut is announced once per fight.
            if (!CutsAnnounced.Add((onMe ? "me" : "opp") + where)) return;
            string place = where.ToString() switch
            {
                "LeftHead" => Loc.L("over the left eye", "sobre el ojo izquierdo"),
                "RightHead" => Loc.L("over the right eye", "sobre el ojo derecho"),
                "CenterHead" => Loc.L("on the face", "en la cara"),
                _ => "",
            };
            string line = (onMe ? Loc.L("You are cut ", "Tienes un corte ") : Name(_opp) + Loc.L(" is cut ", " tiene un corte ")) + place;
            Buffers.FightLog.Add(line);
            Speech.Fight(line, onMe ? "cut" : "oppcut", 2, 3f);
        }

        /// <summary>
        /// Damage as the game shows it on the damage display and between rounds: head and body health,
        /// cuts per side with their level, swelling per eye.
        /// </summary>
        internal static string DamageText(BoxerCore b)
        {
            var parts = new List<string>();
            try
            {
                var h = b.boxerHealth;
                parts.Add(Loc.L("head ", "cabeza ") + (int)InitialPct(h.headHealth));
                parts.Add(Loc.L("body ", "cuerpo ") + (int)InitialPct(h.bodyHealth));
                var head = h.headHealth;
                void Cut(Il2CppSCI.Undisputed.Fight.Boxer.Stats.BoxerCut c, string where)
                {
                    if (c != null && c.CutLevel > 0) parts.Add(Loc.L("cut ", "corte ") + where + Loc.L(" level ", " nivel ") + c.CutLevel);
                }
                Cut(head.leftCut, Loc.C("side", "left", "izquierdo"));
                Cut(head.centerCut, Loc.L("centre", "centro"));
                Cut(head.rightCut, Loc.C("side", "right", "derecho"));
                void Bruise(Il2CppSCI.Undisputed.Fight.Boxer.Stats.BoxerBruise br, string eye)
                {
                    if (br == null) return;
                    if (br.fullyShut) parts.Add(eye + Loc.L(" eye shut", " ojo cerrado"));
                    else if (br.bruisePercentage >= 0.1f) parts.Add(eye + Loc.L(" eye swollen ", " ojo hinchado ") + (int)(br.bruisePercentage * 100));
                }
                Bruise(head.leftBruise, Loc.C("side", "left", "izquierdo"));
                Bruise(head.rightBruise, Loc.C("side", "right", "derecho"));
            }
            catch (Exception ex) { Log.Debug("Damage read failed: " + ex.Message); }
            return string.Join(", ", parts);
        }

        /// <summary>The opponent's guard as a sighted player reads it from their arms.</summary>
        internal static string GuardText(BoxerCore b)
        {
            try
            {
                if (b.isBlockingHigh) return Loc.L("guard high", "guardia alta");
                if (b.isBlockingLow) return Loc.L("guard low", "guardia baja");
                if (b.isBlocking) return Loc.L("guard up", "guardia arriba");
                if (b.isWeaving) return Loc.L("weaving", "esquivando");
                return Loc.L("guard open", "guardia abierta");
            }
            catch { return ""; }
        }

        /// <summary>A punch hit a guard. Verified in the log: the event fires on the blocker's BoxerEvents.</summary>
        private static void OnBlocked(bool mine)
        {
            // Whose punch was stopped: the boxer who is blocking stopped the other one's punch (falls back to the event's owner).
            bool meBlocking = false, oppBlocking = false, mePunching = false, oppPunching = false;
            try
            {
                meBlocking = _me.isBlocking; oppBlocking = _opp.isBlocking;
                mePunching = _me.boxerState == BoxerState.Punching; oppPunching = _opp.boxerState == BoxerState.Punching;
            }
            catch { }
            bool yours = oppBlocking && !meBlocking ? true : meBlocking && !oppBlocking ? false : mePunching && !oppPunching ? true : oppPunching && !mePunching ? false : mine;
            if (Config.Debug) Log.Event($"Punch blocked event on {(mine ? "player" : "opponent")}; blocking me {meBlocking} opp {oppBlocking}, punching me {mePunching} opp {oppPunching} -> {(yours ? "your" : "their")} punch");
            Buffers.FightLog.Add(yours ? Loc.L("Your punch was blocked", "Tu golpe fue bloqueado") : Loc.L("You blocked", "Bloqueaste"));
        }

        private static void OnClinch(ClinchState c)
        {
            Log.Event("Clinch state " + c);
            string name = c.ToString();
            bool on = !(name == "None" || name == "Exit" || name == "Ended" || name == "Idle");
            if (on && !_clinch) { Cues.Play("clinch"); if (!Commentator.Active) Speech.Fight(Loc.L("Clinch", "Clinch"), "clinch", Cued(2), 1.5f); }
            else if (!on && _clinch) Cues.Play("clinch_break");
            _clinch = on;
        }

        internal static string PunchWords(Punch p)
        {
            if (p == null) return "";
            string hand = p.handUsed == Punch.HandUsed.Left ? Loc.L("left ", "izquierdo ") : p.handUsed == Punch.HandUsed.Right ? Loc.L("right ", "derecho ") : "";
            string type = p.punchType switch
            {
                Punch.PunchType.Jab => Loc.L("straight", "recto"),
                Punch.PunchType.Hook => Loc.L("hook", "gancho"),
                Punch.PunchType.Uppercut => Loc.L("uppercut", "uppercut"),
                Punch.PunchType.Clinch => Loc.L("clinch punch", "golpe en clinch"),
                Punch.PunchType.Illegal => Loc.L("illegal blow", "golpe ilegal"),
                _ => Loc.L("punch", "golpe"),
            };
            string target = p.target == Punch.Target.Body ? Loc.L(" to the body", " al cuerpo") : p.target == Punch.Target.Head ? Loc.L(" to the head", " a la cabeza") : "";
            string power = p.powerPunch ? Loc.L("power ", "potente ") : "";
            return Loc.NounFirst ? type + " " + hand + power + target : power + hand + type + target;
        }

        // ---------------------------------------------------------------- cues

        /// <summary>The opponent started a punch: cue by hand (pan), target (pitch), type (glide) and power (timbre).</summary>
        private static void IncomingPunch()
        {
            var p = _opp.punchThrown;
            if (p == null) return;
            ushort id = p.id;
            if (id == _oppPunchId) return;
            _oppPunchId = id;
            if (p.IsEmpty() || p.punchType == Punch.PunchType.None) return;
            HitCues.Exchange();
            if (p.feint)
            {
                Cues.Play("feint", Mathf.Clamp((p.handUsed == Punch.HandUsed.Left ? 0.55f : p.handUsed == Punch.HandUsed.Right ? -0.55f : 0f) + OpponentPan() * 0.5f, -1f, 1f), 0.8f);
                return;
            }
            string type = p.punchType == Punch.PunchType.Hook ? "hook" : p.punchType == Punch.PunchType.Uppercut ? "uppercut" : "jab";
            string target = p.target == Punch.Target.Body ? "body" : "head";
            // The opponent faces you: their left hand arrives on your right.
            float handPan = p.handUsed == Punch.HandUsed.Left ? 0.55f : p.handUsed == Punch.HandUsed.Right ? -0.55f : 0f;
            float pan = Mathf.Clamp(handPan + OpponentPan() * 0.5f, -1f, 1f);
            if (p.punchType == Punch.PunchType.Illegal)
            {
                Fouls.IncomingIllegal(p, pan);
                if (!_subscribed) _oppThrown++;
                return;
            }
            Cues.Play("punch_" + type + "_" + target + (p.powerPunch ? "_power" : ""), pan, p.powerPunch ? 1f : 0.8f);
            if (!_subscribed) _oppThrown++;
        }

        private static void OwnPunch()
        {
            var p = _me.punchThrown;
            if (p == null) return;
            ushort id = p.id;
            if (id == _myPunchId) return;
            _myPunchId = id;
            if (!p.IsEmpty()) HitCues.Exchange();
            if (!_subscribed && !p.IsEmpty()) _myThrown++;
            if (!p.IsEmpty() && p.punchType == Punch.PunchType.Illegal) Fouls.OwnIllegal(p);
            // Learning aid in the tutorial: a punch thrown from too far away cannot land.
            if (_tut != null && !p.IsEmpty() && _band >= 3)
            {
                Cues.Play("too_far", 0f, 0.8f);
                float now = Time.unscaledTime;
                if (now - _tooFarSpokenAt > 10f)
                {
                    _tooFarSpokenAt = now;
                    Speech.Fight(Loc.L("Out of range: step in with ", "Fuera de distancia: avanza con ") + Prompts.ButtonWords("LS Up"), "toofar", 1, 2f, true);
                }
            }
        }

        internal static float OpponentPanPublic() { try { return _me != null && _opp != null ? OpponentPan() : 0f; } catch { return 0f; } }

        /// <summary>Opponent's bearing relative to where the player's boxer faces: -1 left, +1 right.</summary>
        private static float OpponentPan()
        {
            Vector3 fwd = Flat(_me.transform.forward).normalized;
            Vector3 to = Flat(_opp.GetPosition() - _me.GetPosition()).normalized;
            float cross = fwd.z * to.x - fwd.x * to.z; // >0: to the right
            return Mathf.Clamp(cross, -1f, 1f);
        }

        // Distance bands in metres between the boxers' centres (calibrated from the frame log, see CUES.md).
        internal static readonly float[] BandEdges = { 0.8f, 1.1f, 1.6f, 2.4f };

        private static float _bandAt;
        private static float _tooFarSpokenAt = -100f;

        internal static int BandOf(float d)
        {
            for (int i = 0; i < BandEdges.Length; i++) if (d < BandEdges[i]) return i;
            return BandEdges.Length;
        }

        internal static string BandName(int b) => b switch
        {
            0 => Loc.L("clinch range", "distancia de clinch"),
            1 => Loc.L("close range", "distancia corta"),
            2 => Loc.L("punching range", "distancia de golpeo"),
            3 => Loc.L("just outside range", "justo fuera de distancia"),
            _ => Loc.L("far", "lejos"),
        };

        private static void Distance(float d, Vector3 mp, Vector3 op)
        {
            // Hysteresis: a band changes only once the gap is 8 cm past the edge.
            int b = BandOf(d);
            if (_band >= 0 && b != _band)
            {
                float edge = b > _band ? BandEdges[_band] : BandEdges[b];
                if (Mathf.Abs(d - edge) < 0.12f) return;
            }
            if (b == _band) return;
            float now = Time.unscaledTime;
            if (now - _bandAt < 0.4f) return;
            _bandAt = now;
            int was = _band;
            _band = b;
            // Only the edge of punching range is a cue (the locator gives the rest); not while the boxers are placed.
            if (was < 0 || now - _roundLiveAt < 3f || _clinch) return;
            if (was >= 3 && b <= 2) Cues.Play("range_in", OpponentPan() * 0.6f, 0.9f);
            else if (was <= 2 && b >= 3) Cues.Play("range_out", OpponentPan() * 0.6f, 0.8f);
        }

        /// <summary>How far in front of the player's boxer the opponent is: +1 straight ahead, 0 beside, -1 behind.</summary>
        private static float OpponentDot()
        {
            Vector3 fwd = Flat(_me.transform.forward).normalized;
            Vector3 to = Flat(_opp.GetPosition() - _me.GetPosition()).normalized;
            return Mathf.Clamp(Vector3.Dot(fwd, to), -1f, 1f);
        }

        /// <summary>
        /// Opponent locator (Shift+F3): a tick that repeats faster and louder the closer the opponent is
        /// (150 ms at contact, 900 ms at 3 m), panned to their side, pitched high in front and low behind.
        /// Silent in clinches and while the tutorial coach holds the boxers.
        /// </summary>
        private static void Locator(float now, float dist)
        {
            if (!Config.Locator || _clinch || now < _nextLocator || UI.SoundGuide.Open || TutorialCoach.DialogueUp) return;
            try { if (_tut != null && !_me.isControlled) return; } catch { }
            float t = Mathf.Clamp01((dist - 0.7f) / 2.3f);
            _nextLocator = now + Mathf.Lerp(0.22f, 0.9f, t);
            // While punches fly, the hit cues have the floor.
            if (now < HitCues.ExchangeUntil) return;
            Cues.Play(Cues.Locator(OpponentDot()), Mathf.Clamp(OpponentPan() * 1.3f, -1f, 1f), Mathf.Lerp(0.9f, 0.55f, t));
        }

        /// <summary>
        /// The opponent's guard went up high, low, or dropped (what a sighted player reads from their arms).
        /// The AI's block flags flicker for a few frames between punches: a state counts once it has held for 150 ms.
        /// </summary>
        private static void OpponentGuard()
        {
            int g;
            try { g = _opp.isBlockingHigh ? 1 : _opp.isBlockingLow ? 2 : _opp.isBlocking ? 1 : 0; } catch { return; }
            float now = Time.unscaledTime;
            if (g != _oppGuardSeen) { _oppGuardSeen = g; _oppGuardSince = now; }
            if (g == _oppGuard || now - _oppGuardSince < 0.3f) return;
            _oppGuard = g;
            if (now < HitCues.ExchangeUntil) return;
            Cues.Play(g == 1 ? "opp_guard_high" : g == 2 ? "opp_guard_low" : "opp_guard_down", OpponentPan() * 0.5f, 0.8f);
        }

        /// <summary>The opponent slipped or weaved: whoosh on the side they moved to (their left is your right).</summary>
        private static void OnOpponentDodge(Il2CppSCI.Undisputed.Fight.Input.DodgeDirection d)
        {
            float pan = d switch
            {
                Il2CppSCI.Undisputed.Fight.Input.DodgeDirection.Left => 0.7f,
                Il2CppSCI.Undisputed.Fight.Input.DodgeDirection.InLeft => 0.7f,
                Il2CppSCI.Undisputed.Fight.Input.DodgeDirection.Right => -0.7f,
                Il2CppSCI.Undisputed.Fight.Input.DodgeDirection.InRight => -0.7f,
                _ => 0f,
            };
            Cues.Play("opp_dodge", Mathf.Clamp(pan + OpponentPan() * 0.3f, -1f, 1f), 0.9f);
            Buffers.FightLog.Add(Name(_opp) + Loc.L(" dodged", " esquivó"));
        }

        private static void OnOpponentStance(bool southpaw)
        {
            if (Commentator.Active) return;
            Speech.Fight(Name(_opp) + (southpaw ? Loc.L(" switched to southpaw", " cambió a guardia zurda") : Loc.L(" switched to orthodox", " cambió a guardia diestra")), "stance", 3, 2f);
        }

        // ---------------------------------------------------------------- ring model

        private static void BuildRing()
        {
            _ringKnown = false;
            try
            {
                Vector3 c1 = Flat(_me.boxersCorner), c2 = Flat(_opp.boxersCorner);
                Vector3 n1 = Flat(_me.neutralCorner), n2 = Flat(_opp.neutralCorner);
                Log.Info($"Ring corners: red {c1}, blue {c2}, neutral {n1} / {n2}");
                if ((c1 - c2).magnitude < 1f) return;
                _center = (c1 + c2) * 0.5f;
                Vector3 d = (c1 - _center);
                // Edge directions are the diagonal rotated by 45 degrees either way.
                _axisA = (Quaternion.Euler(0, 45, 0) * d).normalized;
                _axisB = (Quaternion.Euler(0, -45, 0) * d).normalized;
                // The corner positions are where boxers stand in the corner, slightly inside the posts.
                _half = d.magnitude / Mathf.Sqrt(2f) + 0.35f;
                float fromRopes = RopeHalfSide();
                if (fromRopes > 1f) _half = fromRopes - 0.15f; // a boxer's centre stops about 15 cm inside the rope line
                _ringKnown = true;
                Log.Info($"Ring model: centre {_center}, half side {_half:F2} m");
            }
            catch (Exception ex) { Log.Warn("Ring model failed: " + ex.Message); }
        }

        internal const float RopeNear = 0.9f;
        private static float _cornerSpokenAt = -100f, _oppCornerSpokenAt = -100f;

        /// <summary>Half the side of the rope square, from the ropes' end points (the corner posts).</summary>
        private static float RopeHalfSide()
        {
            try
            {
                var values = new System.Collections.Generic.List<float>();
                foreach (var g in UnityEngine.Object.FindObjectsOfType<Il2CppSCI.Undisputed.PhysicsSystems.RopeGroup>())
                foreach (var r in g.ropes)
                {
                    if (r == null) continue;
                    foreach (var p in new[] { r.leftPos, r.rightPos })
                    {
                        Vector3 w = p;
                        // End points may be local to the rope group.
                        if (Flat(w).magnitude < 0.5f || Flat(w).magnitude > 20f) w = g.transform.TransformPoint(p);
                        Vector3 rel = Flat(w) - _center;
                        values.Add(Mathf.Max(Mathf.Abs(Vector3.Dot(rel, _axisA)), Mathf.Abs(Vector3.Dot(rel, _axisB))));
                    }
                }
                if (values.Count == 0) return 0;
                values.Sort();
                float median = values[values.Count / 2];
                Log.Info($"Rope end points: {values.Count}, half side median {median:F2} m (min {values[0]:F2}, max {values[values.Count - 1]:F2})");
                return median;
            }
            catch (Exception ex) { Log.Debug("Rope scan failed: " + ex.Message); return 0; }
        }

        /// <summary>Distances from a position to the two nearest ropes: (distance, outward direction).</summary>
        private static void RopeDistances(Vector3 p, out float dA, out Vector3 dirA, out float dB, out Vector3 dirB)
        {
            Vector3 rel = Flat(p) - _center;
            float a = Vector3.Dot(rel, _axisA), b = Vector3.Dot(rel, _axisB);
            dA = _half - Mathf.Abs(a); dirA = _axisA * Mathf.Sign(a);
            dB = _half - Mathf.Abs(b); dirB = _axisB * Mathf.Sign(b);
        }

        /// <summary>0 open ring, 1 on the ropes, 2 in a corner. With a previous state, leaving needs 30 cm more (hysteresis).</summary>
        private static int RopeState(Vector3 p, int previous = -1)
        {
            if (!_ringKnown) return 0;
            RopeDistances(p, out float dA, out _, out float dB, out _);
            float extra = previous >= 1 ? 0.3f : 0f;
            bool a = dA < RopeNear + extra, b = dB < RopeNear + extra;
            int s = a && b ? 2 : a || b ? 1 : 0;
            if (previous == 2 && s == 1 && dA < RopeNear + 0.3f && dB < RopeNear + 0.3f) s = 2;
            return s;
        }

        private static string RopeText(Vector3 p) => _ringKnown ? RopeState(p).ToString() : "?";

        private static void Ropes(Vector3 mp, Vector3 op)
        {
            int mine = RopeState(mp, _myRope);
            // Both boxers start the round in their corners: no rope cues in the first seconds.
            if (Time.unscaledTime - _roundLiveAt < 3f) { _myRope = mine; _oppRope = RopeState(op, _oppRope); return; }
            if (mine != _myRope)
            {
                if (mine > _myRope)
                {
                    Cues.Play(mine == 2 ? "corner" : "rope", RopePan(mp), 1f);
                    if (mine == 2 && Time.unscaledTime - _cornerSpokenAt > 6f && !Commentator.Active)
                    {
                        _cornerSpokenAt = Time.unscaledTime;
                        Speech.Fight(Loc.L("You are in a corner", "Estás en una esquina"), "rope", Cued(2), 1.5f);
                    }
                }
                _myRope = mine;
            }
            int theirs = RopeState(op, _oppRope);
            if (theirs != _oppRope)
            {
                // When both are in the same corner or on the same rope, the player's own cue says it.
                bool together = Flat(op - mp).magnitude < 1.3f && mine > 0;
                if (theirs > _oppRope && !together)
                {
                    Cues.Play(theirs == 2 ? "opp_corner" : "opp_rope", OpponentPan() * 0.6f, 0.8f);
                    if (theirs == 2 && Time.unscaledTime - _oppCornerSpokenAt > 6f && !Commentator.Active)
                    {
                        _oppCornerSpokenAt = Time.unscaledTime;
                        Speech.Fight(Name(_opp) + Loc.L(" is in a corner", " está en una esquina"), "opprope", Cued(2), 1.5f);
                    }
                }
                _oppRope = theirs;
            }
        }

        /// <summary>Pan toward the nearest rope, relative to the player's facing.</summary>
        private static float RopePan(Vector3 p)
        {
            RopeDistances(p, out float dA, out Vector3 dirA, out float dB, out Vector3 dirB);
            Vector3 dir = dA < dB ? dirA : dirB;
            Vector3 fwd = Flat(_me.transform.forward).normalized;
            return Mathf.Clamp(fwd.z * dir.x - fwd.x * dir.z, -1f, 1f);
        }

        /// <summary>"Ropes behind you, 40 centimetres" in words, relative to the player's facing.</summary>
        private static string RopeWords(Vector3 p, bool forMe)
        {
            if (!_ringKnown) return "";
            RopeDistances(p, out float dA, out Vector3 dirA, out float dB, out Vector3 dirB);
            int state = RopeState(p);
            if (state == 0)
            {
                float nearest = Mathf.Min(dA, dB);
                if (nearest > _half * 0.6f) return forMe ? Loc.L("centre of the ring", "centro del ring") : Loc.L("centre of the ring", "centro del ring");
                return Direction(dA < dB ? dirA : dirB) + Loc.L(" ropes ", " cuerdas a ") + Metres(nearest);
            }
            if (state == 2) return Loc.L("in the corner, ropes ", "en la esquina, cuerdas ") + Direction(dirA) + Loc.L(" and ", " y ") + Direction(dirB);
            return Loc.L("on the ropes, ", "en las cuerdas, ") + Direction(dA < dB ? dirA : dirB);
        }

        private static string Direction(Vector3 outward)
        {
            Vector3 fwd = Flat(_me.transform.forward).normalized;
            float front = Vector3.Dot(fwd, outward);
            float right = fwd.z * outward.x - fwd.x * outward.z;
            if (front > 0.7f) return Loc.L("in front", "delante");
            if (front < -0.7f) return Loc.L("behind", "detrás");
            if (right > 0) return front > 0.3f ? Loc.L("front right", "delante a la derecha") : front < -0.3f ? Loc.L("behind right", "detrás a la derecha") : Loc.C("position", "right", "a la derecha");
            return front > 0.3f ? Loc.L("front left", "delante a la izquierda") : front < -0.3f ? Loc.L("behind left", "detrás a la izquierda") : Loc.C("position", "left", "a la izquierda");
        }

        private static string Metres(float m)
        {
            if (m < 1f) return ((int)(m * 100)) + Loc.L(" centimetres", " centímetros");
            return m.ToString("0.0") + Loc.L(" metres", " metros");
        }

        // ---------------------------------------------------------------- conditions

        private static void Conditions()
        {
            bool meDazed = _me.isDazed, oppDazed = _opp.isDazed;
            if (meDazed && !_meDazed) { Cues.Play("self_hurt"); Speech.Fight(Loc.G(MeFemale, "You are hurt! Defend", "¡Estás tocado! Defiéndete", "¡Estás tocada! Defiéndete"), "hurt", Cued(1), 2f, true); }
            if (oppDazed && !_oppDazed) { Cues.Play("opp_hurt", OpponentPan() * 0.5f); Speech.Fight(Loc.G(OppFemale, "{0} is hurt!", "¡{0} está tocado!", "¡{0} está tocada!", Name(_opp)), "opphurt", Cued(1), 2f, true); }
            _meDazed = meDazed; _oppDazed = oppDazed;

            bool meGassed = _me.isGassed, oppGassed = _opp.isGassed;
            if (meGassed && !_meGassed) { Cues.Play("stamina_low"); Speech.Fight(Loc.G(MeFemale, "You are gassed", "Estás agotado", "Estás agotada"), "gassed", Cued(1), 3f); }
            if (oppGassed && !_oppGassed) { Cues.Play("opp_gassed", OpponentPan() * 0.6f); Speech.Fight(Loc.G(OppFemale, "{0} is gassed", "{0} está agotado", "{0} está agotada", Name(_opp)), "oppgassed", Cued(2), 3f); }
            _meGassed = meGassed; _oppGassed = oppGassed;


            float now = Time.unscaledTime;
            // Stamina and current health recover within seconds: warn when they get low, re-arm once they recover.
            float sta = Pct(_me.boxerStamina);
            if (_staminaArmed && sta < 25 && now - _staminaWarnAt > 8f)
            {
                _staminaArmed = false; _staminaWarnAt = now;
                Cues.Play("stamina_low");
                Speech.Fight(Loc.L("Stamina low", "Resistencia baja"), "stamina", Cued(2), 2f);
            }
            else if (sta > 45) _staminaArmed = true;
            float hp = HealthPct(_me);
            if (_healthArmed && hp < 25 && now - _healthWarnAt > 8f)
            {
                _healthArmed = false; _healthWarnAt = now;
                Cues.Play("health_low");
                Speech.Fight(Loc.L("Health critical", "Salud crítica"), "health", Cued(1), 2f);
            }
            else if (hp > 45) _healthArmed = true;
            float blk = Pct(_me.blockHealth);
            if (_guardArmed && blk < 25 && now - _guardWarnAt > 8f)
            {
                _guardArmed = false; _guardWarnAt = now;
                Cues.Play("guard_broken");
                Speech.Fight(Loc.L("Your guard is breaking", "Tu guardia se rompe"), "guard", Cued(2), 2f);
            }
            else if (blk > 45) _guardArmed = true;
            float ohp = HealthPct(_opp);
            if (_oppHealthArmed && ohp < 25 && now - _oppHealthWarnAt > 8f)
            {
                _oppHealthArmed = false; _oppHealthWarnAt = now;
                Cues.Play("opp_health_low", OpponentPan() * 0.5f);
                Speech.Fight(Name(_opp) + Loc.L(" health critical", ": salud crítica"), "opphealth", Cued(2), 2f);
            }
            else if (ohp > 45) _oppHealthArmed = true;
            // Lasting damage: the maximum health falls as the fight goes on and never comes back.
            int mh = Step(MaxHealthPct(_me));
            if (mh < _myHealthStep) Speech.Fight(Loc.L("Your damage: maximum health below ", "Tu daño: salud máxima bajo ") + (mh + 1) * 25, "maxhealth", 3, 3f);
            _myHealthStep = Math.Min(_myHealthStep, mh);
            int omh = Step(MaxHealthPct(_opp));
            if (omh < _oppHealthStep) Speech.Fight(Name(_opp) + Loc.L(": maximum health below ", ": salud máxima bajo ") + (omh + 1) * 25, "oppmaxhealth", 3, 3f);
            _oppHealthStep = Math.Min(_oppHealthStep, omh);
        }


        private static bool _staminaArmed = true, _healthArmed = true;
        private static float _staminaWarnAt = -100f, _healthWarnAt = -100f;

        /// <summary>Maximum health left as a share of the starting maximum: the lasting damage.</summary>
        internal static float MaxHealthPct(BoxerCore b)
        {
            try
            {
                var s = b.boxerHealth;
                float init = s.GetInitialMaxValue();
                return init > 0 ? Mathf.Clamp(s.GetMaxValue() / init * 100f, 0, 100) : 100;
            }
            catch { return 100; }
        }

        /// <summary>The speech level for a message that also has a cue: with the cues on, it is only spoken at the verbose level.</summary>
        internal static int Cued(int level) => Config.Cues ? 3 : level;

        /// <summary>Quarter steps: 3 = 75 to 100, 2 = 50 to 75, 1 = 25 to 50, 0 = below 25.</summary>
        private static int Step(float pct) => pct >= 75 ? 3 : pct >= 50 ? 2 : pct >= 25 ? 1 : 0;

        private static void RoundTime()
        {
            int left = SecondsLeft();
            if (left < 0 || left == _lastTimeAnnounced) return;
            if (left == 30 || left == 10)
            {
                _lastTimeAnnounced = left;
                Speech.Fight(left + Loc.L(" seconds", " segundos"), "time", left == 10 ? 2 : 3, 2f);
            }
        }

        private static Transform _hud;

        /// <summary>A text of the fight HUD by its path under HUDAnchors ("Timer/Timer"), or "".</summary>
        internal static string HudText(string path)
        {
            try
            {
                if (_hud == null || !MenuReaderAlive(_hud))
                {
                    var go = GameObject.Find("GUI/InGame - Fight Overlay/InGame - HUDPrefab/HUDCanvas/HUDAnchors");
                    _hud = go != null ? go.transform : null;
                }
                var t = _hud != null ? _hud.Find(path) : null;
                var tmp = t != null ? t.GetComponent<Il2CppTMPro.TMP_Text>() : null;
                return tmp != null ? Speech.Clean(tmp.text) : "";
            }
            catch { return ""; }
        }

        /// <summary>Seconds left on the clock the player sees (the HUD timer, which follows the relative time rule), or -1.</summary>
        internal static int SecondsLeft()
        {
            string t = HudText("Timer/Timer");
            int colon = t.IndexOf(':');
            if (colon > 0 && int.TryParse(t.Substring(0, colon), out int m) && int.TryParse(t.Substring(colon + 1), out int s))
                return m * 60 + s;
            try { return _fm != null ? Mathf.Max(0, _fm.roundTimeInt) : -1; } catch { return -1; }
        }

        // ---------------------------------------------------------------- keys

        private static string StatusText(bool withOpponent = true)
        {
            string me = Loc.L("You: health ", "Tú: salud ") + (int)HealthPct(_me) + Loc.L(" of maximum ", " de máximo ") + (int)MaxHealthPct(_me) + Loc.L(", stamina ", ", resistencia ") + (int)Pct(_me.boxerStamina) +
                        Loc.L(", guard ", ", guardia ") + (int)Pct(_me.blockHealth);
            if (_me.isDazed) me += Loc.G(MeFemale, ", hurt", ", tocado", ", tocada");
            if (_me.isGassed) me += Loc.G(MeFemale, ", gassed", ", agotado", ", agotada");
            string hr = HudText(_me.boxerID == BoxerID.BoxerOne ? "LeftSide/LeftPlayerHUD/HUD/HeartRateContainer/HeartRateText" : "RightSide/RightPlayerHUD/HUD/HeartRateContainer/HeartRateText");
            if (hr.Length > 0) me += Loc.L(", heart rate ", ", pulso ") + hr;
            if (!withOpponent) return me + ".";
            me += ". " + Loc.L("Damage: ", "Daño: ") + DamageText(_me);
            string opp = Name(_opp) + Loc.L(": health ", ": salud ") + (int)HealthPct(_opp) + Loc.L(" of maximum ", " de máximo ") + (int)MaxHealthPct(_opp) + Loc.L(", stamina ", ", resistencia ") + (int)Pct(_opp.boxerStamina) +
                         Loc.L(", guard ", ", guardia ") + (int)Pct(_opp.blockHealth);
            if (_opp.isDazed) opp += Loc.G(OppFemale, ", hurt", ", tocado", ", tocada");
            string g = GuardText(_opp);
            if (g.Length > 0) opp += ", " + g;
            opp += ". " + Loc.L("Damage: ", "Daño: ") + DamageText(_opp);
            if (_opp.isGassed) opp += Loc.G(OppFemale, ", gassed", ", agotado", ", agotada");
            return me + ". " + opp + ".";
        }

        internal static void SpeakStatus()
        {
            if (!InFight || _me == null) { Speech.Say(Loc.Get("no_fight")); return; }
            Speech.Say(StatusText());
        }

        /// <summary>Both boxers' damage for the results screen, where cuts are drawn as segments: "Ali: head 90, body 95, cut left level 2".</summary>
        internal static string DamageSummary()
        {
            try
            {
                if (_me == null || _opp == null || !MenuReaderAlive(_me) || !MenuReaderAlive(_opp)) return "";
                return Loc.L("Damage. ", "Daño. ") + Name(_me) + ": " + DamageText(_me) + ". " + Name(_opp) + ": " + DamageText(_opp) + ".";
            }
            catch { return ""; }
        }

        /// <summary>Shift+F2: the traits shown above both health bars.</summary>
        internal static void SpeakTraits()
        {
            if (!InFight || _me == null) { Speech.Say(Loc.Get("no_fight")); return; }
            Speech.Say(Traits.Text(_me.boxerID == BoxerID.BoxerOne, Name(_opp)));
        }

        internal static void SpeakDistance()
        {
            if (!InFight || _me == null) { Speech.Say(Loc.Get("no_fight")); return; }
            Vector3 mp = _me.GetPosition(), op = _opp.GetPosition();
            float d = Flat(op - mp).magnitude;
            string s = BandName(BandOf(d)) + ", " + Metres(d) + ". ";
            float pan = OpponentPan();
            if (OpponentDot() < -0.3f) s += Name(_opp) + Loc.L(" behind you", " detrás de ti") + (Mathf.Abs(pan) > 0.3f ? (pan > 0 ? Loc.L(", to your right. ", ", a tu derecha. ") : Loc.L(", to your left. ", ", a tu izquierda. ")) : ". ");
            else if (Mathf.Abs(pan) > 0.3f) s += Name(_opp) + (pan > 0 ? Loc.L(" to your right. ", " a tu derecha. ") : Loc.L(" to your left. ", " a tu izquierda. "));
            string mine = RopeWords(mp, true);
            if (mine.Length > 0) s += Loc.L("You: ", "Tú: ") + mine + ". ";
            if (_ringKnown)
            {
                int os = RopeState(op);
                s += Name(_opp) + ": " + (os == 2 ? Loc.L("in a corner", "en una esquina") : os == 1 ? Loc.L("on the ropes", "en las cuerdas") : Loc.L("off the ropes", "lejos de las cuerdas")) + ".";
            }
            Speech.Say(s);
        }

        internal static void SpeakRound()
        {
            if (!InFight || _me == null) { Speech.Say(Loc.Get("no_fight")); return; }
            int rounds = TotalRounds();
            string s = RoundText();
            int left = SecondsLeft();
            if (left >= 0) s += ", " + (left / 60) + ":" + (left % 60).ToString("00") + Loc.L(" left", " restante");
            s += ". " + Loc.L("Punches landed this round: you ", "Golpes conectados este asalto: tú ") + _myLanded + Loc.L(" of ", " de ") + _myThrown +
                 ", " + Name(_opp) + " " + _oppLanded + Loc.L(" of ", " de ") + _oppThrown + ".";
            try
            {
                int kdMe = _me.totalKnockdowns, kdOpp = _opp.totalKnockdowns;
                if (kdMe + kdOpp > 0) s += " " + Loc.L("Knockdowns: you ", "Caídas: tú ") + kdMe + ", " + Name(_opp) + " " + kdOpp + ".";
            }
            catch { }
            string fouls = Fouls.Text(true);
            if (fouls.Length > 0) s += " " + fouls;
            Speech.Say(s);
        }

        internal static void SpeakControls() => Controls.Speak();
    }
}
