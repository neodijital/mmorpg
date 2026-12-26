# Hava ve gösteri sesleri (yağmur, havai fişek), sıfırdan hesaplanır; hazır kayıt kullanılmaz (pip install numpy, ffmpeg).
#   python tools/ses/hava_sesleri.py  →  client-godot/Sesler/{ortam_yagmur.ogg, fisek_1..3.wav, fisek_cik.wav}
import os, subprocess, tempfile, wave
import numpy as np

HZ = 44100
KOK = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'client-godot', 'Sesler')
R = np.random.default_rng(7)


def suz(x, alt, ust):
    """Frekans aralığı (Hz); döngüde dikiş olmaz (dairesel)."""
    F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / HZ)
    F *= 1 / (1 + (alt / np.maximum(f, 1e-3)) ** 4) / (1 + (f / ust) ** 4)
    return np.fft.irfft(F, len(x))


def yaz(ad, x, tepe=.8):
    x = x / np.abs(x).max() * tepe
    with wave.open(ad, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(HZ); w.writeframes((x * 32767).astype('<i2').tobytes())


def yagmur(sn=14):
    n = sn * HZ; g = R.standard_normal(n)
    t = np.arange(n) / n * 2 * np.pi
    x = suz(g, 500, 7000) * .5 + suz(R.standard_normal(n), 90, 500) * .45
    x *= 1 + .12 * np.sin(2 * t) + .08 * np.sin(5 * t + 1)
    # Yapraklara düşen iri damlalar.
    for _ in range(sn * 26):
        i, L = R.integers(0, n), R.integers(200, 900); f = R.uniform(900, 3200)
        k = np.arange(L); d = np.sin(k * f / HZ * 2 * np.pi) * np.exp(-k / (L / 5)) * R.uniform(.02, .22)
        x[(i + k) % n] += d * np.abs(x).std() * 5
    return x


def fisek(no):
    n = int(2.4 * HZ); t = np.arange(n) / HZ
    x = suz(R.standard_normal(n), 25, 240 + 60 * no) * np.exp(-t / .28) * 9
    x += np.sin(2 * np.pi * (62 * t - 14 * t * t)) * np.exp(-t / .22) * 1.2
    x[:900] += R.standard_normal(900) * np.exp(-np.arange(900) / 160) * .7
    cat = suz(R.standard_normal(n), 2200, 9000)                       # çıtırtı
    kap = np.zeros(n)
    for _ in range(70 + 40 * no):
        i = int(R.uniform(.25, 1.7) * HZ); L = 500
        kap[i:i + L] += np.exp(-np.arange(L) / 90) * R.uniform(.2, 1) * np.exp(-(i / HZ - .25) / .7)
    x += cat * kap * 1.1
    return x * np.minimum(1, (t[-1] - t) / .2)


def cikis():
    n = int(.9 * HZ); t = np.arange(n) / HZ
    f = 700 + 1500 * t; x = np.sin(2 * np.pi * np.cumsum(f) / HZ + 2 * np.sin(t * 60)) * .25 + suz(R.standard_normal(n), 1500, 6000) * .5
    return x * np.sin(np.pi * np.clip(t / t[-1], 0, 1)) ** 1.5


for i in range(3): yaz(f'{KOK}/fisek_{i + 1}.wav', fisek(i))
yaz(f'{KOK}/fisek_cik.wav', cikis(), .5)
with tempfile.TemporaryDirectory() as d:
    yaz(f'{d}/y.wav', yagmur(), .6)
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', f'{d}/y.wav', '-c:a', 'libvorbis', '-q:a', '1', f'{KOK}/ortam_yagmur.ogg'], check=True)
