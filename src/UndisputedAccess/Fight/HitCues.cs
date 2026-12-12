using System;
using System.Collections.Generic;
using Il2CppSCI.Undisputed.Fight;
using Il2CppSCI.Undisputed.Fight.Boxer;
using UndisputedAccess.Audio;
using UndisputedAccess.Core;
using UnityEngine;
using CollisionData = Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionData;
using CollisionZone = Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.CollisionZone;
using DamageType = Il2CppSCI.Undisputed.PhysicsSystems.PunchTarget.DamageType;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// What became of every punch, as sound, so the commentary can stay quiet:
    /// - your punch landed: a crisp snap (land_&lt;zone&gt;), pitched by where it hit (head, face, chest, ribs, stomach),
    ///   panned to that side of the opponent (their left is your right);
    /// - you were hit: an electric zap (taken_&lt;zone&gt;), pitched the same way, on your side that was hit;
    /// - blocks: a muffled snap when they block you (blocked_head/body), a metal clang when you block them
    ///   (you_blocked_head/body); dodges: a whoosh past you (you_dodged); your miss: a soft swish (whiff);
    /// - accents: a rising or falling zip for a counter, a deep blast for a critical power shot.
    /// One outcome per punch (the game fires several events for one punch: the first one wins).
    /// Events: onPunchReceivedFrom on the boxer hit (with the zone), onPunchBlocked on the blocker, onPunchDodged on the
    /// dodger, onPunchMissed and onPunchLanded on the thrower (landed without a zone within 80 ms: the punch's target).
    /// </summary>
    internal static class HitCues
    {
        private static BoxerCore _me, _opp;
        private static readonly Dictionary<int, float> Done = new Dictionary<int, float>();
        private struct Pending { public bool Mine; public ushort Id; public bool Body, Power; public float At; }
        private static readonly List<Pending> Fallback = new List<Pending>();

        /// <summary>Punches are flying until then: the locator and the guard cues keep quiet.</summary>
        internal static float ExchangeUntil;

        internal static void Exchange() => ExchangeUntil = Time.unscaledTime + 0.9f;

        internal static void Reset(BoxerCore me, BoxerCore opp)
        {
            _me = me; _opp = opp;
            Done.Clear(); Fallback.Clear();
            ExchangeUntil = 0;
        }

        private static int Key(bool attackerMine, ushort id) => (attackerMine ? 1 << 16 : 0) | id;

        /// <summary>True the first time an outcome is told for this punch (within a second).</summary>
        private static bool Claim(bool attackerMine, ushort id)
        {
            float now = Time.unscaledTime;
            int k = Key(attackerMine, id);
            if (Done.TryGetValue(k, out float at) && now - at < 1f) return false;
            Done[k] = now;
            Exchange();
            return true;
        }

        internal static void Subscribe(BoxerCore me, BoxerCore opp)
        {
            int ok = 0;
            foreach (bool mine in new[] { true, false })
            {
                var ev = (mine ? me : opp).boxerEvents;
                bool owner = mine;
                ok += Hook(() => ev.onPunchReceivedFrom = ev.onPunchReceivedFrom + (Il2CppSystem.Action<CollisionData, BoxerCore>)(System.Action<CollisionData, BoxerCore>)((c, from) => Safe(() => OnReceived(owner, c))));
                ok += Hook(() => ev.onPunchBlocked = ev.onPunchBlocked + (Il2CppSystem.Action<CollisionData>)(System.Action<CollisionData>)(c => Safe(() => OnBlocked(owner, c?.punch))));
                ok += Hook(() => ev.onPunchDodged = ev.onPunchDodged + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => OnDodged(owner, p))));
                ok += Hook(() => ev.onPunchMissed = ev.onPunchMissed + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => OnMissed(owner, p))));
                ok += Hook(() => ev.onPunchLanded = ev.onPunchLanded + (Il2CppSystem.Action<Punch>)(System.Action<Punch>)(p => Safe(() => OnLanded(owner, p))));
            }
            Log.Info($"Hit cues subscribed to {ok} boxer events.");
        }

        private static int Hook(Action a)
        {
            try { a(); return 1; }
            catch (Exception ex) { Log.Warn("Hit cue subscription failed: " + ex.Message); return 0; }
        }

        private static void Safe(Action a)
        {
            try { if (FightReader.Live) a(); } catch (Exception ex) { Log.Debug("Hit cue handler failed: " + ex.Message); }
        }

        /// <summary>The body part a collision zone belongs to (one of <see cref="Cues.Zones"/>, or "guard" for arms and gloves) and its side (-1 left, +1 right of the boxer hit).</summary>
        internal static string ZoneOf(CollisionZone z, out int side)
        {
            side = 0;
            switch (z)
            {
                case CollisionZone.LeftHead: case CollisionZone.LeftTemple: case CollisionZone.LeftEye: side = -1; return "head";
                case CollisionZone.RightHead: case CollisionZone.RightTemple: case CollisionZone.RightEye: side = 1; return "head";
                case CollisionZone.CenterHead: return "head";
                case CollisionZone.Nose: case CollisionZone.Chin: return "face";
                case CollisionZone.Diaphragm: case CollisionZone.CenterBody: return "chest";
                case CollisionZone.LeftBody: case CollisionZone.LeftLoin: side = -1; return "ribs";
                case CollisionZone.RightBody: case CollisionZone.RightLoin: side = 1; return "ribs";
                case CollisionZone.Stomach: return "stomach";
                case CollisionZone.LeftShoulder: case CollisionZone.LeftArm: case CollisionZone.LeftForeArm: case CollisionZone.LeftHand: side = -1; return "guard";
                default: side = 1; return "guard";
            }
        }

        /// <summary>Pan of a spot on a boxer: on the opponent their left is your right; on you, your left is your left.</summary>
        private static float SidePan(bool onMe, int side) =>
            onMe ? side * 0.45f : Mathf.Clamp(-side * 0.45f + FightReader.OpponentPanPublic() * 0.5f, -1f, 1f);

        private static void OnReceived(bool victimMine, CollisionData c)
        {
            var p = c?.punch;
            if (p == null || p.punchType == Punch.PunchType.Illegal) return;
            bool attackerMine = !victimMine;
            var t = c.target;
            string zone = ZoneOf(t.zone, out int side);
            if (Config.Debug) Log.Debug($"Hit cue: received on {(victimMine ? "player" : "opponent")}, punch {p.id} {p.punchType} {p.target}, zone {t.zone}, damage {t.damage}, force {c.impactForce:F2}");
            if (!Claim(attackerMine, p.id)) return;
            if (zone == "guard") { Blocked(attackerMine, p); return; }
            bool critical = t.damage == DamageType.Critical;
            float gain = t.damage == DamageType.Ignore || t.damage == DamageType.Neutral ? 0.7f : critical ? 1f : 0.85f;
            if (p.powerPunch) gain = Mathf.Min(1f, gain + 0.1f);
            float pan = SidePan(victimMine, side);
            Cues.Play((victimMine ? "taken_" : "land_") + zone, pan, gain);
            if (critical && (p.powerPunch || p.counter)) Cues.Play("big_hit", pan, 0.8f, 0.02f);
        }

        private static void Blocked(bool attackerMine, Punch p)
        {
            string t = p != null && p.target == Punch.Target.Body ? "body" : "head";
            if (attackerMine) Cues.Play("blocked_" + t, FightReader.OpponentPanPublic() * 0.5f, 0.9f);
            else Cues.Play("you_blocked_" + t, HandPan(p) * 0.6f, 0.9f);
        }

        /// <summary>Where the opponent's punch arrives: their left hand on your right.</summary>
        private static float HandPan(Punch p) =>
            p == null ? 0f : p.handUsed == Punch.HandUsed.Left ? 0.55f : p.handUsed == Punch.HandUsed.Right ? -0.55f : 0f;

        private static void OnBlocked(bool blockerMine, Punch p)
        {
            if (p == null || p.punchType == Punch.PunchType.Illegal) return;
            bool attackerMine = Attacker(p, !blockerMine);
            if (!Claim(attackerMine, p.id)) return;
            Blocked(attackerMine, p);
        }

        private static void OnDodged(bool dodgerMine, Punch p)
        {
            if (p == null) return;
            bool attackerMine = Attacker(p, !dodgerMine);
            if (!Claim(attackerMine, p.id)) return;
            // Your punch slipped: the opponent's own dodge whoosh says it (FightReader.OnOpponentDodge).
            if (!attackerMine) Cues.Play("you_dodged", HandPan(p), 0.9f);
        }

        private static void OnMissed(bool throwerMine, Punch p)
        {
            if (p == null || !throwerMine || p.IsEmpty()) return;
            if (!Claim(true, p.id)) return;
            Cues.Play("whiff", FightReader.OpponentPanPublic() * 0.4f, 0.8f);
        }

        private static void OnLanded(bool throwerMine, Punch p)
        {
            if (p == null || p.punchType == Punch.PunchType.Illegal) return;
            bool attackerMine = Attacker(p, throwerMine);
            if (Done.ContainsKey(Key(attackerMine, p.id))) return;
            Fallback.Add(new Pending { Mine = attackerMine, Id = p.id, Body = p.target == Punch.Target.Body, Power = p.powerPunch, At = Time.unscaledTime });
        }

        /// <summary>A counter landed: a crack laid over the hit (yours bright, theirs low).</summary>
        internal static void Counter(bool onMe) => Cues.Play(onMe ? "counter_theirs" : "counter_mine", onMe ? 0f : FightReader.OpponentPanPublic() * 0.5f, 0.85f, 0.05f);

        /// <summary>Whose punch it is: the boxer whose current punch is this object, else the event's usual owner.</summary>
        private static bool Attacker(Punch p, bool fallback)
        {
            try
            {
                var mp = _me?.punchThrown; var op = _opp?.punchThrown;
                if (mp != null && mp.Pointer == p.Pointer) return true;
                if (op != null && op.Pointer == p.Pointer) return false;
            }
            catch { }
            return fallback;
        }

        internal static void Tick(float now)
        {
            for (int i = Fallback.Count - 1; i >= 0; i--)
            {
                var f = Fallback[i];
                if (now - f.At < 0.08f) continue;
                Fallback.RemoveAt(i);
                if (!Claim(f.Mine, f.Id)) continue;
                if (Config.Debug) Log.Debug($"Hit cue: landed without a zone, punch {f.Id}, {(f.Body ? "body" : "head")}");
                string zone = f.Body ? "ribs" : "face";
                Cues.Play((f.Mine ? "land_" : "taken_") + zone, f.Mine ? FightReader.OpponentPanPublic() * 0.5f : 0f, f.Power ? 0.95f : 0.85f);
            }
            if (Done.Count > 64)
            {
                var old = new List<int>();
                foreach (var kv in Done) if (now - kv.Value > 2f) old.Add(kv.Key);
                foreach (int k in old) Done.Remove(k);
            }
        }
    }
}
