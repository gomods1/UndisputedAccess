using System;
using System.Runtime.InteropServices;
using UndisputedAccess.Core;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;

namespace UndisputedAccess.Input
{
    /// <summary>
    /// The controller emulator. Undisputed only reads gamepads, so the mod adds a virtual Xbox controller
    /// to Unity's Input System, inside the game process (no driver, nothing installed system wide), and
    /// feeds it from the keyboard.
    ///
    /// Latency: the keyboard is read with GetAsyncKeyState inside InputSystem.onBeforeUpdate, and the state
    /// event is queued there. Events queued from onBeforeUpdate are processed in the same input update, so
    /// a key press reaches the game in the same frame a real controller's press would.
    ///
    /// The device is described as an XInput device, so the Input System gives it the XInputControllerWindows
    /// layout and the game shows Xbox button prompts. State format 'XINP' (XInputControllerWindowsState):
    ///   ushort buttons, byte leftTrigger, byte rightTrigger, short lx, ly, rx, ry  (12 bytes).
    /// If that layout is unavailable, a plain Gamepad ('GPAD', GamepadState, 28 bytes) is used.
    /// </summary>
    internal static class VirtualPad
    {
        internal static InputDevice Device { get; private set; }
        private static bool _xinput;
        private static IntPtr _buf;
        private static Il2CppSystem.Action _callback;
        private static PadState _sent;
        private static bool _haveSent;
        private static bool _keyboardHidden;
        private static int _failures;

        /// <summary>When true (the mod settings menu), the pad sends neutral state regardless of keys.</summary>
        internal static bool Suspended;
        /// <summary>While suspended: the real controllers' buttons, for the mod menu.</summary>
        internal static volatile ushort RawPadButtons;

        /// <summary>
        /// Analog trigger emulation (the get-up minigame needs partial trigger pressure): while true, Left Shift
        /// and Space raise their trigger gradually while held and lower it gradually when released.
        /// </summary>
        internal static bool AnalogTriggers;
        /// <summary>Debug playtest only: simulated trigger keys (a bot that follows the get-up cues).</summary>
        internal static bool? BotLT, BotRT;
        /// <summary>Trigger travel per second in analog mode (0..1 range).</summary>
        internal static float AnalogRate = 1.1f;
        private static float _lt, _rt;
        private static double _lastAnalog;

        /// <summary>
        /// Opponent-relative movement: the game moves the boxer relative to the camera (stick up = into the
        /// screen), which cannot be followed by ear as the camera swings around the ring. When on, the fight
        /// reader supplies each frame how the boxer's axes (right, toward the opponent) map onto the stick axes.
        /// </summary>
        internal static bool RelativeMove;
        internal static float RxX, RxY, FwX, FwY;

        /// <summary>Left stick vertical value held by a mod helper (scrolling a document); 0 = none.</summary>
        internal static short HoldLeftStickY;

        internal struct PadState : IEquatable<PadState>
        {
            public ushort Buttons; // XInput bit layout
            public byte LT, RT;
            public short LX, LY, RX, RY;
            public bool Equals(PadState o) => Buttons == o.Buttons && LT == o.LT && RT == o.RT && LX == o.LX && LY == o.LY && RX == o.RX && RY == o.RY;
        }

        // XInput button bits.
        internal const ushort DpadUp = 0x0001, DpadDown = 0x0002, DpadLeft = 0x0004, DpadRight = 0x0008,
            Start = 0x0010, Back = 0x0020, LThumb = 0x0040, RThumb = 0x0080, LB = 0x0100, RB = 0x0200,
            A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;

        // Bindings by physical key position (scan codes), resolved to virtual keys at startup.
        private static int vW, vA, vS, vD, vJ, vK, vU, vI, vQ, vE, vT, vF, vG, vH, vC, vV, vP, vO, vGrave, vN, vM;

        /// <summary>A pulse injected by the mod itself (for example "accept" on the terms screen when asked).</summary>
        private static ushort _pulseButtons;
        private static int _pulseFrames;

        internal static bool Ready => Device != null;

        internal static void ResolveKeys()
        {
            vW = Keys.FromScan(0x11); vA = Keys.FromScan(0x1E); vS = Keys.FromScan(0x1F); vD = Keys.FromScan(0x20);
            vJ = Keys.FromScan(0x24); vK = Keys.FromScan(0x25); vU = Keys.FromScan(0x16); vI = Keys.FromScan(0x17);
            vQ = Keys.FromScan(0x10); vE = Keys.FromScan(0x12); vT = Keys.FromScan(0x14); vF = Keys.FromScan(0x21);
            vG = Keys.FromScan(0x22); vH = Keys.FromScan(0x23); vC = Keys.FromScan(0x2E); vV = Keys.FromScan(0x2F);
            vP = Keys.FromScan(0x19); vO = Keys.FromScan(0x18); vGrave = Keys.FromScan(0x29);
            vN = Keys.FromScan(0x31); vM = Keys.FromScan(0x32);
        }

        internal static bool Create()
        {
            if (Device != null) return true;
            ResolveKeys();
            try
            {
                var desc = new InputDeviceDescription();
                desc.interfaceName = "XInput";
                desc.product = "Undisputed Access Virtual Controller";
                desc.manufacturer = "Undisputed Access";
                desc.capabilities = "{\"userIndex\":3,\"type\":1,\"subType\":1,\"flags\":0}";
                Device = InputSystem.AddDevice(desc);
                _xinput = Device != null && Device.stateBlock.format.ToString() == "XINP";
            }
            catch (Exception ex)
            {
                Log.Warn("XInput-described virtual device failed: " + ex.Message);
                Device = null;
            }
            if (Device == null)
            {
                try
                {
                    Device = InputSystem.AddDevice("Gamepad", "UndisputedAccessPad");
                    _xinput = false;
                }
                catch (Exception ex)
                {
                    Log.Error("Virtual gamepad could not be created: " + ex);
                    return false;
                }
            }
            if (Device == null) return false;

            _buf = Marshal.AllocHGlobal(128);
            _callback = (Il2CppSystem.Action)(System.Action)OnBeforeUpdate;
            InputSystem.add_onBeforeUpdate(_callback);
            Log.Info($"Virtual controller created: layout {Device.layout}, format {Device.stateBlock.format}, id {Device.deviceId}, xinput {_xinput}");
            HideKeyboard(Config.DisableGameKeyboard);
            return true;
        }

        /// <summary>
        /// Hides the physical keyboard from the game (the mod reads keys through Windows directly),
        /// so a key never acts twice: once as a keyboard key and once as a controller button.
        /// </summary>
        internal static void HideKeyboard(bool hide)
        {
            try
            {
                var kb = Keyboard.current;
                if (kb == null) return;
                if (hide && kb.enabled) { InputSystem.DisableDevice(kb); _keyboardHidden = true; Log.Info("Game keyboard device disabled."); }
                else if (!hide && _keyboardHidden) { InputSystem.EnableDevice(kb); _keyboardHidden = false; }
            }
            catch (Exception ex) { Log.Warn("Keyboard hide failed: " + ex.Message); }
        }

        private static readonly System.Collections.Generic.List<InputDevice> HiddenPads = new System.Collections.Generic.List<InputDevice>();

        /// <summary>
        /// Hides (disables) every gamepad except the virtual one, or gives them back. The game binds the fight
        /// to one gamepad per player; an idle real controller would otherwise receive the fight.
        /// </summary>
        internal static void HideOtherPads(bool hide)
        {
            try
            {
                if (hide)
                {
                    foreach (var d in InputSystem.devices)
                    {
                        if (Device != null && d.deviceId == Device.deviceId) continue;
                        if (d.TryCast<Gamepad>() == null || !d.enabled) continue;
                        InputSystem.DisableDevice(d);
                        HiddenPads.Add(d);
                        Log.Info($"Other controller hidden from the game: {d.deviceId} {d.displayName}");
                    }
                }
                else
                {
                    foreach (var d in HiddenPads) { try { InputSystem.EnableDevice(d); } catch { } }
                    HiddenPads.Clear();
                }
            }
            catch (Exception ex) { Log.Warn("Controller hide failed: " + ex.Message); }
        }

        /// <summary>Hold buttons for a few frames from mod code.</summary>
        internal static void Pulse(ushort buttons, int frames = 3)
        {
            _pulseButtons = buttons;
            _pulseFrames = frames;
        }

        /// <summary>
        /// The emulated controller's state: the keyboard, merged with every real XInput controller (read natively,
        /// since the game no longer sees them directly), then the fight's opponent-relative stick rotation and
        /// the View-button mod chords.
        /// </summary>
        private static PadState ReadInput()
        {
            var s = new PadState();
            if (_pulseFrames > 0) { s.Buttons |= _pulseButtons; }
            if (HoldLeftStickY != 0 && Keys.GameHasFocus()) { s.LY = HoldLeftStickY; return s; }
            if (!Config.PadEnabled || !Keys.GameHasFocus()) return s;
            if (Suspended)
            {
                // A mod menu owns the input: the game gets a neutral controller, the menu reads the real pads.
                var raw = new PadState();
                if (Config.HideOtherPads) XInputPads.Merge(ref raw, false);
                RawPadButtons = raw.Buttons;
                return s;
            }
            RawPadButtons = 0;
            ReadKeyboard(ref s);
            // Real controllers go through the emulator only while hidden from the game (else they would act twice).
            if (Config.HideOtherPads) XInputPads.Merge(ref s, AnalogTriggers);
            ViewChords(ref s);
            FoulGuard.Filter(ref s);
            if (RelativeMove) Rotate(ref s.LX, ref s.LY);
            return s;
        }

        private static void ReadKeyboard(ref PadState s)
        {
            // The screen reader owns the keyboard while its modifier is held; Alt is for Alt+Tab.
            // Control is the mod's review modifier (Control+arrows, Control+Shift+D): the keyboard goes neutral.
            if (Keys.ScreenReaderModifier || Keys.Alt || Keys.Ctrl) return;

            ushort b = s.Buttons;
            if (Keys.Down(Keys.VK_UP)) b |= DpadUp;
            if (Keys.Down(Keys.VK_DOWN)) b |= DpadDown;
            if (Keys.Down(Keys.VK_LEFT)) b |= DpadLeft;
            if (Keys.Down(Keys.VK_RIGHT)) b |= DpadRight;
            if (Keys.Down(Keys.VK_RETURN) || Keys.Down(vJ)) b |= A;
            if (Keys.Down(Keys.VK_ESCAPE) || Keys.Down(Keys.VK_BACK) || Keys.Down(vK)) b |= B;
            if (Keys.Down(vU)) b |= X;
            if (Keys.Down(vI)) b |= Y;
            // One-key chords for the fight's two-button punches (left uppercut A+X, right uppercut B+Y).
            if (Keys.Down(vN)) b |= (ushort)(A | X);
            if (Keys.Down(vM)) b |= (ushort)(B | Y);
            if (Keys.Down(vQ)) b |= LB;
            if (Keys.Down(vE)) b |= RB;
            if (Keys.Down(vC)) b |= LThumb;
            if (Keys.Down(vV)) b |= RThumb;
            if (Keys.Down(Keys.VK_TAB) || Keys.Down(vP)) b |= Start;
            if (Keys.Down(vGrave) || Keys.Down(vO)) b |= Back;
            s.Buttons = b;

            if (AnalogTriggers)
            {
                // Keys are on or off; the get-up minigame needs partial pressure: ramp while held.
                double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
                float dt = (float)Math.Min(0.1, Math.Max(0, now - _lastAnalog));
                _lastAnalog = now;
                bool lk = BotLT ?? Keys.Down(Keys.VK_LSHIFT), rk = BotRT ?? Keys.Down(Keys.VK_SPACE);
                _lt = Math.Max(0f, Math.Min(1f, _lt + (lk ? AnalogRate : -AnalogRate) * dt));
                _rt = Math.Max(0f, Math.Min(1f, _rt + (rk ? AnalogRate : -AnalogRate) * dt));
                s.LT = (byte)(_lt * 255);
                s.RT = (byte)(_rt * 255);
            }
            else
            {
                _lt = _rt = 0;
                _lastAnalog = UnityEngine.Time.realtimeSinceStartupAsDouble;
                if (Keys.Down(Keys.VK_LSHIFT)) s.LT = 255;
                if (Keys.Down(Keys.VK_SPACE)) s.RT = 255;
            }

            s.LX = Axis(Keys.Down(vA), Keys.Down(vD));
            s.LY = Axis(Keys.Down(vS), Keys.Down(vW));
            s.RX = Axis(Keys.Down(vF) || Keys.Down(Keys.VK_NUMPAD4), Keys.Down(vH) || Keys.Down(Keys.VK_NUMPAD6));
            s.RY = Axis(Keys.Down(vG) || Keys.Down(Keys.VK_NUMPAD5) || Keys.Down(Keys.VK_NUMPAD2), Keys.Down(vT) || Keys.Down(Keys.VK_NUMPAD8));
            // Diagonals: scale to the unit circle so a diagonal is not "more than full" deflection.
            Normalize(ref s.LX, ref s.LY);
            Normalize(ref s.RX, ref s.RY);
        }

        /// <summary>Boxer space (x right, y toward the opponent) to camera space (stick x right, stick y up), length kept.</summary>
        private static void Rotate(ref short lx, ref short ly)
        {
            if (lx == 0 && ly == 0) return;
            float x = lx / 32767f, y = ly / 32767f;
            float len = (float)Math.Sqrt(x * x + y * y);
            float sx = x * RxX + y * FwX, sy = x * RxY + y * FwY;
            float l2 = (float)Math.Sqrt(sx * sx + sy * sy);
            if (l2 > 0.001f) { sx = sx / l2 * len; sy = sy / l2 * len; }
            lx = (short)Math.Max(-32767, Math.Min(32767, sx * 32767));
            ly = (short)Math.Max(-32767, Math.Min(32767, sy * 32767));
        }

        /// <summary>
        /// Gamepad players' mod keys: while View (Back) is held, the d-pad is taken from the game and used for
        /// status (up), distance and ring position (right), round (down), repeat (left); View + Start opens the
        /// mod settings. View itself still reaches the game.
        /// </summary>
        private static void ViewChords(ref PadState s)
        {
            bool view = (s.Buttons & Back) != 0;
            // View + Start opens the mod settings; Start is kept from the game (it would pause).
            ushort chordButtons = DpadUp | DpadDown | DpadLeft | DpadRight | Start;
            ushort dpad = (ushort)(s.Buttons & chordButtons);
            if (view && dpad != 0)
            {
                ushort fresh = (ushort)(dpad & ~_chordPrev);
                if (fresh != 0) ChordPressed = fresh;
                s.Buttons &= unchecked((ushort)~chordButtons);
            }
            _chordPrev = view ? dpad : (ushort)0;
        }

        private static ushort _chordPrev;
        /// <summary>A View+d-pad chord pressed since the main thread last looked (read and cleared by ModKeys).</summary>
        internal static volatile ushort ChordPressed;

        private static short Axis(bool neg, bool pos) => (short)(neg == pos ? 0 : (pos ? 32767 : -32767));

        private static void Normalize(ref short x, ref short y)
        {
            if (x != 0 && y != 0)
            {
                x = (short)(x * 0.7071f);
                y = (short)(y * 0.7071f);
            }
        }

        /// <summary>Current emulated state, for the mod's own queries (for example "is block held").</summary>
        internal static PadState Current => _sent;

        private static void OnBeforeUpdate()
        {
            try
            {
                if (Device == null || !Device.added) return;
                var s = ReadInput();
                if (_pulseFrames > 0) _pulseFrames--;
                if (_haveSent && s.Equals(_sent) && !AnalogTriggers) return;
                Send(s);
                if (Config.Debug && !s.Equals(_sent))
                    Log.Debug($"Pad {s.Buttons:X4} LT{s.LT} RT{s.RT} L({s.LX},{s.LY}) update={InputState.currentUpdateType} focus={Keys.GameHasFocus()}");
                _sent = s;
                _haveSent = true;
            }
            catch (Exception ex)
            {
                if (++_failures <= 5) Log.Error("Virtual pad update failed: " + ex);
            }
        }

        private static unsafe void Send(PadState s)
        {
            byte* p = (byte*)_buf;
            int stateSize = _xinput ? 12 : 28;
            int total = 24 + stateSize;
            *(int*)(p + 0) = FourCC('S', 'T', 'A', 'T');
            *(ushort*)(p + 4) = (ushort)total;
            *(ushort*)(p + 6) = (ushort)Device.deviceId;
            *(uint*)(p + 8) = 0;
            *(double*)(p + 12) = 0;
            byte* st = p + 24;
            if (_xinput)
            {
                *(int*)(p + 20) = FourCC('X', 'I', 'N', 'P');
                *(ushort*)(st + 0) = s.Buttons;
                st[2] = s.LT;
                st[3] = s.RT;
                *(short*)(st + 4) = s.LX;
                *(short*)(st + 6) = s.LY;
                *(short*)(st + 8) = s.RX;
                *(short*)(st + 10) = s.RY;
            }
            else
            {
                *(int*)(p + 20) = FourCC('G', 'P', 'A', 'D');
                uint gb = 0;
                if ((s.Buttons & DpadUp) != 0) gb |= 1u << 0;
                if ((s.Buttons & DpadDown) != 0) gb |= 1u << 1;
                if ((s.Buttons & DpadLeft) != 0) gb |= 1u << 2;
                if ((s.Buttons & DpadRight) != 0) gb |= 1u << 3;
                if ((s.Buttons & Y) != 0) gb |= 1u << 4;
                if ((s.Buttons & B) != 0) gb |= 1u << 5;
                if ((s.Buttons & A) != 0) gb |= 1u << 6;
                if ((s.Buttons & X) != 0) gb |= 1u << 7;
                if ((s.Buttons & LThumb) != 0) gb |= 1u << 8;
                if ((s.Buttons & RThumb) != 0) gb |= 1u << 9;
                if ((s.Buttons & LB) != 0) gb |= 1u << 10;
                if ((s.Buttons & RB) != 0) gb |= 1u << 11;
                if ((s.Buttons & Start) != 0) gb |= 1u << 12;
                if ((s.Buttons & Back) != 0) gb |= 1u << 13;
                *(uint*)(st + 0) = gb;
                *(float*)(st + 4) = s.LX / 32767f;
                *(float*)(st + 8) = s.LY / 32767f;
                *(float*)(st + 12) = s.RX / 32767f;
                *(float*)(st + 16) = s.RY / 32767f;
                *(float*)(st + 20) = s.LT / 255f;
                *(float*)(st + 24) = s.RT / 255f;
            }
            var ptr = new InputEventPtr((InputEvent*)p);
            ptr.time = InputState.currentTime;
            InputSystem.QueueEvent(ptr);
        }

        private static int FourCC(char a, char b, char c, char d) => (a << 24) | (b << 16) | (c << 8) | d;

        internal static void Shutdown()
        {
            try
            {
                if (_callback != null) InputSystem.remove_onBeforeUpdate(_callback);
                HideKeyboard(false);
                if (Device != null) InputSystem.RemoveDevice(Device);
            }
            catch { }
        }
    }
}
