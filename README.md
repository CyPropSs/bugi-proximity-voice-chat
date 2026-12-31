# Bugi Proximity Voice Chat

Discord için mesafeli konuşma. Herkes aynı Discord ses kanalında durur; oyunda uzaklaşan kişinin sesi kısılır, yaklaşınca açılır. Windows'ta ses konuşanın durduğu yandan gelir. TeamSpeak sunucusu kiralamak gerekmez.

![Bugi Proximity Voice Chat penceresi](resim/pencere.png)

*English: proximity voice for Discord. A game writes per-player volume to a text file, this small program applies them through Discord's official local RPC. Windows and Linux. The interface is in Turkish. See [the file format](#kendi-oyununa-bağla) to connect another game.*

> **Deneme sürümü.** Testler sahte bir Discord'a karşı koşuyor; gerçek Discord'da ilk iki kişilik deneme yapıldı. Sorun çıkarsa [Issues](../../issues) kısmına yaz.

## Kurulum

### Grubu kuran kişi (bir kez)

1. [Discord Developer Portal](https://discord.com/developers/applications)'da **New Application** de, bir ad ver.
2. **OAuth2** sayfasında:
   - **Client ID**'yi kopyala.
   - **Redirects** bölümüne `http://localhost` ekle.
   - **Public Client**'ı aç ve kaydet. (Açmazsan Discord izni haftada bir yeniden sorulur.)
3. **App Testers** sayfasından oynayacak kişileri ekle, en fazla 50 kişi. Bu, Discord'un onaysız uygulamalara koyduğu sınır.
4. Client ID'yi oyunda F1 (ya da `!bugi`) > **Konuşma** > **Discord uygulama numarası** kutusuna yaz. Sunucuya giren herkesin programına kendiliğinden gider. (Ya da arkadaşlarına elle yolla.) Gizli bir bilgi değildir. **Client Secret'ı kimseye verme**, program onu hiç istemez.

### Oynayan herkes

1. Discord hesabının e-postasına gelen tester davetini kabul et.
2. [Releases](../../releases) sayfasından programı indir ve aç:
   - **Windows:** `BugiProximityVoice.exe`
   - **Linux:** `tar xzf BugiProximityVoice-linux-x64.tar.gz && ./BugiProximityVoice`
3. Oyunda sunucuya gir. Numara programa kendiliğinden gelir; **Kaydet ve bağlan** de, Discord'da çıkan pencerede izin ver. Bir kez yapılır.
4. Ses kanalına gir. Program oynarken açık kalsın.
5. Discord'da Ayarlar > Oyun İçi Arayüz'ü kapat; açık kalırsa konuşanın gerçek adını oyunda gösterir.

Kanaldaki **herkes** programı açmalı. Açmayan biri herkesi her yerden duyar, herkes de onu duyar. Oyundayken "Ses kanalı" satırı açmayanların adını gösterir.

### CS2

CS2'de sunucuya bir eklenti kurulur, oyuncular oyuna hiçbir şey kurmaz. Yalnız eklentinin kurulu olduğu topluluk sunucularında çalışır; Valve'ın kendi maçlarında çalışmaz.

**Sunucu sahibi (bir kez):**

1. Sunucuda [Metamod](https://www.sourcemm.net/downloads.php?branch=dev) ve [CounterStrikeSharp](https://docs.cssharp.dev/) kurulu olsun.
2. Releases'taki `YakinlikSesi-cs2.zip`'i sunucunun `game/csgo` klasörüne aç, sunucuyu yeniden başlat.
3. `addons/counterstrikesharp/configs/plugins/YakinlikSesi/YakinlikSesi.json` oluşur. `DiscordNo`'ya Client ID'yi yaz, yeniden başlat. Sunucunun IP'si kendiliğinden bulunur; başka adres göstermek istersen `GosterilenAdres`'e yaz.
4. Sunucunun kendi portunun (genelde 27015) **TCP**'si de açık olsun; oyun UDP kullandığı için ikisi birlikte çalışır. Sunucu `-usercon` (RCON) ile açılıyorsa eklenti **TCP 27041**'i kullanır, onu aç. `Port` ile değişir.

**Oyuncu (bir kez):** Yukarıdaki gibi tester davetini kabul et, programı aç, **CS2** sekmesine geç. Oyunda sohbete `!bugi ses` yaz, konsolun sohbete yazdığı adresi ve kodu programa gir. Sonraki girişlerde kendiliğinden bağlanır.

- **Fısıltı / normal / bağırma:** konsola bir kez `bind alt css_ses_mod` yaz, Alt'a basınca değişir.
- **Ayarlar:** `@css/config` yetkisi olan `!sesayar` yazınca liste konsola gelir, `!sesayar Normal 1200` değiştirir. Mesafeler, karşı takım, ölüler, takımın her yerden duyulması, arkadan ve duvar arkasından gelen ses, raunt sonu buradadır. Duvar arkası yalnız Valve'ın haritalarında kısılır (cs_italy ve ar_pool_day hariç); Workshop haritalarında duvar sayılmaz.
- **Güvenlik:** Port yalnız o an sunucuda oynayanların IP'sine yanıt verir. Kod 3 dakika geçerli ve tek kullanımlıktır. Program yalnız konum ve Discord numarası alır, komut almaz. Duyma mesafesi dışındakilerin konumu hiç gönderilmez. Bağlantı şifreli değildir.
- Program CS2'nin dosyalarına ve belleğine dokunmaz.

### Sorun olursa

Numarayı ya da Discord hesabını değiştirmek için **Çıkış yap / numara değiştir** düğmesine bas (Linux: `./BugiProximityVoice cikis`).

Ayar klasöründeki `kayit.txt` son oturumda ne olduğunu yazar (Windows `%AppData%\BugiProximityVoice`, Linux `~/.config/BugiProximityVoice`). [Issues](../../issues) kısmına yazarken ekle; içinde kanal ve kişi adları olabilir, istemiyorsan sil.

## Windows "bilinmeyen yayımcı" diyor

Program henüz imzalı değil, Windows da az indirilen imzasız programlarda bu uyarıyı gösterir. "Ek bilgi > Yine de çalıştır" ile açılır. Bize güvenmek zorunda değilsin:

- **Kendin derle.** Windows'ta bir şey kurmadan `derle.bat`'a çift tıkla, bir saniye sürer.
- **Doğrula.** Releases'taki dosyaları GitHub'ın sunucusu bu koddan üretir ve kaydını tutar: `gh attestation verify BugiProximityVoice.exe -R CyPropSs/bugi-proximity-voice-chat`

## Ne yapar, ne yapmaz

- Oyuna dokunmaz: Garry's Mod'da yalnız kendi klasöründeki metin dosyalarını okur ve yazar, CS2'de yalnız sunucudaki eklentiyle konuşur.
- Yalnız **senin** duyduğun sesi değiştirir, başkasının mikrofonuna dokunmaz. Oyunda susturma tuşuna basarsan **senin** Discord mikrofonunu ya da kulaklığını kapatır, tekrar basınca açar. Oyunda "bas konuş" açıksa tuşa basmadığın sürece Discord mikrofon seviyeni 0 yapar. Kapanınca Discord eski haline döner. Kişilerin Discord'daki ses düzeyini ayar klasöründeki `sesler.txt`'de tutar; program aniden kapanırsa sonraki açılışta geri koyar.
- Dışarıdan kimse bağlanamaz: port açmaz, bilgisayarlar birbirine bağlanmaz.
- Discord'un sol ve sağ hoparlör seviyesini konuşanın yönüne göre ayarlar (yalnız Windows). Discord kişileri ayrı ayrı yana kaydıramadığı için iki kişi aynı anda konuşursa ses, daha gür olana kayar. Program kapanınca eşitlenir.
- Ses dinlemez, kaydetmez; kimin konuştuğunu Discord bildirir, oyun onun başında simge gösterir. İnternette yalnız `discord.com`'a (giriş izni için) ve CS2 sekmesine adresini yazdığın sunucuya bağlanır; o sunucuya Discord numaran gider. Veri toplamaz.
- Discord izni kendi bilgisayarında durur: Windows'ta hesabına bağlı şifreli, Linux'ta yalnız senin okuyabileceğin bir dosyada.
- Kaldırmak için programı ve ayar klasörünü sil (`%AppData%\BugiProximityVoice` ya da `~/.config/BugiProximityVoice`), Discord'da Ayarlar > Yetkilendirilmiş Uygulamalar'dan izni kaldır.

Resmî Discord uygulaması gerekir. Tarayıcıdaki Discord ve Vesktop gibi istemciler desteklenmez.

## Derleme

- **Windows:** `derle.bat`
- **Linux:** [.NET 10 SDK](https://dotnet.microsoft.com/download) ile `dotnet publish -o cikti`
- **CS2 eklentisi:** `dotnet build cs2 -c Release -o cikti_cs2/YakinlikSesi`
- **Test:** `python test.py BugiProximityVoice.exe` ve `python test_cs2.py BugiProximityVoice.exe` (Linux: `python3 test.py cikti/BugiProximityVoice`)

## Kendi oyununa bağla

Garry's Mod'daki Murder Cibo eklentisi için hazırlandı (CS2'nin protokolü `cs2/Ag.cs` başında yazar). Oyun, `garrysmod/data/bugi_voice/` içindeki dosyalarla konuşur:

| Dosya | Yazan | İçerik |
|---|---|---|
| `discord.txt` | Bugi Proximity Voice Chat, 2 saniyede bir | `discord_no unix_zaman kanal_no 8` (kanalda değilse kanal `0`; sondaki sayı program sürümü) |
| `konusan.txt` | Bugi Proximity Voice Chat, değişince | `0` ve o an konuşanların `discord_no`'ları, boşlukla ayrılmış |
| `uygulama.txt` | Oyun, isteğe bağlı | sunucunun Client ID'si; programda kullanıcı onaylar |
| `ses.txt` | Oyun, değişince ve en geç 3 saniyede bir | ilk satır `unix_zaman`, sonra kişi başına `discord_no seviye yön`; isteğe bağlı `ben mikrofon kulaklik` satırı (1 = kapalı) ve bas konuşta tuşa basılı değilken `kapi 1` satırı |

`seviye` kişinin Discord'daki kendi ses ayarının yüzdesidir (0-400; Discord bir kişiyi en çok %200 açar), `yön` -100 (sol) ile 100 (sağ) arası. `ses.txt` 10 saniyeden eskiyse oyun kapanmış sayılır ve sesler normale döner. Oyuncuların Discord numaralarını birbirine ulaştırmak oyun sunucusunun işidir.

## Lisans

[MIT](LICENSE)
