using System;
using System.Linq;
using System.Text;
using Il2CppSCI.Undisputed.UI;
using Il2CppTMPro;
using UndisputedAccess.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UndisputedAccess.Core
{
    /// <summary>Research dumps (Control+Shift+D): menus, texts and input actions, written to UserData/UndisputedAccess.</summary>
    internal static class Dump
    {
        internal static void All()
        {
            try { Menus(); } catch (Exception ex) { Log.Error("Menu dump failed: " + ex); }
            try { Actions(); } catch (Exception ex) { Log.Error("Action dump failed: " + ex); }
            try { Tutorial(); } catch (Exception ex) { Log.Error("Tutorial dump failed: " + ex); }
            Speech.Say("Dump written");
        }

        /// <summary>The tutorial's chapters and stages (loaded with the tutorial): dialogue, task and tooltip keys with their text.</summary>
        internal static void Tutorial()
        {
            var chapters = Resources.FindObjectsOfTypeAll<Il2CppSCI.Undisputed.Tutorial.TutorialChapterData>();
            if (chapters == null || chapters.Length == 0) return;
            var lm = Il2CppSCI.Undisputed.Localisation.LocalisationManager.instance;
            var table = lm != null ? lm.currentLocale : null;
            string T(string key) => key != null && table != null && table.ContainsKey(key) ? Esc(table[key]) : "-";
            var sb = new StringBuilder();
            foreach (var c in chapters)
            {
                sb.AppendLine($"== chapter '{c.chapterName}' ({c.name})");
                if (c.tutorialStageData == null) continue;
                foreach (var st in c.tutorialStageData)
                {
                    if (st == null) continue;
                    sb.AppendLine($"  -- stage {st.GetIl2CppType().Name} '{st.stageName}' progress={st.progressTextKey} = {T(st.progressTextKey)}");
                    if (st.dialogueTexts != null) foreach (var k in st.dialogueTexts) sb.AppendLine($"     dialogue {k} = {T(k)}");
                    var ko = st.TryCast<Il2CppSCI.Undisputed.Tutorial.KOMinigameStageData>();
                    if (ko?.postKnockoutDialogue != null) foreach (var k in ko.postKnockoutDialogue) sb.AppendLine($"     after-ko {k} = {T(k)}");
                    if (st.randomTooltip != null) foreach (var t in st.randomTooltip) sb.AppendLine($"     random-tip {t?.localisationKey} = {T(t?.localisationKey)}");
                    if (st.reminderTooltip != null) foreach (var t in st.reminderTooltip) sb.AppendLine($"     reminder-tip {t?.localisationKey} = {T(t?.localisationKey)}");
                    if (st.targetValueTooltip != null) foreach (var t in st.targetValueTooltip) sb.AppendLine($"     value-tip {t?.localisationKey} = {T(t?.localisationKey)}");
                    if (st.actionPerformedTooltip != null) foreach (var t in st.actionPerformedTooltip) sb.AppendLine($"     action-tip {t?.localisationKey} = {T(t?.localisationKey)}");
                }
            }
            if (table != null)
            {
                sb.AppendLine("== table entries about the tutorial, blocking and the guard");
                foreach (var kv in table)
                {
                    string k = kv.Key ?? "";
                    if (k.Contains("TUTORIAL") || k.Contains("BLOCK") || k.Contains("GUARD") || k.Contains("CONTROL"))
                        sb.AppendLine($"  {k} = {Esc(kv.Value)}");
                }
            }
            Log.WriteFile("dump_tutorial.txt", sb.ToString());
        }

        internal static void Menus()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Focused menu: " + MenuReader.CurrentMenuType);
            foreach (var m in UnityEngine.Object.FindObjectsOfType<UIMenuBase>())
            {
                if (!MenuReader.Alive(m)) continue;
                var sel = MenuReader.SelectedItem(m);
                sb.AppendLine($"== {m.GetIl2CppType().FullName} '{UiText.Path(m.transform)}' active={m.gameObject.activeInHierarchy} focused={m.isFocused} selected={(sel != null ? UiText.Path(sel.transform) : "-")}");
                if (!m.gameObject.activeInHierarchy) continue;
                foreach (var it in m.GetComponentsInChildren<UIGameMenuItem>(false))
                    sb.AppendLine($"   item {it.GetIl2CppType().Name} '{it.name}' sel={it.isSelected} locked={it.locked} text=[{UiText.Join(UiText.Collect(it.gameObject, null, false), " | ")}]");
                foreach (var d in m.GetComponentsInChildren<Il2CppSCI.Undisputed.UI.Tutorial.UITutorialDialogueItem>(false))
                    sb.AppendLine($"   dialogue raw={Esc(d.displayText?.text)} display={Esc(d.displayText?.text)}");
                foreach (var img in m.GetComponentsInChildren<UnityEngine.UI.Image>(false))
                    if (img.sprite != null && img.isActiveAndEnabled)
                        sb.AppendLine($"   image '{UiText.Path(img.transform)}' sprite={img.sprite.name}");
                foreach (var t in m.GetComponentsInChildren<TMP_Text>(false))
                    sb.AppendLine($"   text vis={UiText.Visible(t)} '{UiText.Path(t.transform)}' = {Esc(t.text)}");
            }
            sb.AppendLine("==== Filled images (bars) in the scene");
            foreach (var img in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>())
            {
                try
                {
                    if (img == null || !img.isActiveAndEnabled) continue;
                    if (img.type != UnityEngine.UI.Image.Type.Filled && img.GetComponent<UnityEngine.UI.Slider>() == null) continue;
                    var c = img.color;
                    sb.AppendLine($"   '{UiText.Path(img.transform)}' fill={img.fillAmount:F2} color=({c.r:F2},{c.g:F2},{c.b:F2},{c.a:F2}) sprite={(img.sprite != null ? img.sprite.name : "-")}");
                }
                catch { }
            }
            sb.AppendLine("==== All visible texts in the scene");
            foreach (var t in UnityEngine.Object.FindObjectsOfType<TMP_Text>())
                if (UiText.Visible(t) && !string.IsNullOrWhiteSpace(t.text))
                    sb.AppendLine($"   '{UiText.Path(t.transform)}' = {Esc(t.text)}");
            Log.WriteFile("dump_menus.txt", sb.ToString());
        }

        private static string Esc(string s) => s == null ? "" : s.Replace(((char)10).ToString(), "|");

        internal static void Actions()
        {
            var sb = new StringBuilder();
            foreach (var a in Resources.FindObjectsOfTypeAll<InputActionAsset>())
            {
                sb.AppendLine("==== " + a.name);
                sb.AppendLine(a.ToJson());
            }
            sb.AppendLine("==== Devices");
            foreach (var d in InputSystem.devices)
                sb.AppendLine($"{d.deviceId} {d.layout} '{d.displayName}' enabled={d.enabled} iface={d.description.interfaceName}");
            sb.AppendLine("==== PlayerInputs");
            try
            {
                foreach (var pi in UnityEngine.Object.FindObjectsOfType<UnityEngine.InputSystem.PlayerInput>())
                {
                    var devs = new System.Collections.Generic.List<string>();
                    foreach (var d in pi.devices) devs.Add(d.deviceId + " " + d.displayName);
                    sb.AppendLine($"'{pi.name}' index={pi.playerIndex} map={(pi.currentActionMap != null ? pi.currentActionMap.name : "-")} active={pi.inputIsActive} devices=[{string.Join(", ", devs)}]");
                    var enabled = new System.Collections.Generic.List<string>();
                    foreach (var m in pi.actions.actionMaps) if (m.enabled) enabled.Add(m.name);
                    sb.AppendLine("   enabled maps: " + string.Join(", ", enabled));
                }
            }
            catch (Exception ex) { sb.AppendLine("PlayerInput dump failed: " + ex.Message); }
            try
            {
                foreach (var vc in UnityEngine.Object.FindObjectsOfType<Il2CppSCI.Core.Input.VirtualController>())
                    sb.AppendLine($"VirtualController '{vc.name}' gamepad={(vc.gamepad != null ? vc.gamepad.deviceId + " " + vc.gamepad.displayName : "-")}");
            }
            catch (Exception ex) { sb.AppendLine("VirtualController dump failed: " + ex.Message); }
            Log.WriteFile("dump_actions.txt", sb.ToString());
        }
    }
}
