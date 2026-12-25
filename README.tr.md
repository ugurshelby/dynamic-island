<p align="center"><img src="docs/images/icon.svg" width="88" height="88" alt=""></p>
<h1 align="center">Isoletta</h1>
<p align="center">
  Ekranının kenarında bir kontrol paneli, üstünde o an süreni gösteren küçük bir ada.<br>
  Windows ve macOS için. Ücretsiz, açık kaynak, hesap gerektirmez.
</p>
<p align="center">
  <a href="https://github.com/ugurshelby/dynamic-island/releases/latest/download/Isoletta-Windows-x64.zip"><b>Windows için indir</b></a> ·
  <a href="https://github.com/ugurshelby/dynamic-island/releases/latest/download/Isoletta-macOS.dmg"><b>macOS için indir</b></a> ·
  <a href="https://ugurshelby.github.io/dynamic-island/tr/">Web sitesi</a> ·
  <a href="README.md">English</a>
</p>

![Masaüstünün sol kenarında açık Isoletta paneli: ses, parlaklık, odak ve medya denetimleri](docs/images/readme/tr/hero.webp)

Panel, ekranın kenarında ince bir tutamak olarak bekler. İmleci yaklaştırınca açılır, uzaklaştırınca kapanır. *Isoletta*, İtalyancada *küçük ada* demektir. Üst ortadaki **Ada** o an süren şeyi gösterir: çalan şarkıyı, geri sayan süreyi, değişen sesi.

## Neler yapar?

**Ada olan biteni takip eder.** Pencere değiştirmeden şarkıyı duraklat, zaman çizgisini sürükle veya odak süresinden ne kadar kaldığına bak.

![Ada'da şarkı, odak sayacı, ses değişimi ve takvim bildirimi](docs/images/readme/tr/ada.webp)

**Hesap makinesi çözümü de gösterir.** `x^3+sin(x)` yazıp türevini al, adımları oku. Sonra başka bir fonksiyonla birlikte çiz, kökleri ve kesişimleri listele.

![Hesap makinesinde türev, çözüm adımları ve aynı grafikte iki fonksiyon](docs/images/readme/tr/calculator.webp)

**AI limitlerin göz önünde.** Windows'ta Claude Code, Codex veya Antigravity kullanıyorsan 5 saatlik ve haftalık limitinden ne kadar kaldığını, ne zaman yenileneceğini görürsün. Isoletta bunu kurulu araçların kendisine sorar, kimlik dosyalarını açmaz.

![Claude, Codex ve Antigravity için kalan 5 saatlik ve haftalık limitler](docs/images/readme/tr/limits.webp)

**Ada dosyalarını bekletir.** Windows'ta dosyaları Ada'nın üzerine bırak, gideceği klasörü veya mesajı aç, sonra oradan sürükle. Windows'taki bütün etkin mikrofonları kapatmak ve ekranı açık tutmak da aynı yerde.

Hızlı notlar, odak sayacı, uygulama başına ses, ses çıkışı seçimi, Wi-Fi ve Bluetooth listeleri ile ekran alıntısı da aynı panelde.

## Windows ve macOS

| | Windows | macOS |
| --- | --- | --- |
| Isoletta paneli, Ada, odak sayacı, notlar, ses | Var | Var |
| Diller | Türkçe, İngilizce | Türkçe, İngilizce |
| Medya | Tarayıcılar dahil, Windows'a bilgi veren oynatıcılar | Müzik ve Spotify, isteğe bağlı |
| Ekran | Dahili ekranlarda parlaklık | Karartma filtresi |
| Bağlantılar | Wi-Fi ve Bluetooth ile bulma, bağlanma, eşleştirme | Wi-Fi durumu |
| Hesap makinesi | Çözüm adımları, dört fonksiyona kadar grafik, kökler ve kesişimler | Sayısal türev ve integral, tek grafik |
| Ekranı açık tutma | Var | Var |
| AI limitleri, uygulama başına ses, Ada'da bildirimler | Var | Yok |
| Dosya rafı, mikrofon düğmesi, ses çıkışı | Var | Yok |
| Açma yolları | İmleç, tepsi simgesi, Ctrl+Alt+K ve Ctrl+Alt+A | İmleç, menü çubuğu simgesi, ⌃⌥K ve ⌃⌥A |

Kullanabileceğin özellikler donanıma ve izinlere göre değişebilir. Bütün denetimler [Windows kılavuzunda](windows/README.tr.md).

## Kurulum

**Windows 10 2004 ve üzeri, x64.** ZIP'in tamamını yerinde kalacak bir klasöre, örneğin `%LOCALAPPDATA%\Programs` içine çıkar ve `Isoletta\Isoletta.exe` dosyasını aç. .NET pakete dahildir. [Güncelleme, doğrulama ve kaldırma](windows/README.tr.md#kurulum-güncelleme-ve-kaldırma)

**macOS 13 ve üzeri, Apple Silicon ve Intel.** DMG'yi aç, Isoletta'yı Uygulamalar klasörüne sürükle ve oradan başlat.

Paketlerin ücretli yayıncı sertifikası yok. Bu yüzden ilk açılışta uyarı çıkabilir:

- **SmartScreen:** *Ek bilgi*, ardından *Yine de çalıştır*.
- **Gatekeeper:** Isoletta'yı bir kez açmayı dene. Sonra *Sistem Ayarları → Gizlilik ve Güvenlik* bölümünde *Yine de Aç* düğmesine bas. [Apple'ın kılavuzu](https://support.apple.com/tr-tr/102445)

İndirdiğin dosyayı her [sürümdeki](https://github.com/ugurshelby/dynamic-island/releases/latest) `SHA256SUMS.txt` ile karşılaştırabilir veya uygulamayı [kendin derleyebilirsin](CONTRIBUTING.md#build-and-check).

## Gizlilik

Isoletta'nın sunucusu yok, kullanım verisi toplamaz. Yeni sürüme yalnızca *Güncellemeleri denetle* düğmesine bastığında bakar. Notların ve tercihlerin bilgisayarında kalır: Windows'ta `%LOCALAPPDATA%\Isoletta`, macOS'ta uygulama tercihleri. Ayrıntılar [SECURITY.md](SECURITY.md) dosyasında.

## Katkı ve lisans

Hata bildirimlerini ve katkıları Türkçe veya İngilizce gönderebilirsin: [CONTRIBUTING.md](CONTRIBUTING.md) · [CHANGELOG.md](CHANGELOG.md)

Isoletta [MIT](LICENSE) lisanslıdır. Fluent UI System Icons ve NAudio bildirimleri [windows/NOTICE.txt](windows/NOTICE.txt) dosyasındadır. Isoletta bağımsız bir projedir; Apple, Microsoft, Anthropic, OpenAI veya Google ile bağlantısı yoktur.
