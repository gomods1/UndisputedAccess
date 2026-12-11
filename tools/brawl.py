"""Scripted fighting for playtests: random steps, punches and blocks for N seconds.
Stops at once when the fight ends or any menu is announced (so it never presses keys in menus).
Usage: python brawl.py <seconds> [passive]"""
import os, random, subprocess, sys, time
HERE = os.path.dirname(os.path.abspath(__file__))
LOG = r'S:\steam\steamapps\common\Undisputed\UserData\UndisputedAccess\speech.log'
STOP = ('Fight over', 'Main Menu', 'Fighter Select', 'Select: A', 'Quit to desktop', 'Confirmation', 'Knockout', 'Pause.', 'Result')

def lines():
    try:
        with open(LOG, encoding='utf-8') as f: return f.read().splitlines()
    except FileNotFoundError: return []

dur = float(sys.argv[1]) if len(sys.argv) > 1 else 30
passive = len(sys.argv) > 2
start_len = len(lines())
end = time.time() + dur
moves = ['w:300', 'a:300', 'd:300', 's:250']
punches = ['u', 'u', 'i', 'j', 'k', 'n', 'm', 'q+u', 'e+i', 'q+j']
while time.time() < end:
    new = lines()[start_len:]
    hit = next((l for l in new if any(s in l for s in STOP)), None)
    if hit:
        print('brawl stopped:', hit[14:80]); break
    seq = [random.choice(moves)]
    if passive:
        seq += ['space:800']
    else:
        seq += [random.choice(punches) for _ in range(random.randint(1, 3))]
        if random.random() < 0.3: seq.append('space:500')
    subprocess.run([sys.executable, os.path.join(HERE, 'keys.py')] + seq, capture_output=True)
print('brawl done')
