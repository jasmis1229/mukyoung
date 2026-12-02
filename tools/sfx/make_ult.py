# 묵영파 전용 효과음 3종을 코드로 합성 (모으기 riser / 발사 impact / 광선 유지 loop)
# 구성은 일반적인 레이어 방식: 음높이·필터가 올라가는 riser, 저역 붐+고역 크랙+하강 스윕이 같은 시점에 맞춘 impact, 맥동하는 지속음
import numpy as np, scipy.signal as ss, scipy.io.wavfile as wf, sys
SR = 44100; rng = np.random.default_rng(7)
def t_(d): return np.arange(int(d * SR)) / SR
def saw(ph): return 2 * (ph - np.floor(ph + 0.5))
def phase(f): return np.cumsum(f) / SR
def lp(x, fc, o=2): b, a = ss.butter(o, fc / (SR / 2)); return ss.lfilter(b, a, x)
def hp(x, fc, o=2): b, a = ss.butter(o, fc / (SR / 2), 'high'); return ss.lfilter(b, a, x)
def bp_sweep(x, f0, f1, q=4, blk=512):
    # 시간에 따라 중심 주파수가 움직이는 대역 필터(블록 단위)
    y = np.zeros_like(x); n = len(x); zi = None
    for s in range(0, n, blk):
        k = s / max(1, n - 1); fc = f0 * (f1 / f0) ** k
        b, a = ss.iirpeak(fc / (SR / 2), q)
        seg, zi = ss.lfilter(b, a, x[s:s + blk], zi=zi if zi is not None else ss.lfilter_zi(b, a) * 0)
        y[s:s + blk] = seg
    return y
def norm(x, peak=0.89): return x / (np.max(np.abs(x)) + 1e-9) * peak
def save(name, x): wf.write(name, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))

out = sys.argv[1]
# 1) 모으기 1.35초: 음높이가 오르는 저음+배음, 열리는 노이즈, 빨라지는 반짝임, 끝에 짧게 빨아들임
d = 1.35; t = t_(d); k = t / d
f = 70 * (4.2 ** (k ** 1.6))
body = saw(phase(f)) * 0.5 + np.sin(2 * np.pi * phase(f * 2.005)) * 0.35 + np.sin(2 * np.pi * phase(f * 0.5)) * 0.4
body = lp(body, 2500)
noise = bp_sweep(rng.standard_normal(len(t)), 300, 4200, q=3) * 0.9
trem = 0.6 + 0.4 * np.sin(2 * np.pi * phase(6 + 34 * k ** 2))
shimmer = np.sin(2 * np.pi * phase(1800 + 2600 * k)) * trem * 0.18 * k ** 2
env = (k ** 1.4) * np.where(k > 0.94, np.clip((1 - k) / 0.06, 0, 1) ** 0.5, 1)
charge = norm((body * 0.8 + noise * 0.7 + shimmer) * env, 0.8)
save(f"{out}/ult_charge.wav", charge)

# 2) 발사 1.1초: 같은 시점에 맞춘 세 층 — 저역 붐(60→32Hz), 고역 크랙(노이즈 20ms), 밝은 하강 스윕(2400→260Hz)
d = 1.1; t = t_(d)
fb = 32 + 28 * np.exp(-t * 9)
boom = np.sin(2 * np.pi * phase(fb)) * np.exp(-t * 3.2)
crack = hp(rng.standard_normal(len(t)), 2000) * np.exp(-t * 60)
fz = 260 + 2140 * np.exp(-t * 7)
zap = lp(saw(phase(fz)), 5000) * np.exp(-t * 4.5) * 0.6
air = lp(rng.standard_normal(len(t)), 1200) * np.exp(-t * 2.5) * 0.5
att = np.clip(t / 0.003, 0, 1)
fire = norm((boom * 1.0 + crack * 0.55 + zap + air) * att, 0.92)
fire = np.tanh(fire * 1.6) / np.tanh(1.6)   # 살짝 찌그러뜨려 단단하게
fire[-2200:] *= np.linspace(1, 0, 2200)
save(f"{out}/ult_fire.wav", fire * 0.92)

# 3) 광선 유지 루프 1.2초: 두 줄 엇갈린 저음 톱니 + 노이즈, 화면 광선 맥동(13Hz·38Hz)과 맞춘 흔들림
d = 1.2; t = t_(d)
# 루프 이음새가 맞도록 주파수를 1/d의 정수배로
def fq(x): return round(x * d) / d
hum = saw(t * fq(55)) * 0.5 + saw(t * fq(55.8)) * 0.5 + saw(t * fq(110.4)) * 0.3
hum = lp(np.tile(hum, 3), 900)[len(t):2 * len(t)]
nz = lp(rng.standard_normal(len(t) * 3), 3000)[len(t):2 * len(t)]
nz = nz * (0.6 + 0.4 * np.sin(2 * np.pi * fq(38) * t))
puls = 1 + 0.12 * np.sin(2 * np.pi * fq(13) * t)
beam = norm((hum + nz * 0.55) * puls, 0.7)
fade = int(0.03 * SR); beam[:fade] = beam[:fade] * np.linspace(0, 1, fade) + beam[-fade:] * np.linspace(1, 0, fade)
beam = beam[:-fade]
save(f"{out}/ult_beam.wav", beam)
print("ok", len(charge) / SR, len(fire) / SR, len(beam) / SR)
