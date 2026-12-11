using System;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using MelonLoader;

[assembly: MelonInfo(typeof(UndisputedInteropFix.Plugin), "UndisputedInteropFix", "1.0.0", "Undisputed Access")]
[assembly: MelonGame("Steel City Interactive", "Undisputed")]

namespace UndisputedInteropFix
{
    /// <summary>
    /// Undisputed's GameAssembly.dll wraps every exported il2cpp_* function in a stub:
    ///     call  &lt;spin-wait on a global flag&gt;
    ///     jmp   &lt;original export body&gt;
    /// Il2CppInterop finds its injection hooks by scanning the jump targets of exports and expects
    /// the unwrapped shape (a single jmp), so it throws "Sequence contains more than one element"
    /// and MelonLoader's Il2Cpp support module never loads. This plugin only changes the address
    /// Il2CppInterop *scans*: it follows the stub to the original body. The game's code is untouched.
    /// </summary>
    public class Plugin : MelonPlugin
    {
        public override void OnPreInitialization()
        {
            try
            {
                var helpers = typeof(Il2CppInterop.Runtime.IL2CPP).Assembly
                    .GetType("Il2CppInterop.Runtime.Injection.InjectorHelpers", true);
                var target = helpers.GetMethod("TryGetIl2CppExport", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                var postfix = typeof(Plugin).GetMethod(nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyInstance.Patch(target, postfix: new HarmonyMethod(postfix));
                LoggerInstance.Msg("Patched InjectorHelpers.TryGetIl2CppExport to unwrap export stubs.");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error("Could not patch Il2CppInterop: " + ex);
            }
        }

        private static void Postfix(string name, ref IntPtr address, bool __result)
        {
            if (!__result || address == IntPtr.Zero) return;
            try
            {
                IntPtr original = address;
                for (int guard = 0; guard < 4; guard++)
                {
                    // E8 rel32 (call) immediately followed by E9 rel32 (jmp): skip the call, follow the jmp.
                    if (Marshal.ReadByte(address, 0) == 0xE8 && Marshal.ReadByte(address, 5) == 0xE9)
                    {
                        int rel = Marshal.ReadInt32(address, 6);
                        address = address + 10 + rel;
                        continue;
                    }
                    break;
                }
                if (address != original)
                    MelonLogger.Msg($"[InteropFix] {name}: 0x{original.ToInt64():X} -> 0x{address.ToInt64():X}");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("[InteropFix] unwrap failed for " + name + ": " + ex.Message);
            }
        }
    }
}
