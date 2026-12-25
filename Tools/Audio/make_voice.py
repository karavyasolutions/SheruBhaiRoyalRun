"""Speaks Audio/Voice/lines.txt (Cue|caption|Hindi text) with the Kokoro Hindi voice (Apache 2.0).
The voice is made deep the way a tape is: he speaks faster and is played back slower. Pitch and throat drop together, without a
pitch shifter, so nothing buzzes. Only gentle tone shaping and levelling after that; never clip or stack effects here.
pip install kokoro-onnx;  python make_voice.py <folder with lines.txt> <folder with kokoro-v1.0.onnx and voices-v1.0.bin> [output folder] [voice]"""
import sys, subprocess, numpy as np, wave
from kokoro_onnx import Kokoro
src, model = sys.argv[1:3]; out = sys.argv[3] if len(sys.argv) > 3 else src; voice = sys.argv[4] if len(sys.argv) > 4 else 'hm_omega'
DEEP = 0.84    # playback speed: lower = deeper and bigger
PACE = 0.94    # how fast he talks in the end
RATE = 44100
k = Kokoro(f'{model}/kokoro-v1.0.onnx', f'{model}/voices-v1.0.bin')
fx = ('highpass=f=75:poles=2,equalizer=f=150:t=q:w=0.9:g=2,equalizer=f=420:t=q:w=1:g=-2,equalizer=f=3000:t=q:w=0.7:g=4,highshelf=f=7000:g=2,'
      'acompressor=threshold=-22dB:ratio=2.2:attack=12:release=160:knee=6:makeup=1.5')

def tidy(x, sr):
    """Cuts the silence around the line but keeps the breath before and the tail after it, faded."""
    n = sr // 100; r = np.sqrt((x[:len(x) // n * n].reshape(-1, n) ** 2).mean(1)); on = np.flatnonzero(r > r.max() * 0.012)
    a = max(0, on[0] * n - int(.03 * sr)); b = min(len(x), (on[-1] + 1) * n + int(.12 * sr)); x = x[a:b].copy()
    i, o = int(.015 * sr), int(.09 * sr); x[:i] *= np.sin(np.linspace(0, np.pi / 2, i)) ** 2; x[-o:] *= np.cos(np.linspace(0, np.pi / 2, o)) ** 2
    return np.concatenate([np.zeros(int(.01 * sr)), x, np.zeros(int(.08 * sr))])

def level(x, sr, target=0.17, peak=0.93):
    """Same loudness for every line; a look-ahead gain ride holds the peaks instead of flattening them."""
    n = sr // 50; r = np.sqrt((x[:len(x) // n * n].reshape(-1, n) ** 2).mean(1)); x = x * target / np.sqrt((r[r > r.max() * .1] ** 2).mean())
    need = np.minimum(1, peak / np.maximum(np.abs(x), 1e-9)); w = int(.006 * sr)
    from numpy.lib.stride_tricks import sliding_window_view as win
    low = win(np.pad(need, w, mode='edge'), 2 * w + 1).min(1); h = np.hanning(2 * w + 1); g = np.convolve(np.pad(low, w, mode='edge'), h / h.sum(), 'valid')
    return x * g

for i, line in enumerate([l for l in open(src + '/lines.txt', encoding='utf-8').read().splitlines() if l.strip()], 1):
    x, sr = k.create(line.split('|')[2], voice=voice, speed=PACE / DEEP, lang='hi')
    p = subprocess.run(['ffmpeg', '-v', 'error', '-f', 'f32le', '-ar', str(int(sr * DEEP)), '-ac', '1', '-i', '-', '-af', f'aresample={RATE}:filter_size=64,{fx}', '-f', 'f32le', '-'],
                       input=np.asarray(x).astype('<f4').tobytes(), stdout=subprocess.PIPE, check=True)
    z = level(tidy(np.frombuffer(p.stdout, '<f4').astype(float), RATE), RATE)
    with wave.open(f'{out}/Voice_{i:02}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes((np.clip(z, -.97, .97) * 32767).astype('<i2').tobytes())
    print(f'{i:02} raw {len(x) / sr:.2f}s -> {len(z) / RATE:.2f}s')
