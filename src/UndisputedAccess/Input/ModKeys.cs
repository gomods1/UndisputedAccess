using UndisputedAccess.Core;
using UndisputedAccess.Fight;
using UndisputedAccess.UI;

namespace UndisputedAccess.Input
{
    /// <summary>
    /// The mod's own keys. All on function keys or Control combinations: none of them is a controller
    /// binding of the virtual pad, so pressing one never sends a punch or a menu action to the game.
    /// </summary>
    internal static class ModKeys
    {
        /// <summary>F10 and the mod settings: the keyboard controller on or off, with the game's keyboard and other pads to match.</summary>
        internal static void SetPad(bool on, bool speak)
        {
            Config.PadEnabled = on;
            if (on && !VirtualPad.Ready) VirtualPad.Create();
            VirtualPad.HideKeyboard(on && Config.DisableGameKeyboard);
            if (!on) VirtualPad.HideOtherPads(false);
            if (speak) Speech.Say(Loc.Get(on ? "pad_on" : "pad_off"));
        }

        internal static void Update()
        {
            // The mod settings own the keys while open (and until the closing key is let go).
            if (ModMenu.Update()) { VirtualPad.ChordPressed = 0; return; }
            if (SoundGuide.Update()) { VirtualPad.ChordPressed = 0; return; }
            if (!Keys.GameHasFocus()) return;

            // Gamepad chords: View + d-pad (the emulator takes the d-pad from the game while View is held).
            ushort chord = VirtualPad.ChordPressed;
            if (chord != 0)
            {
                VirtualPad.ChordPressed = 0;
                if ((chord & VirtualPad.Start) != 0) ModMenu.Toggle();
                else if ((chord & VirtualPad.DpadUp) != 0) { if (FightReader.InFight) FightReader.SpeakStatus(); else MenuReader.ReadScreen(); }
                else if ((chord & VirtualPad.DpadRight) != 0) { if (TutorialCoach.Active) TutorialCoach.SpeakDrill(); else FightReader.SpeakDistance(); }
                else if ((chord & VirtualPad.DpadDown) != 0) { if (TutorialCoach.Active) TutorialCoach.SpeakDrill(); else FightReader.SpeakRound(); }
                else if ((chord & VirtualPad.DpadLeft) != 0) Speech.Say(Speech.LastSpoken.Length > 0 ? Speech.LastSpoken : Loc.Get("nothing"));
                return;
            }
            bool ctrl = Keys.Ctrl, shift = Keys.Shift;

            if (Keys.Pressed(Keys.VK_F1))
            {
                if (shift) ModMenu.Toggle();
                else Speech.Say(Loc.Get("help") + " " + Loc.Get("help_more") + " " + Loc.Get("help_commentary"));
                return;
            }
            if (Keys.Pressed(Keys.VK_F1 + 1)) { if (shift) FightReader.SpeakTraits(); else FightReader.SpeakStatus(); return; }
            if (Keys.Pressed(Keys.VK_F1 + 2))
            {
                if (shift) { Config.Locator = !Config.Locator; Speech.Say(Loc.Get(Config.Locator ? "locator_on" : "locator_off")); }
                else FightReader.SpeakDistance();
                return;
            }
            if (Keys.Pressed(Keys.VK_F1 + 3)) { if (TutorialCoach.Active) TutorialCoach.SpeakDrill(); else FightReader.SpeakRound(); return; }
            if (Keys.Pressed(Keys.VK_F1 + 4)) { Speech.Say(Speech.LastSpoken.Length > 0 ? Speech.LastSpoken : Loc.Get("nothing")); return; }
            if (Keys.Pressed(Keys.VK_F1 + 5)) { MenuReader.ReadScreen(); return; }
            if (Keys.Pressed(Keys.VK_F1 + 6))
            {
                if (shift)
                {
                    float v = Config.CueVolume + 0.25f;
                    if (v > 1.001f) v = 0.25f;
                    Config.CueVolume = v;
                    Speech.Say(Loc.Get("volume", (int)(v * 100)));
                }
                else
                {
                    Config.Cues = !Config.Cues;
                    Speech.Say(Loc.Get(Config.Cues ? "cues_on" : "cues_off"));
                }
                return;
            }
            if (Keys.Pressed(Keys.VK_F1 + 7) && shift)
            {
                Config.Commentary = (Config.Commentary + 1) % 4;
                Speech.Say(Loc.Get("commentary", Loc.Get("comm" + Config.Commentary)));
                return;
            }
            if (Keys.Pressed(Keys.VK_F1 + 7))
            {
                Config.FightVerbosity = (Config.FightVerbosity + 1) % 4;
                Speech.Say(Loc.Get("verbosity", Loc.Get("verb" + Config.FightVerbosity)));
                return;
            }
            if (Keys.Pressed(Keys.VK_F1 + 8)) { FightReader.SpeakControls(); return; }
            if (Keys.Pressed(Keys.VK_F1 + 10)) { if (shift) SoundGuide.PlayLessons(null); else SoundGuide.OpenGlossary(); return; }
            if (Keys.Pressed(Keys.VK_F1 + 9)) { SetPad(!Config.PadEnabled, true); return; }

            if (ctrl)
            {
                if (Keys.Pressed(Keys.VK_UP)) Buffers.Move(-1);
                else if (Keys.Pressed(Keys.VK_DOWN)) Buffers.Move(1);
                else if (Keys.Pressed(Keys.VK_LEFT)) Buffers.Switch(-1);
                else if (Keys.Pressed(Keys.VK_RIGHT)) Buffers.Switch(1);
                else if (Keys.Pressed(Keys.VK_HOME)) Buffers.Home();
                else if (shift && Keys.Pressed('D')) Dump.All();
                else if (shift && Keys.Pressed('G') && Config.Debug) { Fight.Getup.Bot = !Fight.Getup.Bot; Speech.Say("Getup bot " + (Fight.Getup.Bot ? "on" : "off")); }
            }
        }
    }
}
