"""Record what the default output device plays (WASAPI loopback) and report when a tone of a given frequency
was present, per channel. Proves that mod cues really reach the speakers, with their pan.
Usage: python loopback.py <seconds> <freq_hz> [<freq_hz> ...]"""
import sys, warnings
import numpy as np
import soundcard as sc
warnings.filterwarnings('ignore')
secs = float(sys.argv[1])
freqs = [float(f) for f in sys.argv[2:]] or [1500.0]
rate = 48000
spk = sc.default_speaker()
mic = sc.get_microphone(id=str(spk.name), include_loopback=True)
with mic.recorder(samplerate=rate, channels=2) as rec:
    data = rec.record(numframes=int(rate * secs))
win = 1024
hop = 512
t = np.arange(win) / rate
hann = np.hanning(win)
print(f'recorded {len(data)/rate:.1f}s from "{spk.name}", peak {np.abs(data).max():.3f}')
for f in freqs:
    probe = np.exp(-2j * np.pi * f * t) * hann
    hits = []
    for start in range(0, len(data) - win, hop):
        seg = data[start:start + win]
        l = abs(np.dot(seg[:, 0], probe)) / win
        r = abs(np.dot(seg[:, 1], probe)) / win
        total = np.sqrt(np.mean(seg ** 2)) + 1e-9
        if max(l, r) > 0.01 and max(l, r) / total > 0.25:
            hits.append((start / rate, l, r))
    # Merge consecutive windows into events.
    events = []
    for h in hits:
        if events and h[0] - events[-1][1] < 0.05:
            events[-1][1] = h[0]; events[-1][2] += h[1]; events[-1][3] += h[2]
        else:
            events.append([h[0], h[0], h[1], h[2]])
    print(f'{f:.0f} Hz: {len(events)} events')
    for e in events[:20]:
        pan = (e[3] - e[2]) / (e[3] + e[2] + 1e-9)
        print(f'   at {e[0]:.2f}s, pan {pan:+.2f} ({"right" if pan > 0.2 else "left" if pan < -0.2 else "centre"})')
