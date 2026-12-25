"""Composes the game's four music loops (original tunes, everything synthesised here, no samples).
Run:  python make_music.py <Assets/_CanyonRexDash/Audio> [track]      needs numpy + scipy
Each loop is written on a ring buffer, so tails wrap round and the loop point is seamless.
Every tune is saved as three layers of equal length that the game mixes live: X.wav (calm groove),
X_Beat.wav (dhol, claps, hats) and X_Full.wav (brass, melody, crowd)."""
import sys, wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
SR = 44100
rng = np.random.default_rng(7)
hz = lambda m: 440 * 2 ** ((m - 69) / 12)
def filt(x, f, kind='low', order=2): return sosfilt(butter(order, np.clip(np.array(f) / (SR / 2), 1e-4, .98), kind, output='sos'), x)
T = lambda d: np.arange(int(d * SR)) / SR
def adsr(n, a, r, s=1.):
    e = np.full(n, s); a = max(1, int(a * SR)); r = max(1, int(r * SR)); a = min(a, n); r = min(r, n)
    e[:a] *= np.linspace(0, 1, a); e[-r:] *= np.linspace(1, 0, r) ** 1.5; return e
def saw(f, t, ph=0.):  # band-limited
    y = np.zeros_like(t); k = 1
    while k * f < 9000 and k < 40: y += np.sin(2 * np.pi * k * f * t + ph * k) / k; k += 1
    return y * .6

# ---------------------------------------------------------------- instruments
def kick(d=.32): t = T(d); return np.tanh(2.2 * np.sin(2 * np.pi * (48 * t + 9 * (1 - np.exp(-t * 34)) * .32)) * np.exp(-t * 11)) * .9
def sub(m, d):
    t = T(d); f = hz(m); return np.tanh(1.7 * np.sin(2 * np.pi * (f * t + .5 * (1 - np.exp(-t * 40))))) * adsr(len(t), .004, min(.12, d * .5)) * np.exp(-t * 1.6)
def clap(d=.28):
    t = T(d); n = filt(rng.standard_normal(len(t)), [900, 5200], 'band'); e = np.exp(-t * 22)
    for o in (0, .011, .023): e += (t >= o) * np.exp(-(t - o).clip(0) * 190) * 1.3
    return n * e * .5
def hat(d=.05): t = T(d); return filt(rng.standard_normal(len(t)), 7500, 'high') * np.exp(-t * 85) * .5
def openhat(d=.24): t = T(d); return filt(rng.standard_normal(len(t)), 6500, 'high') * np.exp(-t * 15) * .4
def dhol_bass(d=.34):   # dagga: gliding skin
    t = T(d); ph = 2 * np.pi * np.cumsum(74 + 60 * np.exp(-t * 26) + 10 * np.sin(np.pi * np.minimum(t / .22, 1))) / SR
    return (np.sin(ph) + .35 * np.sin(1.59 * ph) * np.exp(-t * 18)) * np.exp(-t * 9) + filt(rng.standard_normal(len(t)), 900) * np.exp(-t * 90) * .7
def dhol_tilli(d=.16, f=430):   # thin stick on the treble skin
    t = T(d); return (np.sin(2 * np.pi * f * t) + .6 * np.sin(2 * np.pi * f * 1.62 * t) + .4 * np.sin(2 * np.pi * f * 2.4 * t)) * np.exp(-t * 42) * .5 + filt(rng.standard_normal(len(t)), [1800, 7000], 'band') * np.exp(-t * 75) * .7
def pluck(m, d, buzz=.5, damp=.996):   # tumbi / sitar: plucked string with a buzzing bridge
    f = hz(m); N = max(2, int(SR / f - .5)); n = int(max(d, .5) * SR); q = f * (N + .5) / SR; m2 = int(n * q) + 2; x = filt(rng.uniform(-1, 1, N), 6500); x = x - x.mean()
    out = np.empty(m2); prev = x
    for i in range(0, m2, N):
        out[i:i + N] = prev[:min(N, m2 - i)]; prev = damp * (.5 * prev + .5 * np.roll(prev, 1))
    out = np.interp(np.arange(n) * q, np.arange(m2), out)   # exact pitch
    y = out + buzz * filt(np.tanh(out * 5), 1500, 'high') * .5
    return y * adsr(n, .001, .12)
def brass(m, d, bright=1.):
    t = T(d); f = hz(m); y = sum(saw(f * 2 ** (c / 1200), t, i) for i, c in enumerate((-7, 0, 6))) / 3
    a = filt(y, 900); b = filt(y, 3600); k = np.minimum(t / .06, 1) * np.exp(-t * 1.4) * bright; return (a * (1 - .8 * k) + b * k) * adsr(len(t), .018, .07)
def lead(m, d, slide=None):   # reed (shehnai-like) with vibrato and a scoop into the note
    t = T(d); f0 = hz(m); s = hz(slide if slide is not None else m - .8); f = f0 + (s - f0) * np.exp(-t * 32); f = f * (1 + .008 * np.sin(2 * np.pi * 5.6 * t) * np.minimum(t / .25, 1))
    ph = 2 * np.pi * np.cumsum(f) / SR; y = sum(np.sin(k * ph) * w for k, w in zip(range(1, 9), (.6, .75, .9, .5, .45, .25, .18, .1))); return filt(y, 4200) * .33 * adsr(len(t), .025, .06)
def flute(m, d):
    t = T(d); f = hz(m) * (1 + .006 * np.sin(2 * np.pi * 5 * t) * np.minimum(t / .3, 1)) * (1 - .03 * np.exp(-t * 30)); ph = 2 * np.pi * np.cumsum(f) / SR
    return (np.sin(ph) + .28 * np.sin(2 * ph) + .1 * np.sin(3 * ph) + .05 * filt(rng.standard_normal(len(t)), [1500, 5000], 'band')) * adsr(len(t), .05, .08) * .8
def strings(m, d):
    t = T(d); return filt(sum(saw(hz(m) * 2 ** (c / 1200), t, i * 1.7) for i, c in enumerate((-9, -3, 4, 10))) / 4, 2100) * adsr(len(t), .12, .25)
def bell(m, d=1.2): t = T(d); f = hz(m); return (np.sin(2 * np.pi * f * t + 1.6 * np.exp(-t * 6) * np.sin(2 * np.pi * f * 3.5 * t))) * np.exp(-t * 4) * .6
def hey(d=.3):   # crowd shout: noise + voices through vowel bands
    t = T(d); y = sum(saw(f, t, i) for i, f in enumerate((148, 163, 187, 220, 247))) / 5
    y = y + .15 * rng.standard_normal(len(t)); return (filt(y, [430, 720], 'band') + .8 * filt(y, [1700, 2500], 'band')) * adsr(len(t), .02, .16) * .9

# ---------------------------------------------------------------- layers
class Snd(np.ndarray): layer = 0
def _tag(f, k):
    def g(*a, **kw): y = np.asarray(f(*a, **kw)).view(Snd); y.layer = k; return y
    return g
for _k, _names in ((0, 'kick sub strings pluck bell'), (1, 'clap hat openhat dhol_bass dhol_tilli'), (2, 'brass lead flute hey')):
    for _n in _names.split(): globals()[_n] = _tag(globals()[_n], _k)

# ---------------------------------------------------------------- mixer
class Song:
    def __init__(s, bpm, bars, swing=0.):
        s.step = 60 / bpm / 4; s.bars = bars; s.n = int(round(bars * 16 * s.step * SR)); s.sw = swing
        s.dry = np.zeros((3, 2, s.n)); s.wet = np.zeros((3, 2, s.n)); s.duck = np.ones(s.n)
    def at(s, st): i = int(st); return int(((st + (s.sw if i % 2 == 1 else 0)) * s.step) * SR)
    def add(s, x, st, vol=1., pan=0., rev=0.):
        k = x.layer; x = np.asarray(x); idx = (s.at(st) + np.arange(len(x))) % s.n
        for c, g in enumerate((np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4))):
            np.add.at(s.dry[k, c], idx, x * vol * g * 1.2); np.add.at(s.wet[k, c], idx, x * vol * g * rev) if rev else None
    def dur(s, steps): return steps * s.step
    def master(s):
        """Three layers that add up to the full mix: same filters, same gain."""
        t = T(1.5); out = np.zeros_like(s.dry)
        for c in range(2):
            ir = filt(np.random.default_rng(40 + c).standard_normal(len(t)), [250, 5200], 'band') * np.exp(-t * 4.6); ir /= np.sqrt((ir ** 2).sum())
            for k in range(3):
                w = fftconvolve(s.wet[k, c], ir); r = w[:s.n].copy(); r[:len(w) - s.n] += w[s.n:]; out[k, c] = s.dry[k, c] + r * .9
        spec = np.fft.rfft(out, axis=2); fr = np.fft.rfftfreq(s.n, 1 / SR)   # circular high-pass: no seam
        lift = np.sqrt((.42 ** 2 + (fr / 170) ** 4) / (1 + (fr / 170) ** 4))   # phone speakers: less bass, tune in front
        out = np.fft.irfft(spec * lift * (fr / np.sqrt(fr ** 2 + 38 ** 2)) ** 2, s.n, axis=2)
        out /= np.percentile(np.abs(out.sum(0)), 99.5); return np.tanh(out * .95) / np.tanh(1.6) * .8

def chaal(s, bar, v=1., fill=False):
    """The bhangra dhol groove."""
    for st, w in ((0, 1.), (6, .75), (8, .9), (11, .45), (14, .7)): s.add(dhol_bass(), bar * 16 + st, .8 * v * w, -.1, .06)
    for st, w in ((2, .6), (3, .85), (5, .7), (7, .45), (10, .6), (12, 1.), (13, .4), (15, .75)): s.add(dhol_tilli(), bar * 16 + st, .5 * v * w, .25, .1)
    if fill:
        for i in range(8): s.add(dhol_tilli(f=400 + i * 22), bar * 16 + 12 + i * .5, (.3 + .05 * i) * v, .25, .15)
def line(s, inst, notes, bar, root, vol, pan=0., rev=.2, **k):
    """notes: 'step:semitone:length' separated by blanks."""
    for w in notes.split(): st, n, l = map(float, w.split(':')); s.add(inst(root + n, s.dur(l) * .96, **k), bar * 16 + st, vol, pan, rev)
def pad(s, chord, bar, root, vol, bars=1):
    for i, n in enumerate(chord): s.add(strings(root + n, s.dur(16 * bars)), bar * 16, vol, (-.5, 0, .5, .2)[i % 4], .35)
def stab(s, chord, steps, bar, root, vol, l=1.6):
    for st in steps:
        for i, n in enumerate(chord): s.add(brass(root + n, s.dur(l)), bar * 16 + st, vol, (-.35, .1, .4)[i % 3], .22)

# ---------------------------------------------------------------- tunes
def boss_theme():   # home: slow swagger, D minor with the raised seventh
    s = Song(92, 16, .14); r = 62; ch = [(0, 3, 7), (-4, 0, 3), (-7, -4, 0), (-5, -1, 2)]
    for b in range(16):
        c = ch[b % 4]; full = b >= 4
        for st in (0, 7, 10): s.add(kick(), b * 16 + st, .85)
        for st in (4, 12): s.add(clap(), b * 16 + st, .7, 0, .15)
        for st in range(0, 16, 2): s.add(hat(), b * 16 + st, .3 if st % 4 else .42, .3)
        if b % 2: [s.add(hat(), b * 16 + 14 + i / 3, .3, .3) for i in range(6)]
        for st, l in ((0, 6), (7, 2.5), (10, 5)): s.add(sub(r - 24 + c[0] - (0 if c[0] > -7 else -12), s.dur(l)), b * 16 + st, .62)
        pad(s, c, b, r, .13)
        if full: stab(s, c, (0, 3, 6), b, r, .3); [s.add(brass(r - 12 + c[0], s.dur(3)), b * 16 + st, .3, 0, .2) for st in (0, 6)]
        if b >= 8:
            for st, w in ((0, 1), (6, .7), (8, .8), (14, .6)): s.add(dhol_bass(), b * 16 + st, .5 * w, -.2, .1)
            for st in (3, 5, 11, 13): s.add(dhol_tilli(), b * 16 + st, .3, .3, .15)
    A = ['0:7:3 3:8:1 4:7:2 6:5:2 8:3:4 12:2:2 14:3:2', '0:0:6 8:3:2 10:5:2 12:7:4', '0:8:3 3:7:1 4:5:2 6:3:2 8:5:4 12:3:2 14:5:2', '0:7:4 4:5:2 6:2:2 8:-1:6']
    B = ['0:12:4 4:10:2 6:12:2 8:14:2 10:12:2 12:10:2 14:7:2', '0:8:5 6:7:2 8:8:2 10:10:2 12:12:4', '0:12:3 3:10:1 4:8:2 6:7:2 8:5:3 11:7:1 12:8:4', '0:7:4 4:11:4 8:14:3 11:12:1 12:11:4']
    for b in range(4): line(s, pluck, A[b], b, r + 12, .5, -.15, .25, buzz=.7); line(s, pluck, A[b], b + 4, r + 12, .5, -.15, .25, buzz=.7)
    for b in range(4): line(s, lead, B[b], b + 8, r, .36, .1, .3); line(s, lead, A[b], b + 12, r + 12, .32, .1, .3); line(s, pluck, A[b], b + 12, r, .4, -.3, .2, buzz=.7)
    for b in (7, 11, 15): s.add(hey(), b * 16 + 12, .5, 0, .3); s.add(hey(), b * 16 + 14, .4, 0, .3)
    return s
def golden_airport():   # stage 1: bright royal bhangra, D mixolydian
    s = Song(122, 24, .18); r = 62; ch = [(0, 4, 7), (0, 4, 7), (-2, 2, 5), (-5, 0, 4)]; ch2 = [(5, 9, 12), (0, 4, 7), (-2, 2, 5), (0, 4, 7)]
    tumbi = '0:12:1 1:12:1 2:16:1 3:12:1 5:12:1 6:19:1 7:16:1 8:12:1 9:12:1 10:14:1 11:12:1 13:12:1 14:10:1 15:12:1'
    for b in range(24):
        sec = b // 8; c = (ch2 if sec == 1 else ch)[b % 4]
        chaal(s, b, 1., b % 8 == 7)
        for st in (0, 4, 8, 12): s.add(kick(), b * 16 + st, .6)
        for st in (4, 12): s.add(clap(), b * 16 + st, .5, 0, .12)
        for st in (2, 6, 10, 14): s.add(openhat(.14), b * 16 + st, .28, -.3)
        for st, n in ((0, 0), (3, 0), (6, 7), (8, 0), (11, 0), (14, -2)): s.add(sub(r - 24 + c[0] + n, s.dur(2)), b * 16 + st, .5)
        pad(s, c, b, r, .1); line(s, pluck, tumbi, b, r + (c[0] if sec == 1 else 0), .3 if sec else .45, .35, .12, buzz=.9, damp=.99)
        if sec: stab(s, c, (0, 6), b, r, .2)
    A = ['0:7:2 2:9:2 4:10:3 7:9:1 8:7:4 12:4:2 14:5:2', '0:7:6 8:4:2 10:5:2 12:7:2 14:9:2', '0:10:3 3:9:1 4:7:2 6:5:2 8:4:2 10:5:2 12:2:4', '0:0:2 2:4:2 4:7:4 8:12:6']
    B = ['0:12:3 3:14:1 4:16:4 8:14:2 10:12:2 12:9:4', '0:7:2 2:9:2 4:12:4 8:16:4 12:14:2 14:12:2', '0:10:3 3:12:1 4:14:4 8:12:2 10:10:2 12:9:2 14:7:2', '0:12:8 10:7:2 12:9:2 14:10:2']
    for b in range(4):
        line(s, flute, A[b], b + 4, r + 12, .3, 0, .3)
        for o in (8, 12): line(s, lead, B[b], b + o, r, .33, 0, .28)
        for o in (16, 20): line(s, lead, A[b], b + o, r + 12, .28, .1, .28); line(s, flute, A[b], b + o, r + 12, .16, -.3, .3)
    for b in range(8, 24, 2): s.add(hey(.22), b * 16 + 4, .35, 0, .25); s.add(hey(.22), b * 16 + 12, .35, 0, .25)
    return s
def boss_boulevard():   # stage 2: gangster brass and 808s, D phrygian dominant
    s = Song(104, 16, .1); r = 62; ch = [(0, 4, 7), (1, 5, 8), (0, 4, 7), (-2, 1, 5)]
    riff = '0:0:2 3:1:1 4:4:2 6:5:1 7:4:1 8:1:2 10:0:3 14:-2:2'
    for b in range(16):
        c = ch[b % 4]
        for st in (0, 3, 8, 11): s.add(kick(), b * 16 + st, .85 if st in (0, 8) else .6)
        for st in (4, 12): s.add(clap(), b * 16 + st, .75, 0, .16)
        for st in range(16): s.add(hat(), b * 16 + st, .38 if st % 4 == 2 else .24, .3 if st % 2 else -.2)
        if b % 2: [s.add(hat(), b * 16 + 12 + i * .5, .2 + .02 * i, .3) for i in range(8)]
        for st, n, l in ((0, 0, 3), (3, 0, 4), (8, 0, 2.5), (11, 0, 3), (14, 1, 2)): s.add(sub(r - 24 + c[0] + n, s.dur(l)), b * 16 + st, .62)
        pad(s, c, b, r, .1)
        if b >= 4: stab(s, c, (0, 3, 11), b, r, .32); [s.add(brass(r - 12 + c[0], s.dur(2.4)), b * 16 + st, .32, 0, .2) for st in (0, 3, 11)]
        line(s, pluck, riff, b, r + (0 if b % 4 != 3 else -2), .5 if b < 8 else .34, -.3, .16, buzz=.6)
        if b >= 8: chaal(s, b, .6, b == 15)
    M = ['0:12:4 4:13:2 6:12:2 8:10:2 10:8:2 12:7:4', '0:8:3 3:7:1 4:5:2 6:4:2 8:5:4 12:1:4', '0:7:2 2:8:2 4:10:2 6:12:2 8:13:3 11:12:1 12:16:4', '0:13:4 4:12:2 6:10:2 8:8:2 10:7:2 12:5:2 14:1:2']
    for b in range(4): line(s, lead, M[b], b + 8, r, .36, .1, .28); line(s, lead, M[b], b + 12, r, .32, .1, .28)
    for b in (3, 7, 11, 15): s.add(hey(), b * 16 + 8, .45, 0, .3); s.add(hey(), b * 16 + 12, .5, 0, .3)
    for b in range(0, 16, 4): s.add(bell(r + 24), b * 16, .3, .4, .5); s.add(bell(r + 25), b * 16 + 6, .2, -.4, .5)
    return s
def neon_night():   # stage 3: fast bhangra club, E minor
    s = Song(132, 24, .1); r = 64; ch = [(0, 3, 7), (-4, 0, 3), (-9, -5, -2), (-2, 2, 5)]
    arp = (0, 1, 2, 1, 0, 2, 1, 2, 0, 1, 2, 1, 2, 1, 0, 1)
    for b in range(24):
        sec = b // 8; c = ch[b % 4]; rootn = c[0] if c[0] > -6 else c[0] + 12
        for st in (0, 4, 8, 12): s.add(kick(), b * 16 + st, .95)
        for st in (4, 12): s.add(clap(), b * 16 + st, .65, 0, .14)
        for st in (2, 6, 10, 14): s.add(openhat(), b * 16 + st, .42, .2)
        for st in range(16): s.add(hat(), b * 16 + st, .2, -.3)
        for st in (2, 3, 6, 7, 10, 11, 14, 15): s.add(sub(r - 24 + (rootn if rootn < 3 else rootn - 12), s.dur(.95)), b * 16 + st, .58)
        pad(s, c, b, r, .12)
        for st in range(16): s.add(pluck(r + 12 + c[arp[st]] + (12 if c[0] < -6 else 0), s.dur(1.3), .35, .985), b * 16 + st, .26, (-.5, .5)[st % 2], .2)
        if sec != 1 or b % 8 >= 4: chaal(s, b, .75, b % 8 == 7)
        if sec == 2: stab(s, c, (0, 3, 6, 10), b, r, .22, 1.3)
    A = ['0:7:2 2:10:2 4:12:3 7:10:1 8:7:2 10:5:2 12:3:2 14:5:2', '0:3:4 4:0:2 6:3:2 8:5:2 10:7:4', '0:10:2 2:7:2 4:10:3 7:12:1 8:14:4 12:12:2 14:10:2', '0:5:3 3:7:1 4:9:2 6:10:2 8:7:6']
    B = ['0:12:2 2:12:1 3:14:1 4:15:4 8:14:2 10:12:2 12:10:4', '0:12:3 3:10:1 4:8:2 6:7:2 8:8:2 10:10:2 12:12:4', '0:14:2 2:14:1 3:15:1 4:17:4 8:15:2 10:14:2 12:10:4', '0:14:3 3:12:1 4:10:2 6:9:2 8:10:3 11:12:1 12:14:4']
    for b in range(4):
        line(s, lead, A[b], b + 4, r, .34, .1, .28)
        line(s, flute, A[b], b + 8, r + 12, .3, 0, .4); line(s, flute, A[b], b + 12, r + 12, .3, 0, .4)
        for o in (16, 20): line(s, lead, B[b], b + o, r, .34, .1, .28)
    for b in (7, 15, 19, 23): s.add(hey(.22), b * 16 + 12, .5, 0, .3); s.add(hey(.22), b * 16 + 14, .5, 0, .3)
    return s

TRACKS = {'Music_Home': boss_theme, 'Music_FernValley': golden_airport, 'Music_RedCanyon': boss_boulevard, 'Music_EmberPeaks': neon_night}
if __name__ == '__main__':
    for name, f in TRACKS.items():
        if len(sys.argv) > 2 and sys.argv[2] != name: continue
        for x, layer in zip(f().master(), ('', '_Beat', '_Full')):
            pcm = (np.clip(x, -1, 1).T * 32767).astype('<i2')
            with wave.open(f'{sys.argv[1]}/{name}{layer}.wav', 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
            print(f'{name}{layer}: {x.shape[1]} samples {x.shape[1] / SR:.1f}s rms {np.sqrt((x ** 2).mean()):.3f} peak {np.abs(x).max():.2f} seam {np.abs(x[:, 0] - x[:, -1]).max():.3f} (largest normal step {np.abs(np.diff(x, axis=1)).max():.3f})')
