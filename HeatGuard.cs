using System;
using System.Collections.Generic;

// Sicaklik korumasi (Ayarlar > Sicaklik korumasi). Saf kural; birim testiyle sinanir.
// Sinir 10 sn araliksiz asilinca Hot (donem basina bir kez); iki sicaklik da sinirin 10 derece
// altinda 2 dk kalinca Cooled. Kullanici bu arada profil degistirirse donem sessizce biter.
enum HeatEvent { None, Hot, Cooled }

class HeatGuard
{
    public const int HotSeconds = 10, CoolSeconds = 120, CoolMargin = 10;
    const int GapSeconds = 15;   // olcumler arasinda bundan uzun bosluk (uyku) sureleri sifirlar

    public int CpuLimit = 90, GpuLimit = 85;
    public bool Hot { get; private set; }   // sicak donemde (soguyana kadar)
    bool abandoned;                         // kullanici araya girdi: soguyunca olay yok
    DateTime? last, over, under;

    public void Reset()
    {
        Hot = abandoned = false;
        last = over = under = null;
    }

    // cpuC NaN ya da gpuC -1: o deger okunamadi, yok sayilir. userChanged: koruma profil degistirdikten
    // sonra kullanici ayari kendisi degistirdi.
    public HeatEvent Step(DateTime now, double cpuC, int gpuC, bool userChanged)
    {
        if (Hot && userChanged) abandoned = true;
        bool cpu = !double.IsNaN(cpuC), gpu = gpuC >= 0;
        if (!cpu && !gpu) return HeatEvent.None;
        if (last != null && (now - last.Value).TotalSeconds > GapSeconds) over = under = null;
        last = now;

        if (!Hot)
        {
            if (!(cpu && cpuC > CpuLimit) && !(gpu && gpuC > GpuLimit)) { over = null; return HeatEvent.None; }
            if (over == null) over = now;
            if ((now - over.Value).TotalSeconds < HotSeconds) return HeatEvent.None;
            Hot = true;
            over = under = null;
            return HeatEvent.Hot;
        }

        bool cool = (!cpu || cpuC < CpuLimit - CoolMargin) && (!gpu || gpuC < GpuLimit - CoolMargin);
        if (!cool) { under = null; return HeatEvent.None; }
        if (under == null) under = now;
        if ((now - under.Value).TotalSeconds < CoolSeconds) return HeatEvent.None;
        bool silent = abandoned;
        Hot = abandoned = false;
        under = null;
        return silent ? HeatEvent.None : HeatEvent.Cooled;
    }

    // Gecilebilecek profiller: Full Speed (hicbir siniri yok) haric hepsi
    public static List<string> Targets(List<Profile> profiles)
    {
        List<string> names = new List<string>();
        foreach (Profile p in profiles) if (p.Name != Profile.FullName) names.Add(p.Name);
        return names;
    }

    // Kayitli secim hala gecilebilir bir profilse o, degilse "" (yalniz bildir)
    public static string Target(string saved, List<Profile> profiles)
    {
        return Targets(profiles).Contains(saved) ? saved : "";
    }
}
