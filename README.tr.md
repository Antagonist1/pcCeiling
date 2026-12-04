# pcCeiling

**Windows dizüstüleri için işlemci ve ekran kartı hız sınırı** (CPU & GPU throttling)

English: [README.md](README.md)

İşlemciye ve ekran kartına tavan koy: daha serin, daha sessiz, pilde daha uzun.

<p align="center">
  <img src=".github/img/speed-limit.png" alt="Hız sınırı sayfası: işlemci tavanı ve ekran kartı güç hedefi" width="46%">
  <img src=".github/img/system-monitor.png" alt="Sistem izleyici sayfası: işlemci, ekran kartı, FPS, RAM, disk, ağ, fan" width="46%">
</p>

Arayüz Türkçe ve İngilizce (Ayarlar › Görünüm › Dil; Otomatik, Windows dilini izler).

## Ne yapar

- **İşlemci tavanı.** Windows güç planındaki en yüksek işlemci frekansını ve "en yüksek işlemci durumu"nu sınırlar; Turbo Boost anahtarı var. Her zaman, yalnız pilde ya da yalnız şarjda geçerli olabilir; şarj ve pil için ayrı sınır da verilebilir.
- **Ekran kartı güç hedefi.** NVIDIA ekran kartı için bir watt değeri seçersin. Çoğu dizüstünün sürücüsü gerçek güç sınırını değiştirmeye izin vermez; pcCeiling kartın gücünü saniyede bir ölçer ve hedefi tutmak için çekirdek frekans tavanını oynatır.
- **Ekran kartı frekans tavanı.** Ya da kartın en yüksek hızını sabit bir değere kilitlersin.
- **Profiller.** Bir profil işlemciyi ve ekran kartını birlikte ayarlar. Pencereden ya da tepsi menüsünden geçilir; dosyaya alınıp içe aktarılabilir.
- **Sistem izleyici.** İşlemci, ekran kartı, FPS, RAM, disk, ağ ve fan hızı; canlı, grafikli.
- **Sıcaklık koruması.** İşlemci ya da ekran kartı seçtiğin dereceyi geçince haber verir; istersen soğuyana kadar sessiz bir profile geçer.
- **Tepside yaşar.** İstersen Windows ile başlar, son profili hatırlar, uykudan dönünce sınırları yeniden uygular; açık ve koyu tema vardır.

## Kimin işine yarar

En çok **NVIDIA'lı oyun dizüstü** sahiplerine uygun; makinesi çok ısınan, gürültü yapan ya da pili çabuk biten herkese. pcCeiling fanları yönetmez: ısınmanın asıl sebebi olan yüksek frekansın harcadığı gücü düşürür. Güç azalınca ısı azalır, fanlar da kendiliğinden yavaşlar ve sesi kısılır.

- **Dizüstünde oyun.** Ekran kartını seçtiğin bir watt değerinde (örneğin 50 W) tutarsın; sıcaklık ve fan sesi düşer, kare hızı az kaybolur.
- **Sessiz çalışma ve toplantı.** "Sessiz" profil, yazı yazarken, gezinirken ya da görüşmede frekansı düşürür; makine serin, fanlar sessiz kalır.
- **Pille geçen gün.** İşlemciyi yalnız pildeyken sınırlarsın, prizde tam hız kalır; sınır fişe göre kendiliğinden değişir.
- **Yaz sıcağı ve tozlu fan.** Sıcaklık koruması, belirlediğin derece aşılınca daha sessiz profile geçer, soğuyunca geri döner.

Masaüstü bilgisayarda daha az işe yarar; ekran kartı özellikleri için NVIDIA kart gerekir.

## Gereksinimler

- Windows 10 ya da 11.
- .NET Framework 4.5 veya üstü (Windows 10 ve 11'de hazır gelir).
- Ekran kartı özellikleri için NVIDIA kart. İşlemci sınırları kart olmadan da çalışır.
- Ekran kartı sınırı ve fan hızları için Yönetici modu (Ayarlar › Yönetici modu; bir kez UAC sorulur, sonra sormadan yönetici olarak açılır).

Tek bir dizüstüde (AMD Ryzen 7 7840HS, NVIDIA RTX 4060 Laptop) geliştirildi ve denendi. Intel hibrit işlemciler kodda düşünüldü ama denenmedi.

## Kurulum

[Releases](https://github.com/Antagonist1/pcCeiling/releases) sayfasından indir:

- **`pcCeiling-<sürüm>-setup.exe`**: kurulum dosyası, Başlat menüsüne kısayol ekler.
- **`pcCeiling-<sürüm>-portable.zip`**: istediğin klasöre aç, `pcCeiling.exe`'yi çalıştır. Ayarlar yine `%APPDATA%\pcCeiling` içinde durur.

Program kod imzalı değil; Windows SmartScreen uyarı verebilir. **Ek bilgi › Yine de çalıştır** de.

pcCeiling günde bir kez yeni sürüm olup olmadığına bakar ve yalnız haber verir, kendiliğinden bir şey indirmez. Ayarlar'dan kapatabilirsin.

## Kaldırma

Kaldırıcı `pcCeiling.exe --reset` çalıştırır; programın koyduğu her şey geri alınır: işlemci tavanı sınırsız olur, ekran kartı frekans kilidi kalkar, Windows ile başlat kaydı ve yönetici görevi silinir. Ayarların ve profillerin (`%APPDATA%\pcCeiling`) silinip silinmeyeceğini sorar; varsayılan cevap "koru".

Portable sürümde klasörü silmeden önce `pcCeiling.exe --reset` komutunu kendin çalıştır.

## Nasıl çalışır

İşlemci tavanı etkin Windows güç planına yazılır (en yüksek işlemci frekansı ve en yüksek işlemci durumu); bu yüzden pcCeiling kapalıyken de geçerli kalır. Ekran kartı tarafı çekirdek frekansını kilitlemek için NVIDIA'nın NVML kütüphanesini kullanır; kilit bilgisayar yeniden başlayana kadar kalır, güç hedefi modunda pcCeiling çalışırken onu ayarlar. Voltaj değişmez, hız artırılmaz.

## Kaynaktan derleme

Yalnız Windows gerekir; derleme .NET Framework ile gelen C# derleyicisini kullanır.

```
build.bat
```

Testler: `tests\kontrol.bat` birim testlerini çalıştırır, sonra kodu kasten bozup testlerin yakalayıp yakalamadığına bakar. `tests\hizli.bat` ayrıca gerçek pencereyi sahte tıklamalarla sürer (önce pcCeiling'i kapat).

## Sorumluluk reddi

pcCeiling işlemcinin ve ekran kartının güç ve frekans sınırlarını değiştirir, yönetici hakkıyla çalışır. "Olduğu gibi" sunulur, hiçbir garanti verilmez. **Kullanım tamamen kendi sorumluluğundadır:** programı kullanmaktan doğan hasar, veri kaybı, kararsızlık ya da başka bir sorundan geliştirici sorumlu tutulamaz.

## Lisans

[MIT](LICENSE) © 2026 antagonist.g

<p align="center"><sub>created by <a href="https://github.com/Antagonist1">antagonist.g</a></sub></p>
