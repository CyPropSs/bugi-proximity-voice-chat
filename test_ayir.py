"""Ayni anda konusanlari ayirma, uctan uca: python -X utf8 test_ayir.py <1. kisi.wav> <2. kisi.wav> [klasor]     (Windows 11, ses aygiti; 9'ar saniyeden uzun tek kisi kayitlari)
Sahte Discord iki sesi duyulmaz seviyede calar, program ayirir, cikan ses kaydedilip olculur. Gercek Discord'a dokunmaz."""
import os, shutil, subprocess, sys, time, numpy as np, soundfile as sf
from scipy.signal import resample_poly, stft, fftconvolve
FS, K = 48000, os.path.dirname(os.path.abspath(__file__)); D = os.path.abspath(sys.argv[3]) if len(sys.argv) > 3 else os.path.join(K, "bin", "ayir"); os.makedirs(D, exist_ok=True); os.chdir(D)
GIZLI = dict(creationflags=subprocess.CREATE_NO_WINDOW); AD = f"ta{os.getpid()}"; os.environ["PYTHONUTF8"] = "1"; CSC = os.path.join(os.environ["WINDIR"], "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe")
kaldi = 0
def bak(ad, ok, ek=""): global kaldi; kaldi += not ok; print("gecti" if ok else "KALDI", ad, ek, flush=True)
def derle(ad, *ek): subprocess.run([CSC, "/nologo", "/platform:x64", "/optimize+", "/out:" + ad, *ek, *[os.path.join(K, x) for x in ("test_ayir.cs", "Ayir.cs", "Model.cs", "Yon.cs")]], check=True, **GIZLI)
derle(f"{AD}_ses.exe"); shutil.copy(f"{AD}_ses.exe", f"{AD}_kayit.exe"); derle(f"{AD}_program.exe", *[f"/resource:{K}\\model\\{m},{m}" for m in ("enroll.onnx", "chunk_int8.onnx")])

def ac(f): x, r = sf.read(f, always_2d=True); x = resample_poly(x[:, 0], FS, r); return x / np.sqrt(np.mean(x[np.abs(x) > .02 * np.abs(x).max()] ** 2)) * .12
a, b = ac(sys.argv[1]), ac(sys.argv[2]); n = FS * 40; A, B = np.zeros(n), np.zeros(n)
# 1. kisi 1-9 tek (solda), 2. kisi 9,5-15,5 tek (sagda), 26'dan sonra ikisi birden (arada model isinir), 35-38 1. kisi tek
def koy(X, x, t, s0, s1): p = x[int(s0 * FS):int(s1 * FS)]; X[int(t * FS):int(t * FS) + len(p)] += p
ust = min(8, len(a) / FS - 8, len(b) / FS - 5); koy(A, a, 1, 0, 8); koy(B, b, 9.5, 0, 6); koy(A, a, 26, 8, 8 + ust); koy(B, b, 26, 5, 5 + ust); koy(A, a, 35, 0, 3)
M = A + B; T = max(1, np.abs(M).max() / .98); A, B, M = A / T, B / T, M / T; sf.write("karisik.wav", np.stack([M, M], 1), FS, subtype="PCM_16")
open("cizelge.txt", "w").write("".join(f"{x + .1:.2f} {y + .1:.2f} {k} {yon} 100\n" for x, y, k, yon in ((1, 9, 1, -1), (9.5, 15.5, 2, 1), (26, 26 + ust, 1, -1), (26, 26 + ust, 2, 1), (35, 38, 1, -1))))      # haber 0,1 sn gec
hepsi = []
def ac_(ad, *k): p = subprocess.Popen([os.path.join(D, ad), *k], stdout=subprocess.PIPE, text=True, encoding="utf-8", errors="replace", **GIZLI); hepsi.append(p); return p
try:
    cal = ac_(f"{AD}_ses.exe", "cal", "karisik.wav"); bas = cal.stdout.readline().split(); assert bas[:1] == ["basladi"], bas
    kanal = []; import threading; threading.Thread(target=lambda: [kanal.append((time.time(), s.strip())) for s in cal.stdout], daemon=True).start()
    prog = ac_(f"{AD}_program.exe", "sur", bas[1], "cizelge.txt", "39"); kay = ac_(f"{AD}_kayit.exe", "kayit", str(cal.pid), "giren.f32", str(prog.pid), "cikan.f32", "38")
    kc, _ = kay.communicate(timeout=60); pc, _ = prog.communicate(timeout=20); print(pc.strip()); print(kc.strip())
    time.sleep(.5); bak("program kapaninca Discord'un sesi geri acilir", kanal[-1][1] == "1.0E+000 1.0E+000", kanal[-1][1])
    # Program oldurulurse bekci geri acar
    prog = ac_(f"{AD}_program.exe", "sur", bas[1], "cizelge.txt", "99"); time.sleep(3); kis = kanal[-1][1]; prog.kill(); t = time.time()
    while time.time() - t < 5 and kanal[-1][1] != "1.0E+000 1.0E+000": time.sleep(.05)
    bak("program oldurulunce Discord'un sesi geri acilir", kis == "1.0E-006 1.0E-006" and kanal[-1][1] == "1.0E+000 1.0E+000", f"once {kis}, {time.time() - t:.2f} sn sonra {kanal[-1][1]}")
finally:
    for p in hepsi: p.kill()
z = {s.split()[0]: int(s.split()[1]) for s in kc.strip().splitlines()}
oku = lambda f: np.fromfile(f, np.float32).reshape(-1, 2).astype(float)
G, C = oku("giren.f32"), oku("cikan.f32") / .001; g = G.mean(1); g = g / (np.abs(g).max() + 1e-30)
def kay_(x, y): m = min(len(x), len(y)); c = fftconvolve(y[:m], x[:m][::-1]); return int(np.argmax(np.abs(c))) - (m - 1)      # y, x'ten kac ornek geride
S0 = kay_(M, g); gec = kay_(M, C.sum(1)) - S0 + (z["cikan.f32"] - z["giren.f32"]) * .0048; print(f"eklenen gecikme {gec / 48:.0f} ms")
s = kay_(M, C.sum(1)); L, R = [np.pad(C[max(s, 0):, i], (max(-s, 0), n))[:n] for i in (0, 1)]
np.save("hepsi.npy", np.stack([A, B, L, R]))
db = lambda x, y: 10 * np.log10((np.sum(x ** 2) + 1e-12) / (np.sum(y ** 2) + 1e-12)); d = lambda t0, t1: slice(int(t0 * FS), int(t1 * FS))
def pay(kisi, L, R):      # kisilerin iki kulaktaki payi, dB (+ = sol): kucuk zaman-frekans karelerinde en kucuk kareler
    F = lambda x: stft(x, FS, "hann", 1536, 1152)[2]; X = [F(x) for x in kisi]; q = 8; bb, zz = X[0].shape[0] // q, X[0].shape[1] // q
    kare = lambda Y: Y[:bb * q, :zz * q].reshape(bb, q, zz, q).transpose(0, 2, 1, 3).reshape(bb * zz, q * q); P = np.stack([kare(Y) for Y in X], 2); e = (np.abs(P) ** 2).sum(1); H = P.conj().transpose(0, 2, 1); gm = H @ P + 1e-6 * e.max() * np.eye(len(X)); o = []
    for kulak in (L, R): h = np.linalg.solve(gm, H @ kare(F(kulak))[:, :, None])[:, :, 0]; o.append((np.abs(h) ** 2 * e).sum(0))
    return [round(float(x), 1) for x in 10 * np.log10(o[0] / o[1])]
Q = d(26.3, 25.8 + ust); P_ = lambda q: pay((A[q], B[q]), L[q], R[q]); print("tek 1:", round(float(db(L[d(4, 8.5)], R[d(4, 8.5)])), 1), " tek 2:", round(float(db(L[d(10.5, 15)], R[d(10.5, 15)])), 1), " birlikte ilk 1,5 sn (1. sola +, 2. saga -):", P_(d(26.3, 27.8)), " sonrasi", P_(d(27.8, 25.8 + ust)))
p = P_(Q); bak("birlikte konusurken iki yana ayrilir", p[0] > 6 and p[1] < -6, p)
# Iki kulagin toplami Discord'un kendi sesi mi (bozulma yok mu)
for ad, q in (("tek", d(4, 15)), ("birlikte", Q)):
    x, y = M[q], (L + R)[q]; w = np.array([np.dot(x[i:i + 960], y[i:i + 960]) / (np.dot(x[i:i + 960], x[i:i + 960]) + 1e-9) for i in range(0, len(x) - 960, 960)]); e = np.array([np.mean(x[i:i + 960] ** 2) for i in range(0, len(x) - 960, 960)]); v = w[e > e.max() * .01]; f = db(x[:len(w) * 960], y[:len(w) * 960] - x[:len(w) * 960] * np.repeat(w, 960))      # yanda 1,15, ortada 2: iki kulagin duz toplami
    bak(f"toplam Discord'un sesi, kesinti yok, {ad}", f > 25 and v.min() > 1.1 and v.max() < 2.05, f"kazanc {v.min():.2f}-{v.max():.2f}, fark {f:.1f} dB")
bak("ani yuksek ses yok", np.abs(C).max() < 1.05, f"en yuksek {np.abs(C).max():.2f}, kaynak {np.abs(M).max():.2f}")
print("SONUC:", "GECTI" if not kaldi else f"{kaldi} KALDI"); sys.exit(kaldi > 0)
