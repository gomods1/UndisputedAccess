using Il2CppSCI.Undisputed;
using Il2CppSCI.Undisputed.UI;
using UndisputedAccess.Core;

namespace UndisputedAccess.UI
{
    /// <summary>
    /// Side select: each controller icon slides between the red corner (left), the middle and the blue
    /// corner (right). A sighted player sees where the icons sit; this handler says it and speaks changes.
    /// </summary>
    internal static class SideSelectHandler
    {
        private static string _last = "";

        internal static string OnScreen(UIMenuBase menu)
        {
            _last = State(menu);
            string prompts = Prompts.Describe(MenuReader.ScreenRoot(menu));
            return Loc.L("Side select. ", "Selección de lado. ") + _last + ". " +
                   Prompts.ButtonWords("dpadhorizontal") +
                   Loc.L(" moves your controller to the red corner on the left or the blue corner on the right; the other side is the CPU. X toggles an AI only fight. ",
                         " mueve tu mando a la esquina roja a la izquierda o a la azul a la derecha; el otro lado es la CPU. X alterna un combate solo de IA. ") +
                   prompts;
        }

        internal static void Update(UIMenuBase menu)
        {
            string s = State(menu);
            if (s != _last)
            {
                _last = s;
                Speech.Say(s, true);
            }
        }

        private static string State(UIMenuBase menu)
        {
            try
            {
                var ss = menu.TryCast<UISideSelect>();
                if (ss == null) return "";
                string p1 = Player(ss.p1Selection, Loc.L("Player 1", "Jugador 1"));
                string p2 = Player(ss.p2Selection, Loc.L("Player 2", "Jugador 2"));
                return p2.Length > 0 ? p1 + ". " + p2 : p1;
            }
            catch { return ""; }
        }

        private static string Player(UISideSelectPlayer p, string label)
        {
            if (p == null) return "";
            if (p.isAI) return "";
            string side = p.currentSide switch
            {
                BoxerID.BoxerOne => Loc.L("red corner, left", "esquina roja, izquierda"),
                BoxerID.BoxerTwo => Loc.L("blue corner, right", "esquina azul, derecha"),
                _ => Loc.L("middle, no side chosen", "en el centro, sin lado elegido"),
            };
            string s = label + ": " + side;
            if (p.isLockedIn) s += ", " + Loc.L("locked in", "confirmado");
            return s;
        }
    }
}
