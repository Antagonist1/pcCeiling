# Changelog

Notlar bu dosyadan okunur (exe'ye gömülü, Ayarlar › Hakkında › Sürüm notları). Yeni maddeler önce [Unreleased] altına yazılır; tools\yayinla.ps1 onları sürüme taşır.

## [Unreleased]
İşlemci ve ekran kartı artık tek profilde birlikte ayarlanıyor. Sistem izleyici yenilendi, fan hızı da görünüyor; aşırı ısınma ve uyku için yeni korumalar geldi.

### Added
- İngilizce arayüz: Ayarlar › Görünüm › Dil'den seçiyorsun; Otomatik, Windows'un diline uyuyor
- kurulum: artık kurulum dosyasıyla ya da kurmadan, tek klasörden kullanabiliyorsun; kaldırınca sınırlar da geri alınıyor
- ortak profiller: her profil işlemciyi ve ekran kartını birlikte ayarlıyor; listenin altındaki "+ Yeni profil" o anki ayarı kaydediyor
- sıcaklık koruması: belirlediğin derece aşılınca haber veriyor; istersen sessiz profile geçip soğuyunca geri dönüyor
- fan hızı: sistem izleyicide işlemci ve ekran kartı kartlarında görünüyor
- profilleri taşıma: profillerini dosyaya alıp başka bilgisayara aktarabiliyorsun
- tema seçimi: Ayarlar'da Otomatik, Açık ya da Koyu seçebiliyorsun
- güncelleme haberi: yeni sürüm çıkınca tepside ve Ayarlar'da haber veriyor

### Changed
- yeni ad: program artık pcCeiling; işlemciyle birlikte ekran kartını da sınırlıyor
- sade Hız sınırı: tavan, ne zaman geçerli olduğu ve Turbo önde; öbür ayarlar Gelişmiş'te, ne işe yaradığıyla
- profilde değişiklik: ayar değişince profil seçili kalıyor ve "değişti" yazıyor; Kaydet ya da Geri al senin elinde
- sistem izleyici: bütün kartlar aynı düzende, her kartta öne çıkan tek değer
- ekrana göre düzen: pencere geniş ya da dik ekrana göre kendini düzenliyor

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
