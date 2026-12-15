# Changelog

Notlar bu dosyadan okunur (exe'ye gömülü, Ayarlar › Hakkında › Sürüm notları). Yeni maddeler önce [Unreleased] altına yazılır; tools\yayinla.ps1 onları sürüme taşır.

## [Unreleased]

## [1.0.1] - 2026-12-15
Oyun oynarken boş RAM azalınca program artık belleği kendisi boşaltabiliyor. Yeni sürüm haberi de artık doğru geliyor.

### Added
- RAM bekçisi: Ayarlar'da açınca, boş RAM belirlediğin sınırın altına inince en çok bellek tutan programlardan başlayarak bellek boşaltılıyor; öndeki pencereye ve listene eklediğin programlara dokunulmuyor, istersen "Şimdi boşalt" ile elle de boşaltabiliyorsun

### Fixed
- güncelleme haberi: yeni sürüm çıkınca Ayarlar'da ve tepside artık doğru görünüyor; son bakışın sonucu program kapanınca da kalıyor
- küçük ekran: 1366×768 gibi kısa ekranlarda pencere geniş düzende kalıyor, sığmayan kısım kaydırılıyor
- görünüm: açılır listede fareyle geçtiğin satırlar seçili gibi iz bırakmıyor, FPS kartındaki yazı kırılmıyor

## [1.0.0] - 2026-12-04
İşlemci ve ekran kartı artık tek profilde birlikte ayarlanıyor; program İngilizce de kullanılabiliyor ve kurulum dosyasıyla geliyor. Sistem izleyici yenilendi, aşırı ısınma ve uyku için yeni korumalar geldi.

### Added
- ortak profiller: her profil işlemciyi ve ekran kartını birlikte ayarlıyor; listenin altındaki "+ Yeni profil" o anki ayarı kaydediyor, profillerini dosyaya alıp başka bilgisayara da taşıyabiliyorsun
- kurulum: artık kurulum dosyasıyla ya da kurmadan, tek klasörden kullanabiliyorsun; kaldırınca sınırlar da geri alınıyor
- dil ve tema: Ayarlar'da Türkçe ya da İngilizce arayüz, Otomatik, Açık ya da Koyu tema seçebiliyorsun; Otomatik Windows'a uyuyor
- sıcaklık koruması: belirlediğin derece aşılınca haber veriyor; istersen sessiz profile geçip soğuyunca geri dönüyor
- güncelleme haberi: yeni sürüm çıkınca tepside ve Ayarlar'da haber veriyor

### Changed
- yeni ad: program artık pcCeiling; işlemciyle birlikte ekran kartını da sınırlıyor
- sade Hız sınırı: tavan, ne zaman geçerli olduğu ve Turbo önde; öbür ayarlar Gelişmiş'te, ne işe yaradığıyla
- profilde değişiklik: ayar değişince profil seçili kalıyor ve "değişti" yazıyor; Kaydet ya da Geri al senin elinde
- sistem izleyici: bütün kartlar aynı düzende, işlemci ve ekran kartında fan hızı da görünüyor; pencere geniş ya da dik ekrana göre kendini düzenliyor

### Fixed
- uykudan dönüş: bilgisayar uyanınca sınırlar kendiliğinden yeniden uygulanıyor
- ekran kartı hatası: sürücü anlık hata verince program kendisi yeniden deniyor
- uzun profil adları: listede artık kesilmiyor; ad üstte, sınırlar altında

## [0.12.0]

### Added
- ekran kartı güç grafiği: Sistem izleyicide ekran kartının watt değeri zamanla çiziliyor
- üç sayfa aynı boyda: Hız sınırı, Sistem izleyici ve Ayarlar 1080p ekrana kaydırmadan sığıyor
- imza: Ayarlar › Hakkında'da amblem ve imza duruyor

## [0.11.0]

### Added
- ekran kartı güç hedefi: bir watt değeri seç, program ekran kartının frekans tavanını o hedefe göre ayarlıyor
- ekran kartı frekans tavanı: kartın en yüksek hızı elle sınırlanabiliyor
- yan bilgiler: parantez yerine altta küçük soluk satırla yazılıyor

## [0.10.1]

### Fixed
- ekran kartı güç okuması: 80 W'lık kartta 590 W gibi imkânsız sıçramalar artık gösterilmiyor

## [0.10.0]

### Added
- yeni görünüm: açık ve koyu tema, Windows'a uyuyor
- Ayarlar sayfası: anahtarlarla başlangıç, tepsi ve oyun ayarları
- profiller: yukarı ve aşağı düğmeleriyle istediğin sıraya diziliyor

## [0.9]

### Added
- tepsi modları: program tepside çalışabiliyor, profili oradan değiştirebiliyorsun
- profil silme: kendi profillerini silebiliyorsun

## [0.8]

### Added
- RAM, depolama ve ağ: Sistem izleyicide bellek, disk ve ağ kullanımı görünüyor
- ekrana göre düzen: pencere ekranın boyuna uyuyor

## [0.7]

### Added
- sistem izleyici: işlemci, ekran kartı ve FPS bir arada görünüyor

## [0.6]

### Added
- tek çekirdek göstergesi: en hızlı çekirdek ayrı gösteriliyor
- Intel desteği: P ve E çekirdekleri tanınıyor
- taşınan program: exe başka klasöre taşınınca kendini onarıyor

## [0.5]

### Added
- CPU sıcaklığı ve fan hızı: sıcaklık görünüyor, HP bilgisayarlarda fan hızı da okunuyor

### Fixed
- Oyun Modu: Windows Oyun Modu sınırı bozmasın diye düzeltildi

## [0.4]

### Added
- yeni arayüz: kartlar, grafik, anında uygulama ve özel ayar
- uygulama simgesi: program kendi simgesiyle görünüyor

## [0.3]

### Fixed
- doğru anlık hız: gösterilen frekans gerçek değere yaklaştı
- yüksek en düşük işlemci durumu: %80 gibi değerlerde sınır artık tutuyor

## [0.2]

### Fixed
- en iyi performans modu: bu güç modunda sınır artık uygulanıyor

## [0.0.1]

### Added
- ilk sürüm: işlemci frekans tavanı ve turbo ayarı
