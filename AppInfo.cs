// Uygulama adinin tek kaynagi: ekran yazilari, sistem adlari (ayar klasoru, Run degeri, gorev, mutex, FPS oturumu)
// ve GitHub deposu (Updates) buradan turer. exe adi derleme betiklerinde ayrica yazilir.
static class AppInfo
{
    public const string Name = "pcCeiling";
    // Kategori satiri: GitHub aciklamasi, exe "Comments" alani ve Hakkinda ayni cumleyi kullanir (ad sistemi: docs/tasarim)
    public const string Category = "CPU & GPU throttling for Windows laptops";
    public static string Tagline { get { return Lang.T("İşlemci ve ekran kartı için hız sınırı", "Speed limit for CPU and GPU"); } }
}
