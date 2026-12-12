using System;
using System.Collections.Generic;
using System.Linq;
using UndisputedAccess.Audio;
using UndisputedAccess.Core;
using UndisputedAccess.Input;
using UnityEngine;

namespace UndisputedAccess.UI
{
    /// <summary>
    /// The mod's sounds, taught and looked up:
    /// - Sound lessons: each lesson says what a family of sounds means and plays every sound after its words
    ///   (from Speech.BusyUntil). Played by the game's tutorial before the drills they belong to (TutorialCoach), and on
    ///   demand from the mod settings (all lessons in order) or with Shift+F11. While a lesson plays it owns the keys:
    ///   right, down, Enter or A skip ahead; left or up go back; Escape, B or F11 stop.
    /// - Sound glossary (F11, or the mod settings): every sound with its meaning, by lesson. Up and down move through the
    ///   sounds, left and right through the lessons, Enter or A plays the sound again, Space or Y plays this lesson,
    ///   Escape, B or F11 close.
    /// The game gets a neutral controller while either is open (a coach's dialogue waits for the lesson).
    /// </summary>
    internal static class SoundGuide
    {
        private sealed class Step
        {
            public string Text;
            public string[] Cues;
            public float Pan;
            public int Repeat = 1;
        }

        private sealed class Lesson
        {
            public string Id, Title, Intro;
            public readonly List<Step> Steps = new List<Step>();
        }

        // ---------------------------------------------------------------- content

        private static Lesson L(List<Lesson> all, string id, string title, string intro)
        {
            var l = new Lesson { Id = id, Title = title, Intro = intro };
            all.Add(l);
            return l;
        }

        private static void S(Lesson l, string text, float pan, params string[] cues) => l.Steps.Add(new Step { Text = text, Pan = pan, Cues = cues });

        /// <summary>Built each time, in the current language.</summary>
        private static List<Lesson> Build()
        {
            var all = new List<Lesson>();

            var l = L(all, "intro", Loc.L("How the sounds work", "Cómo funcionan los sonidos"),
                Loc.L("The mod tells the fight with sounds, so the speech can stay quiet. None of them is a punch, a voice or the crowd: those are the game's own. Three rules. Where: a sound comes from the side where it happens, your left ear is your boxer's left. Height: a high sound is high on the body, the head; a low sound is low, the stomach. Family: each kind of event has its own sound.",
                      "El mod cuenta el combate con sonidos, para que la voz pueda callar. Ninguno es un golpe, una voz ni el público: esos son del juego. Tres reglas. Dónde: un sonido viene del lado donde ocurre, tu oído izquierdo es la izquierda de tu boxeador. Altura: un sonido agudo es arriba en el cuerpo, la cabeza; uno grave es abajo, el estómago. Familia: cada tipo de suceso tiene su propio sonido."));
            S(l, Loc.L("A crisp snap, high: your punch landed on the head.", "Un chasquido seco, agudo: tu golpe entró en la cabeza."), 0f, "land_head");
            S(l, Loc.L("The same snap, low: your punch landed on the stomach.", "El mismo chasquido, grave: tu golpe entró en el estómago."), 0f, "land_stomach");
            S(l, Loc.L("An electric zap: you were hit.", "Una descarga eléctrica: te golpearon."), 0f, "taken_face");
            S(l, Loc.L("A whoosh from your right: a punch is coming.", "Un silbido por tu derecha: viene un golpe."), 0.55f, "punch_hook_head");
            S(l, Loc.L("A metal clang: you blocked it.", "Un golpe metálico: lo bloqueaste."), 0f, "you_blocked_head");
            S(l, Loc.L("F11 opens the sound glossary at any time; the mod settings, Shift F1, have these lessons too.", "F11 abre el glosario de sonidos en cualquier momento; los ajustes del mod, Mayúscula F1, también tienen estas lecciones."), 0f);

            l = L(all, "attack", Loc.L("Your punches", "Tus golpes"),
                Loc.L("When your punch lands you hear a crisp snap, pitched by where it hit, from the head down to the stomach, and on that side of the opponent: their left side is on your right.",
                      "Cuando tu golpe entra oyes un chasquido seco, más agudo o más grave según dónde dio, de la cabeza al estómago, y de ese lado del rival: su lado izquierdo está a tu derecha."));
            S(l, Loc.L("Head or temple: the highest.", "Cabeza o sien: el más agudo."), 0f, "land_head");
            S(l, Loc.L("Face: nose or chin.", "Cara: nariz o mentón."), 0f, "land_face");
            S(l, Loc.L("Chest: the solar plexus.", "Pecho: el plexo solar."), 0f, "land_chest");
            S(l, Loc.L("Ribs, here the opponent's left ribs, so on your right.", "Costillas, aquí las izquierdas del rival, así que a tu derecha."), 0.45f, "land_ribs");
            S(l, Loc.L("Stomach: the lowest.", "Estómago: el más grave."), 0f, "land_stomach");
            S(l, Loc.L("A muffled snap: their gloves stopped your punch to the head.", "Un chasquido apagado: sus guantes pararon tu golpe a la cabeza."), 0f, "blocked_head");
            S(l, Loc.L("The same, lower: they blocked your body shot.", "Lo mismo, más grave: bloquearon tu golpe al cuerpo."), 0f, "blocked_body");
            S(l, Loc.L("A soft swish: your punch missed.", "Un roce suave: tu golpe falló."), 0f, "whiff");
            S(l, Loc.L("A rising zip after the snap: you landed a counter.", "Un zip que sube tras el chasquido: conectaste un contragolpe."), 0f, "land_face", "counter_mine");
            S(l, Loc.L("A deep blast: a critical power shot.", "Una explosión grave: un golpe potente crítico."), 0f, "land_head", "big_hit");

            l = L(all, "incoming", Loc.L("Punches coming at you", "Golpes que te llegan"),
                Loc.L("When the opponent starts a punch you hear a whoosh, early enough to block or slip. Their left hand arrives on your right, their right hand on your left. A bright whoosh goes to your head: block high. A dark whoosh goes to your body: block low.",
                      "Cuando el rival empieza un golpe oyes un silbido, con tiempo para bloquear o esquivar. Su mano izquierda te llega por la derecha y su derecha por la izquierda. Un silbido brillante va a tu cabeza: bloquea arriba. Un silbido oscuro va a tu cuerpo: bloquea abajo."));
            S(l, Loc.L("Straight to the head, their left hand, on your right.", "Recto a la cabeza, su mano izquierda, por tu derecha."), 0.55f, "punch_jab_head");
            S(l, Loc.L("Straight to the body, their right hand, on your left.", "Recto al cuerpo, su mano derecha, por tu izquierda."), -0.55f, "punch_jab_body");
            S(l, Loc.L("Hook to the head: the tone falls.", "Gancho a la cabeza: el tono baja."), 0.55f, "punch_hook_head");
            S(l, Loc.L("Hook to the body.", "Gancho al cuerpo."), -0.55f, "punch_hook_body");
            S(l, Loc.L("Uppercut to the head: the tone rises.", "Uppercut a la cabeza: el tono sube."), 0f, "punch_uppercut_head");
            S(l, Loc.L("Uppercut to the body.", "Uppercut al cuerpo."), 0f, "punch_uppercut_body");
            S(l, Loc.L("A power punch: rougher and longer, with a low rush of air. It hurts more.", "Un golpe potente: más áspero y más largo, con una ráfaga grave de aire. Hace más daño."), 0.55f, "punch_hook_head_power");
            S(l, Loc.L("A tiny flick, too short to be a punch: a feint.", "Un roce mínimo, demasiado corto para ser un golpe: un amago."), 0.55f, "feint");

            l = L(all, "defence", Loc.L("Defending and getting hit", "Defenderte y recibir"),
                Loc.L("After the whoosh comes what happened to the punch. Hold Space, or RT, to block; add Q, or LB, for the body.", "Después del silbido llega lo que pasó con el golpe. Mantén Espacio, o RT, para bloquear; añade Q, o LB, para el cuerpo."));
            S(l, Loc.L("A metal clang: you blocked a punch to the head.", "Un golpe metálico: bloqueaste un golpe a la cabeza."), 0.3f, "you_blocked_head");
            S(l, Loc.L("Lower: you blocked a body shot.", "Más grave: bloqueaste un golpe al cuerpo."), -0.3f, "you_blocked_body");
            S(l, Loc.L("Air rushing past: you slipped it.", "Aire que pasa de largo: lo esquivaste."), 0.55f, "you_dodged");
            S(l, Loc.L("An electric zap, high: you were hit on the head, here on your left.", "Una descarga eléctrica, aguda: te dieron en la cabeza, aquí a tu izquierda."), -0.45f, "taken_head");
            S(l, Loc.L("On the face.", "En la cara."), 0f, "taken_face");
            S(l, Loc.L("On the chest.", "En el pecho."), 0f, "taken_chest");
            S(l, Loc.L("On the ribs, your right side.", "En las costillas, tu lado derecho."), 0.45f, "taken_ribs");
            S(l, Loc.L("On the stomach: the lowest.", "En el estómago: el más grave."), 0f, "taken_stomach");
            S(l, Loc.L("A falling zip after the zap: they countered you.", "Un zip que baja tras la descarga: te contragolpearon."), 0f, "taken_face", "counter_theirs");

            l = L(all, "ring", Loc.L("Distance and the ring", "Distancia y ring"),
                Loc.L("The opponent locator is a soft tick that follows the opponent: faster the closer they are, from their side, higher when they are in front of you and lower behind you. It goes quiet while punches fly. Shift F3 turns it on or off.",
                      "El localizador del rival es un tic suave que sigue al rival: más rápido cuanto más cerca está, de su lado, más agudo si está delante de ti y más grave detrás. Calla mientras vuelan los golpes. Mayúscula F3 lo activa o desactiva."));
            l.Steps.Add(new Step { Text = Loc.L("The opponent close, in front of you.", "El rival cerca, delante de ti."), Pan = 0f, Cues = new[] { "locator16" }, Repeat = 4 });
            l.Steps.Add(new Step { Text = Loc.L("Beside you, on your left.", "A tu lado, a tu izquierda."), Pan = -0.9f, Cues = new[] { "locator8" }, Repeat = 2 });
            l.Steps.Add(new Step { Text = Loc.L("Behind you: turn around.", "Detrás de ti: date la vuelta."), Pan = 0f, Cues = new[] { "locator0" }, Repeat = 2 });
            S(l, Loc.L("A light switch clicking on: you are now in punching range.", "Un interruptor que se enciende: ya estás a distancia de golpeo."), 0f, "range_in");
            S(l, Loc.L("Clicking off: out of range.", "Que se apaga: fuera de distancia."), 0f, "range_out");
            S(l, Loc.L("Two knocks on wood: you are on the ropes, here on your left.", "Dos golpes en madera: estás en las cuerdas, aquí a tu izquierda."), -0.6f, "rope");
            S(l, Loc.L("Three knocks: you are in a corner. Get out.", "Tres golpes: estás en una esquina. Sal de ahí."), 0f, "corner");
            S(l, Loc.L("Higher and lighter: the opponent is on the ropes.", "Más agudo y ligero: el rival está en las cuerdas."), 0.3f, "opp_rope");
            S(l, Loc.L("The opponent is trapped in a corner.", "El rival está atrapado en una esquina."), 0.3f, "opp_corner");

            l = L(all, "reading", Loc.L("Reading the opponent", "Leer al rival"),
                Loc.L("What a sighted player reads from the opponent's body.", "Lo que un jugador que ve lee en el cuerpo del rival."));
            S(l, Loc.L("Two high key taps: they raised their guard high. Go to the body.", "Dos teclas agudas: subieron la guardia. Ve al cuerpo."), 0f, "opp_guard_high");
            S(l, Loc.L("Two low key taps: they cover the body. Go to the head.", "Dos teclas graves: cubren el cuerpo. Ve a la cabeza."), 0f, "opp_guard_low");
            S(l, Loc.L("High then low: they dropped their hands.", "Aguda y luego grave: bajaron las manos."), 0f, "opp_guard_down");
            S(l, Loc.L("A flick: they slipped or weaved, here to your right.", "Un roce: esquivaron, aquí hacia tu derecha."), 0.7f, "opp_dodge");
            S(l, Loc.L("Air fluttering out: the opponent is gassed.", "Aire que se escapa temblando: el rival está agotado."), 0f, "opp_gassed");
            S(l, Loc.L("A short rising whine: the opponent is hurt. Attack.", "Un zumbido corto que sube: el rival está tocado. Ataca."), 0f, "opp_hurt");
            S(l, Loc.L("A longer rising whine: their health is critical. Finish it.", "Un zumbido más largo que sube: su salud es crítica. Remata."), 0f, "opp_health_low");

            l = L(all, "condition", Loc.L("Your condition", "Tu estado"),
                Loc.L("Your own body, so you never need to ask how you are doing.", "Tu propio cuerpo, para no tener que preguntar cómo vas."));
            S(l, Loc.L("Air draining out with a flutter: your stamina is low. Throw less.", "Aire que se escapa temblando: tu resistencia está baja. Lanza menos."), 0f, "stamina_low");
            S(l, Loc.L("A crackling fuse: your health is critical. Defend.", "Una mecha que chisporrotea: tu salud es crítica. Defiéndete."), 0f, "health_low");
            S(l, Loc.L("Breaking glass: your guard is breaking. Block less, move more.", "Cristal que se rompe: tu guardia se rompe. Bloquea menos, muévete más."), 0f, "guard_broken");
            S(l, Loc.L("A long wobbling zap: you are hurt. Cover up and move.", "Una descarga larga que tiembla: estás tocado. Cúbrete y muévete."), 0f, "self_hurt");

            l = L(all, "rounds", Loc.L("Rounds, knockdowns and clinches", "Asaltos, caídas y clinches"),
                Loc.L("The big moments of a fight. The bell is the game's own.", "Los grandes momentos del combate. La campana es la del juego."));
            S(l, Loc.L("A long falling sweep: a knockdown.", "Un barrido largo que baja: un derribo."), 0f, "knockdown");
            S(l, Loc.L("A rising sweep: the fighter is back up.", "Un barrido que sube: el boxeador se levanta."), 0f, "getup");
            S(l, Loc.L("A zipper closing: a clinch.", "Una cremallera que se cierra: un clinch."), 0f, "clinch");
            S(l, Loc.L("Opening: the clinch breaks.", "Que se abre: el clinch se rompe."), 0f, "clinch_break");
            S(l, Loc.L("In a clinch, a clock tick at half the time the referee allows.", "En un clinch, un tic de reloj a la mitad del tiempo que permite el árbitro."), 0f, "clinch_timer1");
            S(l, Loc.L("Higher at three quarters.", "Más agudo a tres cuartos."), 0f, "clinch_timer2");
            S(l, Loc.L("Three fast ticks: let go now.", "Tres tics rápidos: suelta ya."), 0f, "clinch_timer3");

            l = L(all, "fouls", Loc.L("Fouls and the referee", "Faltas y árbitro"),
                Loc.L("Headbutts and low blows are fouls: the referee warns, takes points, then disqualifies. The mod's foul guard stops yours from slipping out by accident.",
                      "Los cabezazos y los golpes bajos son faltas: el árbitro avisa, quita puntos y luego descalifica. La protección contra faltas del mod evita que se te escapen por accidente."));
            S(l, Loc.L("A fast two-tone alarm at head height: the opponent throws a headbutt.", "Una alarma rápida de dos tonos a la altura de la cabeza: el rival lanza un cabezazo."), 0f, "foul_incoming_head");
            S(l, Loc.L("Lower: a low blow.", "Más grave: un golpe bajo."), 0f, "foul_incoming_body");
            S(l, Loc.L("A harsh buzz: you threw an illegal blow.", "Un zumbido áspero: lanzaste un golpe ilegal."), 0f, "foul_mine");
            S(l, Loc.L("A relay clack: the foul guard held back your foul. Press again quickly to throw it anyway.", "Un chasquido de relé: la protección retuvo tu falta. Pulsa otra vez rápido para lanzarla igualmente."), 0f, "foul_guarded");
            S(l, Loc.L("Two bursts of radio static: a referee warning.", "Dos ráfagas de estática de radio: un aviso del árbitro."), 0f, "referee_warning");
            S(l, Loc.L("Long static and a low buzz: a point deducted.", "Estática larga y un zumbido grave: un punto menos."), 0f, "point_deducted");

            l = L(all, "getup", Loc.L("Getting up after a knockdown", "Levantarte tras una caída"),
                Loc.L("Down on the canvas, LT and RT raise two markers, and each one must stay inside its moving zone. Each marker clicks on its own.",
                      "En la lona, LT y RT suben dos marcadores, y cada uno debe quedarse dentro de su zona, que se mueve. Cada marcador hace su propio clic."));
            S(l, Loc.L("A low click: the left marker, LT.", "Un clic grave: el marcador izquierdo, LT."), 0f, "getup_left");
            S(l, Loc.L("A high click: the right marker, RT.", "Un clic agudo: el marcador derecho, RT."), 0f, "getup_right");
            l.Steps.Add(new Step { Text = Loc.L("Soft and slow, in the centre: on target.", "Suave y lento, en el centro: en la zona."), Pan = 0f, Cues = new[] { "getup_left_on" }, Repeat = 2 });
            l.Steps.Add(new Step { Text = Loc.L("From the left: too low, hold the trigger.", "Por la izquierda: demasiado bajo, mantén el gatillo."), Pan = -0.8f, Cues = new[] { "getup_left" }, Repeat = 3 });
            l.Steps.Add(new Step { Text = Loc.L("From the right: too high, let go.", "Por la derecha: demasiado alto, suelta."), Pan = 0.8f, Cues = new[] { "getup_left" }, Repeat = 3 });

            l = L(all, "drills", Loc.L("Tutorial drills", "Ejercicios del tutorial"),
                Loc.L("Sounds that only play in the tutorial.", "Sonidos que solo suenan en el tutorial."));
            S(l, Loc.L("A clack: a correct punch of the combo.", "Un chasquido de ficha: un golpe correcto de la combinación."), 0f, "combo_tick");
            S(l, Loc.L("A glitch: the combo broke, start it again.", "Un fallo digital: la combinación se rompió, empieza otra vez."), 0f, "combo_break");
            S(l, Loc.L("A pop, higher each time: one more repetition done.", "Un pop, más agudo cada vez: una repetición más hecha."), 0f, "progress2", "progress5");
            S(l, Loc.L("A rising rush and pops: drill complete.", "Una ráfaga que sube y unos pops: ejercicio completado."), 0f, "flourish");
            S(l, Loc.L("Clock ticks counting down to the opponent's next punch.", "Tics de reloj que cuentan hasta el siguiente golpe del rival."), 0f, "countdown3", "countdown2", "countdown1");
            S(l, Loc.L("Two soft puffs: your punch was thrown from too far. Step in.", "Dos soplos suaves: lanzaste el golpe desde demasiado lejos. Acércate."), 0f, "too_far");

            return all;
        }

        // ---------------------------------------------------------------- state

        private enum Mode { None, Browse, Lesson }
        private static Mode _mode;
        private static bool _releasing, _padWait;
        private static ushort _padPrev;
        private static List<Lesson> _lessons;

        // Browse position.
        private static int _sec, _step;
        // Pending sound: play once the speech sent this frame is estimated done.
        private static Step _soundStep;
        private static int _soundWait; // frames to wait for Speech.Pump
        private static float _soundAt = -1f;
        // Browsing: the sound plays at once, its meaning is said right after it.
        private static string _sayText;
        private static float _sayAt;

        // Lesson playback: a flat list of items (a lesson's title and intro, then its steps).
        private sealed class Item { public string Text; public Step Step; }
        private static readonly List<Item> Items = new List<Item>();
        private static int _item;
        private static int _phase; // 0 say, 1 wait for the speech estimate, 2 wait to play, 3 wait for the next item
        private static float _at;
        private static string _endText;
        private static Action _onEnd;

        internal static bool Open => _mode != Mode.None;
        internal static bool LessonPlaying => _mode == Mode.Lesson;

        /// <summary>True while the guide owns the input (open, or its closing key still held).</summary>
        internal static bool OwnsInput => _mode != Mode.None || _releasing;

        internal static IEnumerable<string> LessonIds => Build().Select(x => x.Id);

        private static void Own()
        {
            VirtualPad.Suspended = true;
            _padWait = true;
            _padPrev = 0;
        }

        private static void Close(string text)
        {
            bool was = _mode != Mode.None;
            _mode = Mode.None;
            Items.Clear();
            _soundStep = null;
            _sayText = null;
            _soundAt = -1f;
            if (!was) return;
            _releasing = true;
            if (!string.IsNullOrEmpty(text)) Speech.SayMenu(text);
            var end = _onEnd;
            _onEnd = null;
            end?.Invoke();
        }

        // ---------------------------------------------------------------- glossary

        internal static void OpenGlossary()
        {
            if (_mode == Mode.Lesson) Close(null);
            _lessons = Build();
            _mode = Mode.Browse;
            _releasing = false;
            Own();
            _sec = Mathf.Clamp(_sec, 0, _lessons.Count - 1);
            _step = Mathf.Clamp(_step, 0, _lessons[_sec].Steps.Count - 1);
            while (_lessons[_sec].Steps[_step].Cues.Length == 0 && _step < _lessons[_sec].Steps.Count - 1) _step++;
            Speech.SayMenu(Loc.L("Sound glossary. Up and down: sounds. Left and right: lessons. Enter: play again. Space: play this lesson. Escape: close. ",
                                 "Glosario de sonidos. Arriba y abajo: sonidos. Izquierda y derecha: lecciones. Intro: repetir. Espacio: reproducir esta lección. Escape: cerrar. ") +
                           SectionLine() + " " + StepLine());
            QueueSound(_lessons[_sec].Steps[_step]);
        }

        private static string SectionLine()
        {
            var l = _lessons[_sec];
            return Loc.F("{0}, lesson {1} of {2}, {3} sounds.", "{0}, lección {1} de {2}, {3} sonidos.", l.Title, _sec + 1, _lessons.Count, l.Steps.Count(x => x.Cues.Length > 0));
        }

        private static string StepLine() => _lessons[_sec].Steps[_step].Text;

        private static void QueueSound(Step s)
        {
            if (s == null || s.Cues.Length == 0) { _soundStep = null; return; }
            _soundStep = s;
            _soundWait = 2;
            _soundAt = -1f;
        }

        /// <summary>Browsing: the sound at once (cutting off the last words), then what it means.</summary>
        private static void SoundThenWords(Step s, string text)
        {
            _soundStep = null;
            Speech.Stop();
            Speech.ClearQueue();
            float len = s != null && s.Cues.Length > 0 ? PlayStep(s) : 0f;
            _sayText = text;
            _sayAt = Time.unscaledTime + Mathf.Min(len, 1.2f) + 0.08f;
        }

        private static void BrowseMove(int d)
        {
            var steps = _lessons[_sec].Steps;
            int n = _step;
            do { n += d; } while (n >= 0 && n < steps.Count && steps[n].Cues.Length == 0);
            if (n < 0 || n >= steps.Count)
            {
                // Past the end of a lesson: on to the next lesson.
                int sec = _sec + d;
                if (sec < 0 || sec >= _lessons.Count) { Cues.Play("menu_edge"); return; }
                _sec = sec;
                var ns = _lessons[_sec].Steps;
                _step = d > 0 ? 0 : ns.Count - 1;
                while (ns[_step].Cues.Length == 0) _step += d > 0 ? 1 : -1;
                SoundThenWords(ns[_step], SectionLine() + " " + StepLine());
                return;
            }
            _step = n;
            SoundThenWords(steps[_step], StepLine());
        }

        private static void BrowseSection(int d)
        {
            int sec = _sec + d;
            if (sec < 0 || sec >= _lessons.Count) { Cues.Play("menu_edge"); return; }
            _sec = sec;
            _step = 0;
            var steps = _lessons[_sec].Steps;
            while (_step < steps.Count - 1 && steps[_step].Cues.Length == 0) _step++;
            SoundThenWords(steps[_step], SectionLine() + " " + StepLine());
        }

        // ---------------------------------------------------------------- lessons

        /// <summary>Plays these lessons (null: all of them) in order; <paramref name="endText"/> is said at the end.</summary>
        internal static void PlayLessons(IEnumerable<string> ids, string endText = null, Action onEnd = null, bool interruptFirst = true)
        {
            var all = Build();
            var pick = ids == null ? all : ids.Select(id => all.FirstOrDefault(x => x.Id == id)).Where(x => x != null).ToList();
            if (pick.Count == 0) { onEnd?.Invoke(); return; }
            Items.Clear();
            foreach (var l in pick)
            {
                Items.Add(new Item { Text = Loc.F("Sound lesson: {0}. {1}", "Lección de sonidos: {0}. {1}", l.Title, l.Intro) });
                foreach (var s in l.Steps) Items.Add(new Item { Text = s.Text, Step = s });
            }
            Items[0].Text = Loc.L("Right or A skips ahead, Escape or B stops. ", "Derecha o A avanza, Escape o B para. ") + Items[0].Text;
            _lessons = all;
            _endText = endText ?? Loc.L("End of the sound lesson.", "Fin de la lección de sonidos.");
            _onEnd = onEnd;
            _mode = Mode.Lesson;
            _releasing = false;
            Own();
            _item = 0;
            _phase = 0;
            _first = interruptFirst;
            Log.Info("Sound lesson: " + string.Join(", ", pick.Select(x => x.Id)));
        }

        private static bool _first;

        private static void LessonJump(int d)
        {
            int n = _item + d;
            if (n < 0) n = 0;
            if (n >= Items.Count) { Close(_endText); return; }
            _item = n;
            _phase = 0;
            _first = true; // interrupt what is being said
        }

        /// <summary>Main thread, every frame: timing of lessons and glossary sounds.</summary>
        internal static void Tick()
        {
            float now = Time.unscaledTime;
            if (_sayText != null && now >= _sayAt) { Speech.SayMenu(_sayText); _sayText = null; }
            // A glossary sound after its words.
            if (_soundStep != null)
            {
                if (_soundWait > 0) { if (--_soundWait == 0) _soundAt = Speech.BusyUntil + 0.1f; }
                else if (_soundAt >= 0 && now >= _soundAt) { PlayStep(_soundStep); _soundStep = null; }
            }
            if (_mode != Mode.Lesson) return;
            if (_item >= Items.Count) { Close(_endText); return; }
            var it = Items[_item];
            switch (_phase)
            {
                case 0:
                    if (_first) { Speech.SayMenu(it.Text); _first = false; } else Speech.Say(it.Text);
                    _phase = 1;
                    _at = 0;
                    break;
                case 1:
                    // Speech.Pump runs after this in the same frame: read the estimate on the next frame.
                    if (++_at < 2) break;
                    _at = Speech.BusyUntil + 0.12f;
                    _phase = 2;
                    break;
                case 2:
                    if (now < _at) break;
                    float len = it.Step != null ? PlayStep(it.Step) : 0f;
                    _at = now + len + (it.Step != null ? 0.45f : 0f);
                    _phase = 3;
                    break;
                case 3:
                    if (now < _at) break;
                    _item++;
                    _phase = 0;
                    break;
            }
        }

        /// <summary>Plays a step's cues one after the other (repeated as asked); returns the seconds it takes.</summary>
        private static float PlayStep(Step s)
        {
            bool was = Config.Cues;
            // Lessons and the glossary play even when the fight cues are off.
            if (!was) Config.Cues = true;
            float t = 0f;
            try
            {
                for (int r = 0; r < Math.Max(1, s.Repeat); r++)
                    foreach (string c in s.Cues)
                    {
                        Cues.Play(c, s.Pan, 1f, t);
                        t += Mathf.Max(0.12f, Cues.Seconds(c)) + (s.Cues.Length > 1 ? 0.03f : 0.18f);
                    }
            }
            finally { if (!was) Config.Cues = false; }
            return t;
        }

        // ---------------------------------------------------------------- keys

        /// <summary>Main thread, every frame (after the mod settings). Returns true while the guide owns the input.</summary>
        internal static bool Update()
        {
            if (_releasing)
            {
                bool held = VirtualPad.RawPadButtons != 0;
                foreach (int vk in new[] { Keys.VK_ESCAPE, Keys.VK_BACK, Keys.VK_RETURN, Keys.VK_SPACE, Keys.VK_UP, Keys.VK_DOWN, Keys.VK_LEFT, Keys.VK_RIGHT, Keys.VK_F1 + 10, Keys.VK_SHIFT })
                    if (Keys.Down(vk)) held = true;
                if (!held) { _releasing = false; if (!ModMenu.Open) VirtualPad.Suspended = false; }
                return true;
            }
            if (_mode == Mode.None) return false;
            if (!Keys.GameHasFocus()) return true;

            ushort pad = VirtualPad.RawPadButtons;
            ushort pressed = 0;
            if (_padWait) { if (pad == 0) _padWait = false; }
            else pressed = (ushort)(pad & ~_padPrev);
            _padPrev = pad;

            bool close = Keys.Pressed(Keys.VK_ESCAPE) || Keys.Pressed(Keys.VK_BACK) || Keys.Pressed(Keys.VK_F1 + 10) || (pressed & VirtualPad.B) != 0;
            if (_mode == Mode.Lesson)
            {
                if (close) { Speech.Stop(); Close(Loc.L("Sound lesson stopped.", "Lección de sonidos detenida.")); return true; }
                if (Keys.Pressed(Keys.VK_RIGHT) || Keys.Pressed(Keys.VK_DOWN) || Keys.Pressed(Keys.VK_RETURN) || Keys.Pressed(Keys.VK_SPACE) ||
                    (pressed & (VirtualPad.DpadRight | VirtualPad.DpadDown | VirtualPad.A)) != 0) LessonJump(1);
                else if (Keys.Pressed(Keys.VK_LEFT) || Keys.Pressed(Keys.VK_UP) || (pressed & (VirtualPad.DpadLeft | VirtualPad.DpadUp)) != 0) LessonJump(-1);
                return true;
            }
            if (close) { Close(Loc.L("Sound glossary closed.", "Glosario de sonidos cerrado.")); return true; }
            if (Keys.Pressed(Keys.VK_UP) || (pressed & VirtualPad.DpadUp) != 0) BrowseMove(-1);
            else if (Keys.Pressed(Keys.VK_DOWN) || (pressed & VirtualPad.DpadDown) != 0) BrowseMove(1);
            else if (Keys.Pressed(Keys.VK_LEFT) || (pressed & VirtualPad.DpadLeft) != 0) BrowseSection(-1);
            else if (Keys.Pressed(Keys.VK_RIGHT) || (pressed & VirtualPad.DpadRight) != 0) BrowseSection(1);
            else if (Keys.Pressed(Keys.VK_RETURN) || (pressed & VirtualPad.A) != 0) SoundThenWords(_lessons[_sec].Steps[_step], StepLine());
            else if (Keys.Pressed(Keys.VK_SPACE) || (pressed & VirtualPad.Y) != 0)
            {
                string id = _lessons[_sec].Id;
                _mode = Mode.None;
                PlayLessons(new[] { id }, null, () => { });
            }
            else if (Keys.Pressed(Keys.VK_HOME)) { _sec = 0; BrowseSection(0); }
            return true;
        }
    }
}
