# Cues

All cues are synthesized at startup (`Audio/Cues.cs`, `Fight/Getup.cs`, `Fight/TutorialCoach.cs`) and played on the mod's own
waveOut stream (48 kHz, about 30 to 40 ms from trigger to speaker). Volume: `CueVolume` (Shift+F7 cycles 25/50/75/100 %).
F7 turns all cues off.

## Mapping (one meaning per parameter)

- **Pan** = where, relative to the player's boxer facing the opponent (left ear = your left).
- **Pitch** = height: head high (1500 Hz), body low (700 Hz).
- **Glide** = punch path: flat for straights and jabs, falling for hooks, rising for uppercuts.
- **Timbre** = category: sine = normal, square = power, triangle = ropes, distance and the get-up, noise = clinch.

## Fight

| Cue | When | Sound |
|---|---|---|
| `punch_<jab/hook/uppercut>_<head/body>[_power]` | The opponent starts a punch (their `punchThrown.id` changes; feints excluded) | 55–95 ms tone; pan: their left hand arrives on your right (±0.55) plus half their bearing (feints get the `feint` blip instead); pitch head/body; glide by type; square and louder for power punches |
| `band0..band4` | The distance between the boxers crosses a band (clinch <0.8 m, close <1.1, punching <1.6, just outside <2.4, far); 12 cm hysteresis, 0.4 s minimum | 25 ms tick, higher when closer (2200 → 800 Hz), panned toward the opponent |
| `locator0..16` | Opponent locator (Shift+F3; MK1's "geiger counter" adapted to a ring): repeats while the round is live, except in clinches and while the tutorial coach holds you | 30 ms sine tick; **rate** by distance (150 ms at contact → 900 ms at 3 m), louder when closer; **pan** to the opponent's side (1.3× their bearing); **pitch** by front/behind: 1741 Hz straight ahead, 1000 beside, 574 behind |
| `opp_guard_high` / `opp_guard_low` / `opp_guard_down` | The opponent's guard changes (`isBlockingHigh/Low/isBlocking`) | Two muted triangle notes at head (1500) or body (700) pitch; a falling 1100→600 note when it drops |
| `opp_dodge` | The opponent slips or weaves (`onDodge`, `onSlip`) | 110 ms whoosh (noise + 1800→900 glide) on the side they moved to (their left = your right) |
| `feint` | The opponent feints (`punchThrown.feint`) | 20 ms 1100 Hz blip on the hand's side: too short to be a punch |
| `hit` / `blocked` | Your punch landed (`onPunchLanded`) / was stopped by their guard (`onPunchBlocked`, attributed by who is blocking or punching) | Bright 2400 Hz click / dull 420 Hz knock |
| `guard_broken` | Your block health drops below 25 % (re-arms above 45 %) | Two low square notes |
| `opp_health_low` | The opponent's current health drops below 25 % (re-arms above 45 %) | Three rising notes |
| `rope` / `corner` | You reach the ropes (within 0.9 m of the rope line) / a corner (two ropes) | Two / three low knocks, panned toward the nearest rope |
| `opp_rope` / `opp_corner` | The opponent reaches the ropes / a corner (not when you are both there) | Brighter knocks |
| `live` / `over` | Round starts / ends | Rising / falling two notes |
| `stamina_low` | Your stamina drops below 25 % (re-arms above 45 %), or you gas out | Soft falling chime |
| `health_low` | Your current health drops below 25 % (re-arms above 45 %) | Two low notes |
| `self_hurt` | You are dazed | Wobble |
| `opp_hurt` | The opponent is dazed | Rising two notes |
| `knockdown` | Anyone goes down | Long falling sweep |
| `clinch` | A clinch starts | Short noise burst |
| `too_far` | Tutorial only: you threw a punch from outside range | Dull double blip |
| `foul_incoming_head` / `foul_incoming_body` | The opponent starts an illegal blow (`punchType == Illegal`: headbutt to the head, low blow to the body), instead of the punch cue | 120 ms square tone plus a second one 6 % higher (beating, alarm-like) at head or body pitch, panned like punches |
| `foul_mine` | You threw an illegal blow | Falling two-note square buzz (440 → 330 Hz) |
| `foul_guarded` | The foul guard held back a headbutt, low blow, or a knee at the limit | Latch click and a low soft thud |
| `referee_warning` | A referee warning (illegal blows or holding), either boxer (`PenaltyTracker` counters) | Two short whistle chirps (1900 → 2300 Hz) |
| `point_deducted` | A point deducted, either boxer | Three falling low triangle notes |
| `clinch_timer1..3` | In a clinch, the player's `clinchTimer` passes 50 %, 75 %, 90 % of `clinchWarnTime` | Triangle ticks at 900, 1300, 1800 Hz; the last one three times |

Settings (Shift+F1): `FoulCues` mutes the foul cues (the opponent's illegal blows then use the plain punch cue), `ClinchTimerCue`
the clinch ticks.

## Get-up minigame

Each marker ticks on its own: left marker (LT / Left Shift) = 500 Hz triangle, right marker (RT / Space) = 1000 Hz triangle.
The **pan** is the marker's position relative to its target zone (offset in zone half-heights ÷ 4, so two zone heights off = full pan):

| Tick | Meaning |
|---|---|
| Centre, soft sine, every 250 ms | On target (the game's own `overlapping` flag) |
| Left of centre | The marker is below its zone: hold that trigger |
| Right of centre | The marker is above its zone: let go |
| Rate 120 → 50 ms | Just outside the zone → two zone heights away |

Keyboard triggers ramp while held (the minigame needs partial pressure). The previous design (fixed 120 ms, low/high pitch for
below/above) was verified with a bot that only followed the ticks; the bot still reads the same hold/let-go signal.

## Tutorial coach

| Cue | When |
|---|---|
| Combo demonstration | When a drill starts (and on F4): the combo played with the punch cues above, panned by *your* hand, 350 ms apart |
| `combo_tick` (1900 Hz, 30 ms) | Each correct punch of a combo |
| `combo_break` (160 Hz square) | A started combo broke |
| Progress chime (600 → 1200 Hz) | The drill counter went up; pitch rises with progress |
| Flourish (arpeggio) | The drill is complete |
