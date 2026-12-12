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

You hear: a fast two-tone alarm when the opponent throws a foul (at head or body height), two bursts of radio static for a
referee warning, long static and a low buzz for a point deducted, and in a clinch clock ticks as the referee's time limit
approaches. Warnings and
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
| F11 | Sound glossary: Up/Down sounds, Left/Right lessons, Enter plays again, Space plays the lesson, Escape closes |
| Shift+F11 | Sound lessons, all in order: Right/Enter skip ahead, Left goes back, Escape stops |
| End / Home | On a long document (licence): scroll to the end / top |
| Control + Up/Down | Read the review buffer line by line (screen text, events, fight log) |
| Control + Left/Right | Switch review buffer |
| Controller: hold View + d-pad | Up status, right distance, down round, left repeat |

## What you hear in a fight

The fight is told with sounds so the speech can stay quiet. Learn them with the **sound lessons** (Shift+F11, or the first
item of the mod settings; the game's tutorial plays each lesson before its drills) and look any of them up in the **sound
glossary** (F11). See `CUES.md` for the full list. Three rules hold everywhere:

- **Where**: a sound comes from the side where it happens (your left ear is your boxer's left; the opponent's left side is
  on your right).
- **Height**: high sounds are high on the body (head), low sounds are low (stomach).
- **Family**: each kind of event has its own sound.

In short (none of these sounds is a punch, a voice, the crowd or the bell: those are the game's own):

- Punches coming at you: a whoosh on the side of the hand that throws it, bright for the head (block high), dark for the
  body (block low: hold Q with Space); it falls for hooks and rises for uppercuts; power punches are rougher, with a low rush.
- Your punch lands: a crisp snap, pitched by where it hit (head, face, chest, ribs, stomach). Their gloves stop it: a muffled
  snap. It misses: a soft swish. A counter adds a rising zip, a critical power shot a deep blast.
- You are hit: an electric zap, pitched the same way, on your side that was hit. You block: a metal clang. You slip it: air
  rushing past.
- Distance: the opponent locator, a soft tick that repeats faster the closer they are, from their side, higher in front of
  you and lower behind (quiet while punches fly; Shift+F3 turns it off); a light switch clicks on when you get into punching
  range and off when you leave it.
- Ropes and corners: two knocks on wood (three in a corner), higher and lighter for the opponent.
- The opponent: two key taps when their guard goes up high or low, a flick when they slip, fluttering air when they are
  gassed, a rising electric whine when they are hurt, a longer one when their health is critical.
- You: air draining out with a flutter when your stamina is low, a crackling fuse when your health is critical, breaking
  glass when your guard is breaking, a long wobbling zap when you are hurt.
- Knockdowns: a long falling sweep, a rising one when the fighter is up; clinches: a zipper closing and opening; referee:
  radio static; fouls: an alarm.
- Speech is kept for what sounds cannot say: round start, knockdowns, cuts, active traits, short round summaries, results.
  The commentator defaults to big moments only (Shift+F8 for play by play).

## Knockdowns: the get-up minigame

Two markers, left (Left Shift or LT) and right (Space or RT), rise while you hold and sink when you let go; keep each inside its
moving zone. Each marker clicks (low left, high right) where it is relative to its zone: centre = on target (soft, slow),
left of centre = too low, hold; right of centre = too high, let go; the further off, the faster. If you prefer to skip the minigame, the game's own
settings have a simulated get-up (Accessibility settings), and the fight rules have "Getup (Override)".

## Tutorial

Local tab → Tutorial. The mod tells the tutorial its own way: the coach's lines and the drills' tips, written for someone
watching, are replaced by the mod's (each drill with its keys, keyboard then gamepad, and what to listen for; F6 still reads
the game's text). Before the drills that need them, the mod plays its sound lessons while the coach waits (how the sounds work
and your punches before the first drill, punches coming at you and defence before the first blocking drill, and so on; Right
skips ahead, Escape stops, then Enter continues). Each drill starts with its task; combo drills play the combo with the punch
sounds first (your left hand on the left), then: a clack for each correct punch, a glitch if the combo breaks, a pop, higher
each time, for each completed repetition and a rising rush when the drill is done. A punch thrown from too far away gives two
soft puffs.

## Settings

`UserData\MelonPreferences.cfg`, section `[UndisputedAccess]`: `VirtualGamepad`, `HideKeyboardFromGame`, `HideOtherControllers`,
`OpponentRelativeMovement`, `SpeechBackend` (Auto, NVDA, JAWS, SAPI, OneCore...), `Language` (Auto, en, es, fr, it, de, pl, ru, zh-Hans, zh-Hant),
`AudioCues`, `CueVolume`, `FightVerbosity`, `Commentary`, `SpeechSecondsPerCharacter` (how fast your screen reader talks,
for the lessons' timing), `Debug`. Put a WAV named like a cue (`land_head.wav`) in `UserData\UndisputedAccess\cues` to replace
that sound.

## Credits

Speech through Prism (see `prism` licences). Built with MelonLoader and Il2CppInterop.
