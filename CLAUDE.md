# Undisputed Access: working notes

Blind accessibility mod for **Undisputed** (Steel City Interactive, boxing sim), following `template_fighting.md`.
Read `STATUS.md` first in every session.

## Game facts (verified)

- Install: `S:\steam\steamapps\common\Undisputed`. Steam app 1451190. Game version 2.0.5 (MelonLoader log), Unity **2022.3.45f1**, **IL2CPP**, x64, build GUID `23d3c848ae254688848f2a80cfc68af4`.
- Anti-tamper DRM wraps `GameAssembly.dll` (sections `.xtls`, `.sxdata`, `.xcode`, `.link`; every `il2cpp_*` export is `call <spin-wait>; jmp <body>`). No anti-cheat in the install. We never touch the DRM: we only unwrap export addresses for Il2CppInterop's scanner (see Loader).
- Online services: PlayFab, Steam. Online game modes: `GameMode.Online*`. The fight reader goes silent there.
- Audio: FMOD (`StreamingAssets/*.bank`). The mod plays its cues on its own waveOut stream.
- Input: Unity Input System. Action maps (dump: Ctrl+Shift+D → `dump_actions.txt`): `menu`, `timeline`, six fight schemes `fight-competitor|advocate|pugilist|gladiator|defendant|prize-fighter` (the enabled one is the player's), `get-up-minigame` (LT/RT), `pause`, `replay`, `results`. The game only reads gamepads; the keyboard device is ignored by the game.
- Default fight controls (competitor): X left jab, Y right jab, A left hook, B right hook, A+X left uppercut, B+Y right uppercut, LB body, RB power, RT block/feint, LT weave, left stick move, L3 slip, d-pad taunts, Start pause. Pause menu confirm is A (prompt), map also lists X.
- Language: `LocalisationManager.instance.GetCurrentLocalSource().name` is the loaded table ("en-GB"); `currentLanguage` can hold the system locale ("es-ES") or "iv" while switching. Game tables: en-GB, en-US, fr-FR, it-IT, de-DE, es-MX, es-ES, pl-PL, ru-RU, zh-CN, zh-TW (the game loads es-ES first at boot on a Spanish system, then the saved one).
- Speech is never paced or held: send it when the information exists and let the screen reader queue it (user's rule; Prism's
  is-speaking is not reliable across readers).
- Mod strings: `Loc.L(en, es)` inline, `Loc.F(en, es, args)` for sentence templates with {0} (let each language reorder; keep
  inserted phrases free of article/case agreement); other languages come from `src/UndisputedAccess/Lang/<code>.json` (English text -> translation, embedded). `Loc.C(context, en, es)` for words whose translation depends on use (`hand|left`, `side|left`, `position|left`, `direction|left`). After adding or changing any English string run `python tools/extract_strings.py`: it rewrites `Lang/strings.json` and lists what each table is missing. Never reword an English string without updating the tables (it is the key). Game text (trait names etc.) comes from `LocalisationManager.currentLocale` (GetTranslation* cannot be called through the interop).
- The game has an `AccessibilityOptions.textToSpeech` setting that no PC code reads (console narration, hypothesis), colour-blind options, flash toggles and `simGetup` (simulated get-up: removes the get-up minigame). The fight rules also have "Getup (Override)".

## UI framework (SCI.User `Il2CppSCI.Undisputed.UI`)

- `UIMenuBase` (screen/panel, `isFocused`) → `UIMenuWithItems` (`currentSelectedItem`) → `UITabbedMenuWithItems` (`tabSelect: UITabSelect` with `currentIndex`, `GetTabCount`, `GetTabLocalisationText(i)`).
- Items: `UIGameMenuItem` (`isSelected`, `locked`), `UIButtonMenuItem`, `UISelectionBoxMenuItem` (settings), `UISmoothScrollItem` (`HasReachedBottom/Top`; documents), `UIBoxerSelectTile` (portrait only: name from object name "X Tile").
- Boot flow: `UIBootUpScreen` chain: timed legal screens, `UIStartScreen` ("press any button"), `UITermsScreen` (EULA, **accept is only enabled after scrolling to the end**), `UIGraphicsBootScreen`, `UIAnalyticsConsentScreen`, `UILanguageBootScreen`, tutorial offer.
- Prompts: `UIPrompt` (icon `promptImage.sprite.name` like "Xbox Controller - A Button", label text child). Screen prompt bars live under the menu's root canvas, not under the menu.
- `UIPauseManager` stays `isFocused` even when the pause menu is hidden: menus with no visible content are ignored.
- Main menu: `UIMainMenuTab` subclasses per tab, items arranged in `Column1..3` → spoken as column/row.
- Side select: `UISideSelect.p1Selection/p2Selection: UISideSelectPlayer` (`currentSide` BoxerOne=red/left, BoxerTwo=blue/right, other=middle; `isLockedIn`, `isAI`).
- Fighter select: `UILocalBoxerSelect` per side (`/Left/` red, `/Right/` blue); nameplate under `PlayerSelectAnchors/<Side>/Name Plate Anchors` (OverallNumber, Nickname, Height, Weight, Reach). Weight class LT/RT, sort LB/RB.
- Results: `UIFightResultManager` (`GUI/InGame - Results/...`), table rows with `Title`, `Percentage` x2, `LeftStats/Landed|Thrown`, `RightStats/...`.
- Fight HUD: `GUI/InGame - Fight Overlay/InGame - HUDPrefab/HUDCanvas/HUDAnchors`: `Timer/Timer` (clock as shown, follows the relative time rule), `Timer/Round` ("Round 1 of 8"), `LeftSide|RightSide/...PlayerHUD/HUD/HeartRateContainer/HeartRateText`.

## Fight model (SCI.Core `Il2CppSCI.Undisputed.Fight`)

- `FightManager` (find with FindObjectOfType): `boxerOne/boxerTwo: BoxerCore`, `currentFightState: FightState` (TaleOfTheTape, Ringwalk, Announcer, PreFightLoop, FightLoop, KnockedDown, KnockedOut, Deduction, DamageCheck, PreRecovery, Recovery, TakeAKnee, Result, BoxerIntro, ...), `roundNumber` (**0-based, increments a moment after the bell**), `roundTime`, `fightRules.RuleSet.numberOfRounds`, `fightRules.GameMode`, `GetupMinigame`.
- `BoxerCore`: `isAI`, `boxerID`, `GetPosition()`, `boxerHealth/boxerStamina/blockHealth` (BoxerStat: `GetCurrentValue/GetMaxValue/GetInitialMaxValue`; **current health recovers within seconds, the max falls with lasting damage**), `isDazed`, `isGassed`, `knockedDown`, `boxerState` (Idle, Punching, Blocking, Push, Dodging, ...), `punchThrown: Punch` (`id` changes per punch, `handUsed`, `punchType` Jab/Hook/Uppercut, `target` Head/Body, `powerPunch`, `feint`, `counter`), `boxersCorner`, `neutralCorner`, `boxerValues.fullNameUnescaped`, `totalKnockdowns`, `boxerEvents`.
- `BoxerEvents`: `ProfiledAction<...>` fields; subscribe with `ev.onX = ev.onX + (Il2CppSystem.Action<T>)(System.Action<T>)handler` (works: onPunchLanded, onPunchThrown, onPunchDodged, onClinch).
- Ring: corner stand positions (±2.25, ±2.25); ropes from `RopeGroup.ropes[].leftPos/rightPos` (world): half side **3.21 m**. Boxer centres get to about 3.07.
- Distance between centres: 0.68 m at contact. The game's `BoxerCore.range` int goes 1 (contact) to 7 (far).
- Fouls: `PunchType.Illegal` (headbutt and low blow, own actions `headbutt` / `low-blow`; competitor: d-pad down, LB + d-pad down;
  `take-knee` RB + d-pad down; `taunt-on` d-pad left). Referee: `FightManager.penaltyManager` (`maxWarnings`, `maxPenalties`,
  `AtKneeCountLimit(id)`, `BoxerOne/BoxerTwoPenaltyTracker`: `illegalBlowWarnings`, `illegalShotPenalties`, `clinchWarnings`,
  `clinchPenalties`, `takeAKneePenalties`, `failedIllegalBlowWarnings`/`failedClinchWarnings` (fouls not seen), `clinchCount`,
  `clinchesForWarning`, `clinchTimer`, `clinchWarnTime`). `WarningType` Clinch, IllegalShot, TakeAKnee. Rules: `RuleSet.foulPunishments`,
  `maxPenalties`. The AI fouls when frustrated.
- Get-up minigame: `GetupMinigame.activePlayer` → `leftBar/rightBar: GetupPlayerSideBar` (`pointerZonePosition`, `pointerZoneSize`), `leftOverlap/rightOverlap: GetupMinigamePlayerIndicator` (`barPos`, `overlapping`), `topBar.barVal` progress; `controlling`, `simulated`, `boxer`.

## Architecture

- `src/InteropFix` → `Plugins/UndisputedInteropFix.dll`: MelonLoader plugin; Harmony postfix on `Il2CppInterop.Runtime.Injection.InjectorHelpers.TryGetIl2CppExport` follows the `call; jmp` export stub. Without it MelonLoader's Il2Cpp support module fails ("Sequence contains more than one element") and no mod runs.
- `src/UndisputedAccess` → `Mods/UndisputedAccess.dll` (net6, references `MelonLoader/Il2CppAssemblies/*`):
  - `Core/`: `Speech` (Prism, queue, fight messages with channel/TTL, `Comment` for commentary, `SayMenu` for droppable menu speech), `PrismNative/PrismSpeech` (from the Hours mod), `Loc` (en/es), `Config` (MelonPreferences `[UndisputedAccess]`), `Buffers` (review buffers), `Log` (UserData/UndisputedAccess: speech.log, events.log, cues.log, frames.csv, dumps), `Dump`.
  - `Input/`: `VirtualPad` (controller emulator), `Keys` (GetAsyncKeyState, scan-code bindings), `ModKeys` (F1–F11, Shift+F1 settings, Control+arrows, Control+Shift+D), `FoulGuard` (holds back accidental headbutts/low blows inside the pad update).
  - `UI/ModMenu`: the mod's spoken settings list (Shift+F1, View+Start); `VirtualPad.Suspended` gives the game a neutral pad meanwhile.
  - `UI/`: `MenuReader` (focus, items, tabs, prompts, context), `OverlayReader` (non-menu text), `ScreenHandlers` (+ `SideSelectHandler`, `BoxerSelectHandler`, results, documents, `ScrollHelper`), `Prompts` (glyph → words + key), `UiText` (visible text, rows/tables).
  - `Fight/`: `FightReader` (states, events, cues, ring model, status keys), `Commentator` (ringside play by play, Shift+F8), `Fouls` (referee warnings/deductions, clinch timer), `Getup`, `Controls` (F9).
  - `Audio/`: `AudioEngine` (winmm waveOut 48 kHz, 4×10 ms, mixer thread), `Synth`, `Cues` (see CUES.md).
- **Controller emulator**: `InputSystem.AddDevice(InputDeviceDescription{interfaceName="XInput"})` → layout `XInputControllerWindows` (Xbox prompts). State events 'STAT'/'XINP' (12-byte XInput state) queued from `InputSystem.onBeforeUpdate`, which the Input System processes in the same update: no added latency. Keys read with GetAsyncKeyState only when the game window is focused; neutral while Control, Alt, Insert, CapsLock or Windows is held. The real keyboard device is disabled for the game (`HideKeyboardFromGame`).
- `prism.dll` (x64) lives next to `Undisputed.exe`.

## Build, deploy, test

- `tools/deploy.sh [nolaunch]`: build (aborts on errors), stop the game, copy DLLs, clear speech log, launch.
- `tools/quickfight.sh`: title → Quick Fight → red corner → default boxers → random venue → Fight!.
- `tools/keys.py`: SendInput by scan code to the focused game window (`enter`, `ctrl+down`, `w:1500`, `wait:500`).
- `tools/waitfor.sh <regex>`: wait for a line in the speech log. `tools/shot.ps1`: DPI-aware window screenshot → `shots/latest.png`.
- `tools/brawl.py <seconds> [passive]`: random fighting for playtests.
- Research: `game/` (ilspycmd of interop assemblies, gitignored), `game/api/*.txt` (member summaries: `tools/summarize_api.py`), `tools/disasm_ga.py` (export disassembly).
- Tools installed: MelonLoader v0.7.3 x64 (official GitHub release, sha256 5b2b2f3d…a416), Python `pefile`, `capstone` (user scope).
- Backup of original files: `C:\Users\Nitropc\code\mods\undisputed-backups\2026-09-26-pre-melonloader` (MelonLoader only adds `version.dll`, `MelonLoader/`, `Mods/`, `Plugins/`, `UserData/`; `prism.dll` added by us). Uninstall = delete those.

## Pitfalls

- Heredocs with backslashes get mangled in this shell: write patch scripts to files (`tools/patch.py`).
- The running game locks `Mods/UndisputedAccess.dll`: always deploy through `deploy.sh`.
- MelonPreferences are only saved on a clean quit; we kill the game, so `UserData/MelonPreferences.cfg` was written by hand.
- Il2Cpp object identity: compare `.Pointer`, not wrappers.
- Screens fade in: the menu reader waits 0.3 s before reading a newly focused screen.
