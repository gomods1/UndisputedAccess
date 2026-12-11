"""Plays the tutorial from what the mod says: reads the speech log, recognises the drill task and sends inputs.
It only uses the mod's output (like a blind player would), which makes it a playtest of the announcements.
Usage: python tutorial_runner.py <minutes>"""
import os, re, subprocess, sys, time
sys.stdout.reconfigure(encoding='utf-8')
HERE = os.path.dirname(os.path.abspath(__file__))
LOG = r'S:\steam\steamapps\common\Undisputed\UserData\UndisputedAccess\speech.log'
minutes = float(sys.argv[1]) if len(sys.argv) > 1 else 10

def keys(*spec):
    subprocess.run([sys.executable, os.path.join(HERE, 'keys.py')] + list(spec), capture_output=True)

def lines():
    try:
        with open(LOG, encoding='utf-8') as f: return f.read().splitlines()
    except FileNotFoundError: return []

seen = max(0, len(lines()) - 8)
keys('ctrl+shift+g')  # debug: the get-up bot follows the mod's get-up ticks
task = ''
quiet_since = time.time() - 5
last_action = time.time()
end = time.time() + minutes * 60
CUES = r'S:\steam\steamapps\common\Undisputed\UserData\UndisputedAccess\cues.log'

def cue_lines():
    try:
        with open(CUES, encoding='utf-8') as f: return f.read().splitlines()
    except FileNotFoundError: return []

def wait_for_cue(timeout):
    """Waits for the mod's incoming punch cue, like a player listening for it."""
    n = len(cue_lines()); t0 = time.time()
    while time.time() - t0 < timeout:
        if any(' punch_' in l for l in cue_lines()[n:]): return True
        time.sleep(0.03)
    return False

KEYNAMES = {'U': 'u', 'I': 'i', 'J': 'j', 'K': 'k', 'N': 'n', 'M': 'm', 'Enter': 'j', 'Escape': 'k'}

def follow_keys(task):
    """The keys the mod announced after the defence part ("RT (Space), then, Y (I), then, A (Enter)")."""
    part = task.split('(Space)', 1)[1] if '(Space)' in task else ''
    part = part.split(' or ')[0]
    return [KEYNAMES[k] for k in re.findall(r'\((\w+)\)', part) if k in KEYNAMES]

def act(t):
    raw = t
    t = t.lower()
    if 'get up' in t or 'still' in t or 'recovery zone' in t: time.sleep(1); return
    if 'block' in t or 'dodge' in t or 'slip' in t or 'weave' in t:
        if wait_for_cue(4.0):
            spec = ['lshift+s:350'] if 'dodge' in t else ['c'] if 'slip' in t else ['lshift+a:400'] if 'weave' in t else ['space:350']
            for k in follow_keys(raw): spec += [k + ':80', 'wait:200']
            keys(*spec)
        return
    if 'loose' in t: keys('up', 'wait:500', 'w:800', 'a:600', 'up'); return
    if 'move' in t or 'movement' in t: keys('w:700', 'a:700', 's:700', 'd:700'); return
    if 'clinch' in t: keys('w:800', 'v', 'wait:1500'); return
    if 'stance' in t: keys('right', 'wait:1500'); return
    if 'power' in t: keys('e+u', 'wait:600', 'e+i', 'wait:900'); return
    if 'body' in t: keys('q+u', 'wait:500', 'q+j', 'wait:900'); return
    if 'uppercut' in t: keys('n', 'wait:500', 'm', 'wait:900'); return
    if 'hook' in t: keys('j', 'wait:500', 'k', 'wait:900'); return
    if 'straight' in t and 'jab' in t: keys('u', 'wait:250', 'i', 'wait:1200'); return
    if 'combination' in t: keys('u', 'wait:300', 'i', 'wait:300', 'j', 'wait:2000'); return
    if 'jab' in t: keys('u', 'wait:900'); return
    keys('u', 'wait:300', 'i', 'wait:900')

while time.time() < end:
    ls = lines()
    new = ls[seen:]; seen = len(ls)
    for l in new:
        text = l[14:].strip()
        if 'Continue: A' in text or 'skip the tutorial' in text:
            time.sleep(1.5); keys('enter'); task = ''
        elif 'Out of range' in text or 'just outside range' in text or 'far,' in text:
            keys('w:500')
        elif re.match(r'(Land|Block|Dodge|Slip|Weave|Throw|Move \d|Move to|Clinch|Perform|Enter|Switch|Get up|Use|Knock|Break)\b', text) and 'whilst' not in text and not text.startswith('Tip'):
            task = text
            print('TASK', text[:120], flush=True)
        elif 'Drill complete' in text:
            print('DONE', task[:60], flush=True); task = ''
    if new: quiet_since = time.time()
    if not task and time.time() - quiet_since > 6:
        # Ask the mod for the drill first (F4); if there is none, it is a dialogue: continue.
        keys('f4'); time.sleep(1.5)
        l2 = lines()[seen:]
        if not any(re.match(r'\s*(Land|Block|Dodge|Slip|Weave|Throw|Clinch|Perform|Switch|Get up|Use|Knock|Break)', x[14:]) for x in l2):
            keys('enter')
        quiet_since = time.time()
    if task:
        act(task)
        keys('f3', 'wait:100') if time.time() - last_action > 20 else None
        if time.time() - last_action > 20: last_action = time.time()
    else:
        time.sleep(0.5)
print('runner finished')
