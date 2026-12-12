using System;
using System.Collections.Generic;
using System.Text;
using UndisputedAccess.Core;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// The tutorial told for a blind player: the coach's dialogue and the drills' tips are replaced by the mod's own
    /// words (how to do the drill with the keys, what to listen for), since the game's are written for someone watching.
    /// A shown line is recognised by its text: the game's string for each key (TUTORIAL_V2_JAB...) in the loaded
    /// language, split into its paragraphs (blank lines) and lines. The first line of a paragraph becomes the mod's; the
    /// paragraph's other lines are dropped, unless the entry keeps them (the welcome keeps its question). The game's own
    /// words stay on screen (F6 reads them).
    /// </summary>
    internal static class TutorialScript
    {
        private sealed class Entry
        {
            public string Key;
            public string[] Pages;
            public bool KeepRest;
        }

        private static Entry E(string key, params string[] pages) => new Entry { Key = key, Pages = pages };

        /// <summary>The mod's words, in the current language. Keys: keyboard first, gamepad after.</summary>
        private static List<Entry> Build()
        {
            var l = new List<Entry>();
            l.Add(new Entry
            {
                Key = "TUTORIAL_INTRO", KeepRest = true,
                Pages = new[] { Loc.L("Your coach, Dave Coldwell, will run you through a few drills. With Undisputed Access you box by ear: the mod tells you each drill and its keys, and its sounds tell you the fight. Before the drills that need them, short sound lessons play: Right skips a sound, Escape stops the lesson. F4 repeats the current drill at any time.",
                                      "Tu entrenador, Dave Coldwell, te hará unos ejercicios. Con Undisputed Access boxeas de oído: el mod te dice cada ejercicio y sus teclas, y sus sonidos te cuentan el combate. Antes de los ejercicios que los necesitan suenan lecciones cortas de sonidos: Derecha salta un sonido, Escape para la lección. F4 repite el ejercicio actual en cualquier momento.") }
            });
            l.Add(E("TUTORIAL_V2_JAB",
                Loc.L("Welcome to Brooklyn Hall. First drill: the jab, your lead hand's quick straight punch: U, or X on a gamepad. Your sparring partner stands in front of you. W steps toward them, S back, A and D circle. The locator tick gets faster as you get closer, and a light switch clicking on means you are in punching range.",
                      "Te damos la bienvenida a Brooklyn Hall. Primer ejercicio: el jab, el golpe recto y rápido de tu mano adelantada: U, o X en un mando. Tu compañero de sparring está delante de ti. W avanza hacia él, S retrocede, A y D giran a su alrededor. El tic del localizador se acelera al acercarte, y un interruptor que se enciende indica que estás a distancia de golpeo."),
                Loc.L("Every jab that lands makes a crisp snap, higher on the head, lower on the body. A soft swish means it missed: step in. Two soft puffs mean you threw from too far. A pop, higher each time, counts the drill.",
                      "Cada jab que entra hace un chasquido seco, más agudo en la cabeza, más grave en el cuerpo. Un roce suave es que falló: acércate. Dos soplos suaves, que lo lanzaste desde demasiado lejos. Un pop, más agudo cada vez, cuenta el ejercicio.")));
            l.Add(E("TUTORIAL_V2_JAB_STRAIGHT",
                Loc.L("Now the one-two: a jab, U, then a straight with your rear hand, I; on a gamepad X then Y. Throw them quickly, one after the other. Each correct punch of the combination clicks; a glitch means it broke: start again with the jab.",
                      "Ahora el uno-dos: un jab, U, y luego un recto con la mano de atrás, I; en un mando X y luego Y. Lánzalos rápido, uno detrás de otro. Cada golpe correcto de la combinación hace clic; un fallo digital indica que se rompió: empieza otra vez con el jab."),
                Loc.L("Hold Q, or LB, with any punch to go to the body, and E, or RB, for a power punch. Power punches cost more stamina: air draining out with a flutter means your stamina is low, so throw less.",
                      "Mantén Q, o LB, con cualquier golpe para ir al cuerpo, y E, o RB, para un golpe potente. Los golpes potentes gastan más resistencia: aire que se escapa temblando indica que tu resistencia está baja, así que lanza menos.")));
            l.Add(E("TUTORIAL_V2_MULTI_COMBO",
                Loc.L("Free combinations: any punches that land in a row. U and I are your jab and straight, J and K your hooks, N and M your uppercuts. On a gamepad: X and Y, A and B, and A with X or B with Y. Mix head and body: listen to the snaps rise and fall as you change targets.",
                      "Combinaciones libres: cualquier golpe que entre seguido. U e I son tu jab y tu recto, J y K tus ganchos, N y M tus uppercuts. En un mando: X e Y, A y B, y A con X o B con Y. Mezcla cabeza y cuerpo: escucha cómo los chasquidos suben y bajan al cambiar de objetivo.")));
            l.Add(E("TUTORIAL_V2_BLOCK",
                Loc.L("Defence. Hold Space, or RT, to block. When the opponent starts a punch you hear a whoosh from the side of their hand: bright for the head, dark for the body. To block a body shot, hold Q, or LB, as well. A metal clang means you blocked it; an electric zap means it got through. Then counter at once.",
                      "Defensa. Mantén Espacio, o RT, para bloquear. Cuando el rival empieza un golpe oyes un silbido del lado de su mano: brillante para la cabeza, oscuro para el cuerpo. Para bloquear un golpe al cuerpo, mantén también Q, o LB. Un golpe metálico indica que lo bloqueaste; una descarga eléctrica, que entró. Después contraataca enseguida.")));
            l.Add(E("TUTORIAL_V2_COUNTER_COMBO",
                Loc.L("Block, then counter with a combination. Wait for the clang of your block, let go of Space and throw the punches the drill asks for. A rising zip after your snap means you landed a counter.",
                      "Bloquea y luego contraataca con una combinación. Espera el golpe metálico de tu bloqueo, suelta Espacio y lanza los golpes que pide el ejercicio. Un zip que sube tras tu chasquido indica que conectaste un contragolpe.")));
            l.Add(E("TUTORIAL_V2_MULTI_COUNTER_COMBO",
                Loc.L("Now block and answer with any combination you like.", "Ahora bloquea y responde con la combinación que quieras."),
                Loc.L("Keep the opponent guessing: change hands and targets. A dark whoosh is a body shot: block it with Q and Space together.",
                      "Que el rival no sepa qué viene: cambia de mano y de objetivo. Un silbido oscuro es un golpe al cuerpo: bloquéalo con Q y Espacio juntos.")));
            l.Add(E("TUTORIAL_V2_PRESSURE",
                Loc.L("Your sparring partner attacks. Block their flurry until they run out of stamina: air fluttering out on their side means they are gassed. Then counter. Knocks on wood mean you are on the ropes, three in a corner: get out with A or D.",
                      "Tu compañero de sparring ataca. Bloquea su ráfaga hasta que se quede sin resistencia: aire que se escapa temblando de su lado indica que está agotado. Entonces contraataca. Golpes en madera indican que estás en las cuerdas, tres en una esquina: sal con A o D.")));
            l.Add(E("TUTORIAL_V2_ADRENALINE",
                Loc.L("When your opponent is against the ropes, your adrenaline rises. Higher knocks on wood from their side tell you they reached the ropes, three for a corner.",
                      "Cuando tu rival está contra las cuerdas, te sube la adrenalina. Golpes en madera más agudos de su lado te dicen que llegó a las cuerdas, tres para una esquina."),
                Loc.L("Adrenaline lets you punch as if you were fresh, but your stamina drops a lot afterwards. Body shots, with Q, drain the opponent.",
                      "La adrenalina te deja golpear como si acabaras de empezar, pero luego tu resistencia cae mucho. Los golpes al cuerpo, con Q, agotan al rival."),
                Loc.L("A short rising whine means the opponent is hurt: attack. A longer one: their health is critical, finish them.",
                      "Un zumbido corto que sube indica que el rival está tocado: ataca. Uno más largo: su salud es crítica, remata.")));
            l.Add(E("TUTORIAL_V2_KNOCKOUT",
                Loc.L("Knock your opponent out. Everything together: block the whooshes, answer with combinations, go to the body to drain them. F2 tells you both boxers' health and stamina, F3 the distance and where you are in the ring.",
                      "Noquea a tu rival. Todo junto: bloquea los silbidos, responde con combinaciones, ve al cuerpo para agotarlo. F2 te dice la salud y la resistencia de los dos, F3 la distancia y dónde estás en el ring.")));
            l.Add(E("TUTORIAL_V2_PRE_KNOCKOUT",
                Loc.L("This drill is about getting back up: stand still and let the punch land. An electric zap is you being hit; a long falling sweep means you are down.",
                      "Este ejercicio va de levantarse: no te muevas y deja que el golpe entre. Una descarga eléctrica es que te golpean; un barrido largo que baja indica que estás en la lona.")));
            l.Add(E("TUTORIAL_V2_GETUP",
                // The get-up prompt (Getup) has just given the keys: only the listening rule here.
                Loc.L("You are down. Keep both markers in their zones to get up: a click in the centre is on target; from the left, too low: hold; from the right, too high: let go.",
                      "Estás en la lona. Mantén los dos marcadores en sus zonas para levantarte: un clic en el centro es que está en la zona; por la izquierda, demasiado bajo: mantén; por la derecha, demasiado alto: suelta.")));

            // The drills' tips.
            l.Add(E("TUTORIAL_V2_TOOLTIP_DODGE",
                Loc.L("Mod tip: dodge with a quick tap of W, A, S or D toward where you want to go. Air rushing past means their punch missed you.",
                      "Consejo del mod: esquiva con un toque rápido de W, A, S o D hacia donde quieras ir. Aire que pasa de largo indica que su golpe no te dio.")));
            l.Add(E("TUTORIAL_V2_TOOLTIP_SLIP",
                Loc.L("Mod tip: slip with C, or a left stick click, while moving with W A S D: a fast move that surprises the opponent.",
                      "Consejo del mod: haz un slip con C, o pulsando el stick izquierdo, mientras te mueves con W A S D: un movimiento rápido que sorprende al rival.")));
            l.Add(E("TUTORIAL_V2_TOOLTIP_WEAVE",
                Loc.L("Mod tip: weave by holding Left Shift, or LT, and steering with W A S D.",
                      "Consejo del mod: haz el juego de cintura manteniendo Mayúscula izquierda, o LT, y dirigiéndolo con W A S D.")));
            l.Add(E("TUTORIAL_V2_TOOLTIP_GUARD",
                Loc.L("Mod tip: keep your guard up with Space, or RT, and add Q, or LB, for the body. The whoosh comes before the punch lands: bright, block high; dark, block low.",
                      "Consejo del mod: mantén la guardia con Espacio, o RT, y añade Q, o LB, para el cuerpo. El silbido llega antes que el golpe: brillante, bloquea arriba; oscuro, bloquea abajo.")));
            l.Add(E("TUTORIAL_V2_TOOLTIP_DIRECTIONAL",
                Loc.L("Mod tip: to aim a jab, hold a direction with W A S D while you press U.",
                      "Consejo del mod: para dirigir un jab, mantén una dirección con W A S D mientras pulsas U.")));
            l.Add(E("TUTORIAL_V2_TOOLTIP_BODY",
                Loc.L("Mod tip: hold Q, or LB, for body shots; they drain the opponent's stamina. Your body shots snap lower than your head shots.",
                      "Consejo del mod: mantén Q, o LB, para golpear al cuerpo; agota la resistencia del rival. Tus golpes al cuerpo suenan más graves que los de la cabeza.")));
            l.Add(E("TUTORIAL_V2_TOOLTIP_POWER_PUNCH",
                Loc.L("Mod tip: hold E, or RB, to turn any punch into a power punch.",
                      "Consejo del mod: mantén E, o RB, para convertir cualquier golpe en un golpe potente.")));
            l.Add(E("TUTORIAL_V2_TOOLTIP_STAMINA",
                Loc.L("Mod tip: stamina powers your punches, so don't throw wildly. F2 tells your stamina, and air draining out with a flutter warns you when it is low.",
                      "Consejo del mod: la resistencia da fuerza a tus golpes, así que no lances a lo loco. F2 te dice tu resistencia, y aire que se escapa temblando te avisa cuando está baja.")));
            l.Add(E("TUTORIAL_V2_COMBO1_TOOLTIP",
                Loc.L("Mod tip: try a jab, a straight and a left hook: U, I, J. Or a jab, a straight and a left uppercut: U, I, N.",
                      "Consejo del mod: prueba jab, recto y gancho izquierdo: U, I, J. O jab, recto y uppercut izquierdo: U, I, N.")));
            l.Add(E("TUTORIAL_V2_COMBO2_TOOLTIP",
                Loc.L("Mod tip: try a jab, a jab and a right hook: U, U, K. Or a jab, a right hook and a left hook: U, K, J.",
                      "Consejo del mod: prueba jab, jab y gancho derecho: U, U, K. O jab, gancho derecho y gancho izquierdo: U, K, J.")));
            l.Add(E("TUTORIAL_V2_BLOCK_COMBO_TOOLTIP",
                Loc.L("Mod tip: try blocking with Space, then a right hook, a jab and a straight: K, U, I. Or block, then a straight, a left hook and a right uppercut: I, J, M.",
                      "Consejo del mod: prueba a bloquear con Espacio y luego gancho derecho, jab y recto: K, U, I. O bloquea y luego recto, gancho izquierdo y uppercut derecho: I, J, M.")));
            l.Add(E("TUTORIAL_V2_ILLEGAL_TOOLTIP",
                Loc.L("Careful: illegal blows may pass in training, but they are punished in the ring. The mod's foul guard holds back an accidental headbutt or low blow.",
                      "Cuidado: los golpes ilegales pueden pasar en el entrenamiento, pero en el ring se castigan. La protección contra faltas del mod retiene un cabezazo o un golpe bajo accidental.")));
            return l;
        }

        // ---------------------------------------------------------------- matching

        private static Dictionary<string, string> _map;
        // Whole texts: the game string's letters (tags removed) -> the entry.
        private static readonly Dictionary<string, Entry> Whole = new Dictionary<string, Entry>();
        private static readonly HashSet<string> Mine = new HashSet<string>();

        /// <summary>A line the mod wrote for the tutorial: read whole, never shortened.</summary>
        internal static bool IsMine(string line) => line != null && Mine.Contains(line);
        private static string _mapLang;
        private static int _mapTable = -1;

        /// <summary>The first letters of a text, lower case, without tags, icons, digits or punctuation.</summary>
        private static string Sig(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", " ");
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (!char.IsLetter(c)) continue;
                sb.Append(char.ToLowerInvariant(c));
                if (sb.Length >= 40) break;
            }
            return sb.ToString();
        }

        private static void EnsureMap()
        {
            Il2CppSystem.Collections.Generic.Dictionary<string, string> table = null;
            try { table = Il2CppSCI.Undisputed.Localisation.LocalisationManager.instance?.currentLocale; } catch { }
            int count = 0;
            try { count = table?.Count ?? 0; } catch { }
            if (_map != null && _mapLang == Loc.Lang && _mapTable == count) return;
            _map = new Dictionary<string, string>();
            Mine.Clear();
            Whole.Clear();
            _mapLang = Loc.Lang;
            _mapTable = count;
            if (table == null) return;
            foreach (var e in Build())
            {
                string text;
                try { if (!table.ContainsKey(e.Key)) continue; text = table[e.Key]; } catch { continue; }
                if (string.IsNullOrEmpty(text)) continue;
                string whole = Sig(text);
                if (whole.Length >= 10 && !Whole.ContainsKey(whole)) Whole[whole] = e;
                Mine.Add(string.Join(" ", e.Pages));
                // Paragraphs are blank-line separated (shown as "||" in the dumps), lines newline separated ("|").
                text = text.Replace("\r", "").Replace("||", "\n\n").Replace('|', '\n');
                var pages = System.Text.RegularExpressions.Regex.Split(text.Trim(), @"\n\s*\n");
                for (int p = 0; p < pages.Length; p++)
                {
                    // More mod pages than the game has: the last game page carries the rest.
                    string mine = p >= e.Pages.Length ? "" : p == pages.Length - 1 ? string.Join(" ", e.Pages, p, e.Pages.Length - p) : e.Pages[p];
                    var lines = pages[p].Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string sig = Sig(lines[i]);
                        if (sig.Length < 10 || _map.ContainsKey(sig)) continue;
                        if (i == 0) { _map[sig] = mine; if (mine.Length > 0) Mine.Add(mine); }
                        else if (!e.KeepRest) _map[sig] = "";
                    }
                }
            }
            Log.Debug("Tutorial script: " + _map.Count + " game lines mapped");
        }

        /// <summary>
        /// The mod's words for a whole text element as the game set it (icons still tags, so it matches the game's string
        /// letter for letter): null to keep it, else the replacement (every paragraph; the welcome keeps its question).
        /// </summary>
        internal static string RewriteRaw(string raw)
        {
            if (!TutorialCoach.Present || string.IsNullOrEmpty(raw)) return null;
            try
            {
                EnsureMap();
                string sig = Sig(raw);
                if (sig.Length < 10) return null;
                foreach (var kv in Whole)
                {
                    if (!(sig.StartsWith(kv.Key, StringComparison.Ordinal) || (sig.Length >= 24 && kv.Key.StartsWith(sig, StringComparison.Ordinal)))) continue;
                    string mine = string.Join(" ", kv.Value.Pages);
                    if (kv.Value.KeepRest)
                    {
                        // The welcome's question (its second line) stays.
                        string norm = raw.Replace("\r", "");
                        int nl = norm.IndexOf('\n');
                        if (nl >= 0) mine += "\n" + norm.Substring(nl + 1);
                    }
                    return mine;
                }
            }
            catch (Exception ex) { Log.Debug("Tutorial script failed: " + ex.Message); }
            return null;
        }

        /// <summary>
        /// The mod's words for a line the tutorial shows: null to keep the line, "" to drop it, else the replacement.
        /// </summary>
        internal static string Rewrite(string line)
        {
            if (!TutorialCoach.Present || string.IsNullOrEmpty(line)) return null;
            try
            {
                EnsureMap();
                string sig = Sig(line);
                if (sig.Length < 10) return null;
                foreach (var kv in _map)
                    if (sig.StartsWith(kv.Key, StringComparison.Ordinal) || (sig.Length >= 24 && kv.Key.StartsWith(sig, StringComparison.Ordinal)))
                        return kv.Value;
            }
            catch (Exception ex) { Log.Debug("Tutorial script failed: " + ex.Message); }
            return null;
        }

        private static readonly System.Text.RegularExpressions.Regex TipHeader = new System.Text.RegularExpressions.Regex(@"^\p{L}+\s*\d+\s*%$");

        /// <summary>Lines with the tutorial's replacements applied (dropped lines removed).</summary>
        internal static List<string> Apply(List<string> lines)
        {
            if (lines == null || !TutorialCoach.Present) return lines;
            var res = new List<string>(lines.Count);
            foreach (var l in lines)
            {
                // A tip's header is a word and its countdown ("Tip 97%"): noise.
                if (TipHeader.IsMatch(l.Trim())) continue;
                string r = Rewrite(l);
                if (r == null) res.Add(l);
                else if (r.Length > 0) res.Add(r);
            }
            return res;
        }
    }
}
