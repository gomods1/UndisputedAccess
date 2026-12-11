using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2CppTMPro;
using UndisputedAccess.Core;
using UndisputedAccess.UI;
using UnityEngine;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// The judges' scorecard after a fight (GUI/InGame - Results/InGame - ScorecardPrefab): a grid of
    /// round scores per judge. Read as one line per judge ("Juan Garcia: Ali 35, Usyk 40. Rounds: 9 10, ..."),
    /// spoken when the card appears and kept in the Screen buffer.
    /// </summary>
    internal static class Scorecard
    {
        private static float _next;
        private static string _lastSig = "";

        private static bool _showing;

        /// <summary>The card when it is on screen (the results pages slide in and out of view), or null.</summary>
        internal static Transform Card()
        {
            var go = GameObject.Find("GUI/InGame - Results/InGame - ScorecardPrefab/ScorecardCanvas/ScorecardAnchors/TransitionContainer/Scorecard");
            if (go == null || !go.activeInHierarchy) return null;
            // Off screen when hidden (it slides sideways); its texts may still be fading in when it arrives.
            if (!UiText.OnScreen(go.GetComponent<RectTransform>())) return null;
            return go.transform;
        }

        internal static void Update()
        {
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + 0.5f;
            var card = Card();
            bool results = MenuReader.CurrentMenuType == "UIFightResultManager";
            if (card == null)
            {
                _lastSig = "";
                // The card slid away and uncovered the punch stats: the results screen is read again.
                if (_showing && results) MenuReader.Reannounce();
                _showing = false;
                return;
            }
            _showing = true;
            var lines = Build(card);
            if (lines.Count == 0) return;
            string sig = string.Join("|", lines);
            if (sig == _lastSig) return;
            _lastSig = sig;
            Buffers.Screen.Set(lines);
            Buffers.Select(Buffers.Screen);
            // On the results screen the menu reader reads the card with the winner.
            if (!results) Speech.Say(string.Join(". ", lines));
        }

        private static string T(Transform t)
        {
            if (t == null) return "";
            var tmp = t.GetComponent<TMP_Text>();
            return tmp != null && tmp.isActiveAndEnabled ? Speech.Clean(tmp.text) : "";
        }

        internal static List<string> Build(Transform card)
        {
            var lines = new List<string> { Loc.L("Scorecard", "Tarjeta de puntuación") };
            string referee = T(card.Find("Background/Fight Data/RefereeName"));
            if (referee.Length > 0) lines.Add(referee);
            string red = FightReader.RedName, blue = FightReader.BlueName;
            var judges = card.Find("Background/Judges");
            if (judges == null) return lines;
            // In the order shown on the card, top to bottom.
            var shown = new[] { "RedJudge", "WhiteJudge", "BlueJudge" }.Select(n => judges.Find(n))
                .Where(j => j != null && j.gameObject.activeInHierarchy).OrderByDescending(j => j.position.y).ToList();
            foreach (var j in shown)
            {
                string name = T(j.Find("JudgeNameBackground/JudgeName"));
                string leftTotal = T(j.Find("Background/Right/Totals/LeftPlayer/Score"));
                string rightTotal = T(j.Find("Background/Right/Totals/RightPlayer/Score"));
                var rounds = new List<string>();
                var scores = j.Find("Background/Centre/Scores");
                if (scores != null)
                {
                    for (int r = 1; r <= 12; r++)
                    {
                        var round = scores.Find("Score - Round " + r);
                        if (round == null) continue;
                        string a = T(round.Find("Red/Text - Score")), b = T(round.Find("Blue/Text - Score"));
                        if (a.Length == 0 || a == "-") continue;
                        rounds.Add(a + "-" + b);
                    }
                }
                var sb = new StringBuilder();
                sb.Append(Loc.L("Judge ", "Juez ")).Append(name).Append(": ").Append(red).Append(' ').Append(leftTotal)
                  .Append(", ").Append(blue).Append(' ').Append(rightTotal);
                if (rounds.Count > 0) sb.Append(". ").Append(Loc.L("Rounds: ", "Asaltos: ")).Append(string.Join(", ", rounds));
                lines.Add(sb.ToString());
            }
            return lines;
        }
    }
}
