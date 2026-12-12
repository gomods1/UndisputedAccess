"""Writes sounds/cues/cues.json (one genny-reloaded batch with every cue of the mod) and renders it.

The game already plays its own fight sounds (punch impacts, grunts and breathing, the crowd, the bell, footsteps,
commentary), so no cue may sound like any of them; and nothing musical (the user's rule: no marimba, no notes).
The palette is sound effects from outside the ring:
- your punch lands: a crisp snap (a pitched noise tick with a click);
- you are hit: an electric zap; your condition (hurt, health) stays in that electric family;
- blocks: a metal clang when you block, a muffled snap when their guard stops yours;
- punches in the air, dodges, misses, feints: whooshes (the user likes them);
- distance: a light switch flicking on (in range) and off; the locator: a pitched tick;
- ropes: knocks on wood; clinch: a zipper; guard breaking: glass; the opponent in trouble: a rising whine;
- referee: radio static; fouls: an alarm.
- pitch = height on the body everywhere: the snap's and the zap's band is higher for the head, lower for the stomach;
- pan is applied by the mod at run time (every file is mono).

Usage: python sounds/make_cues.py [--no-render]
"""
import json, os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'cues')
SR = 48000

sounds = []


def snd(name, layers, fx=None, duration=None, level=-3.0, fade=0.03):
    """One cue: layers on a timeline, mono, peak-normalised to `level` dB, short fade at the end."""
    chain = list(fx or [])
    if fade:
        chain.append({"type": "fade", "out": fade})
    chain.append({"type": "mono"})
    s = {"out": name + ".wav", "sr": SR, "layers": layers, "fx": chain, "normalize": level, "max_loudness": -3.0}
    if duration:
        s["duration"] = duration
    sounds.append(s)


def sfx(sfx_kind, at=0.0, gain=1.0, fx=None, **params):
    l = {"type": "sfx", "kind": sfx_kind, "at": at, "gain": gain, "params": params}
    if fx:
        l["fx"] = fx
    return l


def group(layers, speed=1.0, at=0.0, gain=1.0, fx=None):
    chain = list(fx or [])
    if speed != 1.0:
        chain.insert(0, {"type": "speed", "factor": speed})
    return {"type": "group", "layers": layers, "at": at, "gain": gain, "fx": chain}


LP = lambda hz: {"type": "lowpass", "cutoff": hz}
HP = lambda hz: {"type": "highpass", "cutoff": hz}

BP = lambda hz, q=1.5: {"type": "bandpass", "center": hz, "q": q}


def snap(center, gain=1.0, at=0.0):
    """A crisp pitched tick: a noise burst through a band at `center` Hz and a click tuned to it."""
    return group([sfx("noise", gain=gain, dur=0.06, attack=0.001, color="white", fx=[BP(center, 2.2)]),
                  sfx("click", gain=0.4 * gain, tone=center)], at=at)


def zap(buzz, center, dur=0.13, gain=1.0, at=0.0, fx=None):
    """An electric zap: a buzz at `buzz` Hz through a band at `center` Hz."""
    return sfx("zap", gain=gain, at=at, dur=dur, freq=buzz, fx=[BP(center, 1.2)] + list(fx or []))


# ---------------------------------------------------------------- the body, top to bottom
ZONES = ["head", "face", "chest", "ribs", "stomach"]
SNAP = {"head": 2700, "face": 2100, "chest": 1650, "ribs": 1280, "stomach": 980}
ZAP = {"head": (210, 2100), "face": (175, 1650), "chest": (145, 1300), "ribs": (120, 1020), "stomach": (95, 780)}

for z in ZONES:
    # Your punch landed: a crisp snap, pitched by where it hit.
    snd("land_" + z, [snap(SNAP[z])], fx=[LP(6000)], duration=0.09, level=-2.0, fade=0.03)
    # You were hit: an electric zap, pitched by where it hit.
    b, c = ZAP[z]
    snd("taken_" + z, [zap(b, c)], fx=[LP(4500)], duration=0.15, level=-3.0, fade=0.05)

# Blocks. Their guard stopped yours: the snap, muffled (dull). You blocked theirs: a short metal clang.
for t, z, sp in (("head", "head", 1.15), ("body", "ribs", 0.8)):
    snd("blocked_" + t, [snap(SNAP[z])], fx=[LP(1400)], duration=0.09, level=-1.0, fade=0.03)
    snd("you_blocked_" + t, [group([sfx("sword", action="clash")], speed=sp)], fx=[LP(4000)],
        duration=0.24, level=-8.0, fade=0.14)

# Air: punches coming at you. The whoosh's band gives the height (bright head, dark body), its direction the type
# (short and flat jab, falling hook, rising uppercut) with a faint swish tone under it; a power punch is longer,
# rougher (distorted) and carries a low rush of air.
INC = {
    "jab": {"dur": 0.07, "head": ((1800, 2700, "up"), (1100, 1150)), "body": ((380, 760, "up"), (480, 500))},
    "hook": {"dur": 0.12, "head": ((900, 3000, "down"), (1400, 820)), "body": ((240, 1200, "down"), (650, 380))},
    "uppercut": {"dur": 0.12, "head": ((900, 3000, "up"), (780, 1300)), "body": ((240, 1200, "up"), (380, 650))},
}
for kind, spec in INC.items():
    for t in ("head", "body"):
        (lo, hi, dirn), (f0, f1) = spec[t]
        d = spec["dur"]
        for power in (False, True):
            sweep = "sweep_down" if f1 < f0 else "sweep_up"
            layers = [sfx("whoosh", gain=0.8, dur=d + (0.05 if power else 0), low=lo, high=hi, direction=dirn,
                          fx=[{"type": "distortion", "drive": 3.0, "mix": 0.45, "tone": 3500}] if power else None),
                      sfx(sweep, gain=0.22, start=f0, end=f1, dur=d, wave="sine")]
            if power:
                layers.append(sfx("whoosh", gain=0.6, dur=d + 0.06, low=80, high=320, direction=dirn))
            snd("punch_%s_%s%s" % (kind, t, "_power" if power else ""), layers,
                fx=[LP(5000)], duration=d + (0.09 if power else 0.03), level=-3.0 if power else -5.0, fade=0.025)

# Dodges, misses, feints.
snd("you_dodged", [sfx("whoosh", dur=0.2, low=500, high=2400, direction="down")], fx=[LP(5000)], duration=0.22, level=-6.0, fade=0.06)
snd("whiff", [sfx("swoosh", dur=0.14, fx=[HP(1200), LP(5000)])], duration=0.15, level=-12.0, fade=0.05)
snd("opp_dodge", [sfx("whoosh", dur=0.12, low=800, high=2400, direction="up")], fx=[LP(5000)], duration=0.13, level=-7.0, fade=0.04)
snd("feint", [group([sfx("swoosh", dur=0.08)], speed=1.6)], fx=[LP(3500)], duration=0.05, level=-10.0, fade=0.015)

# Accents layered on a hit: a rising zip for your counter, a falling one for theirs, a deep blast for a big shot.
snd("counter_mine", [sfx("chirp", start=700, end=2300, dur=0.09, wave="square")], fx=[LP(3500)],
    duration=0.1, level=-12.0, fade=0.03)
snd("counter_theirs", [sfx("chirp", start=1900, end=450, dur=0.11, wave="square")], fx=[LP(3000)],
    duration=0.12, level=-12.0, fade=0.03)
snd("big_hit", [sfx("explosion", dur=0.45, boom=0.8), sfx("glitch", gain=0.35, dur=0.1, fx=[LP(3000)])],
    fx=[LP(5000)], duration=0.45, level=-3.0, fade=0.18)

# Distance: a light switch flicks on as you get into punching range, off as you leave it.
snd("range_in", [sfx("switch", state="on")], fx=[LP(5000)], duration=0.1, level=-5.0, fade=0.03)
snd("range_out", [sfx("switch", state="off")], fx=[LP(3500)], duration=0.1, level=-9.0, fade=0.03)

# Opponent locator (Mortal Kombat 1's geiger counter in a ring): a pitched tick; higher in front, lower behind, 17 steps.
for i in range(17):
    dot = i / 16 * 2 - 1
    f = round(1500 * 2 ** (dot * 0.7))   # 923 Hz behind, 1500 beside, 2437 in front
    snd("locator%d" % i, [sfx("noise", dur=0.03, attack=0.001, color="white", fx=[BP(f, 4.0)]),
                          sfx("click", gain=0.5, tone=f)],
        fx=[LP(4500)], duration=0.05, level=-6.0, fade=0.02)

# Ropes and corners: knocks on wood, two for the ropes, three in a corner; higher and lighter for the opponent.
snd("rope", [sfx("knock", count=2, surface="wood", force=0.7)], fx=[LP(4000)], duration=0.32, level=-1.0, fade=0.08)
snd("corner", [sfx("knock", count=3, surface="wood", force=0.7)], fx=[LP(4000)], duration=0.45, level=-1.0, fade=0.08)
snd("opp_rope", [group([sfx("knock", count=2, surface="wood", force=0.5)], speed=1.6)], fx=[LP(4000)], duration=0.22, level=-7.0, fade=0.06)
snd("opp_corner", [group([sfx("knock", count=3, surface="wood", force=0.5)], speed=1.6)], fx=[LP(4000)], duration=0.3, level=-7.0, fade=0.06)

# Condition. Stamina: air draining out, fluttering. Health: a crackling fuse. Guard: breaking glass.
# Dazed: a long wobbling zap. The opponent dazed or nearly finished: a rising electric whine, longer when critical.
snd("stamina_low", [sfx("whoosh", dur=0.65, low=180, high=2000, direction="down",
                        fx=[{"type": "tremolo", "rate": 13.0, "depth": 0.8}])], fx=[LP(4000)], duration=0.66, level=-6.0, fade=0.15)
snd("opp_gassed", [group([sfx("whoosh", dur=0.6, low=180, high=2000, direction="down",
                              fx=[{"type": "tremolo", "rate": 13.0, "depth": 0.8}])], speed=1.45)],
    fx=[LP(5000)], duration=0.42, level=-9.0, fade=0.1)
snd("health_low", [sfx("fire", dur=0.75, crackle=1.0, fx=[HP(500)])], fx=[LP(5000)], duration=0.75, level=-3.0, fade=0.2)
snd("guard_broken", [sfx("glass_break", size=0.3)], fx=[LP(5000)], duration=0.55, level=-8.0, fade=0.15)
snd("self_hurt", [zap(65, 900, dur=0.55, fx=[{"type": "vibrato", "rate": 6.0, "depth": 0.6}])], fx=[LP(3500)],
    duration=0.56, level=-3.0, fade=0.2)
snd("opp_hurt", [sfx("charge", dur=0.45)], fx=[LP(4000)], duration=0.45, level=-9.0, fade=0.1)
snd("opp_health_low", [sfx("charge", dur=0.9)], fx=[LP(4000)], duration=0.9, level=-9.0, fade=0.15)

# Knockdowns: a long falling sweep of air; getting up: a rising one.
snd("knockdown", [sfx("whoosh", dur=0.75, low=120, high=3000, direction="down"),
                  sfx("sweep_down", gain=0.35, start=900, end=110, dur=0.75, wave="sine")],
    fx=[LP(4500)], duration=0.8, level=-3.0, fade=0.2)
snd("getup", [sfx("whoosh", dur=0.45, low=250, high=2200, direction="up"),
              sfx("sweep_up", gain=0.25, start=180, end=900, dur=0.45, wave="sine")],
    fx=[LP(4500)], duration=0.47, level=-7.0, fade=0.08)

# Clinch: a zipper closing; the break: it opening.
snd("clinch", [sfx("zipper", direction="up", dur=0.35)], fx=[LP(5000)], duration=0.38, level=-5.0, fade=0.06)
snd("clinch_break", [sfx("zipper", direction="down", dur=0.22)], fx=[LP(5000)], duration=0.25, level=-8.0, fade=0.05)

# The opponent's guard: two key taps, high or low at the height covered; high then low when it drops.
key = lambda at, sp: group([sfx("keyboard", key="normal")], speed=sp, at=at)
snd("opp_guard_high", [key(0, 1.5), key(0.07, 1.5)], fx=[LP(5000)], duration=0.16, level=-9.0, fade=0.04)
snd("opp_guard_low", [key(0, 0.8), key(0.07, 0.8)], fx=[LP(5000)], duration=0.2, level=-9.0, fade=0.04)
snd("opp_guard_down", [key(0, 1.5), key(0.07, 0.8)], fx=[LP(5000)], duration=0.2, level=-10.0, fade=0.04)

# Fouls and the referee: an alarm for an illegal blow coming, a harsh buzz for yours, a relay clack when the
# foul guard holds one back, radio static for the referee.
for t, (f1, f2) in (("head", (900, 1010)), ("body", (420, 470))):
    snd("foul_incoming_" + t, [sfx("alarm", freq=f1, freq2=f2, rate=14.0, dur=0.28, wave="square")], fx=[LP(3000)],
        duration=0.28, level=-9.0, fade=0.04)
snd("foul_mine", [sfx("error", freq=200, dur=0.25)], fx=[LP(2500)], duration=0.26, level=-7.0, fade=0.05)
snd("foul_guarded", [sfx("solenoid")], fx=[LP(4000)], duration=0.18, level=-3.0, fade=0.05)
static = lambda at, d: sfx("static", at=at, dur=d, fx=[HP(400), LP(3500)])
snd("referee_warning", [static(0, 0.12), static(0.2, 0.12)], duration=0.34, level=-8.0, fade=0.04)
snd("point_deducted", [static(0, 0.5), sfx("error", at=0.45, freq=120, dur=0.3, fx=[LP(1500)])],
    duration=0.8, level=-6.0, fade=0.15)
# Clinch timer: clock ticks, faster and higher as the referee's limit nears; three for the last.
for i, sp in ((1, 1.0), (2, 1.3), (3, 1.7)):
    ticks = [group([sfx("clock_tick", dur=0.1)], speed=sp, at=k * 0.09) for k in range(3 if i == 3 else 1)]
    snd("clinch_timer%d" % i, ticks, fx=[LP(4500)], duration=0.09 + (0.18 if i == 3 else 0), level=-4.0, fade=0.03)

# Learning aids and menus.
puff = lambda at: sfx("noise", at=at, dur=0.05, attack=0.003, color="pink", fx=[LP(1200)])
snd("too_far", [puff(0), puff(0.1)], duration=0.17, level=-1.0, fade=0.04)
snd("menu_edge", [group([sfx("keyboard", key="normal")], speed=0.6)], fx=[LP(2500)], duration=0.12, level=-5.0, fade=0.03)
snd("tick", [sfx("blip", freq=2000, dur=0.015)], duration=0.02, level=-14.0, fade=0.005)
snd("combo_tick", [sfx("chips", action="stack", count=1)], fx=[LP(5000)], duration=0.09, level=-8.0, fade=0.03)
snd("combo_break", [sfx("glitch", dur=0.14)], fx=[LP(2500)], duration=0.15, level=-10.0, fade=0.04)
for i in range(8):
    snd("progress%d" % i, [sfx("pop", freq=round(380 * 2 ** (i / 6)))], duration=0.1, level=-6.0, fade=0.03)
snd("flourish", [sfx("riser", dur=0.8, start=150, end=1800, fx=[LP(4000)])] +
    [sfx("pop", at=0.8 + k * 0.08, freq=f) for k, f in enumerate((700, 900, 1150))],
    duration=1.15, level=-6.0, fade=0.1)
# The drill's countdown to the opponent's next punch: clock ticks, higher each second.
for i, sp in ((1, 1.7), (2, 1.35), (3, 1.05)):
    snd("countdown%d" % i, [group([sfx("clock_tick", dur=0.1)], speed=sp)], fx=[LP(4500)], duration=0.08, level=-3.0, fade=0.03)
# Get-up minigame markers: left low, right high (ticks far apart in pitch); softer while on target.
for side, f in (("left", 700), ("right", 1700)):
    snd("getup_" + side, [sfx("click", gain=0.6, tone=f), sfx("noise", dur=0.035, attack=0.001, fx=[BP(f, 4.0)])],
        fx=[LP(4000)], duration=0.05, level=-1.0, fade=0.02)
    snd("getup_%s_on" % side, [sfx("click", gain=0.6, tone=f)], fx=[LP(2000)], duration=0.04, level=-7.0, fade=0.02)

os.makedirs(OUT, exist_ok=True)
for f in os.listdir(OUT):
    if f.endswith('.wav'):
        os.remove(os.path.join(OUT, f))
batch = os.path.join(OUT, 'cues.json')
with open(batch, 'w', encoding='utf-8') as f:
    json.dump({"out_dir": ".", "sounds": sounds}, f, indent=1)
print(len(sounds), "cues ->", batch)
if '--no-render' not in sys.argv:
    subprocess.run(["genny-reloaded", "render", "cues.json", "--quiet"], cwd=OUT, check=False)
