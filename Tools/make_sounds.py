"""Makes the game's sounds. Needs numpy, scipy and ffmpeg: python make_sounds.py
Engine: loops cut from a CC BY 3.0 recording (credit in Assets/Game/CREDITS.txt). The rest is filtered noise."""
import os, subprocess
import numpy as np
from scipy import signal
from scipy.io import wavfile
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, '..', 'Assets', 'Game', 'Art', 'Audio'); SR = 44100
raw = subprocess.run(['ffmpeg', '-loglevel', 'error', '-i', os.path.join(HERE, 'source', 'v10.opus'), '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
x = signal.sosfiltfilt(signal.butter(3, 35, 'hp', fs=SR, output='sos'), np.frombuffer(raw, np.float32).astype(float))
rng = np.random.default_rng(3)

def save(name, d, rms=None, peak=.89):
    d = d - d.mean()
    if rms: d = d * rms / np.sqrt(np.mean(d ** 2)); d = np.tanh(d * 1.0)
    if not rms or np.abs(d).max() > peak: d = d * peak / np.abs(d).max()
    wavfile.write(os.path.join(OUT, name + '.wav'), SR, (d * 32767).astype(np.int16))

# ---- pitch track: a V10 fires 5 times per crank turn and is strong at half that (2.5 per turn) too
def track(t0, t1, lo, hi, hop=.02, win=.12):
    ts = np.arange(t0, t1, hop); f = np.geomspace(lo, hi, 260); n = 32768; S = []
    for t in ts:
        a = int((t - win / 2) * SR); s = np.abs(np.fft.rfft(x[a:a + int(win * SR)] * np.hanning(int(win * SR)), n)); s = np.log(s + 1e-6); s -= signal.medfilt(s[:6000], 301).tolist() + [0] * (len(s) - 6000)
        S.append(sum(np.interp(f * k, np.arange(len(s)) * SR / n, s) * w for k, w in ((1, 1), (2, 1.3), (3, 1), (4, .6))))
    S = np.array(S); cost = np.zeros_like(S); back = np.zeros(S.shape, int); cost[0] = S[0]; idx = np.arange(len(f)); W = 7
    for i in range(1, len(S)):
        best = np.full(len(f), -1e9)
        for d in range(-W, W + 1):
            c = np.full(len(f), -1e9); j = idx + d; ok = (j >= 0) & (j < len(f)); c[ok] = cost[i - 1][j[ok]] - .06 * abs(d)
            m = c > best; best[m] = c[m]; back[i][m] = j[m]
        cost[i] = best + S[i]
    p = [int(cost[-1].argmax())]
    for i in range(len(S) - 1, 0, -1): p.append(back[i][p[-1]])
    p = np.array(p[::-1]); return ts, f[p], S[np.arange(len(p)), p]

def even(d, ms=70):
    """Levels out slow volume changes, which would be heard as a pulse once looped."""
    n = int(ms / 1000 * SR); e = np.sqrt(np.convolve(np.pad(d ** 2, n, 'reflect'), np.hanning(2 * n + 1) / n, 'valid')); return d / (e + .15 * e.max())

def loop(d, period, seconds):
    """Seamless loop: whole engine cycles, best-matching join, crossfaded."""
    fade = int(.09 * SR); base = int(round(seconds * SR / period) * period); best = (-2, base)
    for n in range(base - int(period), base + int(period)):
        if n + fade > len(d): break
        a, b = d[:fade], d[n:n + fade]; c = np.dot(a, b) / np.sqrt(np.dot(a, a) * np.dot(b, b) + 1e-12)
        if c > best[0]: best = (c, n)
    c, n = best; w = np.linspace(0, 1, fade); out = d[:n].copy()
    k = 1 / np.sqrt(w ** 2 + (1 - w) ** 2 + 2 * max(c, 0) * w * (1 - w))
    out[:fade] = (d[:fade] * w + d[n:n + fade] * (1 - w)) * k
    return out, c

ts, f0, sc = track(27.6, 45.8, 120, 370)
rpm = f0 / 2.5 * 60; rows = []
for name, want in (('low', 4300), ('mid', 6400), ('high', 7600)):
    best = None
    for i in range(len(ts) - 45):  # 0.9 s windows
        r = rpm[i:i + 45]; q = sc[i:i + 45].mean() - 60 * abs(np.log(r.mean() / want)) - 5 * np.log(r.max() / r.min())
        if r.max() / r.min() < 1.35 and (best is None or q > best[0]): best = (q, i)
    i = best[1]; seg = slice(i, i + 45); mean = f0[seg].mean()
    # read the recording at a varying speed so that the pitch comes out constant
    t = np.arange(int(ts[i] * SR), int(ts[i + 44] * SR)) / SR; phase = np.cumsum(np.interp(t, ts, np.convolve(np.pad(f0, 4, 'edge'), np.ones(9) / 9, 'valid')) / mean) / SR
    u = np.interp(np.arange(0, phase[-1], 1 / SR), phase, t); d = np.interp(u * SR, np.arange(len(x)), x)
    d, c = loop(even(d), SR / (mean / 5), .62)
    r = mean / 2.5 * 60; rows.append((name, round(r), round(ts[i], 2), round(float(c), 2), round(len(d) / SR, 2))); save(f'engine_{name}', d, rms=.2)  # the rpm printed below goes into CarAudio.LayerRpm
# idle: autocorrelation gives the engine cycle
s = x[int(22.6 * SR):int(26.4 * SR)]; ac = signal.correlate(s, s, 'full', 'fft')[len(s):]; lo, hi = int(SR * .1), int(SR * .22); cyc = lo + int(ac[lo:hi].argmax())
d, c = loop(s, cyc, 2.6); save('engine_idle', d, rms=.2); rows.append(('idle', round(120 * SR / cyc), 22.6, round(float(c), 2), round(len(d) / SR, 2)))
print('track', *[f'{t:.1f}s:{r:.0f}' for t, r in zip(ts[::25], rpm[::25])])
print('loop, rpm, at second, join match, length'); [print(*r) for r in rows]

# ---- noise loops, made in the frequency domain so they repeat without a seam
def noise(seconds, shape):
    n = int(seconds * SR); f = np.fft.rfftfreq(n, 1 / SR); return np.fft.irfft(shape(np.maximum(f, 1)) * np.exp(2j * np.pi * rng.random(len(f))), n)
band = lambda f, c, w: np.exp(-.5 * (np.log2(f / c) / w) ** 2)
def flutter(d, cycles, depth): return d * (1 + depth * np.sin(2 * np.pi * cycles * np.arange(len(d)) / len(d) + 1))
save('wind', flutter(noise(4, lambda f: band(f, 260, 1.3) / np.sqrt(f)), 3, .15), rms=.18)
save('gravel', flutter(noise(3, lambda f: band(f, 170, .9) + .12 * band(f, 1400, 1.2)), 37, .25), rms=.2)
save('scrape', flutter(noise(2, lambda f: band(f, 2300, .5) * .7 + band(f, 700, .7)), 41, .35), rms=.16)
save('squeal', flutter(noise(2.5, lambda f: band(f, 940, .035) + .8 * band(f, 1130, .03) + .35 * band(f, 1990, .05) + .1 * band(f, 1200, .8)), 29, .2), rms=.16)

def hit(length, low, clank, crunch):
    t = np.arange(int(length * SR)) / SR; d = np.sin(2 * np.pi * (45 * t + 6 * (1 - np.exp(-t * 14)))) * np.exp(-t * 13) * low
    for c, w, dec, g in ((240, .9, 16, .9), (1300, .9, 20 - 9 * crunch, .6 * crunch), (3800, .7, 14, .22 * crunch)):
        k = noise(length, lambda f: band(f, c, w)); d += k / k.std() * np.exp(-t * dec) * g * .35
    for f in (412, 683, 1130, 1790): d += clank * .09 * np.sin(2 * np.pi * f * rng.uniform(.95, 1.05) * t + rng.random() * 6) * np.exp(-t * rng.uniform(7, 12))
    d *= np.minimum(1, t / .002) * np.minimum(1, (length - t) / .05); return d
save('crash_big', hit(1.3, 1, 1, 1)); save('crash_small', hit(.7, .8, .5, .45)); save('thud', hit(.5, 1, 0, .1))
def beep(f, length):
    t = np.arange(int(length * SR)) / SR; return (np.sin(2 * np.pi * f * t) + .25 * np.sin(4 * np.pi * f * t)) * np.minimum(1, t / .005) * np.clip((length - t) / (length * .35), 0, 1)
save('beep', beep(440, .22), peak=.6); save('go', beep(880, .6), peak=.6)
