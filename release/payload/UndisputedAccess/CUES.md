# Cues

Every cue is a WAV file made with genny-reloaded (`sounds/make_cues.py` writes the batch `sounds/cues/cues.json` and renders it
into `sounds/cues/*.wav`), embedded in the DLL as `Cues.<name>.wav` and played on the mod's own waveOut stream (48 kHz, about
30 to 40 ms from trigger to speaker, soft limiter when several overlap). A WAV of the same name in
`UserData/UndisputedAccess/cues/` replaces the built-in one. Volume: `CueVolume` (Shift+F7). F7 turns all cues off.

Two rules from the user: no cue may sound like the game's own fight sounds (punch impacts, grunts and breathing, the
crowd, the bell, footsteps, commentary), and nothing musical (no notes, no mallets). The palette is sound effects from outside
the ring: air (whooshes), dry snaps and clicks, electric zaps, a metal clang, knocks on wood, a zipper, breaking glass, radio
static, an alarm, all from genny-reloaded's procedural effects.

To change a sound: edit `sounds/make_cues.py`, run `python sounds/make_cues.py`, check with `genny-reloaded info sounds/cues/*.wav`
(sharp under about 2, little energy above 5 kHz), rebuild.

## Mapping (one meaning per parameter)

- **Pan** = where, relative to the player's boxer facing the opponent (left ear = your left). On the opponent, their left
  side is on your right.
- **Pitch** = height on the body. The snap's band (land) runs 2700 Hz at the head to 980 Hz at the stomach; the zap's band and
  buzz (taken) 2100 Hz / 210 Hz down to 780 Hz / 95 Hz. Whooshes: bright band for the head, dark for the body.
- **Family** = what happened: snap = you landed (muffled snap = they blocked it); electric zap = you were hit (and your
  damage: a long wobbling zap when dazed); metal clang = you blocked; whoosh = a punch in the air or a dodge; light switch =
  punching range; knocks on wood = ropes; zipper = clinch; fluttering air = stamina; crackling fuse = health; glass = guard;
  rising whine = the opponent in trouble; radio static = referee; alarm = fouls; clock ticks = timers.

## Hit zones

From `CollisionData.target.zone` of `onPunchReceivedFrom` (fires on the boxer hit):

| Cue zone | Game zones | Side |
|---|---|---|
| head | LeftHead, CenterHead, RightHead, Left/RightTemple, Left/RightEye | Left*/Right* |
| face | Nose, Chin | centre |
| chest | Diaphragm, CenterBody | centre |
| ribs | LeftBody, RightBody, LeftLoin, RightLoin | Left*/Right* |
| stomach | Stomach | centre |
| (guard) | shoulders, arms, forearms, hands: told as a block | |

Verified in a quick fight: zones arrive for both boxers with damage Harmful or Neutral; blocked punches do not fire
`onPunchReceivedFrom` (they come through `onPunchBlocked` on the blocker); the zone's side is the hit boxer's own side.

## Fight

| Cue | When | Sound |
|---|---|---|
| `punch_<jab/hook/uppercut>_<head/body>[_power]` | The opponent starts a punch (`punchThrown.id` changes; feints get `feint`) | Whoosh with a faint swish tone: short and flat jab, falling hook, rising uppercut; bright band head, dark body; power: longer, distorted, with a low rush of air. Pan: their left hand on your right (±0.55) plus half their bearing |
| `land_<zone>` | Your punch landed (`onPunchReceivedFrom` on the opponent) | Crisp snap: a band-passed noise burst and a click tuned to it, pitched by zone; pan to that side of the opponent. Gain 0.7 (neutral damage) to 1 (critical) |
| `taken_<zone>` | You were hit (`onPunchReceivedFrom` on you) | Electric zap pitched by zone; pan to your side that was hit |
| `blocked_head/body` | Their guard stopped your punch (`onPunchBlocked` on them) | The snap, low-passed (muffled) |
| `you_blocked_head/body` | You blocked their punch (`onPunchBlocked` on you) | Short metal clang (sword clash), lower for the body |
| `you_dodged` | You slipped their punch (`onPunchDodged` on you) | Air rushing past, on the side of their hand |
| `whiff` | Your punch missed (`onPunchMissed` on you) | Soft swish |
| `counter_mine` / `counter_theirs` | A counter landed (`onCounterLanded`), 50 ms after the hit | Rising zip / falling zip |
| `big_hit` | A critical hit from a power punch or a counter, with the hit | Deep blast |
| `range_in` / `range_out` | The gap crosses into punching range / out of it; not in the first 3 s of a round | A light switch clicking on / off |
| `locator0..16` | Opponent locator (Shift+F3), MK1's geiger counter in a ring: repeats while the round is live, except in clinches, while punches fly (0.9 s after any punch or outcome), during a lesson and while a tutorial dialogue is up | Soft pitched tick; **rate** by distance (220 ms at contact → 900 ms at 3 m), louder when closer; **pan** to the opponent's side; **pitch** 2437 Hz straight ahead, 1500 beside, 923 behind |
| `opp_guard_high` / `opp_guard_low` / `opp_guard_down` | The opponent's guard changes and holds 300 ms (not during exchanges) | Two key taps, high or low; high then low when it drops |
| `opp_dodge` | The opponent slips or weaves (`onDodge`, `onSlip`) | A flick of air on the side they moved to |
| `feint` | The opponent feints | A tiny flick, too short to be a punch |
| `rope` / `corner` | You reach the ropes / a corner | Two / three knocks on wood, toward the nearest rope |
| `opp_rope` / `opp_corner` | The opponent reaches the ropes / a corner (not when you are both there) | The same, higher and lighter |
| (none) | Round starts / ends | The game's own bell |
| `stamina_low` | Your stamina under 25 % (re-arms above 45 %) or you gas out | Air draining out with a flutter |
| `opp_gassed` | The opponent gasses out | The same, higher |
| `health_low` | Your current health under 25 % | A crackling fuse |
| `guard_broken` | Your block health under 25 % | Breaking glass |
| `self_hurt` | You are dazed | A long wobbling zap |
| `opp_hurt` | The opponent is dazed | A short rising electric whine |
| `opp_health_low` | The opponent's health under 25 % | A longer rising whine |
| `knockdown` / `getup` | Anyone goes down / the fight resumes after a knockdown | A long falling sweep / a rising one |
| `clinch` / `clinch_break` | A clinch starts / ends | A zipper closing / opening |
| `too_far` | Tutorial only: you threw a punch from outside range | Two soft puffs |
| `foul_incoming_head` / `foul_incoming_body` | The opponent starts an illegal blow (headbutt, low blow) | Fast two-tone alarm at head or body height |
| `foul_mine` | You threw an illegal blow | Harsh buzz |
| `foul_guarded` | The foul guard held back a press | A relay clack |
| `referee_warning` | A referee warning, either boxer | Two bursts of radio static |
| `point_deducted` | A point deducted, either boxer | Long static and a low buzz |
| `clinch_timer1..3` | In a clinch, the player's `clinchTimer` passes 50 / 75 / 90 % of `clinchWarnTime` | Clock ticks, higher each time; three for the last |

Settings (Shift+F1): `FoulCues` mutes the foul cues, `ClinchTimerCue` the clinch clicks.

## Get-up minigame

Each marker clicks on its own: left marker (LT / Left Shift) `getup_left` (a low tuned click, 700 Hz), right marker
(RT / Space) `getup_right` (1700 Hz); `getup_left_on` / `getup_right_on` (soft) while on target. The **pan** is the marker's position
relative to its target zone: centre = on target, left = below its zone (hold), right = above (let go); 120 → 50 ms between
clicks the further off.

## Tutorial drills

| Cue | When |
|---|---|
| Combo demonstration | When a drill starts (and on F4): the combo played with the incoming-punch whooshes, panned by *your* hand, 350 ms apart |
| `combo_tick` | Each correct punch of a combo (a clay chip clack) |
| `combo_break` | A started combo broke (a glitch) |
| `progress0..7` | The drill counter went up: a pop, higher with progress |
| `flourish` | The drill is complete: a rising rush and three pops |
| `countdown1..3` | The drill's countdown to the opponent's next punch, 3, 2, 1 s: clock ticks rising |

## Sound lessons and glossary

`UI/SoundGuide.cs` holds 11 lessons (how the sounds work, your punches, punches coming at you, defending and getting hit,
distance and the ring, reading the opponent, your condition, rounds/knockdowns/clinches, fouls, getting up, tutorial drills),
each a short spoken intro and every sound with its meaning.

- **Lessons** (Shift+F11, mod settings, and the game's tutorial): each line is said, then its sound plays once the speech is
  estimated done (`Speech.BusyUntil`, from `SpeechSecondsPerCharacter`, default 0.055 s per character). Right/Down/Enter/A skip
  ahead, Left/Up go back, Escape/B/F11 stop. The game gets a neutral controller meanwhile.
- **The tutorial's words** (`TutorialScript`): the coach's dialogue (welcome, each chapter) and the drills' tips are replaced by
  the mod's own lines: the drill with its keys (keyboard, then gamepad) and what to listen for. A shown line is matched by its
  letters against the game's string for each key (`TUTORIAL_V2_JAB`, `TUTORIAL_V2_TOOLTIP_GUARD`...) in the loaded language,
  paragraph by paragraph; the tips' countdown header ("Tip 97%") is dropped. F6 still reads the game's text.
- **In the tutorial** (`TutorialCoach`): the lessons a drill needs are queued when its stage starts (punch drills: how the sounds
  work and your punches; blocking drills: punches coming at you and defence; pressure: ring and reading the opponent; adrenaline:
  your condition; knockout: reading the opponent and rounds; get-up minigame: getting up; dialogue about fouls or clinches: fouls,
  rounds). They play once the coach's dialogue has been spoken (queued after it), while the dialogue waits for A; or before the
  drill announcement when there is no dialogue. Each lesson once per game session.
- **Glossary** (F11, mod settings): Up/Down move through the sounds, Left/Right through the lessons; the sound plays at once and
  its meaning follows; Enter/A plays it again, Space/Y plays the whole lesson, Escape/B/F11 close.
