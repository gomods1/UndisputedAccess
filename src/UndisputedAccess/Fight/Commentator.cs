using System;
using System.Collections.Generic;
using Il2CppSCI.Undisputed;
using Il2CppSCI.Undisputed.Fight;
using Il2CppSCI.Undisputed.Fight.Boxer;
using UndisputedAccess.Core;
using UnityEngine;
using CollisionData = Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData;
using CollisionZone = Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionZone;
using DamageType = Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.DamageType;
using DodgeDirection = Il2CppSCI.Undisputed.Fight.Input.DodgeDirection;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// A ringside commentator for blind players: every punch with its outcome and where it hit, combinations,
    /// footwork, the ring position, ropes and corners, guard and stance, taunts, shoves, fatigue, knockdowns and
    /// clinches, and colour lines when nothing happens. Spoken through <see cref="Speech.Comment"/> as soon as
    /// something happens (the screen reader queues it). Both boxers are named; left and right are always the
    /// player's own. Levels (Config.Commentary): 1 big moments (default: the cues tell every punch), 2 play by play, 3 everything.
    /// Silent in the tutorial and online.
    /// </summary>
    internal static class Commentator
    {
        private static BoxerCore _me, _opp;
        private static bool _enabled;
        private static string _myName = "", _oppName = "";

        internal static bool Active => _enabled && Config.Commentary > 0 && _me != null;

        private static int Level => Config.Commentary;

        // ------------------------------------------------------------ shots

        private sealed class Shot
        {
            public bool Mine;
            public ushort Id;
            public Punch.PunchType Type;
            public Punch.HandUsed Hand;
            public Punch.Target Target;
            public bool Power, Counter, Southpaw;
            public float ThrownAt, OutcomeAt = -1f;
            public bool Landed, Blocked, Dodged, Missed, Spoken;
            public float VictimHealth;
        }

        private struct Received
        {
            public CollisionZone Zone;
            public DamageType Damage;
            public float At;
        }

        /// <summary>One boxer's combination: punches thrown less than 0.6 s apart. Told in one line once it is over.</summary>
        private sealed class Flurry
        {
            public bool Mine;
            public readonly List<Shot> Shots = new List<Shot>();
            public float LastThrown;
            public float VictimHealth;
        }

        private static readonly List<Shot> Shots = new List<Shot>();
        private static readonly List<Flurry> Flurries = new List<Flurry>();
        private static readonly Flurry[] Open = new Flurry[2];
        private static readonly Dictionary<int, Received> ReceivedHits = new Dictionary<int, Received>();
        private static ushort _myPunchId, _oppPunchId;

        /// <summary>The last punch that landed on each boxer (for the knockdown line): [0] on the player, [1] on the opponent.</summary>
        private static readonly string[] LastHitOn = { "", "" };
        private static readonly float[] LastHitAt = { -10f, -10f };

        // ------------------------------------------------------------ movement and position

        private struct Sample { public float T; public Vector3 Me, Opp; }
        private static readonly List<Sample> Samples = new List<Sample>();
        private static float _nextSample;
        private static readonly int[] MoveKind = new int[2];      // 0 still, 1 in, 2 out, 3 own left, 4 own right
        private static readonly float[] MoveSpokenAt = { -10f, -10f };
        private static readonly float[] StillSince = { 0f, 0f };
        private static readonly int[] RopeState = new int[2], RopeCandidate = new int[2];
        private static readonly float[] RopeCandidateSince = new float[2], TiredSpokenAt = { -100f, -100f };
        private static readonly string[] KnockdownCause = { "", "" };
        private static readonly float[] CornerSpokenAt = { -100f, -100f };
        private static float _settleUntil;
        private static readonly float[] RopeSpokenAt = { -10f, -10f };
        private static bool _inRange, _inClose;
        private static float _rangeSpokenAt = -10f, _closeSpokenAt = -10f;
        private static int _presser = -1;
        private static float _pressureSpokenAt = -100f, _nextPressureCheck;

        // ------------------------------------------------------------ states

        private static readonly BoxerState[] LastState = new BoxerState[2];
        private static readonly bool[] Southpaw = new bool[2], Down = new bool[2], TiredArmed = { true, true };
        private static readonly float[] StunSpokenAt = { -10f, -10f }, DodgeSpokenAt = { -10f, -10f };
        private static int _guard, _guardSeen;
        private static float _guardSince, _guardSpokenAt = -10f;
        private static bool _clinch, _live, _minuteSaid;
        private static float _roundStartAt, _lastLineAt, _lastMyPunchAt = -10f;
        private static int _lullIndex;
        private static readonly float[] RoundScore = new float[2];

        // ------------------------------------------------------------ setup

        internal static void Reset(BoxerCore me, BoxerCore opp, bool enabled, string myName, string oppName)
        {
            _me = me; _opp = opp; _enabled = enabled;
            _myName = myName; _oppName = oppName;
            if (string.Equals(_myName, _oppName, StringComparison.OrdinalIgnoreCase))
            {
                // Mirror match: the corners tell them apart.
                bool red = me.boxerID == BoxerID.BoxerOne;
                _myName = red ? Loc.L("Red", "Rojo") : Loc.L("Blue", "Azul");
                _oppName = red ? Loc.L("Blue", "Azul") : Loc.L("Red", "Rojo");
            }
            Shots.Clear(); Flurries.Clear(); ReceivedHits.Clear(); Samples.Clear();
            _myPunchId = _oppPunchId = 0;
            for (int i = 0; i < 2; i++)
            {
                Open[i] = null; LastHitOn[i] = ""; LastHitAt[i] = -10f;
                MoveKind[i] = 0; MoveSpokenAt[i] = -10f; RopeState[i] = RopeCandidate[i] = 0; RopeSpokenAt[i] = -10f;
                TiredSpokenAt[i] = -100f; KnockdownCause[i] = "";
                LastState[i] = BoxerState.Idle; Down[i] = false; TiredArmed[i] = true;
                StunSpokenAt[i] = DodgeSpokenAt[i] = -10f; RoundScore[i] = 0;
            }
            try { Southpaw[0] = me.isSouthpaw; Southpaw[1] = opp.isSouthpaw; } catch { }
            _inRange = _inClose = false;
            _presser = -1; _guard = _guardSeen = 0;
            _clinch = _live = false;
            _lastLineAt = Time.unscaledTime;
            if (enabled) Log.Info($"Commentator ready (level {Config.Commentary}): {_myName} (player) and {_oppName}");
        }

        internal static void Gone()
        {
            _me = _opp = null;
            _enabled = false;
            Shots.Clear(); Flurries.Clear(); ReceivedHits.Clear(); Samples.Clear();
            Open[0] = Open[1] = null;
        }

        /// <summary>A round went live (not after a knockdown): per-round counters start again.</summary>
        internal static void RoundStart()
        {
            _roundStartAt = Time.unscaledTime;
            _lastLineAt = _roundStartAt;
            _minuteSaid = false;
            RoundScore[0] = RoundScore[1] = 0;
            _presser = -1;
            Samples.Clear();
        }

        private static string N(bool mine) => mine ? _myName : _oppName;
        /// <summary>The boxer is a woman (from the game's boxer profile): pronouns and agreement follow.</summary>
        private static bool Fe(bool mine) => mine ? FightReader.MeFemale : FightReader.OppFemale;
        private static bool BothFemale => FightReader.MeFemale && FightReader.OppFemale;
        private static int Ix(bool mine) => mine ? 0 : 1;
        private static BoxerCore B(bool mine) => mine ? _me : _opp;

        private static void Say(string text, int level)
        {
            if (!Active || Level < level || string.IsNullOrEmpty(text)) return;
            _lastLineAt = Time.unscaledTime;
            Buffers.FightLog.Add(text);
            Speech.Comment(text);
        }

        // ------------------------------------------------------------ events

        internal static void Subscribe(BoxerCore me, BoxerCore opp)
        {
            int ok = 0;
            foreach (bool mine in new[] { true, false })
            {
                var ev = (mine ? me : opp).boxerEvents;
                bool owner = mine;
                ok += Hook(() => ev.onPunchLanded = ev.onPunchLanded + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => OnOutcome(p, owner, 'L'))));
                ok += Hook(() => ev.onPunchBlocked = ev.onPunchBlocked + (Il2CppSystem.Action<CollisionData>)(System.Action<CollisionData>)(c => Safe(() => OnOutcome(c?.punch, !owner, 'B'))));
                ok += Hook(() => ev.onPunchDodged = ev.onPunchDodged + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => OnOutcome(p, !owner, 'D'))));
                ok += Hook(() => ev.onPunchMissed = ev.onPunchMissed + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => OnOutcome(p, owner, 'M'))));
                ok += Hook(() => ev.onPunchReceivedFrom = ev.onPunchReceivedFrom + (Il2CppSystem.Action<CollisionData, BoxerCore>)(System.Action<CollisionData, BoxerCore>)((c, from) => Safe(() => OnReceived(owner, c))));
                ok += Hook(() => ev.onAdrenaline = ev.onAdrenaline + (Il2CppSystem.Action<bool>)(System.Action<bool>)(on => Safe(() => { if (on && _live) Say(Loc.F("{0} gets a burst of adrenaline!", "¡{0} recibe un subidón de adrenalina!", N(owner)), 2); })));
                ok += Hook(() => ev.onFlatFooted = ev.onFlatFooted + (Il2CppSystem.Action<bool>)(System.Action<bool>)(on => Safe(() => { if (on && _live) Say(Loc.G(Fe(owner), "{0} is flat-footed", "{0} se queda clavado", "{0} se queda clavada", N(owner)), 2); })));
                ok += Hook(() => ev.onMouthGuardSpit = ev.onMouthGuardSpit + (Il2CppSystem.Action<Transform>)(System.Action<Transform>)(t => Safe(() => Say(Loc.G(Fe(owner), "{0} loses {his} mouthguard!", "¡A {0} se le sale el protector bucal!", "¡A {0} se le sale el protector bucal!", N(owner)), 1))));
            }
            var oe = opp.boxerEvents;
            ok += Hook(() => oe.onDodge = oe.onDodge + (Il2CppSystem.Action<DodgeDirection>)(System.Action<DodgeDirection>)(d => Safe(() => OnOpponentDodge(d))));
            ok += Hook(() => oe.onSlip = oe.onSlip + (Il2CppSystem.Action<DodgeDirection>)(System.Action<DodgeDirection>)(d => Safe(() => OnOpponentDodge(d))));
            Log.Info($"Commentator subscribed to {ok} boxer events.");
        }

        private static int Hook(Action a)
        {
            try { a(); return 1; }
            catch (Exception ex) { Log.Warn("Commentator event subscription failed: " + ex.Message); return 0; }
        }

        private static void Safe(Action a)
        {
            try { a(); } catch (Exception ex) { Log.Debug("Commentator handler failed: " + ex.Message); }
        }

        /// <summary>Whose punch it is: the boxer whose current punch is this object, else the event's usual owner.</summary>
        private static bool AttackerIsMe(Punch p, bool fallback)
        {
            try
            {
                if (p != null)
                {
                    var mp = _me.punchThrown; var op = _opp.punchThrown;
                    if (mp != null && mp.Pointer == p.Pointer) return true;
                    if (op != null && op.Pointer == p.Pointer) return false;
                }
            }
            catch { }
            return fallback;
        }

        private static Shot Find(bool mine, ushort id)
        {
            for (int i = Shots.Count - 1; i >= 0; i--)
                if (Shots[i].Mine == mine && Shots[i].Id == id) return Shots[i];
            return null;
        }

        private static Shot Record(bool mine, Punch p)
        {
            var s = new Shot
            {
                Mine = mine, Id = p.id, Type = p.punchType, Hand = p.handUsed, Target = p.target,
                Power = p.powerPunch, Counter = p.counter, Southpaw = p.southpaw, ThrownAt = Time.unscaledTime,
                VictimHealth = FightReader.HealthPct(B(!mine)),
            };
            Shots.Add(s);
            int i = Ix(mine);
            var f = Open[i];
            if (f == null || s.ThrownAt - f.LastThrown > 0.6f)
            {
                f = new Flurry { Mine = mine, VictimHealth = s.VictimHealth };
                Open[i] = f;
                Flurries.Add(f);
            }
            f.Shots.Add(s);
            f.LastThrown = s.ThrownAt;
            return s;
        }

        private static void OnOutcome(Punch p, bool fallbackAttackerMine, char what)
        {
            if (!Active || p == null) return;
            bool mine = AttackerIsMe(p, fallbackAttackerMine);
            if (p.punchType == Punch.PunchType.Illegal) return; // the foul reader speaks those
            var s = Find(mine, p.id) ?? Record(mine, p);
            if (s.Spoken) return;
            switch (what)
            {
                case 'L': s.Landed = true; s.Counter |= p.counter; break;
                case 'B': s.Blocked = true; break;
                case 'D': s.Dodged = true; break;
                default: s.Missed = true; break;
            }
            if (s.OutcomeAt < 0) s.OutcomeAt = Time.unscaledTime;
            if (Config.Debug) Log.Debug($"Commentator outcome {what} for {(mine ? "player" : "opponent")} punch {p.id} {p.punchType}");
        }

        private static void OnReceived(bool victimMine, CollisionData c)
        {
            if (!Active || c == null) return;
            var p = c.punch;
            if (p == null) return;
            var t = c.target;
            ReceivedHits[(victimMine ? 1 << 16 : 0) | p.id] = new Received { Zone = t.zone, Damage = t.damage, At = Time.unscaledTime };
        }

        private static void OnOpponentDodge(DodgeDirection d)
        {
            if (!Active || !_live) return;
            float now = Time.unscaledTime;
            // A dodge of the player's punch is told with the punch.
            if (now - _lastMyPunchAt < 0.8f || now - DodgeSpokenAt[1] < 1.5f) return;
            DodgeSpokenAt[1] = now;
            // The opponent faces the player: their left is the player's right.
            string s = d switch
            {
                DodgeDirection.Left or DodgeDirection.InLeft => Loc.F("{0} slips to your right", "{0} se desliza hacia tu derecha", _oppName),
                DodgeDirection.Right or DodgeDirection.InRight => Loc.F("{0} slips to your left", "{0} se desliza hacia tu izquierda", _oppName),
                _ => Loc.F("{0} ducks", "{0} se agacha", _oppName),
            };
            Say(s, 3);
        }

        // ------------------------------------------------------------ words

        /// <summary>"left hook", "jab", "straight right", "power right uppercut".</summary>
        private static string PunchName(Shot s)
        {
            bool left = s.Hand == Punch.HandUsed.Left;
            bool lead = s.Southpaw ? !left : left;
            string n = s.Type switch
            {
                Punch.PunchType.Jab => lead ? Loc.L("jab", "jab") : left ? Loc.L("straight left", "recto de izquierda") : Loc.L("straight right", "recto de derecha"),
                Punch.PunchType.Hook => left ? Loc.L("left hook", "gancho de izquierda") : Loc.L("right hook", "gancho de derecha"),
                Punch.PunchType.Uppercut => left ? Loc.L("left uppercut", "uppercut de izquierda") : Loc.L("right uppercut", "uppercut de derecha"),
                Punch.PunchType.Clinch => Loc.L("short punch inside", "golpe corto en el cuerpo a cuerpo"),
                _ => Loc.L("punch", "golpe"),
            };
            if (s.Power) n = Loc.F("power {0}", "{0} potente", n);
            return n;
        }

        /// <summary>The punch with where it went: the exact spot when it landed, otherwise "to the body" for body shots.</summary>
        private static string PunchWithTarget(Shot s, Received? hit)
        {
            string n = PunchName(s);
            bool vf = Fe(!s.Mine);
            if (hit.HasValue)
            {
                switch (hit.Value.Zone)
                {
                    case CollisionZone.Chin: return Loc.G(vf, "{0} to {his} chin", "{0} al mentón", "{0} al mentón", n);
                    case CollisionZone.Nose: return Loc.G(vf, "{0} on {his} nose", "{0} en la nariz", "{0} en la nariz", n);
                    case CollisionZone.LeftTemple: case CollisionZone.RightTemple: return Loc.G(vf, "{0} to {his} temple", "{0} a la sien", "{0} a la sien", n);
                    case CollisionZone.LeftEye: case CollisionZone.RightEye: return Loc.G(vf, "{0} to {his} eye", "{0} al ojo", "{0} al ojo", n);
                    case CollisionZone.Stomach: return Loc.G(vf, "{0} to {his} stomach", "{0} al estómago", "{0} al estómago", n);
                    case CollisionZone.LeftLoin: case CollisionZone.RightLoin: return Loc.G(vf, "{0} to {his} ribs", "{0} a las costillas", "{0} a las costillas", n);
                    case CollisionZone.Diaphragm: return Loc.F("{0} to the solar plexus", "{0} al plexo solar", n);
                    case CollisionZone.LeftBody: case CollisionZone.CenterBody: case CollisionZone.RightBody: return Loc.F("{0} to the body", "{0} al cuerpo", n);
                    case CollisionZone.LeftShoulder: case CollisionZone.RightShoulder: case CollisionZone.LeftArm: case CollisionZone.RightArm:
                    case CollisionZone.LeftForeArm: case CollisionZone.RightForeArm: case CollisionZone.LeftHand: case CollisionZone.RightHand:
                        return Loc.G(vf, "{0} onto {his} gloves", "{0} en los guantes", "{0} en los guantes", n);
                    case CollisionZone.LeftHead: case CollisionZone.CenterHead: case CollisionZone.RightHead: return Loc.F("{0} to the head", "{0} a la cabeza", n);
                }
            }
            return s.Target == Punch.Target.Body && s.Type != Punch.PunchType.Clinch ? Loc.F("{0} to the body", "{0} al cuerpo", n) : n;
        }

        // ------------------------------------------------------------ per frame

        internal static void Tick(float now, bool live, bool clinch)
        {
            if (!Active) return;
            bool paused = Time.timeScale < 0.01f;
            bool wasLive = _live;
            _live = live && !paused;
            if (_live && !wasLive)
            {
                // The round (re)starts: the game moves the boxers back into place, which is not footwork.
                _settleUntil = now + 2.5f;
                Samples.Clear();
            }
            PollDowns();
            if (!_live)
            {
                _clinch = clinch;
                // Punches still in the air when the action stops are not told after the bell.
                if (Flurries.Count > 0 || Shots.Count > 0) { Flurries.Clear(); Shots.Clear(); Open[0] = Open[1] = null; }
                return;
            }
            PollPunches(now);
            ResolveShots(now);
            Vector3 mp = _me.GetPosition(), op = _opp.GetPosition();
            Sampling(now, mp, op);
            if (now - _roundStartAt < 3f || now < _settleUntil) Settle(mp, op);
            else
            {
                Range(now, mp, op);
                Movement(now, mp, op);
                Ropes(now, mp, op);
                Pressure(now);
            }
            States(now);
            Guard(now);
            Clinch(clinch);
            Conditions();
            Clock();
            Lull(now, mp, op);
        }

        private static void PollPunches(float now)
        {
            foreach (bool mine in new[] { true, false })
            {
                var p = B(mine).punchThrown;
                if (p == null) continue;
                ushort id = p.id;
                if (id == (mine ? _myPunchId : _oppPunchId)) continue;
                if (mine) _myPunchId = id; else _oppPunchId = id;
                if (p.IsEmpty() || p.punchType == Punch.PunchType.None || p.punchType == Punch.PunchType.Illegal) continue;
                if (mine) _lastMyPunchAt = now;
                if (p.feint) { Say(Loc.F("{0} feints", "{0} amaga", N(mine)), 3); continue; }
                if (Find(mine, id) == null) Record(mine, p);
            }
        }

        private static void ResolveShots(float now)
        {
            // No outcome within 1.2 s: the punch missed.
            foreach (var s in Shots)
                if (s.OutcomeAt < 0 && now - s.ThrownAt > 1.2f) { s.Missed = true; s.OutcomeAt = now - 1f; }
            // A combination is over once its boxer has thrown nothing for half a second and every punch has an
            // outcome (each outcome waits 60 ms for the hit details and a competing outcome).
            for (int i = 0; i < Flurries.Count; i++)
            {
                var f = Flurries[i];
                if (now - f.LastThrown < 0.5f) continue;
                bool done = true;
                foreach (var s in f.Shots) if (s.OutcomeAt < 0 || now - s.OutcomeAt < 0.06f) { done = false; break; }
                if (!done) continue;
                Flurries.RemoveAt(i--);
                if (Open[Ix(f.Mine)] == f) Open[Ix(f.Mine)] = null;
                foreach (var s in f.Shots) s.Spoken = true;
                Tell(f, now);
            }
            for (int i = 0; i < Shots.Count; i++)
                if (Shots[i].Spoken && now - Shots[i].ThrownAt > 4f) Shots.RemoveAt(i--);
            if (ReceivedHits.Count > 40) ReceivedHits.Clear();
        }

        private static Received? HitOf(Shot s, float now) =>
            ReceivedHits.TryGetValue((s.Mine ? 0 : 1 << 16) | s.Id, out var r) && now - r.At < 3f ? r : (Received?)null;

        /// <summary>The line for one combination (or a single punch).</summary>
        private static void Tell(Flurry f, float now)
        {
            bool mine = f.Mine;
            string a = N(mine), v = N(!mine);
            int ia = Ix(mine), iv = Ix(!mine);
            int n = f.Shots.Count, landed = 0, blocked = 0;
            Shot best = null;
            bool bestBig = false;
            float drop = f.VictimHealth - FightReader.HealthPct(B(!mine));
            foreach (var s in f.Shots)
            {
                if (s.Blocked) { blocked++; continue; }
                if (!s.Landed) continue;
                landed++;
                var hit = HitOf(s, now);
                bool critical = hit.HasValue && hit.Value.Damage == DamageType.Critical;
                bool big = critical && (s.Power || s.Counter);
                RoundScore[ia] += 1f + (s.Power ? 0.5f : 0f) + (big ? 1.5f : 0f);
                LastHitOn[iv] = Loc.F("the {0} from {1}", "{1}, con un {0}", PunchWithTarget(s, hit), a);
                LastHitAt[iv] = now;
                // The punch worth naming: a big one first, then a power punch or a counter, then the last that landed.
                int rank = big ? 3 : s.Power || s.Counter ? 2 : 1;
                int bestRank = best == null ? 0 : bestBig ? 3 : best.Power || best.Counter ? 2 : 1;
                if (rank >= bestRank) { best = s; bestBig = big; }
            }
            if (drop >= 15f && landed > 0) { bestBig = true; RoundScore[ia] += 1.5f; }

            if (n == 1)
            {
                var s = f.Shots[0];
                if (s.Blocked) Say(Loc.F("{0} blocks the {1}", "{0} bloquea el {1}", v, PunchWithTarget(s, null)), 2);
                else if (s.Landed)
                {
                    string what = PunchWithTarget(s, HitOf(s, now));
                    if (s.Counter) Say(bestBig ? Loc.F("Big counter from {0}, a {1}!", "¡Gran contragolpe de {0}, un {1}!", a, what)
                                               : Loc.F("{0} counters with a {1}", "{0} contragolpea con un {1}", a, what), bestBig ? 1 : 2);
                    else if (bestBig) Say(Loc.F("{0} lands a huge {1}!", "¡{0} conecta un tremendo {1}!", a, what), 1);
                    else Say(Loc.F("{0} lands a {1}", "{0} conecta un {1}", a, what), 2);
                }
                else if (s.Dodged) Say(Loc.F("{0} slips the {1}", "{0} esquiva el {1}", v, PunchWithTarget(s, null)), 2);
                else Say(Loc.F("{0} misses with a {1}", "{0} falla un {1}", a, PunchWithTarget(s, null)), s.Power ? 2 : 3);
                return;
            }

            string line;
            int level;
            if (landed == 0)
            {
                line = blocked == n ? Loc.F("{0}, {1} punches, all blocked", "{0}, {1} golpes, todos bloqueados", a, n)
                                    : Loc.F("{0}, {1} punches, nothing lands", "{0}, {1} golpes, ninguno conecta", a, n);
                level = 2;
            }
            else
            {
                string what = PunchWithTarget(best, HitOf(best, now));
                if (best.Counter) what = Loc.F("counter {0}", "contragolpe con {0}", what);
                line = landed == n
                    ? (bestBig ? Loc.F("{0}, {1} punches, all land, a huge {2}!", "¡{0}, {1} golpes, todos conectan, un tremendo {2}!", a, n, what)
                               : Loc.F("{0}, {1} punches, all land, {2}", "{0}, {1} golpes, todos conectan, {2}", a, n, what))
                    : landed == 1
                    ? (bestBig ? Loc.F("{0}, {1} punches, one lands, a huge {2}!", "¡{0}, {1} golpes, conecta uno, un tremendo {2}!", a, n, what)
                               : Loc.F("{0}, {1} punches, one lands, {2}", "{0}, {1} golpes, conecta uno, {2}", a, n, what))
                    : (bestBig ? Loc.F("{0}, {1} punches, {2} land, a huge {3}!", "¡{0}, {1} golpes, conectan {2}, un tremendo {3}!", a, n, landed, what)
                               : Loc.F("{0}, {1} punches, {2} land, {3}", "{0}, {1} golpes, conectan {2}, {3}", a, n, landed, what));
                // Big moments only: the huge shots (the hit cues already tell every punch that lands).
                level = bestBig ? 1 : 2;
            }
            // Everything: the whole combination, punch by punch.
            if (Level >= 3)
            {
                var names = new List<string>();
                foreach (var s in f.Shots) names.Add(PunchName(s));
                line += ". " + string.Join(", ", names);
            }
            Say(line, level);
        }

        // ------------------------------------------------------------ movement

        private static void Sampling(float now, Vector3 mp, Vector3 op)
        {
            if (now < _nextSample) return;
            _nextSample = now + 0.1f;
            Samples.Add(new Sample { T = now, Me = Flat(mp), Opp = Flat(op) });
            while (Samples.Count > 0 && now - Samples[0].T > 9f) Samples.RemoveAt(0);
        }

        private static bool SampleAgo(float now, float ago, out Sample s)
        {
            s = default;
            for (int i = Samples.Count - 1; i >= 0; i--)
                if (now - Samples[i].T >= ago) { s = Samples[i]; return true; }
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>How a boxer moved over the last <paramref name="window"/> seconds: toward the other (radial) and to their own right (lateral).</summary>
        private static bool Motion(float now, bool mine, float window, Vector3 mp, Vector3 op, out float radial, out float lateral)
        {
            radial = lateral = 0;
            if (!SampleAgo(now, window, out var s)) return false;
            Vector3 from = mine ? s.Me : s.Opp, other = mine ? s.Opp : s.Me;
            Vector3 delta = Flat(mine ? mp : op) - from;
            Vector3 u = (other - from).normalized;
            if (u.sqrMagnitude < 0.5f) return false;
            Vector3 right = new Vector3(u.z, 0, -u.x);
            radial = Vector3.Dot(delta, u);
            lateral = Vector3.Dot(delta, right);
            return true;
        }

        private static void Movement(float now, Vector3 mp, Vector3 op)
        {
            if (_clinch) return;
            foreach (bool mine in new[] { true, false })
            {
                int i = Ix(mine);
                if (!Motion(now, mine, 0.7f, mp, op, out float rad, out float lat)) continue;
                float mag = Mathf.Sqrt(rad * rad + lat * lat);
                int kind = mag < 0.4f ? 0 : rad > 0.6f * mag ? 1 : rad < -0.6f * mag ? 2 : lat < 0 ? 3 : 4;
                if (kind == 0)
                {
                    if (MoveKind[i] != 0 && now - StillSince[i] > 0.6f) MoveKind[i] = 0;
                    continue;
                }
                StillSince[i] = now;
                bool punching = false;
                try { punching = B(mine).boxerState == BoxerState.Punching; } catch { }
                if (kind == MoveKind[i] || punching || now - MoveSpokenAt[i] < 2f) continue;
                MoveKind[i] = kind;
                MoveSpokenAt[i] = now;
                string n = N(mine);
                string s = kind switch
                {
                    1 => Loc.F("{0} steps in", "{0} avanza", n),
                    2 => Loc.F("{0} backs away", "{0} retrocede", n),
                    // The opponent faces the player: their left is the player's right.
                    3 => mine ? Loc.G(Fe(true), "{0} circles to {his} left", "{0} gira a su izquierda", "{0} gira a su izquierda", n) : Loc.F("{0} circles to your right", "{0} gira hacia tu derecha", n),
                    _ => mine ? Loc.G(Fe(true), "{0} circles to {his} right", "{0} gira a su derecha", "{0} gira a su derecha", n) : Loc.F("{0} circles to your left", "{0} gira hacia tu izquierda", n),
                };
                Say(s, mine ? 3 : 2);
            }
        }

        /// <summary>Who closed or opened the gap: the boxer who moved more toward (or away from) the other in the last half second.</summary>
        private static bool Mover(float now, Vector3 mp, Vector3 op, bool closing)
        {
            Motion(now, true, 0.5f, mp, op, out float rm, out _);
            Motion(now, false, 0.5f, mp, op, out float ro, out _);
            return closing ? rm >= ro : rm <= ro;
        }

        /// <summary>Takes in the positions without telling anything (round start, after a knockdown).</summary>
        private static void Settle(Vector3 mp, Vector3 op)
        {
            float d = (Flat(op) - Flat(mp)).magnitude;
            _inRange = d < 1.6f;
            _inClose = d < 0.95f;
            if (!FightReader.RingKnown) return;
            RopeState[0] = RopeCandidate[0] = FightReader.RopeStateAt(mp, RopeState[0]);
            RopeState[1] = RopeCandidate[1] = FightReader.RopeStateAt(op, RopeState[1]);
            MoveKind[0] = MoveKind[1] = 0;
        }

        private static void Range(float now, Vector3 mp, Vector3 op)
        {
            float d = (Flat(op) - Flat(mp)).magnitude;
            bool inRange = _inRange ? d < 1.75f : d < 1.5f;
            bool inClose = _inClose ? d < 1.05f : d < 0.9f;
            if (inRange != _inRange)
            {
                _inRange = inRange;
                if (now - _rangeSpokenAt > 2.5f && !_clinch)
                {
                    _rangeSpokenAt = now;
                    bool who = Mover(now, mp, op, inRange);
                    MoveSpokenAt[Ix(who)] = now;
                    MoveKind[Ix(who)] = inRange ? 1 : 2;
                    Say(inRange ? Loc.F("{0} steps into range", "{0} entra en distancia", N(who))
                                : Loc.F("{0} steps out of range", "{0} sale de distancia", N(who)), 2);
                }
            }
            if (inClose != _inClose)
            {
                _inClose = inClose;
                if (inClose && !_clinch && now - _closeSpokenAt > 15f)
                {
                    _closeSpokenAt = now;
                    Say(Loc.L("In close now", "Ya están en corto"), 2);
                }
            }
        }

        private static void Pressure(float now)
        {
            if (now < _nextPressureCheck || Samples.Count < 40) return;
            _nextPressureCheck = now + 1f;
            // Forward steps over the last 8 seconds.
            float fm = 0, fo = 0;
            for (int i = 1; i < Samples.Count; i++)
            {
                var a = Samples[i - 1]; var b = Samples[i];
                Vector3 u = (a.Opp - a.Me).normalized;
                fm += Mathf.Max(0, Vector3.Dot(b.Me - a.Me, u));
                fo += Mathf.Max(0, Vector3.Dot(b.Opp - a.Opp, -u));
            }
            int presser = fo > 2f && fo > 2.5f * fm ? 1 : fm > 2f && fm > 2.5f * fo ? 0 : -1;
            if (presser < 0 || presser == _presser || now - _pressureSpokenAt < 15f) return;
            _presser = presser;
            _pressureSpokenAt = now;
            bool mine = presser == 0;
            Say(Loc.F("{0} is pressing forward, {1} on the back foot", "{0} presiona, {1} retrocede", N(mine), N(!mine)), 2);
        }

        private static string CornerName(Vector3 p)
        {
            try
            {
                var red = _me.boxerID == BoxerID.BoxerOne ? _me : _opp;
                var blue = red == _me ? _opp : _me;
                Vector3 f = Flat(p);
                float dr = (Flat(red.boxersCorner) - f).magnitude, db = (Flat(blue.boxersCorner) - f).magnitude;
                float dn = Mathf.Min((Flat(red.neutralCorner) - f).magnitude, (Flat(blue.neutralCorner) - f).magnitude);
                if (dr <= db && dr <= dn) return Loc.L("red corner", "esquina roja");
                if (db <= dn) return Loc.L("blue corner", "esquina azul");
                return Loc.L("neutral corner", "esquina neutral");
            }
            catch { return Loc.L("corner", "esquina"); }
        }

        private static void Ropes(float now, Vector3 mp, Vector3 op)
        {
            if (!FightReader.RingKnown) return;
            foreach (bool mine in new[] { true, false })
            {
                int i = Ix(mine);
                Vector3 p = mine ? mp : op;
                int st = FightReader.RopeStateAt(p, RopeState[i]);
                if (st != RopeCandidate[i]) { RopeCandidate[i] = st; RopeCandidateSince[i] = now; }
                if (st == RopeState[i] || now - RopeCandidateSince[i] < 0.6f) continue;
                int was = RopeState[i];
                RopeState[i] = st;
                if (_clinch || now - RopeSpokenAt[i] < 2.5f) continue;
                if (st == 2 && was == 1 && now - CornerSpokenAt[i] < 10f) continue;
                if (st == 2) CornerSpokenAt[i] = now;
                RopeSpokenAt[i] = now;
                string v = N(mine), a = N(!mine);
                // The other boxer drove them there when they moved toward them in the last second.
                Motion(now, !mine, 1f, mp, op, out float pushed, out _);
                bool driven = pushed > 0.5f;
                string s;
                if (st == 2) s = driven ? Loc.F("{0} traps {1} in the {2}", "{0} encierra a {1} en la {2}", a, v, CornerName(p))
                                        : Loc.F("{0} is in the {1}", "{0} está en la {1}", v, CornerName(p));
                else if (st == 1 && was == 0) s = driven ? Loc.F("{0} backs {1} onto the ropes", "{0} lleva a {1} contra las cuerdas", a, v)
                                                         : Loc.F("{0} is on the ropes", "{0} está contra las cuerdas", v);
                else if (st == 0) s = was == 2 ? Loc.F("{0} escapes the corner", "{0} escapa de la esquina", v)
                                               : Loc.F("{0} gets off the ropes", "{0} sale de las cuerdas", v);
                else continue; // corner to ropes: still trapped along the ropes
                Say(s, 2);
            }
        }

        // ------------------------------------------------------------ states

        private static void States(float now)
        {
            foreach (bool mine in new[] { true, false })
            {
                int i = Ix(mine);
                var b = B(mine);
                BoxerState st;
                bool sp;
                try { st = b.boxerState; sp = b.isSouthpaw; } catch { continue; }
                if (st != LastState[i])
                {
                    string n = N(mine), o = N(!mine);
                    switch (st)
                    {
                        case BoxerState.Taunting: Say(Loc.F("{0} taunts {1}!", "¡{0} provoca a {1}!", n, o), 2); break;
                        case BoxerState.Push: Say(Loc.F("{0} shoves {1} away", "{0} empuja a {1}", n, o), 2); break;
                        case BoxerState.Stunned:
                            // A hit reaction, frequent in exchanges: play by play only (dazed is the real trouble, with its own cue).
                            if (now - StunSpokenAt[i] > 4f) { StunSpokenAt[i] = now; Say(Loc.G(Fe(mine), "{0} is stunned!", "¡{0} está aturdido!", "¡{0} está aturdida!", n), 2); }
                            break;
                    }
                    LastState[i] = st;
                }
                if (sp != Southpaw[i])
                {
                    Southpaw[i] = sp;
                    Say(sp ? Loc.F("{0} switches to southpaw", "{0} cambia a guardia zurda", N(mine)) : Loc.F("{0} switches to orthodox", "{0} cambia a guardia diestra", N(mine)), 2);
                }
            }
        }

        private static void Guard(float now)
        {
            int g;
            try { g = _opp.isBlockingHigh ? 1 : _opp.isBlockingLow ? 2 : _opp.isBlocking ? 1 : 0; } catch { return; }
            if (g != _guardSeen) { _guardSeen = g; _guardSince = now; }
            // The AI's block flags flicker between punches: a guard counts once it has held for 0.4 s.
            if (g == _guard || now - _guardSince < 0.4f) return;
            _guard = g;
            if (now - _guardSpokenAt < 2f) return;
            _guardSpokenAt = now;
            Say(g == 1 ? Loc.F("{0} covers up high", "{0} se cubre arriba", _oppName)
                : g == 2 ? Loc.G(Fe(false), "{0} protects {his} body", "{0} protege el cuerpo", "{0} protege el cuerpo", _oppName)
                : Loc.G(Fe(false), "{0} drops {his} hands", "{0} baja las manos", "{0} baja las manos", _oppName), 3);
        }

        private static void Clinch(bool clinch)
        {
            if (clinch == _clinch) return;
            _clinch = clinch;
            Say(clinch ? Loc.F("{0} and {1} clinch", "{0} y {1} se abrazan", _myName, _oppName) : Loc.L("They break", "Se separan"), 2);
        }

        private static void Conditions()
        {
            foreach (bool mine in new[] { true, false })
            {
                int i = Ix(mine);
                float sta = FightReader.Pct(B(mine).boxerStamina);
                if (TiredArmed[i] && sta < 40f && Time.unscaledTime - TiredSpokenAt[i] > 40f)
                {
                    TiredArmed[i] = false;
                    TiredSpokenAt[i] = Time.unscaledTime;
                    Say(Loc.F("{0} is starting to tire", "{0} empieza a cansarse", N(mine)), 2);
                }
                else if (sta > 65f) TiredArmed[i] = true;
            }
        }

        /// <summary>Knockdowns and getting up, by the boxers' own flags (works in any state).</summary>
        private static void PollDowns()
        {
            foreach (bool mine in new[] { true, false })
            {
                int i = Ix(mine);
                bool d;
                try { d = B(mine).knockedDown; } catch { continue; }
                if (d == Down[i]) continue;
                Down[i] = d;
                if (d)
                {
                    RoundScore[Ix(!mine)] += 5f;
                    KnockdownCause[i] = Time.unscaledTime - LastHitAt[i] < 4f ? LastHitOn[i] : "";
                }
                else Say(Loc.G(Fe(mine), "{0} is back on {his} feet!", "¡{0} se levanta!", "¡{0} se levanta!", N(mine)), 1);
            }
        }

        private static void Clock()
        {
            if (_minuteSaid) return;
            int left = FightReader.SecondsLeft();
            if (left == 60 && Time.unscaledTime - _roundStartAt > 10f)
            {
                _minuteSaid = true;
                Say(Loc.L("One minute left in the round", "Queda un minuto del asalto"), 2);
            }
        }

        // ------------------------------------------------------------ colour

        private static string Place(bool mine, Vector3 p)
        {
            string n = N(mine);
            int st = FightReader.RingKnown ? FightReader.RopeStateAt(p, -1) : 0;
            if (st == 2) return Loc.F("{0} in the {1}", "{0} en la {1}", n, CornerName(p));
            if (st == 1) return Loc.F("{0} on the ropes", "{0} en las cuerdas", n);
            if (FightReader.NearCentre(p)) return Loc.F("{0} in the centre of the ring", "{0} en el centro del ring", n);
            return Loc.F("{0} near the {1}", "{0} cerca de la {1}", n, CornerName(p));
        }

        /// <summary>After seven quiet seconds: where they are, who is winning the round, how they look, the distance.</summary>
        private static void Lull(float now, Vector3 mp, Vector3 op)
        {
            if (_clinch || now - _lastLineAt < 7f || now - _roundStartAt < 6f || Level < 2) return;
            for (int tries = 0; tries < 4; tries++)
            {
                string s = (_lullIndex++ % 4) switch
                {
                    0 => Place(true, mp) + ", " + Place(false, op),
                    1 => RoundStory(),
                    2 => Looks(),
                    _ => (Flat(op) - Flat(mp)).magnitude > 2.4f ? Loc.G(BothFemale, "Both measuring each other at long range", "Los dos se estudian a larga distancia", "Las dos se estudian a larga distancia") : "",
                };
                if (s.Length == 0) continue;
                Say(s, 2);
                return;
            }
            _lastLineAt = now;
        }

        private static string RoundStory()
        {
            int ml = FightReader.MyLandedThisRound, ol = FightReader.OppLandedThisRound;
            if (ml + ol < 3) return "";
            float d = RoundScore[0] - RoundScore[1];
            if (Mathf.Abs(d) < 2f) return Loc.F("Even round so far, {0} landed to {1}", "Asalto igualado, {0} conectados contra {1}", ml, ol);
            bool mine = d > 0;
            int a = mine ? ml : ol, b = mine ? ol : ml;
            return Mathf.Abs(d) >= 6f ? Loc.F("{0} winning the round clearly, {1} landed to {2}", "{0} domina el asalto, {1} conectados contra {2}", N(mine), a, b)
                                      : Loc.F("{0} edging the round, {1} landed to {2}", "{0} gana el asalto por poco, {1} conectados contra {2}", N(mine), a, b);
        }

        private static string Looks()
        {
            float ms = FightReader.Pct(_me.boxerStamina), os = FightReader.Pct(_opp.boxerStamina);
            float mh = FightReader.MaxHealthPct(_me), oh = FightReader.MaxHealthPct(_opp);
            if (oh < 60f && oh <= mh) return Loc.F("{0} has taken a lot of punishment", "{0} ha recibido mucho castigo", _oppName);
            if (mh < 60f) return Loc.F("{0} has taken a lot of punishment", "{0} ha recibido mucho castigo", _myName);
            if (os < 50f && os <= ms) return Loc.G(Fe(false), "{0} looks tired", "{0} se ve cansado", "{0} se ve cansada", _oppName);
            if (ms < 50f) return Loc.G(Fe(true), "{0} looks tired", "{0} se ve cansado", "{0} se ve cansada", _myName);
            if (ms > 80f && os > 80f) return Loc.G(BothFemale, "Both still look fresh", "Los dos se ven frescos", "Las dos se ven frescas");
            return "";
        }

        // ------------------------------------------------------------ for the fight reader

        /// <summary>The knockdown call with the punch that did it, or "" when there is none to tell.</summary>
        internal static string KnockdownLine(bool meDown)
        {
            if (!Active) return "";
            int i = meDown ? 0 : 1;
            string cause = KnockdownCause[i].Length > 0 ? KnockdownCause[i] : Time.unscaledTime - LastHitAt[i] < 4f ? LastHitOn[i] : "";
            bool known = cause.Length > 0;
            if (meDown) return known ? Loc.F("You are down! {0}.", "¡Estás en la lona! {0}.", Cap(cause)) : "";
            return known ? Loc.G(Fe(false), "Down goes {0}! {1} put {him} there.", "¡{0} cae a la lona! Lo tumbó {1}.", "¡{0} cae a la lona! La tumbó {1}.", _oppName, Cap(cause))
                         : Loc.F("Down goes {0}!", "¡{0} cae a la lona!", _oppName);
        }

        private static string Cap(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s.Substring(1) : s;

        /// <summary>A one-line verdict on the round that just ended ("Close round, Ali just ahead."), or "".</summary>
        internal static string RoundVerdict()
        {
            if (!Active) return "";
            float d = RoundScore[0] - RoundScore[1];
            if (RoundScore[0] + RoundScore[1] < 2f || Mathf.Abs(d) < 1.5f) return Loc.L("Even round.", "Asalto igualado.");
            bool mine = d > 0;
            return Mathf.Abs(d) >= 6f ? Loc.F("Clear round for {0}.", "Asalto claro para {0}.", N(mine))
                                      : Loc.F("Close round, {0} just ahead.", "Asalto cerrado, {0} por delante por poco.", N(mine));
        }
    }
}
