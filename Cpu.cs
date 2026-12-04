using System;
using System.Collections.Generic;
using System.Globalization;

// Islemci sinirinin saf kurallari: sarj (AC) ve pil (DC) tarafina ne yazilacagi. Birim testiyle sinanir.

// "Ne zaman" secimi: sinir hangi guc kaynaginda gecerli
enum CpuWhen { Always = 0, BatteryOnly = 1, AcOnly = 2 }

// powercfg okuma/yazmasinin bicimi (PowerLimit.Reader / Writer)
delegate bool CpuReadFn(string setting, out uint ac, out uint dc);
delegate string CpuWriteFn(int capMhz, int boost, int percent, bool ac, bool dc);

// Bir guc kaynaginin islemci ayari. CapMhz 0 = sinirsiz; -1 = bilinmiyor, yazilmaz.
// Boost 0 kapali, 1 etkin, 2 agresif, -1 dokunma. Percent: en yuksek islemci durumu.
class CpuSide
{
    public readonly int CapMhz, Boost, Percent;

    public CpuSide(int capMhz = 0, int boost = -1, int percent = 100)
    {
        CapMhz = capMhz;
        Boost = boost;
        Percent = percent;
    }

    public CpuSide WithCap(int capMhz) { return new CpuSide(capMhz, Boost, Percent); }
    public CpuSide WithBoost(int boost) { return new CpuSide(CapMhz, boost, Percent); }
    public CpuSide WithPercent(int percent) { return new CpuSide(CapMhz, Boost, percent); }

    public bool Same(CpuSide o)
    {
        return CapMhz == o.CapMhz && Boost == o.Boost && Percent == o.Percent;
    }

    // Sinirsiz taraf: tavan yok, %100, turbo acik (Agresif seciliyse Agresif)
    public CpuSide Freed()
    {
        return new CpuSide(0, Boost < 0 ? -1 : Math.Max(1, Boost), 100);
    }

    // Profile yazilacak hali: okunamayan tavan ve yuzde "sinir yok" olur
    public CpuSide Saved()
    {
        return new CpuSide(Math.Max(0, CapMhz), Boost, Percent < 0 ? 100 : Percent);
    }

    // "2,4 GHz · %80"; sinir yoksa "". Turbo yazilmaz.
    public string Text()
    {
        List<string> parts = new List<string>();
        if (CapMhz > 0) parts.Add(Profile.Ghz1(CapMhz));
        if (Percent >= 0 && Percent < 100) parts.Add(Lang.Pct(Percent));
        return string.Join(" · ", parts.ToArray());
    }
}

static class CpuRules
{
    public static string[] WhenNotes
    {
        get
        {
            return new string[]
            {
                Lang.T("Şarjda da pilde de aynı tavan.", "Same ceiling plugged in and on battery."),
                Lang.T("Şarjdayken sınırsız; pile geçince tavan devreye girer.", "Unlimited while plugged in; the ceiling applies on battery."),
                Lang.T("Pildeyken sınırsız; şarja takılınca tavan devreye girer.", "Unlimited on battery; the ceiling applies when plugged in.")
            };
        }
    }

    // Secicide ne yaziyorsa o olur: secilmeyen taraf sinirsiza yazilir, eski deger arkada kalmaz.
    public static void Spread(CpuSide v, CpuWhen when, out CpuSide ac, out CpuSide dc)
    {
        ac = when == CpuWhen.BatteryOnly ? v.Freed() : v;
        dc = when == CpuWhen.AcOnly ? v.Freed() : v;
    }

    // Kartta hangi kaynagin degeri gosterilir
    public static bool ShowsAc(bool split, bool tabAc, CpuWhen when, bool onAc)
    {
        if (split) return tabAc;
        return when == CpuWhen.AcOnly || (when == CpuWhen.Always && onAc);
    }

    // Profil uygulaninca iki tarafa yazilacaklar
    public static void ProfileTargets(Profile p, bool split, CpuWhen when, out CpuSide ac, out CpuSide dc)
    {
        if (split) { ac = p.Ac; dc = p.Dc; }
        else Spread(p.Ac, when, out ac, out dc);
    }

    // Ayri mod kapanirken iki tarafa yazilacak deger: o an gecerli kaynaginki
    public static CpuSide Merge(CpuSide ac, CpuSide dc, bool onAc)
    {
        return onAc ? ac : dc;
    }

    // null taraf yazilmaz; iki taraf ayniysa tek cagri. Hata varsa mesaji, yoksa null.
    public static string Write(CpuSide ac, CpuSide dc, CpuWriteFn writer)
    {
        if (ac != null && dc != null && ac.Same(dc)) return writer(ac.CapMhz, ac.Boost, ac.Percent, true, true);
        string error = null;
        if (ac != null) error = writer(ac.CapMhz, ac.Boost, ac.Percent, true, false);
        if (error == null && dc != null) error = writer(dc.CapMhz, dc.Boost, dc.Percent, false, true);
        return error;
    }

    // Guc planindaki deger istenenle uyusuyor mu? (-1: istenmiyor ya da okunamiyor)
    public static bool Fits(CpuSide want, CpuSide actual)
    {
        return (want.CapMhz < 0 || want.CapMhz == actual.CapMhz) &&
               (want.Boost < 0 || actual.Boost < 0 || want.Boost == actual.Boost) &&
               (want.Percent < 0 || want.Percent == actual.Percent);
    }

    // Kaydirici / carpan: en yuksek deger "sinirsiz"
    public static int CapFor(int multiplier, int maxMultiplier, int busMhz)
    {
        return multiplier >= maxMultiplier ? 0 : multiplier * busMhz;
    }

    // Ayri modda sekmenin altindaki satir: o anki kaynak ve obur tarafin degeri
    public static string SideNote(bool onAc, bool tabAc, CpuSide other)
    {
        string cap = other.CapMhz < 0 ? Lang.T("okunamadı", "unreadable")
                   : other.CapMhz == 0 ? Lang.T("sınırsız", "unlimited")
                   : (other.CapMhz / 1000.0).ToString("F2", Lang.Culture) + " GHz";
        if (other.Percent >= 0 && other.Percent < 100) cap += ", " + Lang.Pct(other.Percent);
        string turbo = other.Boost < 0 ? "" : ", Turbo " + (other.Boost > 0 ? Lang.T("açık", "on") : Lang.T("kapalı", "off"));
        string now = onAc ? Lang.T("şarjda", "plugged in") : Lang.T("pilde", "on battery");
        string side = tabAc ? Lang.T("pilde ", "on battery ") : Lang.T("şarjda ", "plugged in ");
        return string.Format(Lang.T("Şu an {0}. Diğer taraf: {1}{2}{3}.", "Now {0}. Other side: {1}{2}{3}."), now, side, cap, turbo);
    }

    // Turbo Boost anahtarinin altindaki satir
    public static string BoostNote(int boost, int baseMhz)
    {
        if (boost < 0) return Lang.T("Okunamadı.", "Unreadable.");
        if (boost == 0)
        {
            string baseText = baseMhz > 0 ? Profile.Ghz1(baseMhz) + " " : "";
            return string.Format(Lang.T("Kapalı: taban hız {0}aşılmaz. Daha serin ve sessiz.",
                                        "Off: stays at the base speed {0}or below. Cooler and quieter."), baseText);
        }
        return boost == 2
            ? Lang.T("Agresif: ilk fırsatta en yükseğe çıkar. Daha hızlı, daha sıcak.", "Aggressive: boosts to the maximum right away. Faster, hotter.")
            : Lang.T("Açık: kısa süre taban hızın üstüne çıkar. Daha hızlı, daha sıcak.", "On: briefly goes above the base speed. Faster, hotter.");
    }
}
