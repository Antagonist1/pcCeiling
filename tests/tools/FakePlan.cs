using System;
using System.Collections.Generic;

// Deneme araclari gercek guc planina dokunmasin: kartin okuma/yazmasi bellekteki sahte plana gider.
// Form kurulmadan ONCE Install cagrilir.
static class FakePlan
{
    public static readonly uint[] Cap = { 0, 0 }, Boost = { 2, 2 }, Percent = { 100, 100 };   // [sarj, pil]
    public static Guid Overlay = Guid.Empty;
    public static readonly List<string> Writes = new List<string>();   // "tavan/boost/yuzde/ac|dc"

    public static void Install()
    {
        PowerLimit.Reader = Read;
        PowerLimit.Writer = Write;
        PowerLimit.OverlayReader = delegate { return (Guid?)Overlay; };
        PowerLimit.OverlayWriter = delegate(Guid g) { Overlay = g; return true; };
    }

    static bool Read(string setting, out uint ac, out uint dc)
    {
        uint[] v = setting == PowerLimit.FreqMax ? Cap : setting == PowerLimit.BoostMode ? Boost : Percent;
        ac = v[0];
        dc = v[1];
        return true;
    }

    static string Write(int capMhz, int boost, int percent, bool ac, bool dc)
    {
        Writes.Add(capMhz + "/" + boost + "/" + percent + "/" + (ac ? "ac" : "") + (dc ? "dc" : ""));
        Store(Cap, capMhz, ac, dc);
        Store(Boost, boost, ac, dc);
        Store(Percent, percent, ac, dc);
        return null;
    }

    static void Store(uint[] v, int value, bool ac, bool dc)
    {
        if (value < 0) return;
        if (ac) v[0] = (uint)value;
        if (dc) v[1] = (uint)value;
    }
}
