# Roadmap

Ticked only when exercised in the running game.

## M0 Foundation
- [x] MelonLoader installed from the official release; IL2CPP interop fix plugin (export stub unwrap)
- [x] Prism speech (NVDA verified), speech log, events log
- [x] Controller emulator: virtual XInput pad fed from the keyboard in `onBeforeUpdate`; game keyboard hidden
- [x] Mod language follows the game (English/Spanish mod strings)
- [x] F1 help, F5 repeat, F6 read screen, F10 toggle pad, review buffers (Control+arrows), research dump (Control+Shift+D)

## M1 Menus
- [x] Boot screens: legal screens, press any button, EULA (paragraph review, End to scroll to the end, accept), graphics, analytics consent
- [x] Main menu: tabs (LB/RB) with tab position, grid columns/rows, prompts
- [x] Side select (player side, lock-in)
- [x] Fighter select (name, overall, nickname, height, weight, reach; weight class and sort changes)
- [x] Customisation / Ready Up, venue select, rules, confirmation dialogs, pause menu
- [x] Fight results (winner, method, punch stats table)
- [ ] Venue tiles: read the venue name from the preview panel (tiles are logos)
- [ ] Settings screens (every tab), including the game's accessibility tab (simulated get-up)
- [ ] Career mode screens
- [ ] Store, news, profile, create (character creator)
- [ ] Tutorials: dialogue with inline button icons

## M2 Fight reading
- [x] Fight manager, boxers, player side, online guard
- [x] Fight states spoken (tale of the tape, ring walk, announcer, round start from HUD, knockdown, round end summary, result)
- [x] Frame log (debug), cue log
- [x] Status keys: F2 health/max/stamina/guard/heart rate, F3 distance band and ring position, F4 round/clock/punch counts
- [x] Ring model from the rope end points
- [ ] Knockdown flow and the get-up minigame cues verified in game
- [ ] Between-round corner screen / coach advice
- [ ] Scorecards read at decisions

## M3 Cues
- [x] Audio engine (waveOut) and synthesized cues
- [x] Incoming punch cue (hand pan, head/body pitch, type glide, power timbre)
- [x] Distance band ticks, bearing tick, ropes/corner knocks for both boxers
- [x] Stamina low / health critical / hurt / opponent hurt / knockdown / round live-over
- [ ] Cue glossary (preview every cue)
- [ ] User listening test (masking, fatigue) — needs the user

## M4 Docs and release
- [x] CLAUDE.md, ROADMAP.md, STATUS.md, SCREENS.md, CUES.md, README
- [ ] Release bundle
