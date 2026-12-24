# Kenar

Windows masaüstünde sol veya sağ kenara yaslanan yerel kontrol paneli. Windows 10 sürüm 2004 veya üstü ile .NET 9 Desktop Runtime gerektirir.

## İmleçle açma

Gizli tutamağın, dar çubuğun üst okunun veya küçük Ada’nın üzerinde kısa süre dur. Yaklaşık 180 ms sonra görünüm genişler. İmleci etkileşime girmeden uzaklaştırırsan geri küçülür. Sürükleme sırasında açılmaz. **Panel ayarları → Üzerine gelince aç** iki yüzey için birlikte çalışır.

## Hareket ve gezinme

- Farenin geri tuşu, **Alt + Sol Ok** veya **Esc** ile bir adım geri git. Grafikte önce açık liste kapanır, sonra hesap makinesinin tuşlarına dönersin.
- **Panel ayarları → Hareketi azalt** seçeneği iki pencerede de geçiş hareketlerini kapatır. Windows'ta animasyonları kapattığında bu tercih de dikkate alınır. Klavyeden sayfa değişiminde bekleme olmaz.
- Ada’nın **Denetimler** sekmesinde ses ve parlaklık çizgilerini sürükle veya üzerlerinde tekerleği kullan. Bir oynatıcı konum değiştirmeyi destekliyorsa **Medya** sekmesinde imleçle hedef süreyi gör, zaman çizgisini sürükle ve istediğin noktada bırak.

Ada, oynatıcı Windows'a geç bilgi gönderdiğinde son seçtiğin konumu korur. Yeni parçanın süresi henüz gelmediyse eski parçanın süresini göstermez. Windows'un kapak sağlamadığı parçalarda renkli bir nota simgesi görünür. İleri ve geri düğmeleri oynatıcının izin verdiği işlemlere göre etkinleşir.

## Hesap makinesi

Kenar’daki hesap makinesi simgesinden veya Ada’nın hızlı denetimlerinden açılır. Başka bir pencereye geçince açık kalır. Esc ana panele döner. Klavyeden yaz veya tuşları kullan. Ondalık virgül ve nokta, parantezler, örtük çarpma (`2π`, `3x`) ve bilimsel gösterim (`1.2e-3`) desteklenir.

- **Temel** sekmesinde dört işlem, kare, karekök ve yüzde bulunur. `200×15%` sonucu 30’dur.
- **Bilimsel** sekmesinde trigonometrik işlevler, logaritmalar, kuvvetler, kökler ve faktöriyel bulunur. Varsayılan RAD radyan, DEG derece anlamına gelir. DEG ile `sqrt(144)+2sin(30)` sonucu 13’tür. Sağ tıkla sin, cos ve tan üzerinde ters işlevlere, √ üzerinde küp kök ve n. dereceden köke ulaşabilirsin. Klavyede `root(3;27)`, `abs(-5)`, `ln(e)`, `log(100)`, `asin(1)` veya `pi` yazabilirsin.
- **Türev** sekmesinde x alanı boşken formül gösterilir. Örneğin `x^3+sin(x)` için RAD ile x = 0 noktasında sonuç 1’dir.
- **İntegral** sekmesinde iki sınır boşken desteklenen polinomlar, doğrusal iç fonksiyonlu üsler ve temel trigonometrik ifadeler için belirsiz integral gösterilir. İki sonlu sınır girildiğinde sayısal yaklaşım kullanılır. RAD ile `sin(x)` için 0 ve π arasında sonuç yaklaşık 2’dir. Hesaplar gerçek sayılarla sınırlıdır. Tekillik içeren aralıklar ve uygunsuz integraller için kullanma.
- **Enter** veya **=** sonucu kaydeder. **Ans** son sayısal sonucu kullanır. Saat düğmesi veya Ans üzerinde sağ tık ile son 12 işlemi geri yükleyebilirsin. Geçmiş bellekte tutulur ve uygulama kapanınca silinir. Sonucun solundaki simgeyle kopyalayabilirsin.
- **Ctrl+1…4** sekmeyi değiştirir. **Ctrl+L** ifadeyi seçer. **Tab** x değerine veya sınırlara geçer. **Ctrl+Delete** işlemi temizler.

### Ders çalışırken

- **Ctrl+G** ile grafiği aç. `5x^2` gibi ifadeleri her sekmede çizebilirsin. Tekerlekle veya **Ctrl ve + / −** ile yakınlaştırıp uzaklaştır, sürükleyerek kaydır. Çift tıklama veya **Ctrl+0** görünümü sıfırlar. Başka bir fonksiyon ekleyince baktığın bölge korunur. İmleci eğri üzerinde gezdirerek değerleri oku. Türev noktasını girdiğinde turuncu teğet, integral sınırlarını girdiğinde taralı alan görünür. Grafik sonlu örnekleme kullanır ve çok hızlı değişimleri veya tekillikleri kaçırabilir.
- **+ Fonksiyon** veya **Ctrl+N** ile üç ek ifade gir. Her satıra yalnız sağ taraftaki ifadeyi yaz. Örneğin ana ifadeye `x^2-2`, ikinciye `3-x^2` yazıp **Birlikte çiz** düğmesine bas. Boş satırlar atlanır. Ek ifadeler uygulama kapanana veya bu ekranda **Temizle → Birlikte çiz** seçilene kadar korunur. Ana işleme dönmek için **Düzenle** kullan.
- **Noktalar** veya **Ctrl+M** o an görünen x aralığındaki kökleri, eğri çiftlerinin kesişimlerini ve yerel minimumlarla maksimumları listeler. Bir satıra tıkla veya grafikte işaretin üzerine gel. Renkli daireler kökleri, beyaz daireler kesişimleri, baklava şekilleri yerel uç değerleri gösterir. Aynı yerdeki farklı özellikler listede ayrı satırlarda görünür.
- Noktalar sayısal olarak yaklaşık bulunur. Çok yakın noktalar, hızlı salınımlar, süreksizlikler ve dar tanım aralıkları için yakınlaştırarak kontrol et. Çakışan eğrilerin ortak aralıkları tek tek listelenmez. Yerel uçlar iki taraftaki komşularla karşılaştırılır ve tüm tanım kümesindeki en büyük veya en küçük değer anlamına gelmez.
- **Ctrl+J** veya **Adımlar** ile türev ve integralin ara işlemlerini gör. Desteklenen ifadeler için kurallar, iç türevler, sınırlar ve sonuç gösterilir. Sembolik integral bulunamadığında belirli integral için sayısal yöntem gösterilir. **Özet** açıklamaları gizler, **Açıkla** geri getirir. Esc veya Düzenle ile ifadeye dön.
- **Ctrl+R** karekök, **Ctrl+U** üs, **Ctrl+P** π ekler. Parantez açınca eşi otomatik eklenir. Kapatma parantezini yaz veya boşlukla dışarı çık. Boş parantez içinde Backspace çifti siler. İfadeyi seçip kök veya kuvvet tuşuna basabilirsin. Kopyalama düz metin olarak yapılır.
- **Örnek** olarak RAD modunda İntegral’e geç, `sin(x)` yaz. Tab ile alt sınıra geçip 0 gir. Tekrar Tab’a bas, Ctrl+P ile π ekle. Enter ile sonucu kaydet, Ctrl+J ile çözümü aç.

## Dinamik Ada

Ada ana ekranın üst ortasında, Kenar ile aynı işlemde açılır. Boşta saati, bağlantıyı ve pili gösterir. Tıklayınca hızlı denetimler, müzik çalarken oynatıcı, odak açıkken sayaç genişler. Alt sıradaki simgelerle görünümü değiştir. Sağ tık menüsünden de görünümlere, Kenar’a ve Ada ayarlarına geçebilirsin.

- Ada üstünde tekerlekle sesi, Shift ile parlaklığı ayarla. Ctrl küçük adımlarla ilerler. Ses ve parlaklık değişimleri geçici gösterge açar.
- Medya kartında desteklenen oynatıcılarda zaman çizgisine tıklayarak ileri geri sar. Medya ve odak birlikte etkinse kapak ile geri sayım aynı alanda görünür. Odak başlatma, duraklatma, sürdürme ve bitirme iki yüzeyde aynı sayacı yönetir.
- Windows bildirimleri için varsayılan görünüm yalnızca gönderen uygulamayı gösterir. **Panel ayarları → Dinamik Ada** içinden mesaj önizlemesini açabilir veya bildirimleri kapatabilirsin. Son sekiz bildirim yalnızca bellekte kalır. Zil simgesinden bunları görebilir, Windows’taki asıllarına dokunmadan adadan temizleyebilirsin. Ada açıldıktan sonra Windows bildirim listesine eklenen yeni bildirimler işlenir. Odak sırasında Ada normal bildirimleri sayar ve bitişte özetler. Windows’un bildirim ayarları değişmez.
- Uçak modu, ağ, USB ve Bluetooth, şarj ve düşük pil eşikleri Windows’tan alınabilen durumlara göre gösterilir. Tam ekran algılandığında Ada varsayılan olarak gizlenir. Bu davranışı ve Ada’nın kendisini ayarlardan kapatabilirsin.

## Kontroller

- **Wi-Fi ve Bluetooth** simgelerine sağ tıkla veya simge seçiliyken Shift + F10 kullan. Hem dar hem geniş görünümde aynı liste açılır. Sol tık bağdaştırıcıyı açar veya kapatır. Sağ üstteki oklar taramayı yeniler. Esc ve sol üstteki geri oku önce listeye, ardından panele döner.
- **Wi-Fi** listesinde ağ seç. Açık ağ için onay ver, korumalı ağ için parolayı gir veya kayıtlı Windows profilini kullan. Bağlı ağın adına tıklayıp bağlantıyı kesebilirsin. Bu işlem Wi-Fi’yi kapatmaz. Yeni kişisel bağlantılar için elle bağlanma modu kullanılır. Kurumsal ağlarda önceden yapılandırılmış bir profil gerekir. Tarama için Windows konum izni isteyebilir.
- **Bluetooth** listesinde eşleşmiş cihazlarını ve yakındaki cihazları görürsün. Yeni cihazı eşleştirme moduna al ve adını seç. Gelen isteğe göre PIN gir, ekrandaki kodu diğer cihaza yaz veya eşleşen kodları onayla. Windows ayrıca onay isteyebilir. Bağlantıyı kesmek eşleştirmeyi silmez. Yeniden bağlantı, uyumlu Bluetooth ses sürücülerinde ve GATT destekli Bluetooth LE cihazlarında çalışır. Bazı klavye ve fareler kendi tuşlarıyla uyanıp bağlanır. Başka bir uygulamanın tuttuğu bağlantı etkin kalabilir.
- **Gizlilik** için Kenar ağ parolasını veya cihaz PIN’ini kendi dosyalarına ya da günlüklerine kaydetmez. Windows kendi ağ ve eşleştirme kayıtlarını yönetir.
- **Uygulama sesleri** bölümünde ses düzeyi ve sessize alma yalnızca seçili uygulamanın ses oturumuna uygulanır. Beklemede olan uygulamaların açık ses oturumu vardır. Listeyi yenile ile yeni oturumları gör. Uygulama adı belirlenemezse işlem adı gösterilir.
- **Pil ve güç** yüklü Windows planlarını listeler. Dengeli seçiliyken listeden kaybolabilen standart planlar ayrıca sorgulanır. Geçişten sonra etkin plan yeniden doğrulanır.
- **Ses ve parlaklık** sürgülerinde tekerleğin bir çentiği dört puandır. Shift ile bir puana iner. Hassas kaydırma hareketleri birikir. Ters yönde hareket veya uzun ara, önceki hareketin kalanını sıfırlar. Daha hızlı ayar için sürükle. Sürgü seçiliyken yukarı ve aşağı oklar dört puan, Shift ile bir puan ilerler. Page Up ve Page Down onar puan değiştirir. Home ve End en düşük ve en yüksek düzeyi seçer. Hoparlör sesi kapatır veya açar. Güneş simgesi ve sağ tık, hazır seviyeleri gösterir. Parlaklık, Windows WMI üzerinden kullanılabilen dahili ekranı yönetir.
- **Kulaklık** varsayılan çıkıştaki uygulama seslerini listeler. Uygulama sesi ve sessiz durumu ayrı ayarlanabilir. Yeni oturumlar için Yenile’ye tıkla.
- **Pil** cihazın sunduğu güç planlarını gösterir. Plan seçimi Windows’a doğrudan uygulanır.
- **Medya** alanı Windows medya oturumlarını karşılaştırır. Otomatik modda çalan kaynak önceliklidir. İki oynatıcı da duraklatıldığında en son çalan kaynak, oturumu açık kaldığı sürece seçili kalır. Kapak sonradan geldiyse Ada görseli günceller. Parça alanına tıklayarak veya oynatıcıya sağ tıklayarak kaynak seçebilir, otomatik seçime dönebilir veya yerel medya açabilirsin. Parça ve komut desteği kaynağa bağlıdır. Tarayıcı yalnızca ses oturumu sunuyorsa panel tarayıcının sesini kapatır ve açar. Bu durumda şarkı adı veya parça geçişi bulunmaz.
- **Odak** için hazır süre seç ya da dakika ve saniye gir. Süre 1 saniye ile 23 saat 59 dakika 59 saniye arasında olabilir. Başlattığın süre kaydedilir. Çalışırken veya duraklatıldığında 5 dakika ekleyebilir ya da çıkarabilirsin. Sağ tıkla doğrudan başlat veya bitir. Uygulama kapanırsa sayaç durur. Bildirim ayarları değişmez.
- **Hızlı not** düz metin olarak `%LOCALAPPDATA%\Kenar\not.txt` konumuna yazılır. Panel tercihleri aynı klasördeki `preferences.txt` dosyasında saklanır.
- **Panel ayarları** dişli simgesindedir. Kenarı değiştirebilir, otomatik daraltmayı kapatabilir veya çıkabilirsin. Esc ile geri dönülür. Ekran alıntısı Windows’un alıntı aracını açar. Windows Ayarları’na yönlendirme yoktur.

## Çalıştırma

ZIP’i bir klasöre çıkart. `Kenar-Windows\Kenar.exe` dosyasını aç. DLL ve JSON dosyalarını ve runtimes klasörünü uygulamanın yanında tut. Uygulama Windows başlangıcına eklenmez.

## Geliştirme

Windows üzerinde .NET 9 SDK ile proje klasöründe çalıştır.

```powershell
dotnet publish .\Kenar.csproj -c Release -o .\Kenar-Windows
dotnet .\Kenar-Windows\Kenar.dll --check
dotnet .\Kenar-Windows\Kenar.dll --preview
```

`--check` görünümleri, giriş hareketlerini, menüleri, odak sayacını ve durum okumalarını sınar. Çıktı `checks.log` dosyasına yazılır. `--preview` örnek değerlerle `Kenar.png`, `Kenar-Ada.png`, `Kenar-Baglantilar.png`, `Kenar-Hesap.png`, `Kenar-Ders.png`, `Kenar-Grafik.png` ve `Kenar-Araclar.png` üretir. `--check --scan` Wi-Fi taramasını dener. `--check --scan-bluetooth` gerekirse Bluetooth’u açıp 14 saniyelik taramadan sonra önceki durumuna getirir. Bu işlem kayıtlı cihazların otomatik bağlanmasına neden olabilir. Ek sınamalar için `--check --test-local` sessiz Windows oynatıcısı oluşturur. Chrome’da `Tests/player.html` oynarken `--check --test-player` yalnızca test parçasına komut gönderir. `--check --same-brightness` dahili ekrana okunan parlaklığı yeniden yazar ve doğrular.

Simgeler Microsoft Fluent UI System Icons paketindendir. Lisans bilgileri NOTICE.txt dosyasındadır.
