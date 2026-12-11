using System.Collections.Generic;
using UndisputedAccess.Core;
using UnityEngine;

namespace UndisputedAccess.Audio
{
    /// <summary>
    /// Cue glossary (F11 next, Shift+F11 previous): says what a cue means, then plays it, at an example position.
    /// Works anywhere, so the cues can be learned before the first fight.
    /// </summary>
    internal static class Glossary
    {
        private struct Entry
        {
            public string Cue, En, Es;
            public float Pan;
        }

        private static readonly List<Entry> Entries = new List<Entry>
        {
            new Entry { Cue = "punch_jab_head", Pan = 0.55f, En = "Opponent's straight to the head, their left hand, arriving on your right", Es = "Recto del rival a la cabeza, su mano izquierda, llega por tu derecha" },
            new Entry { Cue = "punch_jab_body", Pan = -0.55f, En = "Straight to the body, their right hand, on your left: lower pitch", Es = "Recto al cuerpo, su mano derecha, por tu izquierda: más grave" },
            new Entry { Cue = "punch_hook_head", Pan = 0.55f, En = "Hook to the head: the pitch falls", Es = "Gancho a la cabeza: el tono baja" },
            new Entry { Cue = "punch_uppercut_head", Pan = -0.55f, En = "Uppercut to the head: the pitch rises", Es = "Uppercut a la cabeza: el tono sube" },
            new Entry { Cue = "punch_hook_body_power", Pan = 0.55f, En = "Power hook to the body: harsher and louder", Es = "Gancho potente al cuerpo: más áspero y fuerte" },
            new Entry { Cue = "band0", Pan = 0f, En = "Distance: clinch range, the highest tick", Es = "Distancia: clinch, el tic más agudo" },
            new Entry { Cue = "band1", Pan = 0f, En = "Distance: close range", Es = "Distancia: corta" },
            new Entry { Cue = "band2", Pan = 0f, En = "Distance: punching range", Es = "Distancia: de golpeo" },
            new Entry { Cue = "band3", Pan = 0f, En = "Distance: just outside range", Es = "Distancia: justo fuera" },
            new Entry { Cue = "band4", Pan = 0f, En = "Distance: far, the lowest tick", Es = "Distancia: lejos, el tic más grave" },
            new Entry { Cue = "locator16", Pan = 0f, En = "Opponent locator: a tick that repeats faster and louder the closer the opponent is. This one is in front of you", Es = "Localizador del rival: un tic que se repite más rápido y más fuerte cuanto más cerca está el rival. Este está delante de ti" },
            new Entry { Cue = "locator8", Pan = -0.9f, En = "Locator: the opponent is beside you, on your left, middle pitch", Es = "Localizador: el rival está a tu lado, a tu izquierda, tono medio" },
            new Entry { Cue = "locator0", Pan = 0f, En = "Locator: the opponent is behind you, the lowest pitch", Es = "Localizador: el rival está detrás de ti, el tono más grave" },
            new Entry { Cue = "opp_guard_high", Pan = 0f, En = "The opponent raised a high guard: go to the body", Es = "El rival subió la guardia alta: ve al cuerpo" },
            new Entry { Cue = "opp_guard_low", Pan = 0f, En = "The opponent covers the body: go to the head", Es = "El rival cubre el cuerpo: ve a la cabeza" },
            new Entry { Cue = "opp_guard_down", Pan = 0f, En = "The opponent dropped the guard", Es = "El rival bajó la guardia" },
            new Entry { Cue = "opp_dodge", Pan = 0.7f, En = "The opponent slipped or weaved, to your right", Es = "El rival esquivó, hacia tu derecha" },
            new Entry { Cue = "feint", Pan = 0.55f, En = "The opponent feinted: a blip too short to be a punch", Es = "El rival amagó: un pitido demasiado corto para ser un golpe" },
            new Entry { Cue = "hit", Pan = 0f, En = "Your punch landed", Es = "Tu golpe conectó" },
            new Entry { Cue = "blocked", Pan = 0f, En = "Your punch was blocked", Es = "Tu golpe fue bloqueado" },
            new Entry { Cue = "guard_broken", Pan = 0f, En = "Your guard is breaking: block less, move more", Es = "Tu guardia se rompe: bloquea menos, muévete más" },
            new Entry { Cue = "opp_health_low", Pan = 0f, En = "The opponent's health is critical: finish", Es = "La salud del rival es crítica: remata" },
            new Entry { Cue = "rope", Pan = -0.6f, En = "You reached the ropes, on your left", Es = "Llegaste a las cuerdas, a tu izquierda" },
            new Entry { Cue = "corner", Pan = 0f, En = "You are in a corner", Es = "Estás en una esquina" },
            new Entry { Cue = "opp_rope", Pan = 0f, En = "The opponent reached the ropes", Es = "El rival llegó a las cuerdas" },
            new Entry { Cue = "opp_corner", Pan = 0f, En = "The opponent is in a corner", Es = "El rival está en una esquina" },
            new Entry { Cue = "live", Pan = 0f, En = "Round starts", Es = "Empieza el asalto" },
            new Entry { Cue = "over", Pan = 0f, En = "Round ends", Es = "Termina el asalto" },
            new Entry { Cue = "stamina_low", Pan = 0f, En = "Your stamina is low", Es = "Tu resistencia está baja" },
            new Entry { Cue = "health_low", Pan = 0f, En = "Your health is critical", Es = "Tu salud es crítica" },
            new Entry { Cue = "self_hurt", Pan = 0f, En = "You are hurt: defend", Es = "Estás tocado: defiéndete" },
            new Entry { Cue = "opp_hurt", Pan = 0f, En = "The opponent is hurt: attack", Es = "El rival está tocado: ataca" },
            new Entry { Cue = "knockdown", Pan = 0f, En = "Knockdown", Es = "Caída" },
            new Entry { Cue = "clinch", Pan = 0f, En = "Clinch", Es = "Clinch" },
            new Entry { Cue = "counter", Pan = 0f, En = "A counter punch landed", Es = "Entró un contragolpe" },
            new Entry { Cue = "too_far", Pan = 0f, En = "Tutorial: that punch was thrown from too far", Es = "Tutorial: ese golpe se lanzó desde demasiado lejos" },
            new Entry { Cue = "foul_incoming_body", Pan = 0f, En = "The opponent throws a low blow: an alarm-like buzz at body height", Es = "El rival lanza un golpe bajo: un zumbido de alarma a la altura del cuerpo" },
            new Entry { Cue = "foul_incoming_head", Pan = 0f, En = "The opponent throws a headbutt: the same buzz at head height", Es = "El rival lanza un cabezazo: el mismo zumbido a la altura de la cabeza" },
            new Entry { Cue = "foul_mine", Pan = 0f, En = "You threw an illegal blow", Es = "Lanzaste un golpe ilegal" },
            new Entry { Cue = "foul_guarded", Pan = 0f, En = "The foul guard held back a headbutt or low blow; press again quickly to throw it", Es = "La protección contra faltas retuvo un cabezazo o golpe bajo; pulsa otra vez rápido para lanzarlo" },
            new Entry { Cue = "referee_warning", Pan = 0f, En = "The referee gives a warning", Es = "El árbitro da un aviso" },
            new Entry { Cue = "point_deducted", Pan = 0f, En = "A point is deducted", Es = "Se quita un punto" },
            new Entry { Cue = "clinch_timer1", Pan = 0f, En = "Clinch timer: half the time the referee allows", Es = "Tiempo de clinch: la mitad de lo que permite el árbitro" },
            new Entry { Cue = "clinch_timer3", Pan = 0f, En = "Clinch timer: almost out, break the clinch now", Es = "Tiempo de clinch: casi agotado, suelta el clinch ya" },
        };

        private static int _index = -1;
        private static string _pending;
        private static float _pendingPan;
        private static float _playAt;

        internal static void Step(int delta)
        {
            _index = Mathf.Clamp(_index + delta, 0, Entries.Count - 1);
            var e = Entries[_index];
            Speech.Say((_index + 1) + "/" + Entries.Count + ". " + Loc.L(e.En, e.Es));
            // Play after the words, estimated from their length.
            _pending = e.Cue;
            _pendingPan = e.Pan;
            _playAt = Time.unscaledTime + 0.3f + Loc.L(e.En, e.Es).Length * 0.05f;
        }

        internal static void Update()
        {
            if (_pending == null || Time.unscaledTime < _playAt) return;
            bool was = Config.Cues;
            // The glossary plays even when cues are muted in fights.
            if (!was) Config.Cues = true;
            Cues.Play(_pending, _pendingPan, 1f);
            if (!was) Config.Cues = false;
            _pending = null;
        }
    }
}
