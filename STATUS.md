# Status

## Current state (2026-09-27, session 3)

- Game build 2.0.5 (Unity 2022.3.45f1 IL2CPP). MelonLoader 0.7.3. Mod 0.1.0.
- Profile: the Steam user's own. EULA accepted, graphics accepted, analytics **declined**. A licensed career was started for testing
  (Jack Dempsey, amateur tournament, first fight lost by the test script).
- The user's real Xbox controller is connected but idle (user away); the mod hides it from the game and proxies it.

### Verified in the running game

- Loader: MelonLoader + `UndisputedInteropFix` (export stub unwrap). Speech through NVDA.
- Controller emulator: keyboard → virtual XInput pad (same-frame), real XInput pads merged through it, game keyboard hidden,
  other gamepads hidden, opponent-relative movement in fights (camera-relative input rotated), analog trigger ramp for the get-up.
- Audio: cues verified **at the speakers** with WASAPI loopback (`tools/loopback.py`): correct frequencies and pan, audible in fights.
- Menus: boot flow + EULA (scroll-to-end helper), main menu tabs/grid, side select, fighter select, customisation, venue, rules,
  pause, confirmations, results, settings (all tabs incl. accessibility, controls with button icons, descriptions), career start flow
  (difficulty, autosave alert, licensed boxer select with info panel, stat allocation, age popup, roster popup, coach hire, tournament),
  prize fights, character creator entry, loading-screen tips.
- Fights (quick fight, career amateur fight, tutorial): states, round start from the HUD, round summaries, status keys F2–F4,
  incoming punch cues, distance bands, bearing, ropes/corners from rope geometry, hurt/gassed/stamina/health warnings,
  knockdown + get-up cues (a bot that only follows the ticks got up), counters, cuts (once per location), results.
- Tutorial: dialogue read after the typewriter, inline icons as keys, drills: task, combo words, combo demo as cues, progress chimes,
  combo ticks, flourish, "out of range" hint, punch countdown ticks. Drills passed by ear: jab, jab-straight, combinations, knockdown/get-up,
  block-hook, block-straight. Block-straight-left-hook not passed by the test script (timing), rest untested.

- Battle stats (session 2): ring walk record with numbers, tale of the tape as a comparison table ("Age: Ali 26, Usyk 34"),
  records in words, active traits announced when they light up ("Usyk: Tireless on") and Shift+F2 for all traits (names from the
  game's string table), between-round recovery (health and stamina with what was regained), judges' scorecard first on the results
  (verified with real scores after 3 rounds), punch stats with power punches, knockdowns and both boxers' damage, LB/RB round pages,
  end-of-fight card in order, fighter stats popup (X) with every stat. False cut announcements at fight start fixed.
- Session 3 (2026-09-27): menu focus speech interrupts (gamepad moves never cut speech before). New fight cues modelled on
  Mortal Kombat 1's accessibility set (distance geiger, blocking, ducking, hit type, health thresholds, arena edge), adapted to
  the ring: opponent locator tick (rate = distance, pan = side, pitch = front/behind; Shift+F3), opponent guard high/low/down
  (debounced 150 ms: the AI's block flags flicker), slip/weave whoosh, feint blip, your punch landed/blocked, your guard
  breaking, opponent health critical; speech for the opponent's stance switch and "behind you" on F3. Verified in a quick
  fight with the brawl bot: all cues in cues.log with the expected timing; `onPunchBlocked` fires on the blocker's events.
  Not yet heard: `opp_dodge` direction correctness, feint blip, stance switch speech (the AI did not do these in the test).
- Prompts name the controller button; the keyboard key in parentheses is added only while no real XInput controller is
  connected (`Prompts.KeysShown`). Get-up, out-of-range and side-select hints are built from `Prompts.ButtonWords` ("LT",
  "LS Up", "dpadhorizontal"). Verified: "Select: A" with the user's pad plugged in.
- Get-up cues redesigned on the user's request: each marker ticks with its own pitch (left 500 Hz, right 1000 Hz); pan = the
  marker's offset from its zone (centre = on target), rate 120 → 50 ms the further off, soft slow tick on target. Not yet
  heard by a human; the debug bot still reads the hold/let-go sign from the same code.
- Fighter select: tiles read as "Ali, 1 of 32, ..."; the screen context adds "weight class 1 of 10, 32 boxers. LT and RT
  change weight class, LB and RB sort" (only for the side that can change it). Classes in order: Heavyweight, Cruiserweight,
  LightHeavyweight, Middleweight, Welterweight, Lightweight, Featherweight, Bantamweight, FemaleWelterweight, FemaleLightweight.
- Languages: the mod follows the game's language table (en, es, fr, it, de, pl, ru, zh-Hans, zh-Hant); French verified in game
  (forced), tables complete for all (`tools/extract_strings.py` checks).

### Not covered yet

What a blind player could still meet without speech or with poor speech. Tested = exercised in the running game with the
speech log checked; everything below was not.

Fights
- Opponent knocked down or out: announcement and cues never observed (the test player never lands punches).
- Clinch cue and speech: never observed in a real fight.
- Opponent dodge (slip/weave) cue direction, feint blip and stance-switch speech: code in, not observed.
- Human check of the new cue set for clutter (locator + guard + hit/blocked at once in exchanges); locator rate curve may need tuning.
- Full-distance decision (all rounds to the cards), draws, disqualifications, referee stoppages, point deductions, fouls
  (low blows, the `Deduction` state): not seen.
- Career-fight extras: coach advice between rounds, any fight-week or post-fight career screens.
- Online modes: the fight reader is deliberately silent; online menus not checked.
- AI vs AI and two-player local (same keyboard or two pads): not checked.
- Instant replay: only "Replay. A skips."; nothing during the replay itself.
- Ring announcer segment: nothing is on screen, so nothing is read (audio only in the game).
- Active traits: announced from HUD icons; only "Tireless" seen so far, negative traits not seen.
- Recovery screen stamina numbers differ from the model's stamina (the screen is taken as the truth, not explained).

Menus
- Career: hub pages, calendar/schedule, training camp, sparring, contracts and offers, coach cards (labels and grades read
  as two lists), My Traits, leaderboard, rankings, retirement, notifications.
- Character creator: appearance editing, sliders, name entry (text input), saving.
- Customisation gear lists (gloves, shorts, boots) on fighter select.
- Profile (My Stats, player card), Store, Credits, News (a hidden item is read when there is no news).
- Text entry fields in general (on-screen keyboard or Steam keyboard): not checked.
- Pop-up notifications and rewards outside the screens above.

Tutorial (last, per the user)
- Drills passed by ear: jab, jab-straight, combinations, get-up, block-hook, block-straight.
- Not passed or not checked: block-straight-left-hook and every drill after it (defence, weaving, slipping, feints,
  power punches, footwork chapters).

Languages
- Mod strings translated for all nine game languages; only English, Spanish and French heard in game. Italian, German,
  Polish, Russian, Chinese: not proofread by native speakers, and Chinese word order with concatenated fragments may read
  awkwardly.
- The game's own language picker at first boot (`UILanguageBootScreen`) not seen (profile already set).

Other
- Human listening test of the cues (masking by the crowd and commentary, fatigue over 12 rounds) needs the user or a blind
  tester.
- Non-XInput controllers (DualShock/DualSense without Steam Input in Xbox mode) are not proxied; rumble is not passed on.
- A rare glitch seen once: "Screen text"/"Events" buffer switches announced repeatedly during a ring walk (possibly real key
  presses at the computer); "Rules" spoken alone a few times. Not reproduced.

## Session 4 (2026-11-18): fouls and mod settings, built, NOT run in game

Built (0 errors), not deployed, not heard. The user tests later.
- `Input/FoulGuard.cs`: in live fights (fight action map enabled, not paused, not get-up) d-pad down (headbutt) and
  LB + d-pad down (low blow) are held back from the game; mode 1 (default) lets a second press within 0.6 s through, mode 2
  always blocks, 0 off. RB + d-pad down (take a knee) is held back the same way only at the take-a-knee limit
  (`PenaltyManager.AtKneeCountLimit`). D-pad left held (taunt mode) makes the d-pad legal. Bindings read from the enabled
  `fight-*` map (logged as "Foul guard bindings from ..."), defaults otherwise.
- `Fight/Fouls.cs`: polls both `PenaltyTracker`s (warnings, penalties, missed fouls, clinch count) and speaks/cues every
  change; clinch timer ticks from `clinchTimer`/`clinchWarnTime`; own illegal blow, opponent illegal blow cue, illegal blow
  landed on you. F4 and the end-of-round summary include fouls. Referee rules logged at fight start ("Referee rules: ...").
- `UI/ModMenu.cs`: Shift+F1 or View+Start: foul guard, knee guard, foul announcements, foul cues, clinch timer, audio cues,
  cue volume, locator, fight speech, relative movement, keyboard controller, mod language. The game gets a neutral pad
  while it is open.
- Tutorial: a foul tip before the first drill of a session; tips after coach dialogue (or for stages) that mention fouls,
  clinches or taking a knee (keyword match in the 9 languages and in the stage's string keys).
- F1 help gained a second part (`help_more`). F9 control words: `dpad/down` paths now read as "D-pad down" (was raw).
- To verify in game: (1) the pause menu disables the fight map (else the guard would hold d-pad down in the pause menu);
  (2) whether pressing LB/RB + down also fires the plain headbutt action; (3) meaning of `maxWarnings` (warnings before a
  deduction?) and whether warnings reset; (4) `clinchTimer` counts up per clinch and is the player's; (5) illegal punch
  `target` is Head for headbutts, Body for low blows; (6) the tutorial's dialogue keys and wording for fouls.

## Session 5 (2026-11-25/26): fight commentator, verified in game

Verified in two quick fights (speech.log): Ali vs Usyk (men, Spanish) and Shields vs Taylor (women, Spanish then English).
All 18 event hooks attach; no handler errors. Seen working: combinations with count and best punch, single punches landed /
blocked / slipped / missed, hit zones (chin, temple, nose, eye, stomach, ribs, solar plexus), counters, "huge" shots, steps in /
backs away / circles, into and out of range, pressure, ropes and corners (who drove whom), adrenaline, mouthguard, stunned,
tiring, one minute left, lull lines, knockdown with its punch, back on feet, round verdict. Gender: the game's boxer profile gives
`sex` 'M' / 'F' (FightRules.boxerOne/TwoInformation.boxer); Spanish agrees ("Estás agotada", "Taylor está aturdida") and English
uses his/her ("Taylor lands a right hook to her ribs").
- Startup pitfall: with no monitor (or only a dummy plug that Windows sees as "WinDisc" 1024x768) Unity stops on a hidden
  "Couldn't switch to requested monitor resolution" box; MelonLoader's log ends after the plugin stage. Check
  `[System.Windows.Forms.Screen]::AllScreens` before blaming the mod.
- The game was in Spanish in this session; `tools/quickfight.sh` waits for English text ("Quick Fight", "Side select", "Rules").
- Gendered lines: `Loc.G(female, en, esM, esF, args)`; English tokens {his} {him} {he} {He} {himself}; tables hold the male text
  under the key and the female text under "female|" + key (the extractor requires both).
- `Fight/Commentator.cs`: ringside commentary through `Speech.Comment` (sent at once, never interrupts, no pacing; the user's rule:
  speak whenever there is information, the screen reader queues). Both boxers by surname ("Red"/"Blue" in a mirror match);
  left/right always the player's. Levels `Commentary` 0 off, 1 big moments, 2 play by play (default), 3 everything; Shift+F8 and
  the mod menu (first item).
- Punches grouped per boxer into combinations (< 0.6 s apart), told once the combination is over (0.5 s idle, every outcome known):
  "Usyk, 3 punches, 2 land, right hook to the chin". Singles: lands / blocks / slips / misses; counters, "Huge ... from X!"
  (critical zone with power or counter, or 10 % health drop). Outcomes from onPunchLanded (thrower), onPunchBlocked (blocker,
  `c.punch`), onPunchDodged (dodger), onPunchMissed, a 1.2 s timeout = missed; hit zone and damage type from
  onPunchReceivedFrom (receiver). Attacker found by comparing the Punch pointer with each boxer's `punchThrown`, falling back to
  the assumed event owner. **To verify**: which BoxerEvents each of these fire on, that zones arrive, `DamageType.Critical` rate.
- Footwork from positions sampled every 0.1 s: steps in / backs away / circles (opponent's to your left/right at level 2, yours at 3),
  steps into or out of range, "in close now", pressure over 8 s, ropes and corners with who drove whom, corner names.
- States: taunts, shoves, stunned, stance switches (both boxers), opponent guard (level 3), dodges without a punch (level 3),
  feints (3), tiring (stamina < 40), adrenaline, flat-footed, mouthguard, back up after a knockdown, clinch / break, one minute left.
- Lulls (7 s quiet): positions, who is winning the round (own score: landed, power, big shots, knockdowns), how they look, long range.
- Knockdown line names the punch ("Down goes Usyk! The right hook to the chin from Ali did it."); round summary starts with a verdict.
- The fight reader's own counter/clinch/stance/corner/landed lines are skipped while the commentator is active.
- `Speech.HoldFight` removed (fight messages no longer wait for exchanges to end), on the user's request.
- `Loc.F(en, es, args)`: sentence templates; `extract_strings.py` collects them.

## Session 6 (2026-12-12): genny-reloaded cues, the tutorial by ear, quieter speech (0.2.0)

The user's requests: the speech was too verbose and noisy in exchanges; replace the cues with genny-reloaded sounds, a different
cue for hitting and for being hit, one per body part (higher or lower by height), more cues so the speech can be quiet; a
tutorial about the cues for blind players, played in the game's tutorial, and a cue glossary. Then: **no marimba**, and (second
round) the cues must not be confusable with the game's own fight sounds and must not be musical; whooshes are good; the
tutorial must teach how to play with the mod, replacing the game's sight-oriented messages; release when done.

- `sounds/make_cues.py` → `sounds/cues/cues.json` → 100 WAVs from genny-reloaded's procedural effects only (noise snaps,
  clicks, zap, sword clash, whoosh/swoosh, switch, knock, keyboard, zipper, glass_break, fire crackle, charge, static, alarm,
  error, solenoid, clock_tick, chirp, pop, riser, explosion), embedded as `Cues.<name>.wav`; `Audio/Cues.cs` loads them (and
  overrides from `UserData/UndisputedAccess/cues`). No drum kit, no orchestra, no breath, no bell (the game rings its own; the
  live/over cues are gone). AudioEngine: delayed voices, soft limiter, 24 voices.
- `Fight/HitCues.cs`: one outcome per punch from `onPunchReceivedFrom` (zone, damage), `onPunchBlocked`, `onPunchDodged`,
  `onPunchMissed`, `onPunchLanded` (fallback after 80 ms). Verified in quick fights (Ali vs Usyk, brawl bot): zones arrive for
  both boxers, the zone side is the hit boxer's own side, blocks only come through `onPunchBlocked` (fires on the blocker),
  counters both ways; with the bot blocking, `you_blocked_*` fires.
- Range in/out replaces the five band ticks; the locator is quiet 0.9 s after any punch, during lessons and while a tutorial
  dialogue is up; guard cues wait 300 ms and skip exchanges.
- Speech: commentary default 1 (migration `SettingsVersion` 2), "stunned" and non-big counters/combos at level 2; messages with a
  cue (`FightReader.Cued`) only at verbosity 3; short round summary (verdict and punches; health and stamina come from the
  recovery screen). A 70 s test fight spoke 5 lines.
- `UI/SoundGuide.cs`: 11 lessons and the glossary (F11; Shift F11 all lessons; first two items of the mod settings).
- `Fight/TutorialScript.cs`: the coach's dialogue (welcome, each chapter's lines) and the drills' tips are replaced by the
  mod's lines (keys and sounds), matched on the text element's raw text (icons still tags, so its letters match the game's
  string for the key in the loaded language); tip headers and countdown bar values dropped; the combination tips become key
  lists (their icons cycled between buttons and stick directions and were re-read). Ctrl+Shift+D writes `dump_tutorial.txt` (chapters, stages, keys, texts).
  Body block confirmed from the game's own text (`TUTORIAL_BODY_BLOCKS`): hold LB while blocking with RT.
- Tutorial flow verified: welcome replaced (its skip question kept), jab chapter replaced (both paragraphs), lessons after the
  coach's words, Escape stops and "Enter, or A, continues" follows, the guard, aim and body tips replaced, the jab drill's
  sounds (too far, whiff, range, five snaps with pops, "Drill complete" and the rush), the one-two and free-combination
  chapters with their tips, then the get-up chapter (this build goes Combos → get-up minigame next).
- MenuReader: lines whose only change is a number are not re-read; the mod's tutorial lines are never shortened.
- Translations: all new strings in fr, it, de, pl, ru, zh-Hans, zh-Hant (translated by subagents from the English and Spanish).

Not verified: the later tutorial chapters in place (blocking, counters, pressure, adrenaline, knockout), how the new
sounds feel to a human ear (only measured: level, brightness, pitch order by zone), the lesson pacing with the user's speech
rate (0.055 s per character assumed).

## Next steps

1. Career fight: coach advice between rounds, coach card label/grade pairing.
2. Opponent knockdown and clinch announcements observed in the log.
3. Remaining tutorial drills (after fights and menus, per the user).
4. Everything else in "Not covered yet" above, fights and menus before the tutorial.
5. Repackage after changes (`tools/package.sh`).
