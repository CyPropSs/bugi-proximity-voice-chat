"""Bugi Proximity Voice Chat testi: sahte Discord (named pipe / unix soketi + token sunucusu). Gercek Discord'a ve oyuna dokunmaz.
Kullanim: python test.py <program> [resim klasoru]     Windows'ta pywin32 ve Pillow ister, pencere gizli masaustunde acilir."""
import base64, hashlib, http.server, json, os, shutil, signal, socket, struct, subprocess, sys, tempfile, threading, time
from urllib.parse import parse_qs

WIN = os.name == "nt"; EXE = os.path.abspath(sys.argv[1]); RESIM = sys.argv[2] if len(sys.argv) > 2 else None
D = tempfile.mkdtemp(prefix="ys_"); AYAR = os.path.join(D, "ayar"); os.makedirs(AYAR)
NO, BEN, A, B, C, UZAK = "123456789012345678", "900000000000000001", "900000000000000002", "900000000000000003", "900000000000000004", "900000000000000005"
hacim = {A: 100, B: 100, C: 100, UZAK: 100}        # kullanicinin Discord'daki kisi sesleri
komut, govde, baglanti, cikti, sus, olay, reddet = [], [], [], [], [], [], {C}      # reddet: kanalda olmayan kisi, hata yaniti


class Api(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        govde.append({k: v[0] for k, v in parse_qs(self.rfile.read(int(self.headers["Content-Length"])).decode()).items()})
        ilk = len(govde) == 1       # ilk deneme reddedilir
        v = json.dumps({"error": "invalid_grant"} if ilk else {"access_token": "TOK", "refresh_token": "YEN", "expires_in": 604800}).encode()
        self.send_response(400 if ilk else 200); self.send_header("Content-Length", str(len(v))); self.end_headers(); self.wfile.write(v)
    def log_message(self, *_): pass


api = http.server.HTTPServer(("127.0.0.1", 0), Api); threading.Thread(target=api.serve_forever, daemon=True).start()

if WIN:
    import ctypes, win32con, win32event, win32file, win32gui, win32pipe, win32process, win32service, win32ui
    from PIL import Image
    BORU, OYUN = f"sahte-{os.getpid()}-", f"ys_oyun_{os.getpid()}"; VERI = os.path.join(D, "oyun", "garrysmod", "data", "bugi_voice"); os.makedirs(VERI)
    open(os.path.join(AYAR, "uygulama.txt"), "w").write(NO)

    def kabul():
        h = win32pipe.CreateNamedPipe(rf"\\.\pipe\{BORU}0", win32pipe.PIPE_ACCESS_DUPLEX, 0, 1, 65536, 65536, 0, None)
        win32pipe.ConnectNamedPipe(h, None)
        return lambda n: win32file.ReadFile(h, n)[1], lambda b: win32file.WriteFile(h, b), lambda: win32file.CloseHandle(h), lambda: win32pipe.DisconnectNamedPipe(h)
else:
    # Flatpak Discord'un soket yeri ve ikinci diskteki Steam kitapligi: ikisini de program kendisi bulmali
    BORU, KIT = "discord-ipc-", os.path.join(D, "disk2"); VERI = os.path.join(KIT, "steamapps/common/GarrysMod/garrysmod/data/bugi_voice")
    os.makedirs(os.path.dirname(VERI)); os.makedirs(os.path.join(D, ".steam/steam/steamapps")); os.makedirs(os.path.join(D, "app/com.discordapp.Discord"))
    open(os.path.join(D, ".steam/steam/steamapps/libraryfolders.vdf"), "w").write(f'"libraryfolders"\n{{\n"0"\n{{\n"path"\t\t"{KIT}"\n}}\n}}')
    dinle = socket.socket(socket.AF_UNIX); dinle.bind(os.path.join(D, "app/com.discordapp.Discord/discord-ipc-0")); dinle.listen()

    def kabul():
        s, _ = dinle.accept()
        def al(n):
            b = s.recv(n)
            if not b: raise OSError
            return b
        return al, s.sendall, s.close, lambda: s.shutdown(socket.SHUT_RDWR)


def sahte():
    while True:
        oku, yaz, kapat, kes = kabul(); baglanti.append(kes)
        def al(n):
            b = b""
            while len(b) < n: b += oku(n - len(b))
            return b
        def yolla(o, op=1): v = json.dumps(o).encode(); yaz(struct.pack("<ii", op, len(v)) + v)
        try:
            while True:
                op, n = struct.unpack("<ii", al(8)); o = json.loads(al(n))
                if op == 0: komut.append(("EL", o)); yolla({"cmd": "DISPATCH", "evt": "READY", "data": {"v": 1}}); continue
                if op == 4: komut.append(("PONG", o)); continue
                if sus: continue        # donmus Discord
                komut.append((o["cmd"], o["args"], o.get("evt")))
                while olay: e, k = olay.pop(0); yolla({"cmd": "DISPATCH", "evt": e, "data": {"user": {"id": k}, "volume": hacim[k]} if e == "VOICE_STATE_UPDATE" else {"user_id": k}})
                if "input" in (o["args"] or {}): continue        # Discord 2.0 bunu bazen yanitsiz birakiyor
                y = {"cmd": o["cmd"], "nonce": o["nonce"], "evt": None, "data": {}}
                if o["cmd"] == "AUTHORIZE": y["data"] = {"code": "KOD"}
                if o["cmd"] == "AUTHENTICATE": yolla({"t": 7, "a": [1, "x"]}, 3); y["data"] = {"user": {"id": BEN, "username": "deneme"}}
                if o["cmd"] == "GET_VOICE_SETTINGS": y["data"] = {"input": {"volume": 72.5}}
                if o["cmd"] == "GET_SELECTED_VOICE_CHANNEL": y["data"] = {"id": "77", "name": "Murder Odası", "voice_states": [{"nick": n, "volume": hacim.get(i, 100), "user": {"id": i, "username": "u"}} for i, n in ((BEN, "Ben"), (A, "Ali"), (B, "Bora"), (C, "Cem"), (UZAK, "Veli"))]}
                if o["cmd"] == "SET_USER_VOICE_SETTINGS" and o["args"]["user_id"] in reddet: y.update(evt="ERROR", data={"message": "yok"})
                elif o["cmd"] == "SET_USER_VOICE_SETTINGS": hacim[o["args"]["user_id"]] = o["args"]["volume"]; olay.append(("VOICE_STATE_UPDATE", o["args"]["user_id"]))
                yolla(y)
        except Exception: kapat()


threading.Thread(target=sahte, daemon=True).start()
ortam = dict(os.environ, BUGI_VOICE_TEST="|".join([BORU, f"http://127.0.0.1:{api.server_port}", "?" + OYUN if WIN else "", AYAR]), HOME=D, XDG_RUNTIME_DIR=D)
kaldi = 0


def bak(ad, ok, ek=""):
    global kaldi; kaldi += not ok; print("gecti" if ok else "KALDI", ad, ek, flush=True)
def bekle(f, sn=8):
    t = time.time()
    while time.time() - t < sn:
        if f(): return True
        time.sleep(0.05)
    return False
def setler(k, n=0): return [x[1] for x in komut[n:] if x[0] == "SET_USER_VOICE_SETTINGS" and x[1]["user_id"] == k]
def son(k): s = setler(k); return s[-1] if s else {"volume": None}
def kayit(): return open(os.path.join(AYAR, "kayit.txt"), encoding="utf-8-sig").read()
def ses(*satir, zaman=None): open(os.path.join(VERI, "ses.txt"), "w").write("\n".join([str(int(zaman or time.time())), *satir]))

if WIN:
    masa = win32service.CreateDesktop("bugi_voice_gizli", 0, win32con.GENERIC_ALL, None)
    def masada(f):
        # Masaustu degisimi yalniz penceresi olmayan yeni bir is parcaciginda olur
        s = []
        def g(): masa.SetThreadDesktop(); s.append(f())
        t = threading.Thread(target=g); t.start(); t.join(); return s[0]
    def pencere(): return win32gui.FindWindow(None, "Bugi Proximity Voice Chat")
    def ac():
        si = win32process.STARTUPINFO(); si.lpDesktop = r"WinSta0\bugi_voice_gizli"
        return win32process.CreateProcess(None, f'"{EXE}"', None, None, False, win32con.CREATE_UNICODE_ENVIRONMENT, ortam, D, si)[0]
    def bitti(h, sn): return win32event.WaitForSingleObject(h, int(sn * 1000)) == 0
    def oldur(h): win32process.TerminateProcess(h, 1)
    def tekrar(yazi="Tekrar dene"):
        def g():
            d = []; win32gui.EnumChildWindows(pencere(), lambda h, _: d.append(h) if win32gui.GetWindowText(h) == yazi and win32gui.IsWindowVisible(h) else None, None)
            if d: win32gui.PostMessage(d[0], win32con.BM_CLICK, 0, 0)
            return bool(d)
        return bekle(lambda: masada(g))
    def kapat(_): masada(lambda: win32gui.PostMessage(pencere(), win32con.WM_CLOSE, 0, 0))
    def resim(ad):
        if not RESIM: return
        def g():
            h = pencere(); x, y, r, b = win32gui.GetWindowRect(h); w, q = r - x, b - y
            dc = win32ui.CreateDCFromHandle(win32gui.GetWindowDC(h)); m = dc.CreateCompatibleDC(); bm = win32ui.CreateBitmap(); bm.CreateCompatibleBitmap(dc, w, q); m.SelectObject(bm)
            ctypes.windll.user32.PrintWindow(h, m.GetSafeHdc(), 2); Image.frombuffer("RGB", (w, q), bm.GetBitmapBits(True), "raw", "BGRX", 0, 1).save(os.path.join(RESIM, ad))
        os.makedirs(RESIM, exist_ok=True); time.sleep(0.6); masada(g)
else:
    def ac():
        p = subprocess.Popen([EXE], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf8", env=ortam, cwd=D)
        def oku():
            while (k := p.stdout.read(1)): cikti.append(k)
        threading.Thread(target=oku, daemon=True).start(); return p
    def yazdi(s): return bekle(lambda: s in "".join(cikti))
    def girdi(s): hp.stdin.write(s + "\n"); hp.stdin.flush()
    def bitti(p, sn):
        try: p.wait(sn); return True
        except subprocess.TimeoutExpired: return False
    def oldur(p): p.kill()
    def tekrar(): ok = yazdi("invalid_grant") and yazdi("Tekrar denemek"); girdi(""); return ok
    def kapat(p): p.send_signal(signal.SIGINT)
    def resim(ad): pass

hp = ac()
try:
    if not WIN:
        yazdi("Client ID"); girdi("12"); bak("yanlis numara kabul edilmez", yazdi("17-20 haneli"))
        os.makedirs(VERI, exist_ok=True); open(os.path.join(VERI, "uygulama.txt"), "w").write(NO); girdi("")
        bak("sunucunun verdigi numara Enter ile onaylanir", bekle(lambda: os.path.exists(os.path.join(AYAR, "uygulama.txt")) and open(os.path.join(AYAR, "uygulama.txt")).read() == NO))
    if WIN:
        # Steam kaydinda bulunmayan oyun: program bekler, oyun acilinca klasorunu surecten bulur
        bak("oyun bulunamayinca soyler, Discord'a gitmez", bekle(lambda: os.path.exists(os.path.join(AYAR, "kayit.txt")) and "Garry's Mod'u aç" in kayit()) and not komut); resim("oyun_yok.png")
        os.makedirs(os.path.join(D, "oyun", "bin")); shutil.copy(os.path.join(os.environ["WINDIR"], "System32", "cmd.exe"), os.path.join(D, "oyun", "bin", OYUN + ".exe"))
        oyun = subprocess.Popen([os.path.join(D, "oyun", "bin", OYUN + ".exe"), "/k"], stdin=subprocess.PIPE, stdout=subprocess.DEVNULL, creationflags=subprocess.CREATE_NO_WINDOW)
        bak("oyun acilinca klasoru kendi bulur", bekle(lambda: len(govde) == 1))
    bekle(lambda: len(govde) == 1); resim("ret.png")
    bak("reddedilen giris sebebiyle gosterilir ve kendiliginden tekrar sormaz", tekrar() and len(govde) == 1)
    bak("ben dosyasi yazilir", bekle(lambda: os.path.exists(os.path.join(VERI, "discord.txt")) and open(os.path.join(VERI, "discord.txt")).read().startswith(BEN + " ")))
    izin, g = [x[1] for x in komut if x[0] == "AUTHORIZE"][-1], govde[-1]
    ozet = base64.urlsafe_b64encode(hashlib.sha256(g["code_verifier"].encode()).digest()).rstrip(b"=").decode()
    bak("PKCE dogru, gizli anahtar yok", izin["code_challenge"] == ozet and izin["code_challenge_method"] == "S256" and len(g["code_verifier"]) >= 43 and "client_secret" not in g and g["client_id"] == NO)
    bak("yalniz gereken izinler istenir", izin["scopes"] == ["rpc", "rpc.voice.read", "rpc.voice.write"] and g["code"] == "KOD" and g["redirect_uri"] == "http://localhost")
    bak("ping aynen yanitlanir", bekle(lambda: ("PONG", {"t": 7, "a": [1, "x"]}) in komut))
    ses(f"{A} 50 0", f"{B} 0 100", f"{C} 30 0", "123 50 0", f"{A} 999 5 fazla")
    bak("mesafe sese doner", bekle(lambda: son(A)["volume"] == 50) and "pan" not in son(A), son(A))
    bak("uzaktaki susar", bekle(lambda: son(B)["volume"] == 0), son(B))
    n = len(komut); ses(f"{A} 51 0", f"{B} 0 100", f"{C} 30 0"); time.sleep(1)
    bak("kucuk fark ve hatali kisi komut yagdirmaz", len(setler(A, n)) == 0 and len(setler(C, n)) <= 1)
    ses(f"{A} 150 0"); bak("oyundan yukseltilen kisi 100'u asar", bekle(lambda: son(A)["volume"] == 150), son(A))
    ses(f"{A} 400 0"); bak("Discord'un siniri 200 asilmaz", bekle(lambda: son(A)["volume"] == 200), son(A))
    # Dosyaya yazildigi andan Discord'a komut gidene kadar
    sure = []
    for v in range(10, 90, 8):
        ses(f"{A} {v} 0"); t = time.time()
        while son(A)["volume"] != v and time.time() - t < 1: time.sleep(0.002)
        sure.append(time.time() - t); time.sleep(0.15)
    bak("ses aninda degisir", sum(sure) / len(sure) < 0.1, f"ortalama {sum(sure) / len(sure) * 1000:.0f} ms, en cok {max(sure) * 1000:.0f} ms")
    n = len(komut); t = time.time()
    with open(os.path.join(VERI, "ses.txt"), "r+b", buffering=0) as f:      # oyun dosyayi acik tutar, kisalan metni bos satirla orter
        while time.time() - t < 2:
            f.seek(0); f.write(f"{int(time.time())}\n{A} {int(time.time() * 400) % 60 + 20} 0".encode().ljust(80, b"\n")); time.sleep(0.02)
    bak("surekli degisince saniyede en fazla 10 komut", 8 <= len(setler(A, n)) <= 22, f"{len(setler(A, n)) / 2:.0f}/sn")
    ses(f"{A} 80 -50"); bekle(lambda: son(A)["volume"] == 80)
    # Oyun ayni dosyaya surekli yazar: ne yazmasi engellensin ne de yarim okunan dosya herkesi 100e dondursun
    n = len(komut); hata = 0; t = time.time()
    while time.time() - t < 3:
        try: ses(f"{A} 80 -50")
        except PermissionError: hata += 1
    bak("oyunun yazmasini engellemez, ses ziplamaz", hata == 0 and not setler(A, n), (hata, setler(A, n)[:2]))
    # Konusan simgesi ve oyundan susturma
    def konusan(): return open(os.path.join(VERI, "konusan.txt")).read().split()[1:]
    bak("konusma olaylarina abone olunur", {x[2] for x in komut if x[0] == "SUBSCRIBE" and x[1] == {"channel_id": "77"}} == {"SPEAKING_START", "SPEAKING_STOP", "VOICE_STATE_UPDATE"})
    olay += [("SPEAKING_START", A), ("SPEAKING_START", B)]; bak("konusanlar oyuna yazilir", bekle(lambda: sorted(konusan()) == [A, B], 4), konusan())
    sesli = False
    if WIN:
        # Sahte Discord'un sag ve sol kanali konusanin yonune gore kisilir (Yon.cs)
        hop = os.path.join(D, f"{BORU}ses.exe"); csc = os.path.join(os.environ["WINDIR"], "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe"); kok = os.path.dirname(os.path.abspath(__file__))
        subprocess.run([csc, "/nologo", "/out:" + hop, os.path.join(kok, "test_ses.cs"), os.path.join(kok, "Yon.cs")], check=True, creationflags=subprocess.CREATE_NO_WINDOW)
        sp = subprocess.Popen([hop], stdout=subprocess.PIPE, text=True, creationflags=subprocess.CREATE_NO_WINDOW); kanal = ["-"]
        threading.Thread(target=lambda: [kanal.append(x.strip()) for x in sp.stdout], daemon=True).start()
        # GitHub'in makinesinde ses aygiti yok: yon orada denenemez, baska yerde bu bir hatadir
        sesli = bekle(lambda: kanal[-1] != "-", 5)
        if not sesli and os.environ.get("CI"): print("ATLANDI sag sol: ses aygiti yok", flush=True)
        else: bak("sahte Discord sesi bulunur", sesli, kanal[-1]); bak("onceki kapanmadan kisik kalan Discord geri acilir", kanal[1] == "0 0" and bekle(lambda: "100" in kanal[-1].split(), 5), kanal[:2] + kanal[-1:])
    if sesli:
        ses(f"{A} 80 -100", f"{B} 0 100"); bak("soldaki soldan gelir", bekle(lambda: kanal[-1] == "100 15"), kanal[-1])
        ses(f"{A} 80 100", f"{B} 0 -100"); t = time.time(); bak("saga gecince saga kayar", bekle(lambda: kanal[-1] == "15 100"), f"{kanal[-1]}, {time.time() - t:.2f} sn")
        ses(f"{A} 80 100", f"{B} 80 -100"); bak("iki yandan esit konusma ortada", bekle(lambda: kanal[-1] == "100 100"), kanal[-1])
        ses(f"{A} 80 100", f"{B} 20 -100"); bak("gur olan agir basar", bekle(lambda: kanal[-1].endswith(" 100") and int(kanal[-1].split()[0]) < 40), kanal[-1])
        ses(f"{A} 100 100"); bak("oyunda olmayan ayni anda konusunca ses onu da ortaya ceker", bekle(lambda: kanal[-1].endswith(" 100") and 50 <= int(kanal[-1].split()[0]) <= 65), kanal[-1])
        olay.append(("SPEAKING_START", BEN)); olay.append(("SPEAKING_STOP", B)); bak("kendi konusmamiz yonu degistirmez", bekle(lambda: kanal[-1] == "15 100"), kanal[-1]); olay.append(("SPEAKING_STOP", BEN)); olay.append(("SPEAKING_START", B))
        ses(f"{A} 80", f"{B} 0"); bak("yon yazmayan oyunda ortada", bekle(lambda: kanal[-1] == "100 100"), kanal[-1]); ses(f"{A} 80 -100", f"{B} 0 0"); bekle(lambda: kanal[-1] == "100 15")
    olay.append(("SPEAKING_STOP", A)); bak("susan silinir", bekle(lambda: konusan() == [B], 4), konusan())
    if sesli: bak("kimse konusmayinca ortaya doner", bekle(lambda: kanal[-1] == "100 100", 3), kanal[-1])
    if sesli:
        # Ayni anda konusanlari ayirma: Discord duyulmaz seviyeye iner, ses programdan calar. Ayirmanin kendisi test_ayir.py'de.
        def canli(f, sn=20): return bekle(lambda: ses(f"{A} 80 0") or time.sleep(0.3) or f(), sn)
        bak("ayirma kapaliyken Discord'a dokunulmaz", not os.path.exists(os.path.join(AYAR, "ayir.txt"))); resim("ayirma_kapali.png")
        ok = tekrar("Aynı anda konuşanları ayır (deneme)"); bak("ayirma acilinca Discord kisilir", ok and canli(lambda: kanal[-1] == "0 0"), kanal[-1]); resim("ayirma_acik.png")
        ses(zaman=time.time() - 60); bak("oyundan cikinca Discord'un sesi geri gelir", bekle(lambda: kanal[-1] == "100 100"), kanal[-1]); canli(lambda: kanal[-1] == "0 0")
        tekrar("Aynı anda konuşanları ayır (deneme)"); bak("ayirma kapaninca Discord'un sesi geri gelir", canli(lambda: kanal[-1] == "100 100"), kanal[-1])
    def ayar(): return [x[1] for x in komut if x[0] == "SET_VOICE_SETTINGS" and "mute" in x[1]]
    bak("dokunulmadikca Discord mikrofonuna karisilmaz", ayar() == [])
    ses("ben 1 0", f"{A} 80 -50"); bak("oyundan mikrofon kapanir", bekle(lambda: ayar()[-1:] == [{"mute": True, "deaf": False}], 1.5), ayar())
    ses("ben 0 1", f"{A} 80 -50"); bak("oyundan kulaklik kapanir", bekle(lambda: ayar()[-1:] == [{"mute": False, "deaf": True}], 1.5))
    ses(f"{A} 80 -50"); bak("geri acilir", bekle(lambda: ayar()[-1:] == [{"mute": False, "deaf": False}], 1.5) and len(ayar()) == 3)
    # Bas konus: mikrofon seviyesiyle, Discord'un susturma sesi cikmadan
    def girdi(): return [x[1]["input"]["volume"] for x in komut if x[0] == "SET_VOICE_SETTINGS" and "input" in x[1]]
    n = len(ayar()); ses("ben 0 0", "kapi 1", f"{A} 80 0"); bak("bas konus: tusa basmayinca mikrofon kisilir", bekle(lambda: girdi() == [0], 1.5), girdi())
    t = time.time(); ses("ben 0 0", f"{A} 80 0"); ok = bekle(lambda: girdi() == [0, 72.5], 1.5); bak("basinca kullanicinin kendi seviyesine doner, susturma kullanilmaz", ok and len(ayar()) == n and time.time() - t < 0.3, (girdi(), round(time.time() - t, 2)))
    ses("ben 0 0", "kapi 1", f"{A} 80 0"); bekle(lambda: len(girdi()) == 3); ses(f"{A} 80 0", zaman=time.time() - 60); bak("oyundan cikinca mikrofon geri gelir", bekle(lambda: girdi()[-1] == 72.5, 3), girdi()); ses(f"{A} 80 0")
    bak("kanalda oldugu oyuna bildirilir", bekle(lambda: open(os.path.join(VERI, "discord.txt")).read().endswith(" 77 8"), 4))
    bak("oyundan cikan normale doner", bekle(lambda: son(B)["volume"] == 100))
    bak("kanalda olup programi acmayan gosterilir", bekle(lambda: "Programı açmayan: Bora, Cem, Veli\n" in kayit()), kayit().splitlines()[0]); resim("pencere.png")
    ses(f"{A} 80 -50", zaman=time.time() - 60)
    bak("oyun kapaninca herkes normale doner", bekle(lambda: son(A)["volume"] == 100))
    ses(f"{A} 40 0"); n = len(baglanti); baglanti[-1]()
    bak("Discord kapanip acilinca yeniden baglanir", bekle(lambda: len(baglanti) > n and son(A)["volume"] == 40, 12))
    sus.append(1); n = len(baglanti); t = time.time()
    ok = bekle(lambda: "yanıt vermiyor" in kayit(), 18); sus.clear()
    bak("donan Discord'da yeniden baglanir", ok and bekle(lambda: ses(f"{A} 60 0") or len(baglanti) > n and son(A)["volume"] == 60, 15), f"{time.time() - t:.0f} sn")
    bak("izin yeniden sorulmaz", sum(x[0] == "AUTHORIZE" for x in komut) == 2 and len(govde) == 2)
    yol = os.path.join(AYAR, "token.dat")
    bak("izin baskasina acik degil", b"TOK" not in open(yol, "rb").read() if WIN else os.stat(yol).st_mode & 0o777 == 0o600)
    if WIN:
        def kutu(yeni=None):
            d = []; win32gui.EnumChildWindows(pencere(), lambda h, _: d.append(h) if "EDIT" in win32gui.GetClassName(h).upper() else None, None)
            if not d: return None       # pencere var, kutusu henuz cizilmedi
            if yeni: ctypes.windll.user32.SendMessageW(d[0], win32con.WM_SETTEXT, 0, yeni)
            b = ctypes.create_unicode_buffer(64); ctypes.windll.user32.SendMessageW(d[0], win32con.WM_GETTEXT, 64, b); return b.value
        YENI = "223456789012345678"
        bak("bagliyken cikis yapilir, sesler duzelir", tekrar("Çıkış yap / numara değiştir") and bekle(lambda: not os.path.exists(yol)) and son(A)["volume"] == 100 and masada(kutu) == NO)
        masada(lambda: kutu(YENI)); tekrar("Kaydet ve bağlan")
        bak("yeni numarayla yeniden izin istenir ve baglanir", bekle(lambda: [x[1]["client_id"] for x in komut if x[0] == "AUTHORIZE"][-1] == YENI and os.path.exists(yol)), komut[-1])
    # (2,2 sn: program son 2 sn'de kendi yazdigi 60'i elle degisiklik saymaz)
    # Discord'da onceden kisilan kisi: oyundaki yuzde onun ustune uygulanir, elle degistirince yeni deger o olur, cikinca geri gelir
    ses(zaman=time.time() - 60); bekle(lambda: hacim[A] == 100); time.sleep(2.2); hacim[A] = 60; olay.append(("VOICE_STATE_UPDATE", A)); time.sleep(2.3)
    ses(f"{A} 50 0"); bak("kisilan kisinin yuzdesi alinir", bekle(lambda: hacim[A] == 30), hacim[A])
    ses(f"{A} 100 0"); bak("en yakinda bile Discord ayarini gecmez", bekle(lambda: hacim[A] == 60), hacim[A])
    ses(f"{A} 80 0"); bekle(lambda: hacim[A] == 48); time.sleep(2.3); hacim[A] = 24; olay.append(("VOICE_STATE_UPDATE", A)); time.sleep(2.3)
    bak("elle kisilan geri yukselmez", hacim[A] == 24, hacim[A]); ses(f"{A} 40 0"); bak("yeni deger onun yuzdesi", bekle(lambda: hacim[A] == 12), hacim[A])
    for v in range(10, 100, 7): ses(f"{A} {v} 0"); time.sleep(0.12)
    ses(f"{A} 100 0"); bak("hareket ederken ilk deger bozulmaz", bekle(lambda: hacim[A] == 30), hacim[A])
    ses(f"{A} 100 0", zaman=time.time() - 60); bak("oyundan cikinca kendi ayarina doner", bekle(lambda: hacim[A] == 30 and not os.path.exists(os.path.join(AYAR, "sesler.txt")), 3), hacim[A])
    ses(f"{A} 50 0"); ok = bekle(lambda: hacim[A] == 15); ses(zaman=time.time() - 60); ok = ok and bekle(lambda: hacim[A] == 30); ses(f"{A} 50 0"); bak("cikip hemen girince ilk deger bozulmaz", ok and bekle(lambda: hacim[A] == 15), hacim[A]); oldur(hp); bitti(hp, 5); ses(f"{A} 50 0", zaman=time.time() - 60); hp = ac()
    bak("aniden kapanan program acilinca geri koyar", bekle(lambda: hacim[A] == 30, 12) and bekle(lambda: not os.path.exists(os.path.join(AYAR, "sesler.txt")), 2), hacim[A]); hacim[A] = 100; olay.append(("VOICE_STATE_UPDATE", A)); time.sleep(2.3)
    olay.append(("SPEAKING_START", A)); ses("ben 1 0", f"{A} 20 -100"); bekle(lambda: son(A)["volume"] == 20)
    if sesli: bekle(lambda: kanal[-1] == "100 15")
    kapat(hp)
    bak("kapatinca program biter", bitti(hp, 6))
    bak("kapanirken sesler ve mikrofon normale doner", son(A)["volume"] == 100 and ayar()[-1] == {"mute": False, "deaf": False} and konusan() == [] and not os.path.exists(os.path.join(VERI, "discord.txt")))
    if sesli: bak("kapanirken sag sol esitlenir", "100 15" in kanal[-60:] and bekle(lambda: kanal[-1] == "100 100", 2), kanal[-1])
    if WIN: os.remove(os.path.join(AYAR, "uygulama.txt")); hp = ac(); bekle(lambda: masada(pencere))
    if WIN:
        open(os.path.join(VERI, "uygulama.txt"), "w").write(NO)
        bak("sunucunun verdigi numara kutuya gelir, onaysiz baglanmaz", bekle(lambda: masada(kutu) == NO) and not os.path.exists(os.path.join(AYAR, "uygulama.txt"))); resim("kurulum.png")
finally:
    if not bitti(hp, 0): oldur(hp); bitti(hp, 5)
    if WIN and "oyun" in globals(): oyun.kill(); oyun.wait()
    if WIN and "sp" in globals(): sp.kill(); sp.wait()
    if kaldi and cikti: print("".join(cikti))
    time.sleep(0.3); shutil.rmtree(D, ignore_errors=True)
print("SONUC:", "KALDI" if kaldi else "GECTI", flush=True); os._exit(1 if kaldi else 0)
