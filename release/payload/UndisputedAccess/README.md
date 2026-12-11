# Undisputed Access

A screen reader and audio accessibility mod for **Undisputed** (Steel City Interactive), for blind and low-vision players.
It speaks the menus through your screen reader (NVDA, JAWS, or Windows speech when none is running), turns the fight into
sound cues, teaches the tutorial by ear, and lets you play with the keyboard or with any controller.

Offline modes only: in online fights the mod stays silent.

## Install

Easiest: download `UndisputedAccessibilityInstaller.exe` from the latest release
(https://github.com/gomods1/UndisputedAccess/releases/latest) and run it. It finds the game through Steam, installs
MelonLoader 0.7.3, the mod and `prism.dll`, and can update or uninstall the mod later.

By hand: download `UndisputedAccess-vX.Y.Z.zip` from the same page and unzip it into the game folder
(`...\steamapps\common\Undisputed`, the one with `Undisputed.exe`). It already contains MelonLoader, the mod
(`Mods\UndisputedAccess.dll`), its loader plugin (`Plugins\UndisputedInteropFix.dll`, required: without it MelonLoader
cannot run mods in this game) and `prism.dll`.

Start the game from Steam. The first start takes a few minutes longer (MelonLoader prepares the game). You hear
"Undisputed Access loaded".

Uninstall: run the installer and choose Uninstall, or delete `version.dll`, `prism.dll` and the `MelonLoader`, `Mods`,
`Plugins`, `UserData` and `UndisputedAccess` folders from the game folder.

## Language

The mod speaks in the game's language: English, Spanish, French, Italian, German, Polish, Russian, Chinese (Simplified and
Traditional). Everything the game shows is read from the game itself; the mod's own words (help, cues, fight summaries) are
translated in `Lang/*.json`. Change the game's language in its settings and the mod follows within a second. To force one,
set `Language` in `UserData/MelonPreferences.cfg`.

## Controllers

The game only accepts controllers. The mod adds its own virtual Xbox controller:

- **Keyboard** (layout by key position, works on any keyboard layout):
  - Left stick: W A S D. D-pad: arrow keys. A: Enter or J. B: Escape, Backspace or K. X: U. Y: I.
  - LB: Q. RB: E. LT: Left Shift. RT: Space. Right stick: T F G H or numpad 8 4 5 6. Stick clicks: C and V.
  - Start: Tab or P. View: the key left of 1, or O. N = A+X (left uppercut), M = B+Y (right uppercut).
- **Your own controller** also works: the mod reads Xbox-compatible (XInput) controllers directly and passes them to the game
  through the virtual controller. (Controllers that are not XInput-compatible need Steam Input set to Xbox mode.) Rumble is not passed on.
- **Movement in fights is relative to your boxer**, not to the camera: forward goes toward the opponent, back away, left and
  right circle. (The game itself moves relative to the camera, which cannot be followed by ear.) Setting: `OpponentRelativeMovement`.
- F10 turns the virtual controller off (and gives controllers back to the game directly).

## Fight controls (game default, "Competitor")

U left jab, I right jab, J left hook, K right hook, N left uppercut, M right uppercut. Hold Q for body shots, E for power punches.
Space blocks (tap for a feint), Left Shift weaves with the movement keys, C slips. Tab pauses. F9 reads the game's current
controls (after remapping or another control scheme) into the review buffer.

## Fouls and the foul guard

The referee punishes headbutts and low blows, holding too much in clinches, and taking a knee too often: warnings, then
point deductions, then disqualification. In the default controls **d-pad down (the Down arrow) is a headbutt** and
**LB + d-pad down (Q + Down) is a low blow**, easy to press by accident. The mod's **foul guard** holds those presses back
during fights and says so; press again quickly to throw the foul anyway (or set it to always block, or off). Once you are at
the take-a-knee limit, taking a knee (RB + d-pad down) also needs a second quick press.

You hear: an alarm-like buzz when the opponent throws a foul (at head or body height), two chirps for a referee warning,
three falling notes for a point deducted, and in a clinch rising ticks as the referee's time limit approaches. Warnings and
deductions are spoken with how many are left before disqualification; F4 includes the fouls so far.

## Mod keys

| Key | Action |
|---|---|
| F1 | Help |
| Shift+F1 | Mod settings (also: hold View and press Start on a controller). Up/Down choose, Left/Right/Enter change, Escape closes |
| F2 | Status: your health (and maximum health, the lasting damage), stamina, guard, heart rate; the same for the opponent |
| Shift+F2 | Traits of both boxers (the icons above the health bars); active traits say whether they are on |
| F3 | Distance in words and metres, where the opponent is (side, behind you), your position in the ring (ropes, corners) |
| Shift+F3 | Opponent locator tick on/off |
| F4 | Round, clock, punches landed; in the tutorial: the drill, progress and the combo played again |
| F5 | Repeat the last thing spoken |
| F6 | Read the whole screen |
| F7 / Shift+F7 | Audio cues on/off / cue volume |
| F8 | Fight speech: off, results only, standard, verbose |
| F9 | The game's fight controls |
| F10 | Virtual controller on/off |
| End / Home | On a long document (licence): scroll to the end / top |
| Control + Up/Down | Read the review buffer line by line (screen text, events, fight log) |
| Control + Left/Right | Switch review buffer |
| Controller: hold View + d-pad | Up status, right distance, down round, left repeat |

## What you hear in a fight

See `CUES.md` for the full list. In short:

- The opponent's punches: a beep on the side of the hand that throws it (their left hand on your right), high for the
  head, low for the body, gliding down for hooks and up for uppercuts, harsher for power punches.
- Distance: a tick when the gap changes band (clinch, close, punching range, just outside, far), higher when closer.
- Ropes and corners: low knocks when you reach the ropes (three in a corner), brighter knocks for the opponent.
- Opponent locator: a soft tick that repeats faster and louder the closer the opponent is, on the side they are, higher when
  they are in front of you and lower when they are behind (Shift+F3 turns it off).
- The opponent's guard: two notes, high or low, when it goes up at that height; a falling note when it drops. A whoosh when
  they slip or weave, a very short blip when they feint.
- Your punches: a click when one lands, a dull knock when their guard stops it. Two low notes when your own guard is breaking,
  three rising notes when the opponent's health is critical.
- Warnings: hurt, gassed, stamina low, health critical, knockdown; round start and end.
- Speech between exchanges: round start, knockdowns, cuts, active traits lighting up ("Usyk: Tireless on"), round summaries, results.

## Knockdowns: the get-up minigame

Two markers, left (Left Shift or LT) and right (Space or RT), rise while you hold and sink when you let go; keep each inside its
moving zone. Each marker ticks (low tone left, high tone right) where it is relative to its zone: centre = on target (soft, slow),
left of centre = too low, hold; right of centre = too high, let go; the further off, the faster. If you prefer to skip the minigame, the game's own
settings have a simulated get-up (Accessibility settings), and the fight rules have "Getup (Override)".

## Tutorial

Local tab → Tutorial. The coach's dialogue is read with the buttons as your keys. Each drill starts with its task; combo drills
play the combo with the punch sounds first (your left hand on the left), then: a tick for each correct punch, a buzz if the combo
breaks, a rising chime for each completed repetition and a flourish when the drill is done. A punch thrown from too far away
gives a dull double blip.

## Settings

`UserData\MelonPreferences.cfg`, section `[UndisputedAccess]`: `VirtualGamepad`, `HideKeyboardFromGame`, `HideOtherControllers`,
`OpponentRelativeMovement`, `SpeechBackend` (Auto, NVDA, JAWS, SAPI, OneCore...), `Language` (Auto, en, es, fr, it, de, pl, ru, zh-Hans, zh-Hant),
`AudioCues`, `CueVolume`, `FightVerbosity`, `Debug`.

## Credits

Speech through Prism (see `prism` licences). Built with MelonLoader and Il2CppInterop.
