using System;
using System.Collections.Generic;
using UndisputedAccess.Audio;
using UndisputedAccess.Core;
using UndisputedAccess.Input;

namespace UndisputedAccess.UI
{
    /// <summary>
    /// The mod's own settings, as a spoken list (Shift+F1, or View + Start on a gamepad). While it is open the
    /// game gets a neutral controller and the list owns the keys: up and down choose, left and right (or Enter,
    /// Space, A) change, Escape, Backspace, B or Shift+F1 close. Every change is saved at once
    /// (UserData/MelonPreferences.cfg, section UndisputedAccess).
    /// </summary>
    internal static class ModMenu
    {
        private sealed class Item
        {
            public Func<string> Name;
            public Func<string> Value;
            public Action<int> Change;
            public Func<string> Help;
        }

        internal static bool Open { get; private set; }
        private static bool _releasing;
        private static int _index;
        private static ushort _padPrev;
        private static bool _padWait;
        private static List<Item> _items;

        private static string OnOff(bool v) => v ? Loc.C("setting", "on", "activado") : Loc.C("setting", "off", "desactivado");

        private static readonly string[] Languages = { "Auto", "en", "es", "fr", "it", "de", "pl", "ru", "zh-Hans", "zh-Hant" };
        private static readonly string[] LanguageNames = { "", "English", "Español", "Français", "Italiano", "Deutsch", "Polski", "Русский", "简体中文", "繁體中文" };

        private static int Wrap(int v, int d, int n) => ((v + d) % n + n) % n;

        private static List<Item> Build() => new List<Item>
        {
            new Item
            {
                Name = () => Loc.L("Sound lessons", "Lecciones de sonidos"),
                Value = () => Loc.L("Enter to start", "Intro para empezar"),
                Change = d => { Close(false); SoundGuide.PlayLessons(null); },
                Help = () => Loc.L("Every fight sound explained and played, lesson by lesson: your punches, punches coming at you, defence, distance and the ring, the opponent, your condition, rounds, fouls, getting up. The game's tutorial plays each lesson before its drills. Shift F11 anywhere.",
                                   "Cada sonido del combate explicado y reproducido, lección a lección: tus golpes, golpes que te llegan, defensa, distancia y ring, el rival, tu estado, asaltos, faltas, levantarte. El tutorial del juego reproduce cada lección antes de sus ejercicios. Mayúscula F11 en cualquier momento."),
            },
            new Item
            {
                Name = () => Loc.L("Sound glossary", "Glosario de sonidos"),
                Value = () => Loc.L("Enter to open", "Intro para abrir"),
                Change = d => { Close(false); SoundGuide.OpenGlossary(); },
                Help = () => Loc.L("Look up any sound: up and down through the sounds, left and right through the lessons, Enter plays it again. F11 anywhere.",
                                   "Busca cualquier sonido: arriba y abajo por los sonidos, izquierda y derecha por las lecciones, Intro lo repite. F11 en cualquier momento."),
            },
            new Item
            {
                Name = () => Loc.L("Commentary", "Comentarios"),
                Value = () => Loc.Get("comm" + Config.Commentary),
                Change = d => Config.Commentary = Wrap(Config.Commentary, d, 4),
                Help = () => Loc.Get("help_commentary"),
            },
            new Item
            {
                Name = () => Loc.L("Foul guard", "Protección contra faltas"),
                Value = () => Config.FoulGuard == 0 ? Loc.L("off, fouls allowed", "desactivada, faltas permitidas")
                            : Config.FoulGuard == 1 ? Loc.L("double tap to throw a foul", "doble pulsación para lanzar una falta")
                            : Loc.L("always block fouls", "bloquear siempre las faltas"),
                Change = d => Config.FoulGuard = Wrap(Config.FoulGuard, d, 3),
                Help = () => Loc.L("Headbutts and low blows are fouls: warnings, lost points, then disqualification. In fights, ", "Los cabezazos y golpes bajos son faltas: avisos, puntos perdidos y luego descalificación. En los combates, ") +
                             Input.FoulGuard.Buttons(Input.FoulGuard.Kind.Headbutt) + Loc.L(" is a headbutt and ", " es un cabezazo y ") + Input.FoulGuard.Buttons(Input.FoulGuard.Kind.LowBlow) +
                             Loc.L(" a low blow. The guard holds those presses back; with double tap, a second quick press throws the foul.", " un golpe bajo. La protección retiene esas pulsaciones; con doble pulsación, una segunda pulsación rápida lanza la falta."),
            },
            new Item
            {
                Name = () => Loc.L("Take a knee guard", "Protección de rodilla"),
                Value = () => OnOff(Config.KneeGuard),
                Change = d => Config.KneeGuard = !Config.KneeGuard,
                Help = () => Loc.L("Taking a knee too often costs points. Once you are at the limit, taking a knee needs a quick second press.", "Hincar la rodilla demasiado cuesta puntos. Cuando estás en el límite, hincar la rodilla necesita una segunda pulsación rápida."),
            },
            new Item
            {
                Name = () => Loc.L("Foul announcements", "Avisos de faltas"),
                Value = () => OnOff(Config.FoulSpeech),
                Change = d => Config.FoulSpeech = !Config.FoulSpeech,
                Help = () => Loc.L("Speaks illegal blows, referee warnings, point deductions with how many are left before disqualification, and fouls the referee did not see.", "Dice los golpes ilegales, los avisos del árbitro, los puntos quitados con cuántos quedan antes de la descalificación y las faltas que el árbitro no vio."),
            },
            new Item
            {
                Name = () => Loc.L("Foul cues", "Sonidos de faltas"),
                Value = () => OnOff(Config.FoulCues),
                Change = d => { Config.FoulCues = !Config.FoulCues; if (Config.FoulCues) Cues.Play("referee_warning"); },
                Help = () => Loc.L("Sounds for the opponent's illegal blows, your own, referee warnings and point deductions. The sound glossary, F11, plays them all.", "Sonidos para los golpes ilegales del rival, los tuyos, los avisos del árbitro y los puntos quitados. El glosario de sonidos, F11, los reproduce todos."),
            },
            new Item
            {
                Name = () => Loc.L("Clinch timer", "Tiempo de clinch"),
                Value = () => OnOff(Config.ClinchTimer),
                Change = d => { Config.ClinchTimer = !Config.ClinchTimer; if (Config.ClinchTimer) Cues.Play("clinch_timer3"); },
                Help = () => Loc.L("In a clinch, clock ticks, higher each time, at half, three quarters and almost all of the time the referee allows, so you can let go before a holding warning.", "En un clinch, tics de reloj cada vez más agudos a la mitad, a tres cuartos y casi al final del tiempo que permite el árbitro, para soltar antes de un aviso por agarrar."),
            },
            new Item
            {
                Name = () => Loc.L("Audio cues", "Sonidos de ayuda"),
                Value = () => OnOff(Config.Cues),
                Change = d => { Config.Cues = !Config.Cues; if (Config.Cues) Cues.Play("land_face"); },
                Help = () => Loc.L("All the mod's sounds. F7 does the same anywhere.", "Todos los sonidos del mod. F7 hace lo mismo en cualquier momento."),
            },
            new Item
            {
                Name = () => Loc.L("Cue volume", "Volumen de sonidos"),
                Value = () => (int)Math.Round(Config.CueVolume * 100) + " %",
                Change = d =>
                {
                    int v = (int)Math.Round(Config.CueVolume * 10) + d;
                    v = v < 1 ? 10 : v > 10 ? 1 : v;
                    Config.CueVolume = v / 10f;
                    Cues.Play("land_face");
                },
                Help = () => Loc.L("Left and right in steps of 10 percent.", "Izquierda y derecha en pasos de 10 por ciento."),
            },
            new Item
            {
                Name = () => Loc.L("Opponent locator", "Localizador del rival"),
                Value = () => OnOff(Config.Locator),
                Change = d => Config.Locator = !Config.Locator,
                Help = () => Loc.L("A soft tick that follows the opponent: faster when closer, on their side, higher in front, lower behind, quiet while punches fly. Shift F3 anywhere.", "Un tic suave que sigue al rival: más rápido cuanto más cerca, de su lado, más agudo delante, más grave detrás, callado mientras vuelan los golpes. Mayúscula F3 en cualquier momento."),
            },
            new Item
            {
                Name = () => Loc.L("Fight speech", "Voz en combate"),
                Value = () => Loc.Get("verb" + Config.FightVerbosity),
                Change = d => Config.FightVerbosity = Wrap(Config.FightVerbosity, d, 4),
                Help = () => Loc.L("How much is said during fights. F8 anywhere.", "Cuánto se dice durante los combates. F8 en cualquier momento."),
            },
            new Item
            {
                Name = () => Loc.L("Opponent-relative movement", "Movimiento relativo al rival"),
                Value = () => OnOff(Config.RelativeMovement),
                Change = d => Config.RelativeMovement = !Config.RelativeMovement,
                Help = () => Loc.L("In fights, forward on the stick or W goes toward the opponent, back away, left and right circle. Off: movement follows the camera.", "En los combates, adelante en el stick o W va hacia el rival, atrás se aleja, izquierda y derecha rodean. Desactivado: el movimiento sigue a la cámara."),
            },
            new Item
            {
                Name = () => Loc.L("Keyboard controller", "Mando por teclado"),
                Value = () => OnOff(Config.PadEnabled),
                Change = d => ModKeys.SetPad(!Config.PadEnabled, false),
                Help = () => Loc.L("The keyboard drives a virtual Xbox controller, and real controllers go through it. The foul guard and this menu's gamepad keys need it. F10 anywhere.", "El teclado maneja un mando de Xbox virtual, y los mandos reales pasan por él. La protección contra faltas y las teclas del mando de este menú lo necesitan. F10 en cualquier momento."),
            },
            new Item
            {
                Name = () => Loc.L("Mod language", "Idioma del mod"),
                Value = () =>
                {
                    int i = Array.FindIndex(Languages, l => l.Equals(Config.Language, StringComparison.OrdinalIgnoreCase));
                    return i <= 0 ? Loc.L("follow the game", "el del juego") : LanguageNames[i];
                },
                Change = d =>
                {
                    int i = Math.Max(0, Array.FindIndex(Languages, l => l.Equals(Config.Language, StringComparison.OrdinalIgnoreCase)));
                    Config.Language = Languages[Wrap(i, d, Languages.Length)];
                    Loc.Refresh(Main.GameLanguage());
                },
                Help = () => Loc.L("The language of the mod's own speech.", "El idioma de la voz del propio mod."),
            },
        };

        internal static void Toggle()
        {
            if (Open) Close();
            else Show();
        }

        private static void Show()
        {
            _items = Build();
            Open = true;
            _releasing = false;
            VirtualPad.Suspended = true;
            _padWait = true;
            _padPrev = 0;
            if (_index >= _items.Count) _index = 0;
            string intro = Loc.L("Mod settings. Up and down to choose, left and right to change, Escape to close. ", "Ajustes del mod. Arriba y abajo para elegir, izquierda y derecha para cambiar, Escape para cerrar. ");
            if (Fight.FightReader.Live) intro += Loc.L("The fight keeps going and your boxer stands still. ", "El combate sigue y tu boxeador se queda quieto. ");
            Speech.SayMenu(intro + Line(true));
        }

        private static void Close(bool speak = true)
        {
            Open = false;
            // Keep the controller neutral until the closing key is let go, so Escape does not reach the game as B.
            _releasing = true;
            if (speak) Speech.SayMenu(Loc.L("Mod settings closed", "Ajustes del mod cerrados"));
        }

        private static string Line(bool withHelp)
        {
            var it = _items[_index];
            string s = it.Name() + ": " + it.Value() + ". " + Loc.Get("of", _index + 1, _items.Count) + ".";
            if (withHelp) s += " " + it.Help();
            return s;
        }

        private static void Move(int d)
        {
            int n = _index + d;
            if (n < 0 || n >= _items.Count) { Cues.Play("menu_edge"); n = Math.Max(0, Math.Min(_items.Count - 1, n)); }
            _index = n;
            Speech.SayMenu(Line(true));
        }

        private static void Change(int d)
        {
            var it = _items[_index];
            try { it.Change(d); } catch (Exception ex) { Log.Warn("Setting change failed: " + ex.Message); }
            // An action that closed the menu (the sound lessons, the glossary) speaks for itself.
            if (Open) Speech.SayMenu(it.Value());
        }

        /// <summary>Main thread, every frame (before the other mod keys). Returns true while the menu owns the input.</summary>
        internal static bool Update()
        {
            if (_releasing)
            {
                bool held = VirtualPad.RawPadButtons != 0;
                foreach (int vk in new[] { Keys.VK_ESCAPE, Keys.VK_BACK, Keys.VK_RETURN, Keys.VK_SPACE, Keys.VK_UP, Keys.VK_DOWN, Keys.VK_LEFT, Keys.VK_RIGHT, Keys.VK_F1, Keys.VK_SHIFT })
                    if (Keys.Down(vk)) held = true;
                if (!held) { _releasing = false; VirtualPad.Suspended = SoundGuide.OwnsInput; }
                return true;
            }
            if (!Open) return false;
            if (!Keys.GameHasFocus()) return true;

            // Buttons still held from opening the menu (View + Start) count only once they are let go.
            ushort pad = VirtualPad.RawPadButtons;
            ushort pressed = 0;
            if (_padWait) { if (pad == 0) _padWait = false; }
            else pressed = (ushort)(pad & ~_padPrev);
            _padPrev = pad;

            bool shift = Keys.Shift;
            if (Keys.Pressed(Keys.VK_ESCAPE) || Keys.Pressed(Keys.VK_BACK) || (shift && Keys.Pressed(Keys.VK_F1)) ||
                (pressed & VirtualPad.B) != 0 || ((pad & VirtualPad.Back) != 0 && (pressed & VirtualPad.Start) != 0))
            { Close(); return true; }
            if (Keys.Pressed(Keys.VK_F1)) { Speech.SayMenu(Line(true)); return true; }
            if (Keys.Pressed(Keys.VK_UP) || (pressed & VirtualPad.DpadUp) != 0) Move(-1);
            else if (Keys.Pressed(Keys.VK_DOWN) || (pressed & VirtualPad.DpadDown) != 0) Move(1);
            else if (Keys.Pressed(Keys.VK_HOME)) { _index = 0; Speech.SayMenu(Line(true)); }
            else if (Keys.Pressed(Keys.VK_END)) { _index = _items.Count - 1; Speech.SayMenu(Line(true)); }
            else if (Keys.Pressed(Keys.VK_LEFT) || (pressed & VirtualPad.DpadLeft) != 0) Change(-1);
            else if (Keys.Pressed(Keys.VK_RIGHT) || Keys.Pressed(Keys.VK_RETURN) || Keys.Pressed(Keys.VK_SPACE) ||
                     (pressed & (VirtualPad.DpadRight | VirtualPad.A)) != 0) Change(1);
            return true;
        }
    }
}
