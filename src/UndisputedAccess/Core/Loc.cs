using System;
using System.Collections.Generic;
using System.Globalization;

namespace UndisputedAccess.Core
{
    /// <summary>
    /// The mod's own strings, per language. Game text is always read from the game itself;
    /// this table only holds words the game never shows (key help, cue names, fight summaries).
    /// Language follows the game's LocalisationManager unless the config forces one.
    /// </summary>
    internal static class Loc
    {
        private static string _lang = "en";
        private static bool _known;
        internal static string Lang => _lang;

        private static readonly Dictionary<string, (string en, string es)> T = new Dictionary<string, (string, string)>
        {
            ["loaded"] = ("Undisputed Access loaded. Press F1 for help.", "Undisputed Access cargado. Pulsa F1 para ayuda."),
            ["pad_on"] = ("Virtual controller on", "Mando virtual activado"),
            ["pad_off"] = ("Virtual controller off", "Mando virtual desactivado"),
            ["pad_ready"] = ("Virtual controller connected", "Mando virtual conectado"),
            ["pad_fail"] = ("Could not create the virtual controller", "No se pudo crear el mando virtual"),
            ["nothing"] = ("Nothing to read", "Nada que leer"),
            ["no_fight"] = ("Not in a fight", "No estás en un combate"),
            ["buffer_empty"] = ("Empty", "Vacío"),
            ["top"] = ("Top", "Principio"),
            ["bottom"] = ("End", "Final"),
            ["screen_text"] = ("Screen text", "Texto de pantalla"),
            ["events"] = ("Events", "Eventos"),
            ["fight_log"] = ("Fight log", "Registro del combate"),
            ["cues_on"] = ("Audio cues on", "Sonidos de ayuda activados"),
            ["cues_off"] = ("Audio cues off", "Sonidos de ayuda desactivados"),
            ["verbosity"] = ("Fight speech: {0}", "Voz en combate: {0}"),
            ["verb0"] = ("off", "desactivada"),
            ["verb1"] = ("results only", "solo resultados"),
            ["verb2"] = ("standard", "normal"),
            ["verb3"] = ("verbose", "detallada"),
            ["comm0"] = ("off", "desactivados"),
            ["comm1"] = ("big moments only", "solo momentos clave"),
            ["comm2"] = ("play by play", "jugada a jugada"),
            ["comm3"] = ("everything", "todo"),
            ["commentary"] = ("Commentary: {0}", "Comentarios: {0}"),
            ["help_commentary"] = (
                "A ringside commentator describes the fight as it happens: every combination with how many punches landed and where, single punches landed, blocked, slipped or missed, " +
                "footwork, who steps in or backs away, the opponent circling to your left or right, ropes and corners, who is pressing, clinches, taunts, shoves, stance switches, fatigue, knockdowns, " +
                "and colour lines when nothing happens: where the boxers are, who is winning the round, how they look. " +
                "Big moments only keeps the huge shots, counters, big combinations and knockdowns. Everything adds every miss, feints, guard changes, your own footwork and each punch of a combination. Shift F8 anywhere.",
                "Un comentarista a pie de ring describe el combate en directo: cada combinación con cuántos golpes conectan y dónde, golpes sueltos conectados, bloqueados, esquivados o fallados, " +
                "el juego de pies, quién avanza o retrocede, el rival girando hacia tu izquierda o derecha, cuerdas y esquinas, quién presiona, clinches, provocaciones, empujones, cambios de guardia, cansancio, caídas, " +
                "y comentarios cuando no pasa nada: dónde están los boxeadores, quién gana el asalto, cómo se ven. " +
                "Solo momentos clave deja los golpes tremendos, contragolpes, grandes combinaciones y caídas. Todo añade cada fallo, amagos, cambios de guardia, tu propio juego de pies y cada golpe de una combinación. Mayúscula F8 en cualquier momento."),
            ["locked"] = ("locked", "bloqueado"),
            ["of"] = ("{0} of {1}", "{0} de {1}"),
            ["loading"] = ("Loading", "Cargando"),
            ["volume"] = ("Cue volume {0} percent", "Volumen de sonidos {0} por ciento"),
            ["locator_on"] = ("Opponent locator on", "Localizador del rival activado"),
            ["locator_off"] = ("Opponent locator off", "Localizador del rival desactivado"),
            ["help_more"] = (
                "Shift F1 opens the mod settings; on a gamepad, hold View and press Start. " +
                "Fouls: in fights, D-pad down, the down arrow, is a headbutt and Q with down is a low blow. They cost warnings, points and then the fight. " +
                "The foul guard holds them back: press again quickly to throw one anyway. An alarm buzz means the opponent throws a foul, two chirps a referee warning, three falling notes a lost point. " +
                "In a clinch, rising ticks count down the time the referee allows. F4 also tells the fouls so far.",
                "Mayúscula F1 abre los ajustes del mod; en el mando, mantén Vista y pulsa Start. " +
                "Faltas: en los combates, la cruceta abajo, la flecha abajo, es un cabezazo y Q con abajo es un golpe bajo. Cuestan avisos, puntos y luego el combate. " +
                "La protección contra faltas las retiene: pulsa otra vez rápido para lanzar una igualmente. Un zumbido de alarma es una falta del rival, dos pitidos un aviso del árbitro, tres notas descendentes un punto perdido. " +
                "En un clinch, tics cada vez más agudos marcan el tiempo que permite el árbitro. F4 también dice las faltas hasta ahora."),
            ["help"] = (
                "Keyboard controller. Left stick: W A S D. D-pad: arrow keys. " +
                "A button: Enter or J. B button: Escape, Backspace or K. X button: U. Y button: I. " +
                "Left bumper: Q. Right bumper: E. Left trigger: Left Shift. Right trigger: Space. " +
                "Right stick: T F G H, or numpad 8 4 5 6. Left stick click: C. Right stick click: V. " +
                "Start: Tab or P. View: Backquote or O. " +
                "In fights, movement is relative to your boxer, keyboard or gamepad: forward goes toward the opponent, back away, left and right circle. " +
                "A real gamepad works too, through the mod. On a gamepad, hold View and press the d-pad: up status, right distance and ring position, down round, left repeat. " +
                "In the fight, with the default controls: U left jab, I right jab, J left hook, K right hook, N left uppercut, M right uppercut. " +
                "Hold Q for body shots, E for power punches. Space blocks, Left Shift weaves with W A S D, C slips. Tab pauses; in the pause menu U confirms. " +
                "Audio cues: the opponent's punches beep on the side of the hand that throws them, high for head, low for body, gliding down for hooks and up for uppercuts, harsher for power punches. " +
                "Ticks mark distance changes, knocks mark the ropes and corners. " +
                "A soft tick follows the opponent: faster and louder the closer they are, on the side they are, higher in front of you, lower behind you. Two notes mark the opponent's guard, high or low; a falling note when it drops. " +
                "Mod keys: F1 help. F2 status, health and stamina; Shift F2 traits. F3 distance and position in the ring; Shift F3 opponent locator on or off. F4 round, time and score. " +
                "F5 repeat last. F6 read the whole screen. F7 audio cues on or off. Shift F7 cue volume. F8 fight speech verbosity. " +
                "F9 describe the current control scheme. F10 virtual controller on or off. F11 and Shift F11: cue glossary, hear every sound with its meaning. " +
                "Control plus up or down arrow reads the review buffer line by line, control plus left or right changes buffer.",
                "Mando por teclado. Stick izquierdo: W A S D. Cruceta: flechas. " +
                "Botón A: Intro o J. Botón B: Escape, Retroceso o K. Botón X: U. Botón Y: I. " +
                "Gatillo superior izquierdo, LB: Q. LB derecho, RB: E. Gatillo izquierdo, LT: Mayúscula izquierda. Gatillo derecho, RT: Espacio. " +
                "Stick derecho: T F G H, o teclado numérico 8 4 5 6. Clic del stick izquierdo: C. Clic del stick derecho: V. " +
                "Start: Tabulador o P. Botón Vista: tecla de grado o O. " +
                "En los combates, el movimiento es relativo a tu boxeador, con teclado o mando: adelante va hacia el rival, atrás se aleja, izquierda y derecha rodean. " +
                "También funciona un mando real, a través del mod. En el mando, mantén Vista y pulsa la cruceta: arriba estado, derecha distancia y posición, abajo asalto, izquierda repetir. " +
                "En el combate, con los controles por defecto: U jab izquierdo, I jab derecho, J gancho izquierdo, K gancho derecho, N uppercut izquierdo, M uppercut derecho. " +
                "Mantén Q para golpes al cuerpo, E para golpes potentes. Espacio bloquea, Mayúscula izquierda esquiva con W A S D, C para slip. Tabulador pausa; en la pausa U confirma. " +
                "Sonidos: los golpes del rival suenan del lado de la mano que golpea, agudos a la cabeza, graves al cuerpo, bajando en ganchos y subiendo en uppercuts, más ásperos si son potentes. " +
                "Los tics marcan cambios de distancia, los golpes secos marcan cuerdas y esquinas. " +
                "Un tic suave sigue al rival: más rápido y más fuerte cuanto más cerca está, del lado en que está, más agudo delante de ti, más grave detrás. Dos notas marcan la guardia del rival, alta o baja; una nota descendente cuando la baja. " +
                "Teclas del mod: F1 ayuda. F2 estado, salud y resistencia; Mayúsculas F2 rasgos. F3 distancia y posición en el ring; Mayúscula F3 activar o desactivar el localizador del rival. F4 asalto, tiempo y puntuación. " +
                "F5 repetir lo último. F6 leer toda la pantalla. F7 activar o desactivar sonidos de ayuda. Mayúscula F7 volumen de sonidos. F8 nivel de voz en combate. " +
                "F9 describir los controles del combate. F10 activar o desactivar el mando virtual. F11 y Mayúscula F11: glosario de sonidos, escucha cada sonido con su significado. " +
                "Control más flecha arriba o abajo lee el búfer de revisión línea a línea, control más izquierda o derecha cambia de búfer."),
        };

        /// <summary>The game's languages beyond English and Spanish: English text to translation, from Lang/*.json.</summary>
        private static readonly Dictionary<string, Dictionary<string, string>> Tables = new Dictionary<string, Dictionary<string, string>>();
        private static Dictionary<string, string> _table;

        private static Dictionary<string, string> Table(string lang)
        {
            if (Tables.TryGetValue(lang, out var t)) return t;
            t = null;
            try
            {
                using var stream = typeof(Loc).Assembly.GetManifestResourceStream("Lang." + lang + ".json");
                if (stream != null) t = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
            }
            catch (Exception ex) { Log.Warn("Translation " + lang + " failed to load: " + ex.Message); }
            Tables[lang] = t;
            return t;
        }

        /// <summary>A language name as the game or the config gives it ("fr-FR", "zh-TW", "Russian") as the mod's code.</summary>
        internal static string Code(string name)
        {
            if (string.IsNullOrEmpty(name)) return "en";
            string n = name.Trim().ToLowerInvariant();
            if (n.StartsWith("es") || n.Contains("spa")) return "es";
            if (n.StartsWith("fr")) return "fr";
            if (n.StartsWith("ru")) return "ru";
            if (n.StartsWith("it")) return "it";
            if (n.StartsWith("de") || n.Contains("germ")) return "de";
            if (n.StartsWith("pl") || n.Contains("polish")) return "pl";
            if (n.StartsWith("zh") || n.Contains("chin"))
                return n.Contains("hant") || n.Contains("tw") || n.Contains("hk") || n.Contains("mo") || n.Contains("trad") ? "zh-Hant" : "zh-Hans";
            return "en";
        }

        internal static void Refresh(string gameLanguage)
        {
            string forced = Config.Language;
            string pick;
            if (!string.IsNullOrEmpty(forced) && !forced.Equals("Auto", StringComparison.OrdinalIgnoreCase)) pick = forced;
            else if (!string.IsNullOrEmpty(gameLanguage) && gameLanguage.Length >= 2 && !gameLanguage.StartsWith("iv", StringComparison.OrdinalIgnoreCase))
                pick = gameLanguage;
            else if (_known) return; // keep the last real language (the game reports "iv" while it is switching)
            else pick = CultureInfo.CurrentUICulture.Name;
            if (!string.IsNullOrEmpty(gameLanguage) && !gameLanguage.StartsWith("iv", StringComparison.OrdinalIgnoreCase)) _known = true;
            string lang = Code(pick);
            if (lang != _lang) Log.Info("Mod language: " + lang + " (from '" + pick + "')");
            _lang = lang;
            _table = lang == "en" || lang == "es" ? null : Table(lang);
        }

        private static string Pick(string en, string es)
        {
            if (_lang == "es") return es;
            if (_table != null && en != null && _table.TryGetValue(en, out var t) && !string.IsNullOrEmpty(t)) return t;
            return en;
        }

        internal static string Get(string key)
        {
            if (!T.TryGetValue(key, out var v)) return key;
            return Pick(v.en, v.es);
        }

        internal static string Get(string key, params object[] args)
        {
            try { return string.Format(Get(key), args); }
            catch { return Get(key); }
        }

        /// <summary>Inline literal for one-off strings: English and Spanish here, other languages from the English text.</summary>
        internal static string L(string en, string es) => Pick(en, es);

        /// <summary>
        /// A sentence template with {0}, {1}... (English and Spanish here, other languages from the English template),
        /// so each language can put the names and the punch where its grammar wants them.
        /// </summary>
        internal static string F(string en, string es, params object[] args)
        {
            string t = Pick(en, es);
            try { return string.Format(t, args); }
            catch { try { return string.Format(en, args); } catch { return en; } }
        }

        /// <summary>
        /// A template about a boxer whose gender shows in the words: English uses the tokens {his} {him} {he} {He}
        /// {himself}, replaced by the female forms for a woman; Spanish has both forms here; the other tables hold
        /// the male text under the English key and the female text under "female|" + the English key.
        /// </summary>
        internal static string G(bool female, string en, string esM, string esF, params object[] args)
        {
            string t = null;
            if (_lang == "es") t = female ? esF : esM;
            else if (_table != null)
            {
                if (female && _table.TryGetValue("female|" + en, out var tf) && !string.IsNullOrEmpty(tf)) t = tf;
                else if (_table.TryGetValue(en, out var tm) && !string.IsNullOrEmpty(tm)) t = tm;
            }
            t = Pronouns(t ?? en, female);
            try { return string.Format(t, args); }
            catch { try { return string.Format(Pronouns(en, female), args); } catch { return Pronouns(en, female); } }
        }

        private static string Pronouns(string s, bool female) => s
            .Replace("{his}", female ? "her" : "his").Replace("{him}", female ? "her" : "him")
            .Replace("{himself}", female ? "herself" : "himself")
            .Replace("{he}", female ? "she" : "he").Replace("{He}", female ? "She" : "He");

        /// <summary>
        /// A word whose translation depends on its use ("left" as a hand, "left" as a direction): the tables hold it
        /// as "context|english"; the plain English entry is the fallback.
        /// </summary>
        internal static string C(string context, string en, string es)
        {
            if (_lang != "es" && _table != null && _table.TryGetValue(context + "|" + en, out var t) && !string.IsNullOrEmpty(t)) return t;
            return Pick(en, es);
        }

        /// <summary>Languages that put the adjective after the noun ("gancho izquierdo", "crochet gauche", "gancio sinistro").</summary>
        internal static bool NounFirst => _lang == "es" || _lang == "fr" || _lang == "it";
    }
}
