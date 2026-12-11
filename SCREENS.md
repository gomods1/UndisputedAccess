# Screens and fight states

Status: not started / announced / navigable / verified (verified = exercised in the running game with the speech log checked).

## Screens

| Screen | Class / object | How it is read | Status |
|---|---|---|---|
| Legal / partner logos | `UITimedUIBootUpScreen` | Text read once (long text shortened, rest in the buffer) | verified |
| Press any button | `UIStartScreen` | Text | verified |
| Licence agreement (EULA) | `UITermsScreen` / `UITermsScrollItem` | Title, how to read, scroll requirement, prompts. Paragraphs in the Screen buffer (Control+arrows). End scrolls to the end (holds the stick), "End of the text" then Accept | verified |
| Graphics settings (first boot) | `UIGraphicsBootScreen` | Title, settings as items with values (left/right changes) | verified |
| Analytics consent | `UIAnalyticsConsentScreen` | Like the EULA | verified (declined) |
| Language boot screen | `UILanguageBootScreen` | Generic | not seen (first boot skipped it) |
| Main menu (6 tabs) | `UIMainMenuTab` subclasses (`UIMainHubTab`, `UILocalTab`, ...) | Page, tab name and "tab n of 6", tile title + description, "column c, row r", prompt bar | verified |
| Side select | `UISideSelect` | Player 1 side (red/left, middle, blue/right), lock-in; instructions | verified |
| Fighter select | `UILocalBoxerSelect` (left and right) | Corner, weight class, tile = name, overall, nickname, height, weight, reach; weight class (LT/RT) and sort (LB/RB) changes | verified |
| Customisation / Ready Up | `UILocalBoxerCustomisation` | Items | verified (Ready Up); gear lists not explored |
| Fighter stats popup (X) | `Left/RightPlayerStatsPopUp` | Page (Breakdown, Stats), style, rating, traits by icon, every stat with its number; again on paging (LB/RB) and on a new boxer | verified |
| Venue select | venue carousel | Icon tiles named from the details panel: name, location, capacity | verified |
| Rules | rules menu | Setting name + value, value changes spoken alone | verified |
| Tale of the tape / ring walk / announcer | overlays `GUI/InGame - Tale of the Tape`, `InGame - Ring Walk`, fight states | Fight state announcement + overlay text: name, hometown, record with numbers ("Wins 56. Losses 5") | verified |
| Fight HUD | `GUI/InGame - Fight Overlay/.../HUDAnchors` | Not read live (F2–F4 read it); clock, round, heart rate; trait icons: active traits announced when they light up, Shift+F2 lists all | verified |
| Pause menu | `UIPauseManager` | Items | verified |
| Confirmation dialogs | `UIConfirmationMenu` | Question + prompts | verified (surrender) |
| Between rounds (recovery) | `GUI/InGame - Recovery` | Round summary (fight reader), then `Recovery`: health and stamina with the amount regained, both boxers | verified (quick fight; career coach advice not checked) |
| Instant replay | `GUI/InGame - InstantReplay` | "Replay. A skips." | verified |
| Get-up minigame | `GetupMinigame` | Instructions, stereo ticks, progress quarters | verified (bot following the ticks got up) |
| Winner card | `GUI/InGame - Results/InGame - WinnerResultsCard` | Overlay: winner, method, name | verified |
| Fight results | `UIFightResultManager` | Judges' scorecard first (per judge: totals and rounds), then punch stats: total, power punches, knockdowns, both boxers' damage; LB/RB round pages re-read; table in the buffer | verified |
| End of fight | `UIEndResults` | Winner, method, round, time, each corner's boxer and controller | verified |
| Tutorial dialogue | `UITutorialNewControl` / `UITutorialDialogueItem` | Read once the typewriter finished, inline button icons as keys, Continue/Skip keys | verified |
| Tutorial drill | `TutorialController.currentChapter.currentStage`, task popup | Task spoken when the dialogue closes, combos described and played as cues, progress chimes (see CUES.md) | verified for jab, jab-straight, punch combinations; rest in progress |
| Loading screens | `UILoadingScreen`, `UIFightLoadingScreen` | Tips read; menus behind are silent | verified |
| Settings (all tabs) | `UISettingsTab` subclasses | Name, value, description; value changes | verified |
| Career mode | `UIMainCareerHub` and many | Generic + start flow handlers | navigable: start flow verified (difficulty, boxer select, stats, age, roster, coach hire, tournament); hub pages, calendar, training camp, contracts, coach cards, my traits, leaderboard not checked |
| Online menus | Online tab | Menus read; the fight reader is inert in online game modes | announced |
| Prize fights | various | Generic | verified |
| Character creator | various | Generic | entry verified; editing sliders/appearance not checked |
| Store, news, profile | various | Generic | not checked (news: a hidden item is read when there is no news) |
| Credits | `UICreditsScreen` | Generic | not started |

## Fight states

| State | What the player gets | Status |
|---|---|---|
| TaleOfTheTape / Ringwalk / Announcer / BoxerIntro | Spoken state with "A skips", overlay texts | verified |
| FightLoop start | "live" cue, "Round n of m. Fight!" (from the HUD, after the game's late counter update) | verified |
| Neutral / exchanges | Incoming punch cues, distance bands, bearing ticks, ropes and corners, hurt/gassed/low stamina/critical health | verified in logs |
| Clinch | Cue + "Clinch" | announced (event subscribed, not yet observed) |
| KnockedDown (you) | Knockdown cue, "You are down!", get-up minigame guidance | verified |
| KnockedDown (opponent) | Knockdown cue, "<name> is down!" | not yet observed |
| Knockout / Result | "Knockout!", "Fight over", winner card, results | verified |
| PreRecovery / Recovery | "over" cue, round summary (landed/thrown, your status) | verified |
| Deduction / DamageCheck / TakeAKnee / Disqualification / Surrender | Spoken | surrender verified |
| Replay | "Replay. A skips." | verified |
| Paused | Pause menu read | verified |
