using System.Collections.Generic;
using Il2CppTMPro;
using UndisputedAccess.Core;
using UndisputedAccess.UI;
using UnityEngine;

namespace UndisputedAccess.Fight
{
    /// <summary>
    /// The corner between rounds (GUI/InGame - Recovery): each boxer's health and stamina with what the rest gave back
    /// ("90%, +3%"), which count up for a few seconds. Read once they settle: "Recovery. You: health 90%, up 3; stamina 100%, up 6.
    /// Usyk: health 100%; stamina 85%, up 3." The damage panels beside them are in the round summary.
    /// </summary>
    internal static class Recovery
    {
        private const string Root = "GUI/InGame - Recovery/RecoveryCanvas/RecoveryAnchors";
        private static float _next, _stableSince;
        private static string _sig = "", _spoken = "";

        internal static void Update()
        {
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + 0.25f;
            var root = GameObject.Find(Root);
            if (root == null || !root.activeInHierarchy || FightReader.Live || !FightReader.InFight || MenuReader.Loading) { _sig = ""; _spoken = ""; return; }
            string left = Side(root.transform, "Left"), right = Side(root.transform, "Right");
            if (left.Length == 0 && right.Length == 0) { _sig = ""; _spoken = ""; return; }
            string sig = left + "|" + right;
            if (sig != _sig) { _sig = sig; _stableSince = now; return; }
            if (now - _stableSince < 1.2f || sig == _spoken) return;
            _spoken = sig;
            bool meLeft = FightReader.PlayerIsLeft;
            string me = meLeft ? left : right, opp = meLeft ? right : left;
            var lines = new List<string>
            {
                Loc.L("Recovery", "Recuperación"),
                Loc.L("You: ", "Tú: ") + me,
                (meLeft ? FightReader.BlueName : FightReader.RedName) + ": " + opp,
            };
            foreach (var l in lines) Buffers.Events.Add(l);
            Speech.Say(string.Join(". ", lines));
        }

        private static string T(Transform root, string path)
        {
            var t = root.Find(path);
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            return tmp != null && UiText.Visible(tmp) ? Speech.Clean(tmp.text) : "";
        }

        private static string Bar(Transform bars, string what, string word)
        {
            string cur = T(bars, what + "/" + what + "/Current"), rec = T(bars, what + "/" + what + "/Recovered");
            if (cur.Length == 0) return "";
            string s = word + " " + cur;
            if (rec.StartsWith("+")) s += Loc.L(", up ", ", sube ") + rec.Substring(1);
            return s;
        }

        private static string Side(Transform root, string side)
        {
            var bars = root.Find(side + "Side/" + side + "PlayerRecovery/Recovery/BarBackground/Bars");
            if (bars == null || !bars.gameObject.activeInHierarchy) return "";
            string h = Bar(bars, "Health", Loc.L("health", "salud")), s = Bar(bars, "Stamina", Loc.L("stamina", "resistencia"));
            if (h.Length == 0 && s.Length == 0) return "";
            return h + (h.Length > 0 && s.Length > 0 ? "; " : "") + s;
        }
    }
}
