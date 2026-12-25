# Windows için Isoletta

[English](README.md) · [Ana sayfa](../README.tr.md)

Windows masaüstünde sol veya sağ kenara yaslanan kontrol paneli ve üst ortada o an süreni gösteren küçük bir ada (**Ada**). Windows 10 sürüm 2004 veya üzeri (x64) gerektirir.

## Kurulum, güncelleme ve kaldırma

1. **İndirdiğin dosyayı doğrula (isteğe bağlı).** Aşağıdaki komutun verdiği kodu [sürüm sayfasındaki](https://github.com/ugurshelby/dynamic-island/releases/latest) `SHA256SUMS.txt` dosyasında `Isoletta-Windows-x64.zip` satırıyla karşılaştır. Harflerin büyük veya küçük olması fark etmez.

   ```powershell
   Get-FileHash "$HOME\Downloads\Isoletta-Windows-x64.zip"
   ```

2. **ZIP'in tamamını çıkar.** Yerinde kalacak bir klasör seç, örneğin `%LOCALAPPDATA%\Programs`. ZIP'in içinden çalıştırma. Dosyaları bir arada tut; .NET pakete dahildir.
3. **`Isoletta\Isoletta.exe` dosyasını aç.** Uygulamanın ücretli yayıncı sertifikası olmadığı için SmartScreen durdurabilir: *Ek bilgi*, ardından *Yine de çalıştır*. İlk açılışta üç kısa adım paneli ve Ada'yı gösterir.

- **Güncelleme:** Tepsi simgesinden Isoletta'dan çık, eski `Isoletta` klasörünü sil ve yeni ZIP'i aynı yere çıkar. Notun ve ayarların başka bir klasörde durur, silinmez.
- **Kaldırma:** Ayarlardan *Windows ile başlat* seçeneğini kapat, Isoletta'dan çık ve klasörü sil. Notunu ve ayarlarını da silmek istersen `%LOCALAPPDATA%\Isoletta` klasörünü sil.

## Açma ve kapama

- **İmleçle açma:** Gizli tutamağın, dar çubuğun üst okunun veya küçük Ada'nın üzerinde yaklaşık 180 ms dur. Etkileşime girmeden uzaklaştırırsan geri kapanır. Sürükleme sırasında açılmaz.
- **Klavye kısayolları:** `Ctrl+Alt+K` paneli, `Ctrl+Alt+A` genişletilmiş Ada'yı açıp kapatır ve odaklar; `Ctrl+Alt+M` mikrofonu kapatıp açar. Hepsi varsayılan olarak açıktır.
- **Tepsi simgesi:** Sol tık paneli açar. Sağ tık menüsünden paneli açabilir, Ada'yı gösterip gizleyebilir, odağı başlatıp duraklatabilir, ekranı açık tutabilir, ayarlara geçebilir veya çıkabilirsin.
- **Geri ve kapatma:** Farenin geri tuşu, `Alt+Sol Ok` veya `Esc` bir adım geri gider. Grafikte önce açık liste kapanır, sonra tuş takımına dönersin. Ada'da `Esc` görünümü küçültür.
- **Ekran alıntısı:** Windows'un alıntı aracını açar. Windows Ayarları'na yönlendirme yoktur.

## Ayarlar

Dişli simgesinden açılır. Kaydırılabilir listede şunlar bulunur:

- **Ekran kenarı:** Sol veya Sağ.
- **Dil:** Otomatik, Türkçe veya English. Panel, Ada ve tepsi menüsü anında güncellenir.
- **Windows ile başlat:** Varsayılan olarak kapalıdır. Windows başlangıç kaydına `Isoletta` girdisini ekler veya kaldırır.
- **Arka plana geçince daralt**, **Üzerine gelince aç** (panel ve Ada için birlikte çalışır) ve **Hareketi azalt** (iki pencerede de geçiş hareketlerini kapatır; Windows animasyon ayarı da dikkate alınır, klavyeden sayfa geçişinde bekleme olmaz).
- **Klavye kısayolları:** `Ctrl+Alt+K`, `Ctrl+Alt+A` ve `Ctrl+Alt+M` kısayollarını açıp kapatır. Bir kısayol başka uygulamada kullanımdaysa uyarı gösterir.
- **AI limit uyarısı:** Yalnızca desteklenen bir AI aracı kuruluysa görünür.
- **Ada ayarları:** Ada'yı açıp kapatabilir, tam ekranda gizleyebilir, bildirim önizlemesini açabilir veya bildirimleri kapatabilirsin.
- **Güncellemeleri denetle:** Son sürümü GitHub'a sorar, yenisi varsa indirme sayfasını açar. Isoletta kendiliğinden denetlemez.
- **Kenara gizle** ve **Isoletta'yı kapat**.

## Ada

Ada, ana ekranın üst ortasında Isoletta ile aynı işlemde çalışır. Boşta saati, bağlantıyı ve pili gösterir. Tıklayınca hızlı denetimler açılır; müzik çalarken veya odak çalışırken genişler. Alt sıradaki simgelerle veya sağ tık menüsüyle görünümler arasında geçebilirsin.

- **Tekerlek ve klavye:** Ada üzerinde tekerlek sesi, `Shift` + tekerlek parlaklığı, `Ctrl` küçük adımları ayarlar. Ses ve parlaklık değişimleri geçici gösterge açar. Ses, parlaklık ve zaman çizgileri sürüklenebilir, tekerlekle veya odaktayken ok tuşlarıyla ayarlanabilir.
- **Raf:** Dosya veya klasörleri Ada'nın üzerine bırak, elinin altında beklesin. Tek tek veya *Hepsini sürükle* ile başka bir klasöre, uygulamaya veya mesaja taşı; tıklayınca açılır, sağ tıkta diğer işlemler var, `Delete` raftan kaldırır. Raf en çok 10 öğe alır, yalnızca konumlarını bellekte tutar ve uygulamadan çıkınca boşalır. Asıl dosyalar taşınmaz veya silinmez.
- **Mikrofon:** Windows'taki bütün etkin mikrofonları kapatır ve her birinin kapandığını okuyarak doğrular. Kapalıyken taktığın mikrofon da kapatılır. Açarken yalnızca Isoletta'nın kapattıkları açılır; bir cihaz isteği kabul etmezse mesaj çıkar. Hepsi kapalıyken boştaki Ada kırmızı bir mikrofon gösterir, tıklayınca açılır. Windows'un mikrofon listesi yerine kendi ses sürücüsünü kullanan uygulamalar bunun dışındadır. Kapalıyken çıkarsan mikrofonlar Windows'ta kapalı kalır.
- **Ekranı açık tut:** Kapatana veya uygulamadan çıkana kadar ekranın ve bilgisayarın uyumasını önler. Şarjda değilken pil %20'ye inince kendiliğinden kapanır.
- **Medya ve odak birlikte:** İkisi aynı anda etkinse kapak ile geri sayım aynı alanda görünür. Odağı başlatma, duraklatma, sürdürme ve bitirme iki yüzeyde aynı sayacı yönetir.
- **Bildirimler:** Varsayılan olarak yalnızca gönderen uygulamayı gösterir. Mesaj önizlemesini açmak veya bildirimleri kapatmak için *Panel ayarları → Ada ayarları* bölümünü kullan. Yalnızca Ada açıldıktan sonra gelen yeni bildirimler işlenir. Son 8 bildirim yalnız bellekte tutulur; zil simgesinden bakabilir, Windows'taki asıllarına dokunmadan tek tek veya topluca kaldırabilirsin. Odak sırasında normal bildirimler sayılır ve bitişte özetlenir; Windows bildirim ayarları değişmez.
- **Durum ve tam ekran:** Uçak modu, ağ, USB, Bluetooth, şarj ve düşük pil uyarıları Windows'un bildirdiği durumlara göre görünür. Tam ekran algılandığında Ada varsayılan olarak gizlenir.

## Hesap makinesi

Panelden veya Ada'nın hızlı denetimlerinden açılır. Başka bir pencereye geçince açık kalır; `Esc` ana panele döner. Kopyalama düz metin olarak yapılır.

### Yazma ve hesaplama

Klavyeden yaz veya tuşları kullan. Ondalık virgül ve nokta, parantezler, örtük çarpma (`2π`, `3x`) ve bilimsel gösterim (`1.2e-3`) desteklenir. `(` açınca `)` otomatik eklenir; kapatma parantezini yazarak veya boşlukla dışarı çıkabilir, boş `()` içinde Backspace ile çifti silebilirsin. Bir ifadeyi seçip kök veya kuvvet tuşuna basarak sarmalayabilirsin.

- **Temel:** Dört işlem, kare, karekök ve yüzde (`200×15%` = 30).
- **Bilimsel:** Trigonometrik işlevler, logaritmalar, kuvvetler, kökler ve faktöriyel. Varsayılan `RAD` (radyan), `DEG` derecedir (`sqrt(144)+2sin(30)` DEG modunda 13 verir). `sin`, `cos`, `tan` üzerinde sağ tıkla ters işlevlere; `√` üzerinde küp kök ve n. dereceden köke ulaşabilirsin. Klavyede `root(3;27)`, `abs(-5)`, `ln(e)`, `log(100)`, `asin(1)` ve `pi` yazabilirsin.
- **Geçmiş:** `Enter` veya `=` sonucu kaydeder. `Ans` son sayısal sonucu ekler. Saat düğmesi veya `Ans` üzerinde sağ tıkla son 12 işlemi geri yükleyebilirsin. Geçmiş bellekte tutulur ve uygulama kapanınca silinir.

### Türev ve integral

- **Türev:** `x` alanı boşken sembolik formül gösterilir; değer girersen hesaplanır (`x^3+sin(x)` için RAD modunda `x = 0` sonucu `1`).
- **İntegral:** İki sınır boşken desteklenen polinomlar, doğrusal iç fonksiyonlu üsler ve temel trigonometrik ifadeler için belirsiz integral gösterilir. İki sonlu sınır girildiğinde sayısal yaklaşım kullanılır (`sin(x)` için 0 ile `π` arası RAD modunda yaklaşık `2`). Hesaplar gerçek sayılarla sınırlıdır; tekillik içeren aralıklar ve uygunsuz integraller için kullanma.

### Adımlar

`Ctrl+J` veya **Adımlar** ile kuralları, iç türevleri, sınırları ve sonucu gör. Sembolik integral bulunamadığında belirli integral için sayısal yöntem gösterilir. **Özet** açıklamaları gizler, **Açıkla** geri getirir.

### Grafik

Her sekmeden `Ctrl+G` ile `5x^2` gibi ifadeleri çizebilirsin. Tekerlekle veya `Ctrl` + `+`/`−` ile yakınlaştır, sürükleyerek veya ok tuşlarıyla kaydır, çift tıklama veya `Ctrl+0` ile sıfırla. Yeni fonksiyon ekleyince baktığın bölge korunur. İmleci eğri üzerinde gezdirerek değerleri oku. Türev noktasında turuncu teğet, integral sınırlarında taralı alan görünür. Grafik sonlu örnekleme kullanır; çok hızlı değişimleri veya tekillikleri kaçırabilir.

- **Ek fonksiyonlar:** `+ Fonksiyon` (`Ctrl+N`) ile 3 ek ifade girebilirsin (yalnız sağ taraf; boş satırlar atlanır). Uygulama kapanana veya *Temizle → Birlikte çiz* seçilene kadar korunur.
- **Noktalar:** **Noktalar** (`Ctrl+M`) görünen x aralığındaki kökleri (renkli daire), kesişimleri (beyaz daire) ve yerel uç değerleri (baklava) listeler. Değerler sayısal yaklaşımdır: çok yakın noktalar, hızlı salınımlar, süreksizlikler ve dar tanım aralıkları için yakınlaştırarak kontrol et. Çakışan eğrilerin ortak aralıkları tek tek listelenmez. Yerel uçlar yalnızca iki taraftaki komşularla karşılaştırılır, tüm tanım kümesi anlamına gelmez.

### Kısayollar

| Kısayol | İşlev |
| --- | --- |
| `Ctrl+1`–`4` | Sekme değiştir (Temel, Bilimsel, Türev, İntegral) |
| `Ctrl+L` | İfadeyi seç |
| `Tab` | `x` değerine veya sınırlara geç |
| `Enter` / `=` | Sonucu kaydet |
| `Ctrl+Delete` | İşlemi temizle |
| `Ctrl+R` / `Ctrl+U` / `Ctrl+P` | Karekök / üs / `π` ekle |
| `Ctrl+G` | Grafiği aç (`Ctrl` + `+`/`−` yakınlaştır, `Ctrl+0` sıfırla) |
| `Ctrl+N` | 3 ek fonksiyona kadar ekle |
| `Ctrl+M` | Kökleri, kesişimleri ve yerel uçları listele |
| `Ctrl+J` | Çözüm adımlarını göster |

## Medya

Isoletta, etkin Windows medya oturumlarını karşılaştırır. Otomatik modda çalan kaynak önceliklidir; oynatıcılar duraklatıldığında en son çalan kaynak oturumu açık kaldığı sürece seçili kalır. Parça alanına tıklayarak veya oynatıcı düğmelerine sağ tıklayarak kaynak seçebilir, otomatik seçime dönebilir veya yerel medya açabilirsin.

- **Sarma ve düğmeler:** Oynatıcı destekliyorsa zaman çizgisinde imleçle hedef süreyi gör, sürükle veya tıklayarak sar. İleri ve geri düğmeleri oynatıcının izin verdiği işlemlere göre etkinleşir.
- **Geç gelen bilgi:** Ada son seçtiğin konumu korur, yeni parçanın süresi henüz gelmediyse eski süreyi göstermez ve kapak sonradan gelince görseli günceller. Kapak yoksa renkli bir nota simgesi görünür.
- **Yalnızca tarayıcı sesi:** Tarayıcı yalnız ses oturumu sunuyorsa panel tarayıcının sesini kapatıp açar; parça adı veya geçiş düğmeleri bulunmaz.

## Wi-Fi ve Bluetooth

Sol tık bağdaştırıcıyı açar veya kapatır. Sağ tık (veya odaktayken `Shift+F10`) hem dar çubukta hem geniş görünümde listeyi açar. Sağ üstteki oklar taramayı yeniler.

- **Wi-Fi:** Açık ağ için onay ver, korumalı ağda parola gir veya kayıtlı Windows profilini kullan. Bağlı ağa tıklayarak Wi-Fi'yi kapatmadan bağlantıyı kesebilirsin. Yeni kişisel bağlantılar elle bağlanma modunu kullanır; kurumsal ağlar için kayıtlı profil gerekir. Tarama için Windows konum izni isteyebilir.
- **Bluetooth:** Eşleşmiş ve yakındaki cihazları listeler. Yeni cihazı eşleştirme moduna alıp seç; gelen isteğe göre PIN gir, ekrandaki kodu diğer cihaza yaz veya eşleşen kodları onayla (Windows ayrıca onay isteyebilir). Bağlantıyı kesmek eşleştirmeyi silmez. Yeniden bağlantı, uyumlu Bluetooth ses sürücülerinde ve GATT destekli Bluetooth LE cihazlarında çalışır. Bazı klavye ve fareler kendi tuşlarıyla uyanıp bağlanır; başka uygulamanın tuttuğu bağlantı etkin kalabilir.
- **Gizlilik:** Isoletta, ağ parolasını veya cihaz PIN'ini kendi dosyalarına ya da günlüklerine kaydetmez; bu kayıtları Windows yönetir.

## Ses ve parlaklık

- **Sürgüler:** Tekerleğin bir çentiği 4 puandır (`Shift` ile 1 puan). Hassas kaydırma adımları birikir; ters yöne geçiş veya uzun ara kalanı sıfırlar. Hızlı ayar için sürükle. Odaktayken yukarı/aşağı oklar 4 puan (`Shift` ile 1), `Page Up`/`Page Down` 10 puan değiştirir; `Home`/`End` en düşük ve en yüksek düzeye gider.
- **Hızlı işlemler:** Hoparlör sesi kapatır veya açar. Güneş simgesi ve sağ tık hazır düzeyleri gösterir.
- **Dahili ekran:** Parlaklık, Windows WMI üzerinden erişilebilen dahili ekranı yönetir.
- **Ses çıkışı:** Ses karıştırıcısının ilk satırı geçerli çıkışı gösterir. Başka birini seçersen Windows'un varsayılanı olur, aramalar da oraya geçer.
- **Ses karıştırıcısı:** Varsayılan çıkıştaki etkin ve beklemedeki uygulama seslerini listeler. Uygulama sesi ve sessiz durumu ayrı ayarlanır; yeni oturumlar için *Yenile*'ye tıkla. Uygulama adı belirlenemezse işlem adı gösterilir.
- **Pil ve güç:** Yüklü Windows güç planlarını listeler (Dengeli seçiliyken gizlenebilen standart planlar dahil), seçimi doğrudan uygular ve geçiş sonrası etkin planı doğrular.

## Odak sayacı

Hazır süre seç veya dakika ve saniye gir (`00:01` ile `23:59:59` arası). Başlattığın süre kaydedilir. Çalışırken veya duraklatıldığında 5 dakika ekleyip çıkarabilirsin. Odak düğmesine sağ tıklayarak doğrudan başlat veya bitir. Isoletta kapanınca sayaç durur. Windows bildirim ayarları değişmez.

## Notlar

Hızlı notlar düz metin olarak otomatik biçimde `%LOCALAPPDATA%\Isoletta\not.txt` dosyasına kaydedilir. Not kaydedilemezse, sen kaydedene veya silmeyi seçene kadar Isoletta kapanmaz. Kopyala düğmesi tüm notu panoya alır.

## AI limitleri

Yalnızca **Claude Code**, **Codex** veya **Antigravity** kuruluysa alt araç satırında görünür. Kalan 5 saatlik ve haftalık limitleri yenilenme saatleriyle gösterir; ayrıntı kartında model grupları veya yaklaşık yerel kullanım yer alır. Sayfa açılınca güncellenir (5 dakika önbellekli) veya yenile düğmesiyle okunur.

Isoletta, kurulu komut satırı araçlarını boş bir geçici klasörden doğrudan sorgular. Kimlik dosyalarını açmaz. Claude Code kendi `/usage` komutunu bir model kullanmadan yanıtlar. Bu komutu bilmeyen bir sürüm olabilir diye çağrıda var olmayan bir model adı verilir; Anthropic isteği reddeder, kota harcanmaz ve o sürüme bir daha sorulmaz. Ayarlardan **AI limit uyarısı** açıldığında 15 dakikada bir kontrol eder ve ana limit %15 veya altına inince uyarır.

## Isoletta'nın yazdığı dosyalar

- `%LOCALAPPDATA%\Isoletta\not.txt` — Hızlı not (düz metin).
- `%LOCALAPPDATA%\Isoletta\not-<tarih>.txt`: Yalnızca başka bir Windows oturumu aynı anda notu değiştirdiyse yazılır, böylece iki metin de kalır.
- `%LOCALAPPDATA%\Isoletta\microphones.txt`: Isoletta'nın kapattığı mikrofonlar; yeniden başlatınca aynılarını açabilmesi için. Mikrofonu açınca silinir.
- `%LOCALAPPDATA%\Isoletta\preferences.txt` — Panel ve Ada ayarları.
- `%LOCALAPPDATA%\Isoletta\errors.log`: Beklenmeyen bir hatanın teknik ayrıntıları. Yalnızca hata olursa yazılır (en çok 64 KB'lık iki dosya) ve hiçbir yere gönderilmez.
- `%LOCALAPPDATA%\Isoletta\claude-usage-blocked.txt`: `/usage` komutunu bilmeyen Claude Code sürümü; yeniden sorulmaması için tutulur.
- `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (`Isoletta`) — Yalnızca *Windows ile başlat* açıkken yazılır; kapatılınca silinir.
- `%TEMP%\Isoletta` — AI araçlarını proje yönergeleri veya kancaları olmadan çalıştırmak için kullanılan boş klasör.

Fluent UI System Icons ve NAudio bildirimleri [NOTICE.txt](NOTICE.txt) dosyasındadır.

## Geliştiriciler için kontroller

Derleme adımları ve katkı kuralları [CONTRIBUTING.md](../CONTRIBUTING.md) dosyasındadır. Windows'ta .NET 10 SDK gerekir.

```powershell
./windows/package.ps1                      # dist/Isoletta derle, --check çalıştır, ZIP oluştur
.\dist\Isoletta\Isoletta.exe --check             # düzen, giriş, hesap makinesi ve durum kontrolleri -> checks.log
.\dist\Isoletta\Isoletta.exe --preview --lang en # İngilizce önizleme PNG'leri (Türkçe için --lang en kaldır)
.\dist\Isoletta\Isoletta.exe --check --usage     # kurulu AI araçlarından canlı limit okumasını ekle
```

İsteğe bağlı sınamalar (`--check` ile birlikte kullanılır; [package.ps1](package.ps1) ve `Checks/` içinde):

| Seçenek | Ne sınar |
| --- | --- |
| `--scan` | Wi-Fi taraması yapar ve sayıları günlüğe yazar. |
| `--scan-bluetooth` | Gerekirse Bluetooth'u açar, 14 sn tarar ve önceki durumuna döndürür (kayıtlı cihazlar otomatik bağlanabilir). |
| `--test-local` | Sessiz Windows oynatıcısı oluşturup komutları sınar (`local-check.log`). |
| `--test-player` | Chrome'da [Checks/player.html](Checks/player.html) çalarken yalnızca test parçasına komut gönderir (`player-check.log`). |
| `--same-brightness` | Dahili ekrandan okunan parlaklığı geri yazar ve doğrular. |
| `--same-output` | Geçerli ses çıkışını yeniden seçer ve doğrular. |
| `--probe-listener` | Windows bildirim listesinin okunup okunamadığını sınar. |
