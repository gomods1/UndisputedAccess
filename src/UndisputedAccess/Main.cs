using System;
using MelonLoader;
using UndisputedAccess.Core;
using UndisputedAccess.Input;
using UndisputedAccess.UI;
using UnityEngine;

[assembly: MelonInfo(typeof(UndisputedAccess.Main), "Undisputed Access", "0.1.0", "Undisputed Access")]
[assembly: MelonGame("Steel City Interactive", "Undisputed")]

namespace UndisputedAccess
{
    public class Main : MelonMod
    {
        private bool _started;
        private float _nextLangCheck;
        private int _errors;
        private float _nextPadCheck;

        public override void OnInitializeMelon()
        {
            Log.Init();
            Config.Init();
            Loc.Refresh(null);
            Speech.Init();
            try { Fight.FightReader.Init(); } catch (Exception ex) { Log.Error("Audio init failed: " + ex); }
            Log.Info("Undisputed Access initialised.");
        }

        public override void OnUpdate()
        {
            try
            {
                if (!_started)
                {
                    // The Input System and the game's singletons exist from the first frame on.
                    _started = true;
                    if (Config.PadEnabled && !VirtualPad.Create()) Speech.Say(Loc.Get("pad_fail"));
                    Speech.Say(Loc.Get("loaded"));
                }

                float now = Time.unscaledTime;
                if (now >= _nextLangCheck)
                {
                    _nextLangCheck = now + 1f;
                    Loc.Refresh(GameLanguage());
                }

                if (now >= _nextPadCheck)
                {
                    // Controllers can connect at any time: keep the others hidden while the keyboard controller is on.
                    _nextPadCheck = now + 2f;
                    if (Config.PadEnabled && Config.HideOtherPads && VirtualPad.Ready) VirtualPad.HideOtherPads(true);
                    // Prompts drop the keyboard key while a real controller is connected.
                    else XInputPads.Count();
                }
                Keys.Update();
                ModKeys.Update();
                Fight.FightReader.Update();
                Fight.TutorialCoach.Update();
                Fight.Scorecard.Update();
                Fight.Recovery.Update();
                MenuReader.Update();
                OverlayReader.Update();
                Audio.Glossary.Update();
                Speech.Pump();
            }
            catch (Exception ex)
            {
                if (++_errors <= 20 || _errors % 500 == 0) Log.Error("Update failed: " + ex);
            }
        }

        private static bool _sourcesLogged;

        internal static string GameLanguage()
        {
            try
            {
                var lm = Il2CppSCI.Undisputed.Localisation.LocalisationManager.instance;
                if (lm == null) return null;
                // The loaded string table is what the player sees; currentLanguage can hold the system locale.
                try
                {
                    string src = lm.GetCurrentLocalSource().name;
                    if (!_sourcesLogged && lm.sourceNames != null)
                    {
                        _sourcesLogged = true;
                        var names = new System.Collections.Generic.List<string>();
                        foreach (var n in lm.sourceNames) names.Add(n);
                        Log.Info("Game languages: " + string.Join(", ", names) + "; current " + src);
                    }
                    if (!string.IsNullOrEmpty(src)) return src;
                }
                catch { }
                // Before the string table loads, currentLanguage holds the system locale, not the game's language.
                try
                {
                    var o = lm.languageOverride;
                    string on = o.ToString(); if (on != "None") return on;
                }
                catch { }
                return null;
            }
            catch { return null; }
        }

        public override void OnApplicationQuit()
        {
            Audio.AudioEngine.Stop();
            VirtualPad.Shutdown();
            Speech.Shutdown();
        }
    }
}
