using System;
using System.Runtime.InteropServices;

namespace UndisputedAccess.Input
{
    /// <summary>
    /// Real XInput controllers, read directly from Windows. The game does not see them (they are hidden so it
    /// never binds the fight to one of them); their state is merged into the virtual controller instead, which
    /// lets the mod rotate the movement stick to be opponent-relative for gamepad players too.
    /// </summary>
    internal static class XInputPads
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger, bRightTrigger;
            public short sThumbLX, sThumbLY, sThumbRX, sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public XINPUT_GAMEPAD Gamepad;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern uint GetState(uint user, out XINPUT_STATE state);

        private static readonly bool[] Missing = new bool[4];
        private static readonly double[] RetryAt = new double[4];
        private static bool _unavailable;

        /// <summary>How many real controllers answered on the last read.</summary>
        internal static int Connected { get; private set; }

        private const int Deadzone = 7849; // XINPUT_GAMEPAD_LEFT_THUMB_DEADZONE

        internal static void Merge(ref VirtualPad.PadState s, bool analogTriggers)
        {
            if (_unavailable) return;
            int connected = 0;
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            for (uint i = 0; i < 4; i++)
            {
                // Polling an empty slot is slow in XInput: retry empty slots once a second.
                if (Missing[i] && now < RetryAt[i]) continue;
                uint r;
                XINPUT_STATE st;
                try { r = GetState(i, out st); }
                catch (DllNotFoundException) { _unavailable = true; return; }
                catch (EntryPointNotFoundException) { _unavailable = true; return; }
                if (r != 0) { Missing[i] = true; RetryAt[i] = now + 1.0; continue; }
                Missing[i] = false;
                connected++;
                var g = st.Gamepad;
                s.Buttons |= g.wButtons;
                if (g.bLeftTrigger > s.LT) s.LT = g.bLeftTrigger;
                if (g.bRightTrigger > s.RT) s.RT = g.bRightTrigger;
                if (Mag(g.sThumbLX, g.sThumbLY) > Math.Max(Deadzone, Mag(s.LX, s.LY))) { s.LX = g.sThumbLX; s.LY = g.sThumbLY; }
                if (Mag(g.sThumbRX, g.sThumbRY) > Math.Max(Deadzone, Mag(s.RX, s.RY))) { s.RX = g.sThumbRX; s.RY = g.sThumbRY; }
            }
            Connected = connected;
        }

        /// <summary>Counts the connected controllers without merging (when the game reads them itself).</summary>
        internal static void Count()
        {
            var s = default(VirtualPad.PadState);
            Merge(ref s, false);
        }

        private static int Mag(short x, short y) => (int)Math.Sqrt((double)x * x + (double)y * y);
    }
}
