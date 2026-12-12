using System;
using System.Collections.Generic;
using System.Text;
using Il2CppSCI.Undisputed.Fight;
using Il2CppSCI.Undisputed.Tutorial;
using UndisputedAccess.Audio;
using UndisputedAccess.Core;
using UnityEngine;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// The game's tutorial, taught by ear. The coach's dialogue is read by the menu reader; this class adds
    /// what a sighted player gets from the drill UI, as sound:
    /// - each drill starts with its name and target count, and for combo drills the combo is *played* with
    ///   the same punch sounds the opponent's punches make (panned by your hand: left hand left), so the drill
    ///   also teaches the cue vocabulary; then it is said once with the keys;
    /// - every correct punch of a combo ticks, a broken combo buzzes, every completed repetition chimes one
    ///   step higher, the finished drill plays a flourish;
    /// - F4 (or F3) in the tutorial repeats the drill, progress and combo demonstration;
    /// - the mod's sound lessons (UI.SoundGuide) play before the drills they belong to, while the coach's dialogue
    ///   waits: how the sounds work and your punches before the first drill, punches coming at you and defence before
    ///   the first blocking drill, the ring and the opponent before pressure drills, and so on; each once per session.
    /// </summary>
    internal static class TutorialCoach
    {
        private static TutorialController _tc;
        private static float _nextFind;
        private static IntPtr _stage;
        private static int _landed = -1, _required, _nextIdx = -1;
        private static float _nextReady;
        private static readonly List<(float at, string cue, float pan)> Scheduled = new List<(float, string, float)>();


        internal static bool Active => _tc != null && UI.MenuReader.Alive(_tc) && CurrentStage() != null;
        /// <summary>The tutorial is running (its welcome included, before the first drill).</summary>
        internal static bool Present => _tc != null && UI.MenuReader.Alive(_tc);
        /// <summary>A coach's dialogue box is up (the drill waits for A): the locator stays quiet.</summary>
        internal static bool DialogueUp { get; private set; }

        internal static void Update()
        {
            float now = Time.unscaledTime;
            if (_tc == null || !UI.MenuReader.Alive(_tc))
            {
                _tc = null;
                if (now < _nextFind) return;
                _nextFind = now + 1.5f;
                try { _tc = UnityEngine.Object.FindObjectOfType<TutorialController>(); } catch { _tc = null; }
                if (_tc == null) { _stage = IntPtr.Zero; return; }
            }
            try { Tick(now); }
            catch (Exception ex) { Log.Debug("Tutorial coach failed: " + ex.Message); }
        }

        private static void Snd(string cue) => Cues.Play(cue, 0f, 0.9f);

        private static TutorialStage CurrentStage()
        {
            try { return _tc?.currentChapter?.currentStage; } catch { return null; }
        }

        private static void Tick(float now)
        {
            // Scheduled demonstration sounds.
            for (int i = Scheduled.Count - 1; i >= 0; i--)
            {
                if (Scheduled[i].at > now) continue;
                Cues.Play(Scheduled[i].cue, Scheduled[i].pan, 0.9f);
                Scheduled.RemoveAt(i);
            }

            PunchTimer(now);
            DialogueTips();
            Lessons(now);

            var stage = CurrentStage();
            if (stage == null) return;
            if (stage.Pointer != _stage)
            {
                // The drill counter hides the moment the drill is done: one short of the target counts as done.
                if (_stage != IntPtr.Zero && _required > 0 && _landed >= _required - 1 && _landed < _required)
                {
                    Snd("flourish");
                    Speech.Fight(Loc.L("Drill complete", "Ejercicio completado"), "tutorial", 1, 3f, true);
                }
                _required = 0;
                _stage = stage.Pointer;
                _landed = -1;
                _nextIdx = -1;
                OnStage(stage, now);
            }

            if (now >= _nextReady) { _nextReady = now + 0.3f; AnnounceWhenReady(now); }

            // Progress from the drill's own counter ("2 / 5"): the same for every kind of drill.
            var (landed, required) = Counter();
            if (required > 0)
            {
                _required = required;
                if (_landed >= 0 && landed > _landed)
                {
                    if (landed >= required)
                    {
                        Snd("flourish");
                        Speech.Fight(Loc.L("Drill complete", "Ejercicio completado"), "tutorial", 1, 3f, true);
                    }
                    else
                    {
                        float frac = (float)landed / required;
                        Snd("progress" + Mathf.Clamp((int)(frac * 8), 0, 7));
                        if (Config.FightVerbosity >= 3) Speech.Fight(landed + Loc.L(" of ", " de ") + required, "tutorial", 3, 1.5f);
                    }
                    _nextIdx = 0;
                }
                _landed = landed;
            }

            var combo = stage.TryCast<TutorialComboStage>();
            if (combo == null) return;
            // Combo progress: the furthest tracker's next expected punch.
            int idx = 0;
            try
            {
                var trackers = combo.comboTrackers;
                if (trackers != null)
                    foreach (var t in trackers)
                        if (t != null && t.nextPunchIndex > idx) idx = t.nextPunchIndex;
            }
            catch { }
            if (_nextIdx >= 0 && idx != _nextIdx && ComboLength(combo) > 1)
            {
                if (idx > _nextIdx) Snd("combo_tick");
                else if (idx == 0 && _landed == _lastLandedAtTick) Snd("combo_break");
            }
            _nextIdx = idx;
            _lastLandedAtTick = _landed;
        }

        private static int _lastLandedAtTick;

        private static Il2CppSCI.Undisputed.UI.Tutorial.UITutorialPunchTimer _timer;
        private static float _nextTimerFind;
        private static int _lastWhole = -1;

        /// <summary>
        /// The drill's countdown to the opponent's next punch ("2.0" over their head): soft ticks at 3, 2 and 1
        /// seconds, rising as the punch approaches, so the block can be prepared like a sighted player does.
        /// </summary>
        private static void PunchTimer(float now)
        {
            try
            {
                if (_timer == null || !UI.MenuReader.Alive(_timer))
                {
                    _timer = null;
                    if (now < _nextTimerFind) return;
                    _nextTimerFind = now + 1f;
                    _timer = UnityEngine.Object.FindObjectOfType<Il2CppSCI.Undisputed.UI.Tutorial.UITutorialPunchTimer>();
                    if (_timer == null) return;
                }
                if (!_timer.isActiveAndEnabled) { _lastWhole = -1; return; }
                var t = _timer.GetComponentInChildren<Il2CppTMPro.TMP_Text>();
                if (t == null || !UI.UiText.Visible(t) || !float.TryParse(t.text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float left)) { _lastWhole = -1; return; }
                int whole = Mathf.CeilToInt(left);
                if (whole != _lastWhole && whole >= 1 && whole <= 3)
                {
                    Snd("countdown" + whole);
                }
                _lastWhole = whole;
            }
            catch { }
        }

        /// <summary>The drill counter on screen, "2 / 5" → (2, 5); (0, 0) when none.</summary>
        private static (int, int) Counter()
        {
            try
            {
                foreach (var t in UnityEngine.Object.FindObjectsOfType<Il2CppTMPro.TMP_Text>())
                {
                    if (t.name != "InstructionTextNumber" || !UI.UiText.Visible(t)) continue;
                    var parts = (t.text ?? "").Split('/');
                    if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out int a) && int.TryParse(parts[1].Trim(), out int b)) return (a, b);
                }
            }
            catch { }
            return (0, 0);
        }

        private static bool _pendingAnnounce;
        private static float _taskSeenAt = -1;
        private static string _lastTask = "";

        private static void OnStage(TutorialStage stage, float now)
        {
            Log.Event("Tutorial stage: " + stage.stageName + " / " + stage.progressTextKey + " (" + StageKind(stage) + ")");
            _pendingAnnounce = true;
            DueFor(stage);
            // Drills about fouls, clinches or taking a knee get the mod's tip once the coach has spoken.
            try
            {
                _topics |= Topics((stage.progressTextKey ?? "") + " " + (stage.stageName ?? ""));
                if (stage.dialogueTexts != null) foreach (var k in stage.dialogueTexts) _topics |= Topics(k ?? "");
            }
            catch { }
        }

        // ---------------------------------------------------------------- mod tips

        private const int TopicFouls = 1, TopicClinch = 2, TopicKnee = 4;
        private static int _topics, _tipped;
        private static bool _dialogueWas;

        // ---------------------------------------------------------------- sound lessons

        private static readonly List<string> DueLessons = new List<string>();
        private static readonly HashSet<string> Taught = new HashSet<string>();
        private static string _dlgText = "";
        private static float _dlgSince;
        private static bool _dlgRead;

        private static void Due(string id)
        {
            if (!Taught.Contains(id) && !DueLessons.Contains(id)) DueLessons.Add(id);
        }

        private static string StageKind(TutorialStage st)
        {
            if (st.TryCast<TutorialBlockComboStage>() != null || st.TryCast<TutorialBlockFreeComboStage>() != null) return "block";
            if (st.TryCast<TutorialComboStage>() != null || st.TryCast<TutorialFreeComboStage>() != null) return "punch";
            if (st.TryCast<TutorialPressureStage>() != null) return "pressure";
            if (st.TryCast<TutorialAdrenalineStage>() != null) return "adrenaline";
            if (st.TryCast<TutorialKOMinigameStage>() != null) return "getup";
            if (st.TryCast<TutorialKnockoutStage>() != null) return "knockout";
            return "other";
        }

        /// <summary>The sound lessons a drill needs before it starts.</summary>
        private static void DueFor(TutorialStage st)
        {
            string kind;
            try { kind = StageKind(st); } catch { return; }
            Due("intro");
            switch (kind)
            {
                case "punch": Due("attack"); break;
                case "block": Due("incoming"); Due("defence"); break;
                case "pressure": Due("ring"); Due("reading"); break;
                case "adrenaline": Due("condition"); break;
                case "knockout": Due("reading"); Due("rounds"); break;
                case "getup": Due("getup"); break;
            }
        }

        /// <summary>
        /// Plays the due lessons. On a coach's dialogue they are queued after the coach's words (no interruption) and the
        /// dialogue waits, since the game gets a neutral controller meanwhile.
        /// </summary>
        private static bool StartLessons(bool onDialogue)
        {
            if (DueLessons.Count == 0 || UI.SoundGuide.Open) return false;
            var ids = new List<string>(DueLessons);
            DueLessons.Clear();
            foreach (var id in ids) Taught.Add(id);
            Log.Event("Tutorial sound lessons: " + string.Join(", ", ids));
            UI.SoundGuide.PlayLessons(ids, onDialogue ? Loc.L("End of the sound lesson.", "Fin de la lección de sonidos.")
                                                      : Loc.L("End of the sound lesson. Back to the drill.", "Fin de la lección de sonidos. Volvemos al ejercicio."),
                                      () =>
                                      {
                                          _pendingAnnounce = true;
                                          // Ended or stopped on the coach's box: it still waits for A.
                                          if (DialogueVisible()) Speech.Say(Loc.L("Enter, or A, continues.", "Intro, o A, continúa."));
                                      }, interruptFirst: false);
            return true;
        }

        /// <summary>Starts the due lessons once a coach's dialogue has been up, unchanged, for a moment (typed out and read).</summary>
        private static void Lessons(float now)
        {
            if (DueLessons.Count == 0 || UI.SoundGuide.Open) return;
            string text = DialogueText();
            if (text != _dlgText) { _dlgText = text; _dlgSince = now; _dlgRead = false; return; }
            if (text.Length == 0) return;
            // The text is set before its typewriter runs: wait until the menu reader has sent the coach's words.
            if (!_dlgRead)
            {
                // The mod's words replace the coach's (TutorialScript): wait for those.
                string clean = TutorialScript.RewriteRaw(text) ?? System.Text.RegularExpressions.Regex.Replace(Speech.Clean(text), @"<[^>]*>", "");
                string frag = clean.Length > 24 ? clean.Substring(0, 24) : clean;
                if (Speech.SentRecently(frag, 60f)) { _dlgRead = true; _dlgSince = now; }
                else if (now - _dlgSince > 20f) { _dlgRead = true; _dlgSince = now; } // never read: go on anyway
                return;
            }
            if (now - _dlgSince > 0.3f) StartLessons(true);
        }

        // Words for the topics in the game's languages (dialogue text) and in its string keys (LOW_BLOW, CLINCH...).
        private static readonly System.Text.RegularExpressions.Regex FoulWords = new System.Text.RegularExpressions.Regex(
            @"illegal|foul|low.?blow|head.?butt|ilegal|falta|golpe bajo|cabezazo|ill[ée]gal|coup bas|coup de t[êe]te|irregolar|scorrett|colpo basso|testata|unerlaubt|regelwidrig|tiefschlag|kopfsto|nieprzepisow|faul|poni[żz]ej pasa|uderzeni[ea] g[łl]ow|запрещ|фол|ниже пояса|головой|犯规|犯規|低击|低擊|头槌|頭槌",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex ClinchWords = new System.Text.RegularExpressions.Regex(
            @"clinch|klincz|клинч|搂抱|摟抱|corps[- ]à[- ]corps",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex KneeWords = new System.Text.RegularExpressions.Regex(
            @"knee|rodilla|genou|ginocchi|knie|kolan|колен|跪",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        private static int Topics(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int t = 0;
            if (FoulWords.IsMatch(text)) t |= TopicFouls;
            if (ClinchWords.IsMatch(text)) t |= TopicClinch;
            if (KneeWords.IsMatch(text)) t |= TopicKnee;
            return t;
        }

        /// <summary>The coach's dialogue text while it is showing, or "".</summary>
        private static string DialogueText()
        {
            try
            {
                foreach (var d in UnityEngine.Object.FindObjectsOfType<Il2CppSCI.Undisputed.UI.Tutorial.UITutorialDialogueItem>())
                    if (d.displayText != null && UI.UiText.Visible(d.displayText) && !string.IsNullOrWhiteSpace(d.displayText.text)) return d.displayText.text;
            }
            catch { }
            return "";
        }

        /// <summary>
        /// When the coach's dialogue closes after talking about fouls, clinches or taking a knee (or the drill is
        /// about them), the mod says what it does about them; each topic once per game session.
        /// </summary>
        private static void DialogueTips()
        {
            string text = DialogueText();
            DialogueUp = text.Length > 0;
            if (text.Length > 0)
            {
                _dialogueWas = true;
                _topics |= Topics(text);
                if ((_topics & TopicFouls) != 0) Due("fouls");
                if ((_topics & TopicClinch) != 0) Due("rounds");
                return;
            }
            if (!_dialogueWas) return;
            _dialogueWas = false;
            SpeakTips();
        }

        /// <summary>The tips for the topics met since the last ones, each once per game session.</summary>
        private static void SpeakTips()
        {
            int todo = _topics & ~_tipped;
            _topics = 0;
            if (todo == 0) return;
            _tipped |= todo;
            // Fouls and clinches are taught by their sound lessons.
            if ((todo & TopicFouls) != 0) Due("fouls");
            if ((todo & TopicClinch) != 0) Due("rounds");
            if ((todo & TopicKnee) != 0)
                Say(Loc.L("Mod tip: taking a knee too often costs points. Once you are at the limit, the mod holds the next knee back until you press again quickly.",
                          "Consejo del mod: hincar la rodilla demasiado cuesta puntos. Cuando estás en el límite, el mod retiene la siguiente hasta que pulses otra vez rápido."));
        }

        private static void Say(string tip)
        {
            Buffers.FightLog.Add(tip);
            Speech.Say(tip);
        }

        /// <summary>What the foul guard does, with the player's own foul buttons and the current setting.</summary>
        internal static string FoulTip()
        {
            string hb = Input.FoulGuard.Buttons(Input.FoulGuard.Kind.Headbutt), lb = Input.FoulGuard.Buttons(Input.FoulGuard.Kind.LowBlow);
            string s = Loc.L("Mod tip: headbutts, ", "Consejo del mod: los cabezazos, ") + hb + Loc.L(", and low blows, ", ", y los golpes bajos, ") + lb +
                       Loc.L(", are fouls: the referee warns, takes points, then disqualifies. ", ", son faltas: el árbitro avisa, quita puntos y luego descalifica. ");
            s += Config.FoulGuard == 1 ? Loc.L("The mod's foul guard holds them back so they are never thrown by accident: press twice quickly to throw one. ", "La protección contra faltas del mod las retiene para que nunca se lancen por accidente: pulsa dos veces rápido para lanzar una. ")
               : Config.FoulGuard == 2 ? Loc.L("The mod's foul guard blocks them. ", "La protección contra faltas del mod las bloquea. ")
               : Loc.L("The mod's foul guard is off. ", "La protección contra faltas del mod está desactivada. ");
            return s + Loc.L("Shift F1 opens the mod settings.", "Mayúscula F1 abre los ajustes del mod.");
        }

        /// <summary>The coach's dialogue box is showing (the drill starts when it closes).</summary>
        private static bool DialogueVisible()
        {
            try
            {
                foreach (var d in UnityEngine.Object.FindObjectsOfType<Il2CppSCI.Undisputed.UI.Tutorial.UITutorialDialogueItem>())
                    if (d.displayText != null && UI.UiText.Visible(d.displayText) && !string.IsNullOrWhiteSpace(d.displayText.text)) return true;
            }
            catch { }
            return false;
        }

        /// <summary>The task line of the drill ("Land 5 Jabs X (U)"), icons as keys.</summary>
        private static string TaskText()
        {
            try
            {
                foreach (var t in UnityEngine.Object.FindObjectsOfType<Il2CppTMPro.TMP_Text>())
                {
                    if (t.name != "InstructionText" || !UI.UiText.Visible(t)) continue;
                    if (!UI.UiText.Path(t.transform).Contains("/TutorialTasks/")) continue;
                    return Speech.Clean(UI.UiText.WithIcons(t, t.text ?? ""));
                }
            }
            catch { }
            return "";
        }

        private static string TaskKey()
        {
            try
            {
                foreach (var t in UnityEngine.Object.FindObjectsOfType<Il2CppTMPro.TMP_Text>())
                    if (t.name == "InstructionText" && UI.UiText.Path(t.transform).Contains("/TutorialTasks/"))
                        return System.Text.RegularExpressions.Regex.Replace(t.text ?? "", "<[^>]*>", "").Trim();
            }
            catch { }
            return "";
        }

        /// <summary>Announces the drill once the dialogue is gone and the task line is up (or changed).</summary>
        private static void AnnounceWhenReady(float now)
        {
            if (DialogueVisible() || UI.SoundGuide.Open) return;
            string task = TaskText();
            if (task.Length == 0) { _taskSeenAt = -1; return; }
            // A drill with no dialogue before it: its lessons play first, then the drill is announced.
            if (StartLessons(false)) return;
            if (_taskSeenAt < 0) _taskSeenAt = now;
            // Prefer the button version of the alternating icon (keys are easier than stick flicks), for up to 2 s.
            if (task.Contains("stick") && !task.Contains("(U)") && !task.Contains("(I)") && !task.Contains("(J)") && !task.Contains("(K)") && now - _taskSeenAt < 4f) return;
            // The task icon alternates between the button and the stick alternative: compare the words only.
            string key = TaskKey();
            if (!_pendingAnnounce && key == _lastTask) return;
            _pendingAnnounce = false;
            _lastTask = key;
            var stage = CurrentStage();
            var combo = stage?.TryCast<TutorialComboStage>();
            string text = task;
            if (combo != null && ComboLength(combo) > 1) text += ". " + ComboWords(combo);
            var free = stage?.TryCast<TutorialFreeComboStage>();
            if (free != null)
                text += ". " + Loc.L("Any combination of ", "Cualquier combinación de ") + free.numberOfPunches + Loc.L(" punches that land in a row.", " golpes que conecten seguidos.");
            SpeakTips();
            Buffers.FightLog.Add(text);
            Speech.Say(text);
            if (combo != null) ScheduleDemo(combo, now + 0.4f + text.Length * 0.055f);
        }

        internal static void SpeakDrill()
        {
            var stage = CurrentStage();
            if (stage == null) { Speech.Say(Loc.Get("nothing")); return; }
            var combo = stage.TryCast<TutorialComboStage>();
            string task = TaskText();
            var sb = new StringBuilder(task.Length > 0 ? task : Pretty(stage.stageName));
            if (combo != null)
            {
                var (l, r) = Counter();
                if (r > 0) sb.Append(", ").Append(l).Append(Loc.L(" of ", " de ")).Append(r);
                string words = ComboWords(combo);
                if (words.Length > 0) sb.Append(". ").Append(words);
                ScheduleDemo(combo, Time.unscaledTime + 0.4f + sb.Length * 0.055f);
            }
            Speech.Say(sb.ToString());
        }

        private static int ComboLength(TutorialComboStage combo)
        {
            try
            {
                var trackers = combo.comboTrackers;
                if (trackers != null && trackers.Length > 0 && trackers[0] != null && trackers[0].punch != null) return trackers[0].punch.Length;
            }
            catch { }
            return 0;
        }

        private static IEnumerable<TutorialComboStageData.TutorialPunchData> FirstCombo(TutorialComboStage combo)
        {
            var trackers = combo.comboTrackers;
            if (trackers == null || trackers.Length == 0 || trackers[0] == null || trackers[0].punch == null) yield break;
            foreach (var p in trackers[0].punch) if (p != null) yield return p;
        }

        /// <summary>"Left jab, U. Right straight, I." with the keys; every accepted combo when the drill takes several.</summary>
        private static string ComboWords(TutorialComboStage combo)
        {
            var combos = new List<string>();
            try
            {
                var trackers = combo.comboTrackers;
                if (trackers != null)
                    foreach (var t in trackers)
                    {
                        if (t == null || t.punch == null) continue;
                        var parts = new List<string>();
                        foreach (var p in t.punch) if (p != null) parts.Add(PunchWords(p));
                        if (parts.Count > 0) combos.Add(string.Join(Loc.L(", then ", ", luego "), parts));
                        if (combos.Count >= 4) break;
                    }
            }
            catch { }
            if (combos.Count == 0) return "";
            if (combos.Count == 1) return (combos[0].Contains("then") ? Loc.L("Combo: ", "Combinación: ") : "") + combos[0] + ".";
            var sb = new StringBuilder(Loc.L("Any of these combos. ", "Cualquiera de estas combinaciones. "));
            for (int i = 0; i < combos.Count; i++) sb.Append(i + 1).Append(": ").Append(combos[i]).Append(". ");
            return sb.ToString();
        }

        private static string PunchWords(TutorialComboStageData.TutorialPunchData p)
        {
            bool left = p.handUsed == Punch.HandUsed.Left, right = p.handUsed == Punch.HandUsed.Right;
            string hand = left ? Loc.C("hand", "left", "izquierdo") : right ? Loc.C("hand", "right", "derecho") : "";
            string type, key;
            switch (p.punchType)
            {
                case Punch.PunchType.Hook: type = Loc.L("hook", "gancho"); key = left ? "J" : right ? "K" : "J / K"; break;
                case Punch.PunchType.Uppercut: type = Loc.L("uppercut", "uppercut"); key = left ? "N" : right ? "M" : "N / M"; break;
                case Punch.PunchType.Jab:
                    type = p.isStraight ? Loc.L("straight", "recto") : Loc.L("jab", "jab");
                    if (left || right) key = left ? "U" : "I";
                    else
                    {
                        // No hand given: the jab is the lead hand, the straight the rear hand.
                        bool southpaw = FightReader.PlayerSouthpaw;
                        bool leftHand = p.isStraight ? southpaw : !southpaw;
                        key = leftHand ? "U" : "I";
                        hand = leftHand ? Loc.C("hand", "left", "izquierdo") : Loc.C("hand", "right", "derecho");
                    }
                    break;
                default: type = Loc.L("any punch", "cualquier golpe"); key = "U I J K"; break;
            }
            bool body = p.target == Punch.Target.Body;
            if (body) key = Loc.L("hold Q and ", "mantén Q y ") + key;
            string w = hand.Length == 0 ? type + Loc.L(" with either hand", " con cualquier mano") : Loc.NounFirst ? type + " " + hand : hand + " " + type;
            if (body) w += Loc.L(" to the body", " al cuerpo");
            return w + ", " + key;
        }

        /// <summary>Plays the combo as punch cues, 350 ms apart: pan by the player's hand, pitch by target.</summary>
        private static void ScheduleDemo(TutorialComboStage combo, float start)
        {
            Scheduled.Clear();
            float at = start;
            try
            {
                foreach (var p in FirstCombo(combo))
                {
                    string type = p.punchType == Punch.PunchType.Hook ? "hook" : p.punchType == Punch.PunchType.Uppercut ? "uppercut" : "jab";
                    string target = p.target == Punch.Target.Body ? "body" : "head";
                    float pan = p.handUsed == Punch.HandUsed.Left ? -0.6f : p.handUsed == Punch.HandUsed.Right ? 0.6f : 0f;
                    Scheduled.Add((at, "punch_" + type + "_" + target, pan));
                    at += 0.35f;
                }
            }
            catch { }
        }

        private static string Pretty(string n)
        {
            if (string.IsNullOrEmpty(n)) return Loc.L("Drill", "Ejercicio");
            return UI.MenuReader.CleanName(n.Replace("Stage", "").Replace("Tutorial", ""));
        }
    }
}
