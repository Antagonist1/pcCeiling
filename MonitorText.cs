using System;
using System.Collections.Generic;
using System.Globalization;

// Sistem izleyicinin alt kartlarindaki yazilar: saf islevler (birim testiyle sinanir), cizim Monitor.cs'te.
// Okunamayan deger "—" yazilir; sayilar ondalik virgullu.

// Fan okumasinin durumu: Off yonetici modu kapali ya da yetki yok, Failed anlik hata, Absent HP BIOS arayuzu yok
enum FanRead { Ok, Off, Failed, Absent }

static class MonitorText
{
    // HP BIOS'un verdigi sira: birinci fan islemcinin, ikinci fan ekran kartinin
    public const int CpuFanIndex = 0, GpuFanIndex = 1;
    const int MaxCoreTiles = 8;
    const string Unknown = "—";
    static CultureInfo tr { get { return Lang.Culture; } }   // gorunen sayi bicimi (dile gore)

    // "AMD Ryzen 7 7840HS w/ Radeon 780M Graphics" -> "AMD Ryzen 7 7840HS"
    public static string ShortCpuName(string name)
    {
        foreach (string mark in new string[] { " w/ ", " with " })
        {
            int at = name.IndexOf(mark, StringComparison.OrdinalIgnoreCase);
            if (at > 0) name = name.Substring(0, at);
        }
        return name.TrimEnd();
    }

    // Mantiksal islemcileri gercek cekirdege gore toplar: her grup Mhz/Load dizilerindeki sira numaralari.
    // ids "CPU n" numaralaridir; ayni cekirdegin is parcaciklari pes pese gelir. En cok 8 grup (kart 8 kutu).
    public static List<int[]> CoreGroups(IList<int> ids, int perCore)
    {
        if (perCore < 1) perCore = 1;
        SortedDictionary<int, List<int>> byCore = new SortedDictionary<int, List<int>>();
        for (int i = 0; i < ids.Count; i++)
        {
            int core = ids[i] / perCore;
            List<int> members;
            if (!byCore.TryGetValue(core, out members)) byCore[core] = members = new List<int>();
            members.Add(i);
        }
        List<int[]> groups = new List<int[]>();
        foreach (List<int> members in byCore.Values)
            if (groups.Count < MaxCoreTiles) groups.Add(members.ToArray());
        return groups;
    }

    // Cekirdek cubuklarinin tam boyu: tavan varsa tavan, yoksa islemcinin gorulen en yuksek frekansi
    public static double BarScaleMhz(int capMhz, double seenMaxMhz, int baseMhz)
    {
        return capMhz > 0 ? capMhz : Math.Max(seenMaxMhz, baseMhz);
    }

    public static NowRow CpuBadge(int capMhz, bool unknown)
    {
        string text = unknown ? BadgeText.Unreadable : capMhz > 0 ? Lang.T("tavan ", "ceiling ") + Profile.Ghz1(capMhz) : BadgeText.NoLimit;
        return new NowRow { Value = text, Kind = BadgeKind.Neutral };
    }

    // { buyuk deger, yanindaki soluk yazi }
    public static string[] GpuPower(double powerW, int targetW, double limitW)
    {
        if (double.IsNaN(powerW) || powerW < 0) return new string[] { Unknown, "" };
        string aside = targetW > 0 ? "/ " + targetW + Lang.T(" W hedef", " W target")
                     : limitW > 0 ? "/ " + limitW.ToString("F0", tr) + Lang.T(" W en çok", " W max") : "";
        return new string[] { powerW.ToString("F0", tr) + " W", aside };
    }

    public static string Pcie(int gen, int width)
    {
        return gen > 0 ? "PCIe " + gen + " ×" + width : Unknown;
    }

    public static string Percent(int value)
    {
        return value >= 0 ? Lang.Pct(value) : Unknown;
    }

    // Depolama ve ag kartlarinda buyuk degerin sagindaki iki satir
    public static string DiskAside(double readBps, double writeBps)
    {
        return Lang.T("okuma ", "read ") + Fmt.Bytes(readBps) + "\n" + Lang.T("yazma ", "write ") + Fmt.Bytes(writeBps);
    }

    public static string NetAside(double upBps, double sessionDown, double sessionUp)
    {
        return "↑ " + Fmt.Bits(upBps) + "\n" + Lang.T("oturum ", "session ") + "↓" + Fmt.Total(sessionDown) + " ↑" + Fmt.Total(sessionUp);
    }

    // on: yonetici modu acik ve yetkili; rpm: HpFan.Read sonucu; noBios: HP BIOS arayuzu hic yok
    public static FanRead FanState(bool on, int[] rpm, bool noBios)
    {
        if (!on) return FanRead.Off;
        if (rpm != null && rpm.Length > 0) return FanRead.Ok;
        return noBios ? FanRead.Absent : FanRead.Failed;
    }

    // Islemci ve ekran karti kartinda fan yazisi: { soluk baslik, deger }; null = yazi gorunmez.
    // strong: deger yari kalin ve yazi renginde (sayi ya da "duruyor"), degilse soluk.
    public static string[] Fan(FanRead state, int[] rpm, int index, out bool strong)
    {
        strong = false;
        if (state == FanRead.Absent) return null;
        if (state == FanRead.Off) return new string[] { "fan", Lang.T("kapalı", "off") };
        if (state == FanRead.Failed) return new string[] { "fan", BadgeText.Unreadable };
        if (rpm == null || index >= rpm.Length) return null;
        strong = true;
        if (rpm[index] == 0) return new string[] { "fan", Lang.T("duruyor", "stopped") };
        return new string[] { "fan", rpm[index] + " RPM" };
    }

    // { buyuk deger, alt satir, sag ust, sag alt }
    public static string[] Fps(FpsSample f)
    {
        if (f.Process.Length == 0) return new string[] { Unknown, Lang.T("oyun yok", "no game"), "", "" };
        string big = f.FrameMs > 0 ? f.FrameMs.ToString("F1", tr) + " ms" : Unknown;
        bool worst = f.WorstMs > 0;
        return new string[] { big, f.Process, worst ? Lang.T("en kötü kare", "worst frame") : "", worst ? f.WorstMs.ToString("F1", tr) + " ms" : "" };
    }
}
