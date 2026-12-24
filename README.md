# Kenar

Windows ve macOS için Türkçe masaüstü paneli. İmleci ekranın kenarına götürüp sesi ayarla, hızlı bir not al veya odak süreni başlat. Ekranın üst ortasındaki **Ada** süreyi ve oynatmayı takip eder.

[Windows x64 indir](https://github.com/ugurshelby/dynamic-island/releases/latest/download/Kenar-Windows-x64.zip) · [Mac için indir](https://github.com/ugurshelby/dynamic-island/releases/latest/download/Kenar-macOS.dmg) · [Tanıtım ve kullanım](https://ugurshelby.github.io/dynamic-island/) · [Sürüm notları ve SHA-256](https://github.com/ugurshelby/dynamic-island/releases/latest)

![Windows'ta Kenar'ın dar görünümü, ses sürgüsü ve açık kontrol paneli](docs/images/hero.png)

## Kurulum

**Windows 10 2004 ve üzeri, x64**  
ZIP'in tamamını bir klasöre çıkar. Klasördeki `Kenar.exe` dosyasını aç. .NET paketle birlikte gelir. Uygulama taşınabilirdir. Kaldırmak için panelden çık ve çıkardığın klasörü sil.

**macOS 13 ve üzeri, Apple Silicon ve Intel**  
DMG'yi aç. Kenar'ı Applications (Uygulamalar) klasörüne sürükle. Disk görüntüsünü çıkar ve Kenar'ı Uygulamalar'dan aç. İlk açılışta panel görünür. Menü çubuğundaki simgeyle paneli geri getirebilir, iki yüzeyi gizleyebilir veya uygulamadan çıkabilirsin.

Paketlerin yayıncı sertifikası yoktur. Mac paketi yerel imzalıdır (ad hoc), Apple noter onayından geçmemiştir. Windows SmartScreen ve macOS Gatekeeper uyarı gösterebilir. [Apple'ın açıklaması](https://support.apple.com/tr-tr/102445) · [Kaynak koddan derleme](#geliştirme)

## Günlük kullanım

- **Panel** için kenardaki tutamağa, **Ada** için üst ortadaki kapsüle kısa süre yaklaş. Tıklayarak da açabilirsin.
- **Odak** için bir hazır süre seç veya dakika ve saniye gir. Sayacı duraklatıp sürdürebilirsin. Uygulamadan çıkınca sayaç durur.
- **Notlar** cihazda düz metin olarak saklanır. Windows'ta `%LOCALAPPDATA%\Kenar`, Mac'te uygulama tercihleri kullanılır. Kenar hesap açtırmaz ve notları bir sunucuya göndermez.
- **Windows** üzerinde Wi-Fi ve Bluetooth'a sağ tıklayarak ağ ve cihaz listelerini aç. Donanım ve erişim izinlerine göre kullanılabilen özellikler değişir. [Windows kılavuzu](windows/README.md)
- **Mac** üzerinde Ayarlar'da açık olan Müzik veya Spotify masaüstü uygulamasını seç. Gerekli Otomasyon iznini yalnızca oynatıcıyı kullanmak istiyorsan ver. Tarayıcı sekmeleri Mac oynatıcısına dahil değildir. Güneş sürgüsü karartma filtresi uygular. Donanım parlaklığını değiştirmez.

| Özellik | Windows | macOS |
| --- | --- | --- |
| Kenar paneli, Ada, odak, notlar, ses | Var | Var |
| Medya | Windows medya oturumları, destekleyen tarayıcılar | Müzik ve Spotify, isteğe bağlı |
| Ekran | Uyumlu ekranlarda parlaklık | Yazılımsal karartma |
| Bağlantılar | Wi-Fi ve Bluetooth yönetimi | Wi-Fi durumu |
| Hesap makinesi | Bilimsel işlemler, çözüm adımları, çoklu grafik | Bilimsel işlemler, sayısal türev ve integral, grafik |
| Sistem bildirimleri ve uygulama ses karıştırıcısı | Windows desteğine bağlı | Yok |

![Windows Ada'sının medya ve sayaç görünümleri](docs/images/ada.png)

## Geliştirme

Windows'ta .NET 9 SDK ile `dotnet run --project windows` komutunu kullan. Bağımsız paketi ve kontrolleri PowerShell'de `./windows/package.ps1` ile çalıştır.

Mac'te Xcode 15 veya üzeriyle `swift test --package-path macos` ve `bash macos/package.sh` çalıştır. Betik iki mimariyi birleştirir, uygulamayı imzalar, disk görüntüsünü doğrular ve grafik oturumunda iki paneli sınar. Paketler `dist/` dizinine yazılır.

Hata bildirimlerinde sistem sürümünü, mimariyi ve tekrar adımlarını belirt. Ekran görüntülerinden özel bilgileri çıkar. Notları, ağ parolalarını ve kişisel bildirimleri paylaşma.

## Lisans

[MIT](LICENSE). Windows'ta kullanılan Fluent UI System Icons ve NAudio için [üçüncü taraf bildirimleri](windows/NOTICE.txt) geçerlidir. Kenar bağımsız bir projedir.
