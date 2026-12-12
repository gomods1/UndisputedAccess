using System;
using MelonLoader;

namespace UndisputedAccess.Core
{
    /// <summary>Player settings, stored by MelonLoader in UserData/MelonPreferences.cfg (section UndisputedAccess).</summary>
    internal static class Config
    {
        private static MelonPreferences_Category _cat;
        private static MelonPreferences_Entry<bool> _debug, _padEnabled, _disableGameKeyboard, _cues, _hideOtherPads, _relativeMove, _locator,
            _foulSpeech, _foulCues, _clinchTimer, _kneeGuard;
        private static MelonPreferences_Entry<string> _backend, _language;
        private static MelonPreferences_Entry<int> _fightVerbosity, _foulGuard, _commentary, _settingsVersion;
        private static MelonPreferences_Entry<float> _cueVolume, _speechCharSeconds;

        internal static bool Debug => _debug?.Value ?? false;
        internal static bool PadEnabled { get => _padEnabled.Value; set { _padEnabled.Value = value; Save(); } }
        internal static bool DisableGameKeyboard => _disableGameKeyboard.Value;
        internal static bool HideOtherPads => _hideOtherPads.Value;
        internal static bool RelativeMovement { get => _relativeMove.Value; set { _relativeMove.Value = value; Save(); } }
        internal static string SpeechBackend => _backend.Value;
        internal static string Language { get => _language.Value; set { _language.Value = value; Save(); } }
        internal static bool Cues { get => _cues.Value; set { _cues.Value = value; Save(); } }
        /// <summary>The continuous opponent locator tick (Shift+F3).</summary>
        internal static bool Locator { get => _locator.Value; set { _locator.Value = value; Save(); } }
        internal static float CueVolume { get => _cueVolume.Value; set { _cueVolume.Value = value; Save(); } }
        /// <summary>0 off, 1 results, 2 standard, 3 verbose.</summary>
        internal static int FightVerbosity { get => _fightVerbosity.Value; set { _fightVerbosity.Value = value; Save(); } }
        /// <summary>Accidental fouls from the controller: 0 allowed, 1 double tap to throw, 2 always blocked.</summary>
        internal static int FoulGuard { get => _foulGuard?.Value ?? 1; set { _foulGuard.Value = value; Save(); } }
        /// <summary>Speech for fouls, referee warnings, point deductions and fouls the referee missed.</summary>
        internal static bool FoulSpeech { get => _foulSpeech?.Value ?? true; set { _foulSpeech.Value = value; Save(); } }
        /// <summary>Cues for illegal blows (yours, the opponent's), warnings and deductions.</summary>
        internal static bool FoulCues { get => _foulCues?.Value ?? true; set { _foulCues.Value = value; Save(); } }
        /// <summary>Clock ticks while a clinch runs toward the referee's time limit.</summary>
        internal static bool ClinchTimer { get => _clinchTimer?.Value ?? true; set { _clinchTimer.Value = value; Save(); } }
        /// <summary>At the take-a-knee limit, taking a knee needs a double tap.</summary>
        internal static bool KneeGuard { get => _kneeGuard?.Value ?? true; set { _kneeGuard.Value = value; Save(); } }

        /// <summary>Fight commentary: 0 off, 1 big moments, 2 play by play, 3 everything (every punch, footwork, guard).</summary>
        internal static int Commentary { get => _commentary?.Value ?? 1; set { _commentary.Value = value; Save(); } }

        /// <summary>Seconds a screen reader takes per character, to lay the sound lessons' sounds after their words.</summary>
        internal static float SpeechCharSeconds => Math.Max(0.01f, _speechCharSeconds?.Value ?? 0.055f);

        internal static void Init()
        {
            _cat = MelonPreferences.CreateCategory("UndisputedAccess", "Undisputed Access");
            _debug = _cat.CreateEntry("Debug", false, description: "Extra logging and research dump keys.");
            _padEnabled = _cat.CreateEntry("VirtualGamepad", true, description: "Keyboard drives a virtual Xbox controller.");
            _disableGameKeyboard = _cat.CreateEntry("HideKeyboardFromGame", true, description: "Hide the real keyboard from the game so its own keyboard handling never fights the virtual controller.");
            _hideOtherPads = _cat.CreateEntry("HideOtherControllers", true, description: "While the keyboard controller is on, hide other gamepads from the game so it never listens to an idle controller. F10 turns the keyboard controller off and gives them back.");
            _relativeMove = _cat.CreateEntry("OpponentRelativeMovement", true, description: "In fights, W A S D move relative to your boxer (W toward the opponent, S away, A and D circle) instead of relative to the camera.");
            _backend = _cat.CreateEntry("SpeechBackend", "Auto", description: "Auto, or a Prism backend name such as NVDA, JAWS, SAPI, OneCore.");
            _language = _cat.CreateEntry("Language", "Auto", description: "Auto (follow the game), or one of en, es, fr, ru, zh-Hans, zh-Hant.");
            _cues = _cat.CreateEntry("AudioCues", true, description: "Fight audio cues (distance, ropes, stamina).");
            _locator = _cat.CreateEntry("OpponentLocator", true, description: "Continuous tick that follows the opponent in fights: faster and louder when closer, panned to their side, higher in front, lower behind.");
            _cueVolume = _cat.CreateEntry("CueVolume", 0.5f, description: "0.0 to 1.0");
            _fightVerbosity = _cat.CreateEntry("FightVerbosity", 2, description: "0 off, 1 results only, 2 standard, 3 verbose.");
            _foulGuard = _cat.CreateEntry("FoulGuard", 1, description: "Headbutts and low blows from the controller in fights (d-pad down, LB + d-pad down by default): 0 allowed, 1 a single press is blocked and a quick second press throws it, 2 always blocked.");
            _foulSpeech = _cat.CreateEntry("FoulAnnouncements", true, description: "Speak fouls, referee warnings, point deductions and fouls the referee did not see.");
            _foulCues = _cat.CreateEntry("FoulCues", true, description: "Cues for illegal blows, referee warnings and point deductions.");
            _clinchTimer = _cat.CreateEntry("ClinchTimerCue", true, description: "Clock ticks while a clinch runs toward the referee's time limit.");
            _commentary = _cat.CreateEntry("Commentary", 1, description: "Fight commentary: 0 off, 1 big moments only (default: the cues tell every punch), 2 play by play, 3 everything (every punch, footwork and guard).");
            _speechCharSeconds = _cat.CreateEntry("SpeechSecondsPerCharacter", 0.055f, description: "How long your screen reader takes per character (0.055 is about 180 words a minute; lower it for faster speech). The sound lessons and the glossary play each sound after its words.");
            _settingsVersion = _cat.CreateEntry("SettingsVersion", 0, description: "Internal: settings migrations already applied.");
            if (_settingsVersion.Value < 2)
            {
                // 0.2: the new hit cues tell every punch, so the commentary drops to big moments.
                if (_commentary.Value == 2) _commentary.Value = 1;
                _settingsVersion.Value = 2;
                Save();
            }
            _kneeGuard = _cat.CreateEntry("TakeAKneeGuard", true, description: "Once you are at the take-a-knee limit, taking a knee needs a quick second press.");
        }

        internal static void Save() { try { _cat.SaveToFile(false); } catch { } }
    }
}
