"""CS2 sekmesinin testi: sahte eklenti (TCP) + test.py'deki sahte Discord. CS2'ye ve gercek Discord'a dokunmaz.
Kullanim: python test_cs2.py <program> [resim klasoru]"""
import os, sys
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "test.py"), encoding="utf-8").read().split("\nhp = ac()")[0].replace("bugi_voice_gizli", "bugi_voice_gizli2"))
import re
ANAHTAR, KOD = "0123456789abcdef0123456789abcdef", "123456"; istek, bagli = [], []; kabul_et = True
kapi = socket.socket(); kapi.bind(("127.0.0.1", 0)); kapi.listen(); ADRES = f"127.0.0.1:{kapi.getsockname()[1]}"


def musteri(c):
    s = c.makefile("r").readline().strip(); istek.append(s)
    if s == "ESLES " + KOD: c.sendall(f"ANAHTAR {ANAHTAR} {NO}\n".encode()); c.close()
    elif s.startswith("ESLES"): c.sendall(b"HATA kod\n"); c.close()
    elif not kabul_et: c.setsockopt(socket.SOL_SOCKET, socket.SO_LINGER, struct.pack("HH" if WIN else "ii", 1, 0)); c.close()      # kapanan sunucu gibi aniden
    elif s == f"BAGLAN {ANAHTAR} {BEN}": c.sendall(b"TAMAM\n"); bagli.append(c)
    else: c.sendall(b"HATA anahtar\n"); c.close()
def eklenti():
    while True: threading.Thread(target=musteri, args=(kapi.accept()[0],), daemon=True).start()
threading.Thread(target=eklenti, daemon=True).start()
def yolla(s): bagli[-1].sendall((s + "\n").encode())
def durum(s): return bekle(lambda: s in kayit())
def ses_bekle(k, v, sn=3): return bekle(lambda: abs(hacim[k] - v) <= 1, sn)

if WIN:
    def kutular(*yazi):      # gorunen kutulari sirayla doldurur
        def g():
            d = []; win32gui.EnumChildWindows(pencere(), lambda h, _: d.append(h) if "EDIT" in win32gui.GetClassName(h).upper() and win32gui.IsWindowVisible(h) else None, None)
            for h, y in zip(d, yazi): ctypes.windll.user32.SendMessageW(h, win32con.WM_SETTEXT, 0, y)
            b = ctypes.create_unicode_buffer(64); r = []
            for h in d: ctypes.windll.user32.SendMessageW(h, win32con.WM_GETTEXT, 64, b); r.append(b.value)
            return r
        return masada(g)
    def uyari():      # acilan uyari kutusunun yazisini okur, kapatir
        s = []
        def g():
            n = len(s)
            def bul(h, _):
                if win32gui.GetClassName(h) == "#32770": win32gui.EnumChildWindows(h, lambda c, _: s.append(win32gui.GetWindowText(c)), None); win32gui.PostMessage(h, win32con.WM_CLOSE, 0, 0)
            win32gui.EnumWindows(bul, None); return len(s) == n
        bekle(lambda: not masada(g), 7); bekle(lambda: masada(g)); return " ".join(s)      # ikinci bekleme: kutunun basligi pencereninkiyle ayni, kapanmadan pencere aranmasin
    os.remove(os.path.join(AYAR, "uygulama.txt"))
else: open(os.path.join(AYAR, "oyun.txt"), "w").write("cs2")
hp = ac()
try:
    if WIN:
        bekle(lambda: masada(pencere)); bak("acilista Garry's Mod secili", bekle(lambda: len(kutular()) == 1)); resim("cs2_gmod.png")
        bak("CS2 sekmesi adres ve kod ister", tekrar("CS2") and bekle(lambda: len(kutular()) == 2)); resim("cs2_esles.png")
        kutular("bozuk adres!", KOD); tekrar("Eşleş"); bak("bozuk adres sunucuya gitmez", "geçersiz" in uyari() and not istek)
        kutular(ADRES, "000000"); tekrar("Eşleş"); u = uyari(); bak("yanlis kod sebebiyle soylenir", "!bugi ses" in u, (u, istek))
        n = len(istek); kutular(ADRES, ""); tekrar("Eşleş"); u = uyari(); bak("bos kod sunucuya gitmez, ne eksik soylenir", "6 haneli" in u and len(istek) == n, u)
        kutular(ADRES, "Kod: " + KOD[:3] + " " + KOD[3:]); tekrar("Eşleş"); bak("sunucunun uygulama numarasi kutuya gelir, onaysiz baglanmaz", bekle(lambda: kutular() == [NO]) and not komut)
        tekrar("Kaydet ve bağlan"); bekle(lambda: len(govde) == 1); tekrar()
    else:
        yazdi("adresi: "); girdi("bozuk adres!"); yazdi("kod: "); girdi(KOD); bak("bozuk adres sunucuya gitmez", yazdi("geçersiz") and not istek)
        girdi(ADRES); girdi("000000"); bak("yanlis kod sebebiyle soylenir", yazdi("Kod yanlış")); girdi(ADRES); girdi(KOD)
        bak("sunucunun uygulama numarasi onaysiz kullanilmaz", yazdi("Sunucunun verdiği numara " + NO) and not komut); girdi(""); bekle(lambda: len(govde) == 1); tekrar()
    bak("anahtarla ve Discord numarasiyla baglanir", bekle(lambda: bagli), istek[-1:])
    if WIN: bak("anahtar dosyada acik durmaz", ANAHTAR.encode() not in open(os.path.join(AYAR, "cs2.dat"), "rb").read())
    D0 = "100 200 0 90 60 133"      # dinleyen: kuzeye bakiyor, arka %60, ust alt %133
    yolla(f"{D0};{A} 100 450 0 1000 100 0;{B} 0"); bak("onde 250: %75", ses_bekle(A, 75), hacim[A]); bak("duyulmayan susar", ses_bekle(B, 0)); resim("cs2_bagli.png")
    for ad, k, v in (("sagda 500: %40", "600 200 0 1000 100 0", 40), ("arkada 500: %30", "100 -300 0 1000 100 0", 30), ("ustte 300: %60", "100 200 300 1000 100 0", 60), ("onde 500, duvar arkasi: %25", "100 700 0 1000 50 0", 25),
                     ("fisilti menzili 250, 125 otede: %50", "100 325 0 250 100 0", 50), ("takim her yerden en az %35", "35", 35), ("uzak takim arkadasi en azin altina inmez", "100 1100 0 1000 100 35", 35), ("herkes duyar", "100", 100)):
        yolla(f"{D0};{A} {k};{B} 0"); bak(ad, ses_bekle(A, v), hacim[A])
    yolla(f"-;{A} 100;{B} 0"); bak("olu dinleyen", ses_bekle(A, 100)); yolla(f"{D0};{A} 20;{B} 0"); ses_bekle(A, 20)
    for b in ("", ";;;", "a b c d e f;" + A + " x", f"{D0};{A} NaN", f"{D0};{A} 1 2", f"{D0};{A} 1e9 0 0 1000 100 0", f"{D0};{A[:5]} 50", f"-;{A} 1 2 3 1000 100 0"): yolla(b); time.sleep(0.12)
    yolla(f"{D0};{A} 999999;{B} 0"); bak("bozuk satirlar programi dusurmez, ses 200'u asmaz", ses_bekle(A, 200) and len(bagli) == 1, hacim[A])
    n = len(bagli); bagli[-1].sendall(b"x" * 40000); bak("bitmeyen satir baglantiyi keser, yeniden baglanir", bekle(lambda: len(bagli) > n, 8)); yolla(f"{D0};{A} 30;{B} 0"); ses_bekle(A, 30)
    kabul_et = False; bagli[-1].shutdown(socket.SHUT_RDWR); bagli[-1].close(); bak("oyundan cikinca sesler normale doner", ses_bekle(A, 100) and ses_bekle(B, 100)); bak("ne beklendigi yazar", durum("önce CS2'de sunucuya gir")); bak("Windows'un ham hata yazisi gorunmez", all(re.search(r"koptu|yanıt vermedi|Oyunda|Sunucuya|bekleniyor|girmen", l) for l in kayit().splitlines() if " Oyun: " in l), [l for l in kayit().splitlines() if " Oyun: " in l][-3:])
    n = len(bagli); kabul_et = True; bak("sunucuya donunce kendiliginden baglanir", bekle(lambda: len(bagli) > n, 8)); yolla(f"{D0};{A} 30;{B} 0"); bak("ses yine kisilir", ses_bekle(A, 30))
    if WIN:
        tekrar("Garry's Mod"); bak("Garry's Mod'a gecince sesler duzelir, CS2 birakilir", ses_bekle(A, 100, 6) and open(os.path.join(AYAR, "oyun.txt")).read() == "gmod")
        n = len(bagli); tekrar("CS2"); bak("CS2'ye donunce kod istemeden baglanir", bekle(lambda: len(bagli) > n, 8)); yolla(f"{D0};{A} 30;{B} 0"); ses_bekle(A, 30)
    kapat(hp); bak("kapaninca sesler duzelir", bitti(hp, 6) and hacim[A] == 100)
finally:
    if not bitti(hp, 0): oldur(hp); bitti(hp, 5)
    if kaldi and cikti: print("".join(cikti))
    if kaldi and os.path.exists(os.path.join(AYAR, "kayit.txt")): print(kayit()[-1500:])
    time.sleep(0.3); shutil.rmtree(D, ignore_errors=True)
print("SONUC:", "KALDI" if kaldi else "GECTI", flush=True); os._exit(1 if kaldi else 0)
