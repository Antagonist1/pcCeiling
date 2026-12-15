using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// Sistem izleyici: ana pencerenin ust menusunden acilan ikinci sayfa.
// Islemci, NVIDIA ekran karti, anlik FPS (Fps.cs) ve en cok islemci kullananlar.
// Veriler yalnizca sayfa acikken okunur
// (NVML sorgusu uykudaki ekran kartini uyandirir, pil tuketir).

// ---- NVIDIA (NVML) --------------------------------------------------------
//
// nvml.dll surucuyle gelir (System32). nvidia-smi de bunu kullanir; ayri surec acmaz,
// yonetici gerekmez. Bir deger desteklenmiyorsa ilgili alan -1 kalir.

class GpuSample
{
    public string Name = "";
    public int ClockMhz = -1, MaxClockMhz = -1, MemClockMhz = -1;
    public int TempC = -1;
    public double PowerW = -1, LimitW = -1;
    public int Util = -1, EncUtil = -1, DecUtil = -1;
    public int PcieGen = -1, PcieWidth = -1;
    public long VramUsedMb = -1, VramTotalMb = -1;
}

static class NvGpu
{
    const int Success = 0;
    const int ErrorUninitialized = 1, ErrorNotSupported = 3;
    const int ClockGraphics = 0, ClockMem = 2;

    [StructLayout(LayoutKind.Sequential)]
    struct Utilization { public uint Gpu; public uint Memory; }

    [StructLayout(LayoutKind.Sequential)]
    struct Memory { public ulong Total; public ulong Free; public ulong Used; }

    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlShutdown();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCount_v2(out uint count);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
    [DllImport("nvml.dll", CharSet = CharSet.Ansi)] static extern int nvmlDeviceGetName(IntPtr device, StringBuilder name, uint length);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr device, int type, out uint mhz);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxClockInfo(IntPtr device, int type, out uint mhz);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint celsius);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliwatts);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr device, out uint milliwatts);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out Utilization util);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out Memory mem);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetEncoderUtilization(IntPtr device, out uint util, out uint samplingUs);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetDecoderUtilization(IntPtr device, out uint util, out uint samplingUs);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrPcieLinkGeneration(IntPtr device, out uint gen);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr device, out uint width);
    [DllImport("nvml.dll")] static extern int nvmlDeviceSetGpuLockedClocks(IntPtr device, uint minMHz, uint maxMHz);
    [DllImport("nvml.dll")] static extern int nvmlDeviceResetGpuLockedClocks(IntPtr device);

    static IntPtr device;
    static string name = "";
    static int users;   // izleyici sayfasi ve GPU siniri ayni baglantiyi paylasir

    // Hata yoksa null, varsa kullaniciya gosterilecek neden.
    // Basarili her Open icin bir Close cagrilmali; basarisizsa cagrilmaz.
    public static string Open()
    {
        if (users > 0)
        {
            users++;
            return null;
        }
        try
        {
            if (nvmlInit_v2() != Success) return Lang.T("NVIDIA sürücüsü başlatılamadı", "Couldn't start the NVIDIA driver");
            users = 1;
            uint count;
            if (nvmlDeviceGetCount_v2(out count) != Success || count == 0) return Fail(Lang.T("NVIDIA ekran kartı bulunamadı", "No NVIDIA GPU found"));
            if (nvmlDeviceGetHandleByIndex_v2(0, out device) != Success) return Fail(Lang.T("NVIDIA ekran kartına erişilemedi", "Couldn't access the NVIDIA GPU"));
            StringBuilder sb = new StringBuilder(96);
            name = nvmlDeviceGetName(device, sb, 96) == Success ? sb.ToString() : "NVIDIA";
            return null;
        }
        catch (DllNotFoundException)
        {
            return Lang.T("NVIDIA ekran kartı yok\nnvml.dll bulunamadı", "No NVIDIA GPU\nnvml.dll not found");
        }
        catch (Exception ex)
        {
            return Fail(ex.Message);
        }
    }

    static string Fail(string reason)
    {
        Close();
        return reason;
    }

    public static void Close()
    {
        if (users == 0 || --users > 0) return;
        try
        {
            nvmlShutdown();
        }
        catch (Exception)
        {
        }
        device = IntPtr.Zero;
    }

    // Cekirdek frekansi kilidi (yonetici gerekir). Bilgisayar yeniden baslayana kadar kalir.
    // Donus: NVML hata kodu; 0 basarili, 3 desteklenmiyor, 4 yetki yok.
    public static int SetLockedClocks(int minMhz, int maxMhz)
    {
        if (device == IntPtr.Zero) return ErrorUninitialized;
        try
        {
            return nvmlDeviceSetGpuLockedClocks(device, (uint)minMhz, (uint)maxMhz);
        }
        catch (EntryPointNotFoundException)
        {
            return ErrorNotSupported;   // eski surucu
        }
    }

    public static int ResetLockedClocks()
    {
        if (device == IntPtr.Zero) return ErrorUninitialized;
        try
        {
            return nvmlDeviceResetGpuLockedClocks(device);
        }
        catch (EntryPointNotFoundException)
        {
            return ErrorNotSupported;
        }
    }

    public static GpuSample Read()
    {
        GpuSample s = new GpuSample();
        s.Name = name;
        if (device == IntPtr.Zero) return s;
        try
        {
            uint v;
            if (nvmlDeviceGetClockInfo(device, ClockGraphics, out v) == Success) s.ClockMhz = (int)v;
            if (nvmlDeviceGetMaxClockInfo(device, ClockGraphics, out v) == Success) s.MaxClockMhz = (int)v;
            if (nvmlDeviceGetClockInfo(device, ClockMem, out v) == Success) s.MemClockMhz = (int)v;
            if (nvmlDeviceGetTemperature(device, 0, out v) == Success) s.TempC = (int)v;
            if (nvmlDeviceGetEnforcedPowerLimit(device, out v) == Success) s.LimitW = v / 1000.0;
            if (nvmlDeviceGetPowerUsage(device, out v) == Success)
            {
                s.PowerW = SanePower(v / 1000.0, s.LimitW, lastPowerW);
                lastPowerW = s.PowerW;
            }

            Utilization u;
            if (nvmlDeviceGetUtilizationRates(device, out u) == Success) s.Util = (int)u.Gpu;

            uint period;
            if (nvmlDeviceGetEncoderUtilization(device, out v, out period) == Success) s.EncUtil = (int)v;
            if (nvmlDeviceGetDecoderUtilization(device, out v, out period) == Success) s.DecUtil = (int)v;
            // PCIe hizi bostayken guc tasarrufu icin duser (or. 1.0), yuk gelince yukselir
            if (nvmlDeviceGetCurrPcieLinkGeneration(device, out v) == Success) s.PcieGen = (int)v;
            if (nvmlDeviceGetCurrPcieLinkWidth(device, out v) == Success) s.PcieWidth = (int)v;

            Memory m;
            if (nvmlDeviceGetMemoryInfo(device, out m) == Success)
            {
                s.VramUsedMb = (long)(m.Used / (1024 * 1024));
                s.VramTotalMb = (long)(m.Total / (1024 * 1024));
            }
        }
        catch (Exception)
        {
            // surucu gecici olarak yanit vermezse bu ornek bos kalir
        }
        return s;
    }

    static double lastPowerW = -1;

    // Surucu arada bir imkansiz guc degeri donduruyor (or. 80 W sinirli kartta 590 W).
    // Sinirin 1,5 katini asan okuma yok sayilir, son gecerli deger gosterilir
    // (hic yoksa -1: "bilinmiyor"). Sinir okunamadiysa 1000 W ust sinir kabul edilir.
    public static double SanePower(double watts, double limitW, double lastGood)
    {
        double max = limitW > 0 ? limitW * 1.5 : 1000;
        if (watts >= 0 && watts <= max) return watts;
        return lastGood;
    }
}

// ---- islemci ornekleyici ---------------------------------------------------

class CpuSampler : IDisposable
{
    readonly int baseMhz;
    readonly List<PerformanceCounter> perf = new List<PerformanceCounter>();
    readonly List<PerformanceCounter> time = new List<PerformanceCounter>();
    readonly List<PerformanceCounter> zones = new List<PerformanceCounter>();
    PerformanceCounter totalPerf, totalTime;

    public readonly List<int> Ids = new List<int>();   // "CPU n" numaralari
    public double[] Mhz = new double[0];
    public double[] Load = new double[0];
    public double AvgMhz, Usage, TempC = double.NaN;
    public bool UsageKnown;          // sayac okunamazsa Usage 0 kalir; serit onu "%0" diye yazmasin

    public CpuSampler(int baseMhz)
    {
        this.baseMhz = baseMhz;
        try
        {
            totalPerf = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total");
            totalTime = new PerformanceCounter("Processor Information", "% Processor Time", "_Total");

            PerformanceCounterCategory cat = new PerformanceCounterCategory("Processor Information");
            List<KeyValuePair<int, string>> found = new List<KeyValuePair<int, string>>();
            foreach (string inst in cat.GetInstanceNames())
            {
                Match m = Regex.Match(inst, @"^(\d+),(\d+)$");
                if (m.Success)
                    found.Add(new KeyValuePair<int, string>(
                        int.Parse(m.Groups[1].Value) * 64 + int.Parse(m.Groups[2].Value), inst));
            }
            found.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (KeyValuePair<int, string> f in found)
            {
                perf.Add(new PerformanceCounter("Processor Information", "% Processor Performance", f.Value));
                time.Add(new PerformanceCounter("Processor Information", "% Processor Time", f.Value));
                Ids.Add(f.Key);
            }
        }
        catch (Exception)
        {
        }

        // ACPI termal bolgeleri: bos (0 K) ya da sabit sahte olabilir; en yuksek gecerli deger alinir.
        try
        {
            PerformanceCounterCategory tz = new PerformanceCounterCategory("Thermal Zone Information");
            foreach (string inst in tz.GetInstanceNames())
                zones.Add(new PerformanceCounter("Thermal Zone Information", "High Precision Temperature", inst));
        }
        catch (Exception)
        {
        }

        Mhz = new double[perf.Count];
        Load = new double[perf.Count];
        Sample();   // oran sayaclari ilk okumada 0 verir
    }

    public void Sample()
    {
        try
        {
            if (totalPerf != null) AvgMhz = baseMhz * totalPerf.NextValue() / 100.0;
            if (totalTime != null) { Usage = totalTime.NextValue(); UsageKnown = true; }
            for (int i = 0; i < perf.Count; i++)
            {
                Mhz[i] = baseMhz * perf[i].NextValue() / 100.0;
                Load[i] = Math.Max(0, Math.Min(100, time[i].NextValue()));
            }
        }
        catch (Exception)
        {
        }

        double best = double.NaN;
        foreach (PerformanceCounter z in zones)
        {
            try
            {
                double t = z.NextValue() / 10.0 - 273.15;   // onda bir Kelvin
                if (t > 5 && t < 125 && (double.IsNaN(best) || t > best)) best = t;
            }
            catch (Exception)
            {
            }
        }
        TempC = best;
    }

    public void Dispose()
    {
        foreach (PerformanceCounter c in perf) c.Dispose();
        foreach (PerformanceCounter c in time) c.Dispose();
        foreach (PerformanceCounter c in zones) c.Dispose();
        if (totalPerf != null) totalPerf.Dispose();
        if (totalTime != null) totalTime.Dispose();
    }
}

// ---- en cok islemci kullanan uygulamalar ----------------------------------
//
// Iki ornek arasindaki islemci suresi farki / (gecen sure x mantiksal cekirdek).
// Ayni ada sahip surecler (or. tarayici sekmeleri) toplanir.

class ProcessTop
{
    readonly Dictionary<int, TimeSpan> last = new Dictionary<int, TimeSpan>();
    readonly Stopwatch clock = Stopwatch.StartNew();
    double lastSeconds;

    public List<KeyValuePair<string, double>> Sample(int count)
    {
        double now = clock.Elapsed.TotalSeconds;
        double span = now - lastSeconds;
        lastSeconds = now;

        Dictionary<int, TimeSpan> current = new Dictionary<int, TimeSpan>();
        Dictionary<string, double> byName = new Dictionary<string, double>();
        foreach (Process p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == 0) continue;   // Idle
                TimeSpan cpu = p.TotalProcessorTime;
                current[p.Id] = cpu;
                TimeSpan prev;
                if (span > 0 && last.TryGetValue(p.Id, out prev))
                {
                    double pct = (cpu - prev).TotalSeconds / (span * Environment.ProcessorCount) * 100.0;
                    double sum;
                    byName.TryGetValue(p.ProcessName, out sum);
                    byName[p.ProcessName] = sum + Math.Max(0, pct);
                }
            }
            catch (Exception)
            {
                // korumali surecler (erisim yok) atlanir
            }
            finally
            {
                p.Dispose();
            }
        }
        last.Clear();
        foreach (KeyValuePair<int, TimeSpan> kv in current) last[kv.Key] = kv.Value;

        List<KeyValuePair<string, double>> list = new List<KeyValuePair<string, double>>(byName);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        if (list.Count > count) list.RemoveRange(count, list.Count - count);
        return list;
    }
}

// ---- cizim kontrolleri -----------------------------------------------------

// Kayan gosterim (cubuk ve grafikler): veri saniyede bir gelir, gosterim her animasyon karesinde
// (20/sn) hedefe biraz yaklasir; ziplamak yerine kayarak degisir.
class Smooth
{
    const double Rate = 0.25;   // kare basina kalan farkin orani (20 kare/sn ile ~0,4 sn.de %90)
    public double Value, Target;
    bool started;

    public void Set(double target)
    {
        Target = target;
        if (!started)
        {
            Value = target;   // ilk deger animasyonsuz
            started = true;
        }
    }

    // Bir animasyon adimi; deger degistiyse true
    public bool Step()
    {
        double d = Target - Value;
        if (d == 0) return false;
        // Gorunur fark kalmayinca dur (gereksiz yeniden cizim olmasin)
        if (Math.Abs(d) < Math.Max(0.01, Math.Abs(Target) * 0.002)) Value = Target;
        else Value += d * Rate;
        return true;
    }
}

// Kucuk kutu (cekirdekler ve ekran kartinin dort degeri): ustte soluk baslik, altinda kalin deger ve
// yaninda kucuk soluk birim, istenirse en altta ince cubuklar (kayarak).
class MiniTile : Control
{
    const int Pad = 4, UnitGap = 3, MaxBars = 2;
    const TextFormatFlags One = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
    static readonly Font small = new Font("Segoe UI", 8f), bold = new Font("Segoe UI", 9f, FontStyle.Bold);

    public string Title = "", Value = "", Unit = "";
    public bool Hot;   // cerceve ve deger marka renginde
    readonly Smooth[] bars = { new Smooth(), new Smooth() };
    int barCount;
    string drawn = "";

    public MiniTile()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    // 0-1 arasi oranlar, en cok iki cubuk
    public void SetBars(params double[] fractions)
    {
        barCount = Math.Min(MaxBars, fractions.Length);
        for (int i = 0; i < barCount; i++) bars[i].Set(Math.Max(0, Math.Min(1, fractions[i])));
    }

    // Cubuklar kayar; yazilar degistiyse de burada yeniden cizilir
    public void Animate()
    {
        bool changed = false;
        for (int i = 0; i < barCount; i++) changed |= bars[i].Step();
        string now = Title + "|" + Value + "|" + Unit + "|" + Hot + "|" + barCount;
        if (!changed && now == drawn) return;
        drawn = now;
        Invalidate();
    }

    static int WidthOf(string text, Font f)
    {
        return text.Length == 0 ? 0 : TextRenderer.MeasureText(text, f, new Size(1000, 100), One).Width;
    }

    // Baslik ve deger (birimiyle) kutuya kesilmeden siger mi
    public bool TextFits()
    {
        int unit = WidthOf(Unit, small);
        return WidthOf(Title, small) <= Width - 2 * Pad && WidthOf(Value, bold) + (unit > 0 ? UnitGap + unit : 0) <= Width - 2 * Pad;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Tile);
        using (Pen border = new Pen(Hot ? Theme.Accent : Theme.Border))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        const TextFormatFlags cut = One | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g, Title, small, new Rectangle(Pad, 5, Width - 2 * Pad, 16), Theme.Muted, cut);
        int vw = Math.Min(WidthOf(Value, bold), Width - 2 * Pad);
        TextRenderer.DrawText(g, Value, bold, new Rectangle(Pad, 22, vw, 20), Hot ? Theme.Accent : Theme.Text, cut);
        int x = Pad + vw + UnitGap;
        if (Unit.Length > 0 && x < Width - Pad)
            TextRenderer.DrawText(g, Unit, small, new Rectangle(x, 25, Width - Pad - x, 16), Theme.Muted, cut);

        float w = Width - 2 * Pad;
        using (Brush track = new SolidBrush(Theme.Track))
        using (Brush fill = new SolidBrush(Theme.Accent))
            for (int i = 0; i < barCount; i++)
            {
                int y = Height - 8 - (barCount - 1 - i) * 6;
                g.FillRectangle(track, Pad, y, w, 3);
                g.FillRectangle(fill, Pad, y, (float)(w * bars[i].Value), 3);
            }
    }
}

// Tek ince oran cubugu (ekran kartinda buyuk degerin altinda)
class ThinBar : Control
{
    public Color BarColor = Theme.Accent;
    readonly Smooth fraction = new Smooth();
    Color drawn;

    public ThinBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void Set(double frac)
    {
        fraction.Set(Math.Max(0, Math.Min(1, frac)));
    }

    public void Animate()
    {
        if (!fraction.Step() && drawn == BarColor) return;
        drawn = BarColor;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Track);
        using (Brush fill = new SolidBrush(BarColor))
            e.Graphics.FillRectangle(fill, 0, 0, (float)(Width * fraction.Value), Height);
    }
}

// Baslik + sagda deger (dogrudan) + altta oran cubugu (kayarak)
class BarRow : Control
{
    public string Title = "";
    public Func<double, string> Format;
    readonly Smooth fraction = new Smooth();
    double value;
    bool known;

    public BarRow()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
    }

    // v < 0: deger yok ("—")
    public void Set(double v, double frac)
    {
        bool k = v >= 0;
        if (k != known)
        {
            known = k;
            Invalidate();
        }
        if (!k) return;
        if (v != value)
        {
            value = v;
            Invalidate();
        }
        fraction.Set(Math.Max(0, Math.Min(1, frac)));
    }

    public void Animate()
    {
        if (fraction.Step()) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        string text = known && Format != null ? Format(value) : "—";
        using (Brush muted = new SolidBrush(Theme.Muted))
        using (Brush brush = new SolidBrush(Theme.Text))
        using (Font bold = new Font(Font, FontStyle.Bold))
        {
            g.DrawString(Title, Font, muted, 0, 0);
            SizeF vs = g.MeasureString(text, bold);
            g.DrawString(text, bold, brush, Width - vs.Width, 0);
        }
        float y = Height - 10;
        using (Brush track = new SolidBrush(Theme.Track))
            g.FillRectangle(track, 0, y, Width, 6);
        if (!known) return;
        using (Brush fill = new SolidBrush(Theme.Accent))
            g.FillRectangle(fill, 0, y, (float)(Width * fraction.Value), 6);
    }
}

// Ad + yuzde satirlari (en cok kullananlar listesi); iki sutunda satirlar sutun sutun dizilir
class TopList : Control
{
    const int RowHeight = 25, ColumnGap = 28;
    public int Columns = 1;
    readonly List<string> names = new List<string>();
    readonly Dictionary<string, Smooth> values = new Dictionary<string, Smooth>();

    public TopList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
    }

    public void Set(List<KeyValuePair<string, double>> items)
    {
        names.Clear();
        foreach (KeyValuePair<string, double> kv in items)
        {
            names.Add(kv.Key);
            Smooth s;
            if (!values.TryGetValue(kv.Key, out s))
            {
                s = new Smooth();
                values[kv.Key] = s;
            }
            s.Set(kv.Value);
        }
        // Listeden cikanlar unutulur
        List<string> gone = new List<string>();
        foreach (string n in values.Keys) if (!names.Contains(n)) gone.Add(n);
        foreach (string n in gone) values.Remove(n);
        Invalidate();
    }

    public void Animate()
    {
        bool changed = false;
        foreach (Smooth s in values.Values) changed |= s.Step();
        if (changed) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        const TextFormatFlags one = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        using (Font bold = new Font(Font, FontStyle.Bold))
        using (Brush track = new SolidBrush(Theme.Track))
        using (Brush fill = new SolidBrush(Theme.Accent))
        {
            if (names.Count == 0)
            {
                TextRenderer.DrawText(g, Lang.T("ölçülüyor…", "measuring…"), Font, Point.Empty, Theme.Muted, one);
                return;
            }
            // Cubuk olcegi: en yogun uygulamaya gore (kucuk degerler de gorunsun)
            double top = 1;
            foreach (Smooth s in values.Values) top = Math.Max(top, s.Value);
            int perColumn = (names.Count + Columns - 1) / Columns;
            int width = (Width - (Columns - 1) * ColumnGap) / Columns;
            for (int i = 0; i < names.Count; i++)
            {
                Smooth v = values[names[i]];
                int x = i / perColumn * (width + ColumnGap), y = i % perColumn * RowHeight;
                string value = Lang.Pct(v.Target.ToString("F1", Lang.Culture));   // sayi dogrudan, cubuk kayarak
                int vw = TextRenderer.MeasureText(value, bold, new Size(1000, 100), one).Width;
                TextRenderer.DrawText(g, names[i], Font, new Rectangle(x, y, width - vw - 8, 17), Theme.Text, one | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, value, bold, new Point(x + width - vw, y), Theme.Text, one);
                g.FillRectangle(track, x, y + 19, width, 3);
                g.FillRectangle(fill, x, y + 19, (float)(width * v.Value / top), 3);
            }
        }
    }
}

// Gecmis grafigi (son 120 ornek). Varsayilan 0-100; AutoMax ile olcek en yuksek degere uyar (FPS, hizlar).
// Kayan cizim: ornekler arasinda grafik surekli sola akar, sag uctaki "bas" noktasi yeni
// degere yumusakca yaklasir; saniyede bir sicrama olmaz.
// Iki seri olabilir (or. indirme/yukleme): ilki dolgulu, ikincisi yalnizca cizgi.
class Sparkline : Control
{
    public const int MaxSamples = 120;
    public double IntervalMs = 1000;   // veri araligi (Ayarlar > Yenileme)

    // Seri basina: sabitlenmis ornekler + sag uctaki canli nokta
    readonly List<double>[] values;
    readonly Smooth[] heads;
    readonly Stopwatch since = new Stopwatch();
    bool hasHead;
    float drawnShift = -1;

    public Color LineColor = Theme.Accent, LineColor2 = Theme.Core;
    public bool AutoMax;
    public double FixedMax;       // sabit olcek (0 = yok)
    public double RefLine = -1;   // kesikli hedef cizgisi (-1 = yok)
    public string Legend1, Legend2;   // iki serili grafikte sol ustte renkli gosterge

    // Grafigin tepe degeri. Sabit olcekte tepe onu asarsa olcek biraz buyur (Dynamic Boost'ta
    // sinirin ustu kirpilmasin); sabit yoksa AutoMax veriye uyar, o da yoksa 0-100.
    public static double ScaleMax(double peak, bool autoMax, double fixedMax)
    {
        if (fixedMax > 0) return Math.Max(fixedMax, peak * 1.05);
        return autoMax ? Math.Max(1e-9, peak) * 1.15 : 100;
    }

    public Sparkline() : this(1)
    {
    }

    public Sparkline(int series)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        values = new List<double>[series];
        heads = new Smooth[series];
        for (int i = 0; i < series; i++)
        {
            values[i] = new List<double>();
            heads[i] = new Smooth();
        }
    }

    public void Add(double v)
    {
        Add(new double[] { v });
    }

    public void Add(double a, double b)
    {
        Add(new double[] { a, b });
    }

    void Add(double[] v)
    {
        for (int i = 0; i < values.Length && i < v.Length; i++)
        {
            double x = AutoMax || FixedMax > 0 ? Math.Max(0, v[i]) : Math.Max(0, Math.Min(100, v[i]));
            // Bas noktasinin hedefi sabitlenir; o an sag uctaki konumuna yerlesir (kesintisiz)
            if (hasHead) values[i].Add(heads[i].Target);
            heads[i].Set(x);
            if (values[i].Count > MaxSamples) values[i].RemoveAt(0);
        }
        hasHead = true;
        since.Restart();
    }

    // Bas noktasi degistiyse ya da kayma en az yarim piksel ilerlediyse yeniden ciz
    public void Animate()
    {
        if (!hasHead) return;
        bool moved = false;
        foreach (Smooth h in heads) moved |= h.Step();
        if (moved || Math.Abs(CurrentShift() - drawnShift) >= 0.5f) Invalidate();
    }

    float CurrentShift()
    {
        float dx = (float)(Width - 1) / (MaxSamples - 1);
        return (float)(dx * Math.Min(1.0, since.ElapsedMilliseconds / IntervalMs));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = new Rectangle(0, 2, Width - 1, Height - 4);

        using (Pen grid = new Pen(Theme.Grid))
        {
            g.DrawLine(grid, r.Left, r.Top + r.Height / 2, r.Right, r.Top + r.Height / 2);
            g.DrawRectangle(grid, r);
        }
        double peak = Math.Max(0, RefLine);   // hedef cizgisi olcegin disinda kalmasin
        for (int s = 0; s < values.Length; s++)
        {
            peak = Math.Max(peak, heads[s].Value);
            foreach (double v in values[s]) if (v > peak) peak = v;
        }
        double max = ScaleMax(peak, AutoMax, FixedMax);
        if (RefLine >= 0)
        {
            float y = r.Bottom - (float)(RefLine / max * r.Height);
            using (Pen p = new Pen(Theme.Cap, 1.5f))
            {
                p.DashStyle = DashStyle.Dash;
                g.DrawLine(p, r.Left, y, r.Right, y);
            }
        }
        if (values[0].Count < 1) return;

        float shift = CurrentShift();
        drawnShift = shift;
        g.SetClip(r);
        // Ikinci seri once (arkada), birinci seri dolgulu one
        for (int s = values.Length - 1; s >= 0; s--)
            DrawSeries(g, r, values[s], heads[s].Value, max, shift, s == 0 ? LineColor : LineColor2, s == 0);
        g.ResetClip();
        DrawLegend(g);
    }

    void DrawLegend(Graphics g)
    {
        if (Legend1 == null) return;
        float x = 6;
        string[] labels = { Legend1, Legend2 };
        Color[] colors = { LineColor, LineColor2 };
        using (Brush bg = new SolidBrush(Color.FromArgb(220, BackColor)))
        using (Brush muted = new SolidBrush(Theme.Muted))
        {
            for (int i = 0; i < labels.Length && labels[i] != null; i++)
            {
                SizeF sz = g.MeasureString(labels[i], Font);
                g.FillRectangle(bg, x - 2, 4, sz.Width + 18, sz.Height);
                using (Pen p = new Pen(colors[i], 2f)) g.DrawLine(p, x, 4 + sz.Height / 2, x + 10, 4 + sz.Height / 2);
                g.DrawString(labels[i], Font, muted, x + 13, 4);
                x += sz.Width + 22;
            }
        }
    }

    static void DrawSeries(Graphics g, Rectangle r, List<double> vals, double head, double max, float shift, Color color, bool fill)
    {
        float dx = (float)r.Width / (MaxSamples - 1);
        PointF[] pts = new PointF[vals.Count + 1];
        for (int i = 0; i < vals.Count; i++)
            pts[i] = new PointF(r.Right - shift - (vals.Count - 1 - i) * dx,
                                r.Bottom - (float)(vals[i] / max * r.Height));
        pts[vals.Count] = new PointF(r.Right, r.Bottom - (float)(head / max * r.Height));
        if (pts.Length < 2) return;

        if (fill)
        {
            using (GraphicsPath area = new GraphicsPath())
            {
                area.AddLine(pts[0].X, r.Bottom, pts[0].X, pts[0].Y);
                area.AddLines(pts);
                area.AddLine(pts[pts.Length - 1].X, pts[pts.Length - 1].Y, pts[pts.Length - 1].X, r.Bottom);
                area.CloseFigure();
                using (Brush b = new SolidBrush(Color.FromArgb(40, color)))
                    g.FillPath(b, area);
            }
        }
        using (Pen line = new Pen(color, 1.5f))
            g.DrawLines(line, pts);
    }
}

// ---- sayfa ------------------------------------------------------------------
//
// Ana pencerenin ikinci sayfasi (ayri pencere degil; gorev cubugunda tek pencere kalsin).
// Sayfa gorunur oldugunda Start, gizlenince Stop cagrilir: okuma yalnizca sayfa acikken yapilir.
// Kart yerleri ortak izgaradan (Layout.cs, PageGrid); sutun sayisini ana pencere secer.
// Ustte ozet seridi; altinda uc tip kart:
//   tip 1 (islemci, ekran karti): baslik + rozet, alt satir, buyuk deger, ayrinti blogu, kullanim grafigi
//   tip 2 (fps, depolama, ag): alt satir, buyuk deger + sagda iki satir, grafik
//   tip 3 (en cok kullananlar): iki sutunlu liste
// Ayni tipteki kartlarin grafigi ayni y'de baslar ve ayni boydadir. Yazilar MonitorText.cs'te.
// Veri saniyede bir okunur. Sayilar dogrudan yazilir; cubuk ve grafikler ayri bir
// zamanlayiciyla (20/sn) kayarak guncellenir.

class MonitorPanel : Panel
{
    public static Func<string> OpenGpu = NvGpu.Open;   // surucu yokken sayfayi sinayan deneme degistirir
    public const int RightWidth = 150;                 // akis kartinda sagdaki iki satirin eni
    const int Type1GraphTop = 258, Type2GraphTop = 123;
    const int BigTop = 51, BigHeight = 37;             // buyuk deger (20 pt)
    static CultureInfo tr { get { return Lang.Culture; } }   // gorunen sayi bicimi (dile gore)

    LayoutMode columns = LayoutMode.Wide;
    Card cpuCard, topCard, gpuCard, fpsCard, diskCard, netCard;
    public readonly SummaryStrip Strip = new SummaryStrip();

    public void Arrange(LayoutMode cols)
    {
        columns = cols;
        PlaceCards();
    }

    // Yuva sirasi PageGrid'de
    void PlaceCards()
    {
        Strip.Arrange(columns);
        PageGrid.Arrange(this, new Control[] { Strip, cpuCard, gpuCard, fpsCard, diskCard, netCard, topCard }, PageGrid.Slots(PageKind.Monitor, columns));
        if (cpuCard != null) FitCpu(cpuCard);
        if (gpuCard != null) FitGpu(gpuCard);
        if (fpsCard != null) FitFps(fpsCard);
        if (diskCard != null) FitFlow(diskCard, lblDiskBig, lblDiskBigNote, lblDiskRight, diskGraphTitle, diskHistory);
        if (netCard != null) FitFlow(netCard, lblNetBig, lblNetBigNote, lblNetRight, netGraphTitle, netHistory);
        if (topCard != null) topList.SetBounds(12, 36, topCard.Width - 24, Math.Max(40, topCard.Height - 36 - 8));
    }

    readonly CpuInfo cpu;
    readonly Timer timer, anim;
    readonly ToolTip tips = new ToolTip();
    readonly FrameCounter frames = new FrameCounter();
    readonly ProcessTop top = new ProcessTop();
    CpuSampler sampler;
    string gpuError, fpsError;
    bool built, running;

    // Program'dan gelen sinirlar (SetLimits)
    NowState gpuState = new NowState();
    int cpuCap;
    bool cpuCapUnknown = true;

    // Islemci
    Badge cpuBadge;
    Label lblCpuSub, lblCpuBig, lblCpuBigNote, cpuHistTitle;
    readonly List<MiniTile> tiles = new List<MiniTile>();
    List<int[]> coreGroups;
    Sparkline cpuHistory;
    TopList topList;
    Label lblCpuFanCap, lblCpuFan;
    int fastest = -1;            // en hizli cekirdek (coreGroups sirasi)
    double seenMaxMhz;

    // Ekran karti
    Badge gpuBadge;              // null: kart surucusuz kuruldu
    Label lblGpuName, lblGpuBig, lblGpuBigNote, gpuHistTitle;
    Label lblGpuFanCap, lblGpuFan;
    Font fanBold;
    ThinBar gpuPowerBar;
    BarRow rowClock, rowVram;
    readonly List<MiniTile> gpuTiles = new List<MiniTile>();
    Sparkline gpuHistory;
    int gpuMaxClock;
    long gpuVramTotalMb;

    // FPS
    Label lblFpsSub, lblFpsBig, lblFpsBigNote, lblFpsRight, fpsGraphTitle, fpsEmpty;
    Sparkline fpsHistory;

    // Bellek (seritte) / depolama / ag
    MemSampler mem;
    DiskSampler disk;
    NetSampler net;
    Label lblDiskSub, lblDiskBig, lblDiskBigNote, lblDiskRight, diskGraphTitle;
    Label lblNetSub, lblNetBig, lblNetBigNote, lblNetRight, netGraphTitle;
    Sparkline diskHistory, netHistory;

    public MonitorPanel(CpuInfo cpu)
    {
        this.cpu = cpu;
        BackColor = Theme.Back;
        Size = PageGrid.SizeFor(columns);
        Controls.Add(Strip);

        timer = new Timer();
        timer.Interval = 1000;
        timer.Tick += delegate { Tick(); };

        anim = new Timer();
        anim.Interval = 50;
        anim.Tick += delegate { Animate(); };
    }

    // Program her UpdateNow'da cagirir: o anki guc kaynaginda uygulanan islemci tavani ve ekran karti durumu
    public void SetLimits(NowState st, int cpuCapMhz, bool capUnknown)
    {
        gpuState = st;
        cpuCap = cpuCapMhz;
        cpuCapUnknown = capUnknown;
        if (cpuBadge != null) SetBadge(cpuBadge, MonitorText.CpuBadge(cpuCap, cpuCapUnknown));
        ShowCpuFan();
        ShowGpuFan();
    }

    public void Start()
    {
        if (running) return;
        running = true;
        if (sampler == null) sampler = new CpuSampler(cpu.BaseMhz);
        if (mem == null)
        {
            mem = new MemSampler();
            if (mem.Description.Length > 0) tips.SetToolTip(Strip.MemBox, "RAM  ·  " + mem.Description);
        }
        if (disk == null) disk = new DiskSampler(Elevation.IsElevated());
        if (net == null) net = new NetSampler();
        gpuError = OpenGpu();
        fpsError = frames.Start();

        // Kartlar ilk acilista kurulur (GPU karti, surucunun acilip acilmadigina gore)
        if (!built)
        {
            built = true;
            BuildCpuCard();
            BuildTopCard();
            BuildGpuCard();
            BuildFpsCard();
            BuildDiskCard();
            BuildNetCard();
            PlaceCards();
        }
        if (gpuError != null) Strip.SetGpu(false, 0, 0, 0);
        Tick();
        timer.Start();
        anim.Start();
    }

    public void Stop()
    {
        if (!running) return;
        running = false;
        timer.Stop();
        anim.Stop();
        if (gpuError == null) NvGpu.Close();   // acilamadiysa baskasinin baglantisini kapatma
        frames.Stop();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Stop();
            timer.Dispose();
            anim.Dispose();
            tips.Dispose();
            if (sampler != null) sampler.Dispose();
            if (disk != null) disk.Dispose();
            if (net != null) net.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---- ortak parcalar ----

    static Label AddLabel(Control parent, string text, int x, int y, int w, int h)
    {
        Label l = new Label();
        l.UseMnemonic = false;
        l.Text = text;
        l.ForeColor = Theme.Text;
        l.SetBounds(x, y, w, h);
        parent.Controls.Add(l);
        return l;
    }

    static Label AddMuted(Control parent, string text, int x, int y, int w, int h)
    {
        Label l = AddLabel(parent, text, x, y, w, h);
        l.ForeColor = Theme.Muted;
        return l;
    }

    // Konum ve boy PlaceCards'ta (PageGrid yuvasi) verilir; kart ici Fit* ile yerlesir.
    // Alt satir tek satirdir, sigmayan sonu "..." ile kesilir.
    Card AddCard(string title, string subtitle, out Label sub, int titleWidth)
    {
        Card c = new Card();
        c.Width = PageGrid.Width;
        Controls.Add(c);
        AddLabel(c, title, 12, 10, titleWidth, 20).Font = new Font(Font, FontStyle.Bold);
        sub = AddMuted(c, subtitle, 12, 32, 338, 18);
        sub.AutoEllipsis = true;
        return c;
    }

    Card AddCard(string title, string subtitle, out Label sub)
    {
        return AddCard(title, subtitle, out sub, 100);
    }

    // Basligin saginda durum rozeti
    Card AddCard(string title, string subtitle, out Label sub, out Badge badge)
    {
        Card c = AddCard(title, subtitle, out sub);
        badge = new Badge();
        badge.Top = 10;
        c.Controls.Add(badge);
        return c;
    }

    static void SetBadge(Badge b, NowRow r)
    {
        BadgeKind kind = r.Kind ?? BadgeKind.Neutral;
        if (b.Kind != kind) b.Kind = kind;
        if (b.Text != r.Value) b.Text = r.Value;
        b.Left = b.Parent.Width - 12 - b.Width;
    }

    Label AddBig(Control parent)
    {
        Label l = AddLabel(parent, "", 10, BigTop, 100, BigHeight);
        l.Font = new Font(Font.FontFamily, 20f, FontStyle.Bold);
        l.ForeColor = Theme.Accent;
        return l;
    }

    // Soluk ek buyuk degerin hemen saginda, sagdaki satirlara (yoksa kart kenarina) kadar
    static void PlaceNote(Label big, Label note, Label right)
    {
        note.Left = big.Right;
        note.Width = Math.Max(0, (right != null ? right.Left : note.Parent.Width - 12) - note.Left);
    }

    // Buyuk deger yazisi kadar genistir
    static void SetBig(Label big, Label note, string value, string noteText, Label right)
    {
        if (big.Text != value)
        {
            big.Text = value;
            big.Width = TextRenderer.MeasureText(value, big.Font).Width + 2;
        }
        SetText(note, noteText);
        PlaceNote(big, note, right);
        // Soluk ek yazi kalan yere sigmiyorsa iki satira kirilmaz, hic gosterilmez (asil bilgi buyuk degerdir)
        if (noteText.Length > 0 && TextRenderer.MeasureText(noteText, note.Font).Width + 4 > note.Width) SetText(note, "");
    }

    BarRow AddRow(Control parent, string title, int y, Func<double, string> format)
    {
        BarRow r = new BarRow();
        r.Font = Font;
        r.Title = title;
        r.Format = format;
        r.SetBounds(12, y, 338, 38);
        parent.Controls.Add(r);
        return r;
    }

    static MiniTile AddTile(Control parent, string title, int x, int y, int height)
    {
        MiniTile t = new MiniTile();
        t.Title = title;
        t.SetBounds(x, y, 80, height);
        parent.Controls.Add(t);
        return t;
    }

    Sparkline AddHistory(Control parent, int graphTop, Color color, int series)
    {
        Sparkline s = new Sparkline(series);
        s.LineColor = color;
        s.SetBounds(12, graphTop, 338, 60);
        parent.Controls.Add(s);
        FitRate(s);
        return s;
    }

    // Ayarlar > Yenileme: veri araligi. Grafikte ornek sayisi ayni kalir, kapsadigi sure uzar.
    int stepMs = 1000, seconds;

    public int Interval
    {
        get { return stepMs; }
        set
        {
            if (value == stepMs) return;
            stepMs = value;
            timer.Interval = value;
            foreach (Sparkline s in new Sparkline[] { cpuHistory, gpuHistory, fpsHistory, diskHistory, netHistory })
                if (s != null) FitRate(s);
        }
    }

    void FitRate(Sparkline s)
    {
        s.IntervalMs = stepMs;
        tips.SetToolTip(s, string.Format(Lang.T("son {0} dakika", "last {0} minutes"), Sparkline.MaxSamples * stepMs / 60000));   // sure grafik etiketine yazilmaz
    }

    // Grafik basligi graphTop'un 22 px ustunde; grafik graphTop'tan kartin altina 10 px kalana dek
    static void FitHistory(Card c, Label title, Sparkline history, int graphTop)
    {
        title.SetBounds(12, graphTop - 22, c.Width - 24, 18);
        history.SetBounds(12, graphTop, c.Width - 24, c.Height - graphTop - 10);
    }

    // ---- tip 1: islemci ve ekran karti ----

    // Fan yazisi: buyuk deger satirinda, kartin sag kenarinda soluk "fan" ve degeri
    static Label AddFan(Card c, out Label value)
    {
        Label cap = AddMuted(c, "", 0, 66, 0, 18);
        value = AddMuted(c, "", 0, 66, 0, 18);
        cap.Visible = value.Visible = false;
        return cap;
    }

    // Soluk ekin dayandigi sag sinir: fan yazisi yoksa kart kenari (Visible sayfa gizliyken de false doner)
    static Label FanEdge(Label cap)
    {
        return cap != null && cap.Text.Length > 0 ? cap : null;
    }

    void ShowCpuFan()
    {
        ShowFan(lblCpuFanCap, lblCpuFan, lblCpuBig, lblCpuBigNote, MonitorText.CpuFanIndex);
    }

    void ShowGpuFan()
    {
        ShowFan(lblGpuFanCap, lblGpuFan, lblGpuBig, lblGpuBigNote, MonitorText.GpuFanIndex);
    }

    void ShowFan(Label cap, Label value, Label big, Label note, int index)
    {
        if (cap == null) return;   // kart henuz kurulmadi ya da surucusuz
        bool strong;
        string[] t = MonitorText.Fan(gpuState.fanRead, gpuState.fanRpm, index, out strong);
        cap.Visible = value.Visible = t != null;
        SetText(cap, t == null ? "" : t[0]);
        SetText(value, t == null ? "" : t[1]);

        if (fanBold == null) fanBold = new Font(cap.Font, FontStyle.Bold);
        Font font = strong ? fanBold : cap.Font;
        if (!value.Font.Equals(font)) value.Font = font;
        value.ForeColor = strong ? Theme.Text : Theme.Muted;
        SetTip(cap, gpuState.fanNote ?? "");
        SetTip(value, gpuState.fanNote ?? "");

        value.Width = TextRenderer.MeasureText(value.Text, value.Font).Width + 2;
        value.Left = value.Parent.Width - 12 - value.Width;
        // Etiketlerin kendi ic boslugu kelime arasini verir; ek aralik "fan" ile degeri koparir
        cap.Width = TextRenderer.MeasureText(cap.Text, cap.Font).Width;
        cap.Left = value.Left - cap.Width;
        PlaceNote(big, note, FanEdge(cap));
    }

    void BuildCpuCard()
    {
        Card c = cpuCard = AddCard(Lang.T("İşlemci", "CPU"), MonitorText.ShortCpuName(cpu.Name), out lblCpuSub, out cpuBadge);
        tips.SetToolTip(lblCpuSub, cpu.Name);
        lblCpuBig = AddBig(c);
        lblCpuBigNote = AddMuted(c, "", 10, 66, 100, 18);
        lblCpuFanCap = AddFan(c, out lblCpuFan);

        // Gercek cekirdekler: 4 sutun, 2 sira
        int perCore = cpu.Cores > 0 ? Math.Max(1, cpu.Threads / cpu.Cores) : 1;
        coreGroups = MonitorText.CoreGroups(sampler.Ids, perCore);
        for (int i = 0; i < coreGroups.Count; i++)
        {
            MiniTile t = AddTile(c, Lang.T("Çekirdek ", "Core ") + (i + 1), 12 + (i % 4) * 86, 88 + (i / 4) * 76, 70);
            t.Unit = "GHz";
            tiles.Add(t);
        }

        cpuHistTitle = AddMuted(c, Lang.T("Kullanım", "Usage"), 12, Type1GraphTop - 22, 338, 18);
        cpuHistory = AddHistory(c, Type1GraphTop, Theme.Accent, 1);
        SetBadge(cpuBadge, MonitorText.CpuBadge(cpuCap, cpuCapUnknown));
    }

    void FitCpu(Card c)
    {
        cpuBadge.Left = c.Width - 12 - cpuBadge.Width;
        ShowCpuFan();
        FitHistory(c, cpuHistTitle, cpuHistory, Type1GraphTop);
    }

    void BuildGpuCard()
    {
        if (gpuError != null)
        {
            gpuCard = AddCard(Lang.T("Ekran kartı", "GPU"), gpuError, out lblGpuName);
            lblGpuName.Height = 36;   // neden iki satir olabilir
            lblGpuName.ForeColor = Theme.Warn;
            return;
        }

        Card c = gpuCard = AddCard(Lang.T("Ekran kartı", "GPU"), "", out lblGpuName, out gpuBadge);
        lblGpuBig = AddBig(c);
        lblGpuBigNote = AddMuted(c, "", 10, 66, 100, 18);
        lblGpuFanCap = AddFan(c, out lblGpuFan);
        gpuPowerBar = new ThinBar();
        gpuPowerBar.SetBounds(12, 90, 338, 6);
        c.Controls.Add(gpuPowerBar);

        rowClock = AddRow(c, Lang.T("Çekirdek saati", "Core clock"), 102, v => v.ToString("F0", Lang.Culture) + " / " + gpuMaxClock + " MHz");
        rowVram = AddRow(c, Lang.T("Video belleği", "Video memory"), 140,
            v => (v / 1024.0).ToString("F1", tr) + " / " + (gpuVramTotalMb / 1024.0).ToString("F1", tr) + " GB");

        string[] names = { Lang.T("bellek saati", "VRAM clock"), Lang.T("bağlantı", "link"), Lang.T("kodlayıcı", "encoder"), Lang.T("kod çözücü", "decoder") };
        for (int i = 0; i < names.Length; i++) gpuTiles.Add(AddTile(c, names[i], 12 + i * 86, 182, 48));

        gpuHistTitle = AddMuted(c, Lang.T("Kullanım", "Usage"), 12, Type1GraphTop - 22, 338, 18);
        gpuHistory = AddHistory(c, Type1GraphTop, Theme.Core, 1);
    }

    void FitGpu(Card c)
    {
        if (gpuBadge == null) return;
        gpuBadge.Left = c.Width - 12 - gpuBadge.Width;
        ShowGpuFan();
        FitHistory(c, gpuHistTitle, gpuHistory, Type1GraphTop);
    }

    // ---- tip 2: fps, depolama, ag ----

    Card BuildFlowCard(string title, out Label sub, out Label big, out Label bigNote, out Label right,
                       out Label graphTitle, out Sparkline history, int series)
    {
        Card c = AddCard(title, "", out sub);
        big = AddBig(c);
        bigNote = AddMuted(c, "", 10, 66, 0, 18);
        right = AddMuted(c, "", PageGrid.Width - 12 - RightWidth, 56, RightWidth, 32);
        right.TextAlign = ContentAlignment.TopRight;
        graphTitle = AddMuted(c, "", 12, Type2GraphTop - 22, 338, 18);
        history = AddHistory(c, Type2GraphTop, Theme.Accent, series);
        history.AutoMax = true;
        return c;
    }

    static void FitFlow(Card c, Label big, Label bigNote, Label right, Label graphTitle, Sparkline history)
    {
        right.SetBounds(c.Width - 12 - RightWidth, 56, RightWidth, 32);
        PlaceNote(big, bigNote, right);
        FitHistory(c, graphTitle, history, Type2GraphTop);
        history.Height -= history.Height % 2;   // yuvalar 1 px farkli olabilir; grafikler esit kalsin
    }

    void BuildFpsCard()
    {
        fpsCard = BuildFlowCard("FPS", out lblFpsSub, out lblFpsBig, out lblFpsBigNote, out lblFpsRight,
            out fpsGraphTitle, out fpsHistory, 1);
        fpsGraphTitle.Text = "FPS";
        fpsHistory.LineColor = Theme.Core;

        // Kare cizen uygulama yokken grafigin yerinde durur
        fpsEmpty = AddMuted(fpsCard, Lang.T("oyun ya da tam ekran uygulama açık değil", "no game or full-screen app running"), 12, Type2GraphTop, 338, 60);
        fpsEmpty.TextAlign = ContentAlignment.MiddleCenter;
        fpsEmpty.Visible = false;
        fpsEmpty.Paint += delegate(object s, PaintEventArgs e)
        {
            using (Pen p = new Pen(Theme.Border))
            {
                p.DashStyle = DashStyle.Dash;
                e.Graphics.DrawRectangle(p, 0, 0, fpsEmpty.Width - 1, fpsEmpty.Height - 1);
            }
        };
    }

    void FitFps(Card c)
    {
        FitFlow(c, lblFpsBig, lblFpsBigNote, lblFpsRight, fpsGraphTitle, fpsHistory);
        fpsEmpty.Bounds = fpsHistory.Bounds;
    }

    void BuildDiskCard()
    {
        diskCard = BuildFlowCard(Lang.T("Depolama", "Storage"), out lblDiskSub, out lblDiskBig, out lblDiskBigNote, out lblDiskRight,
            out diskGraphTitle, out diskHistory, 2);
        diskHistory.Legend1 = Lang.T("okuma", "read");
        diskHistory.Legend2 = Lang.T("yazma", "write");
    }

    void BuildNetCard()
    {
        netCard = BuildFlowCard(Lang.T("Ağ", "Network"), out lblNetSub, out lblNetBig, out lblNetBigNote, out lblNetRight,
            out netGraphTitle, out netHistory, 2);
        netHistory.Legend1 = Lang.T("indirme", "download");
        netHistory.Legend2 = Lang.T("yükleme", "upload");
    }

    // ---- tip 3: liste ----

    void BuildTopCard()
    {
        Label sub;
        Card c = topCard = AddCard(Lang.T("En çok işlemci kullananlar", "Top CPU users"), "", out sub, 300);
        sub.Visible = false;
        topList = new TopList();
        topList.Font = Font;
        topList.Columns = 2;
        topList.SetBounds(12, 36, 338, 92);
        c.Controls.Add(topList);
    }

    // ---- veri (secilen yenileme araliginda) ----

    void Tick()
    {
        int before = seconds;
        seconds += stepMs / 1000;
        UpdateCpu();
        if (gpuError == null && gpuBadge != null) UpdateGpu();
        UpdateFps();
        UpdateMem();
        UpdateDisk(RefreshRate.Crossed(before, seconds, 10));
        UpdateNet();
        // Surec listesi taramasi daha agir: 2 saniyede bir, yalniz kart gorunurken
        if ((before == 0 || RefreshRate.Crossed(before, seconds, 2)) && topCard.Visible) topList.Set(top.Sample(6));
    }

    void UpdateCpu()
    {
        sampler.Sample();
        Strip.SetCpu(sampler.TempC, sampler.AvgMhz, sampler.UsageKnown ? sampler.Usage : double.NaN);

        // Cekirdegin frekansi, hizli olan is parcaciginki
        double[] mhz = new double[coreGroups.Count];
        for (int g = 0; g < mhz.Length; g++)
            foreach (int i in coreGroups[g]) mhz[g] = Math.Max(mhz[g], sampler.Mhz[i]);
        foreach (double m in mhz) seenMaxMhz = Math.Max(seenMaxMhz, m);

        // En hizli cekirdek: yenisi en az %3 hizli degilse vurgu yerinde kalir (gozu yormasin)
        for (int g = 0; g < mhz.Length; g++)
            if (fastest < 0 || fastest >= mhz.Length || mhz[g] > mhz[fastest] * 1.03) fastest = g;

        bool any = fastest >= 0 && fastest < mhz.Length;
        SetBig(lblCpuBig, lblCpuBigNote, any ? (mhz[fastest] / 1000.0).ToString("F2", tr) + " GHz" : "—",
            any ? Lang.T("en hızlı çekirdek", "fastest core") : "", FanEdge(lblCpuFanCap));

        double scale = MonitorText.BarScaleMhz(cpuCapUnknown ? 0 : cpuCap, seenMaxMhz, cpu.BaseMhz);
        for (int g = 0; g < tiles.Count; g++)
        {
            tiles[g].Value = (mhz[g] / 1000.0).ToString("F2", tr);
            tiles[g].Hot = g == fastest;
            tiles[g].SetBars(Array.ConvertAll(coreGroups[g], i => scale > 0 ? sampler.Mhz[i] / scale : 0));
        }
        SetBadge(cpuBadge, MonitorText.CpuBadge(cpuCap, cpuCapUnknown));
        cpuHistory.Add(sampler.Usage);
    }

    void UpdateGpu()
    {
        GpuSample s = NvGpu.Read();
        SetText(lblGpuName, s.Name);
        Strip.SetGpu(true, s.TempC, s.ClockMhz, s.Util);

        // Rozet Su an kartiyla ayni islevden; anlik guc bu sayfanin okumasi
        // (Program ekran kartini yalniz Hiz siniri sayfasinda okur, oradaki deger burada bayattir)
        gpuState.gpuNowW = s.PowerW < 0 ? double.NaN : s.PowerW;
        NowRow state = NowText.GpuBadge(gpuState);
        SetBadge(gpuBadge, state);

        int target = gpuState.gpuMode == GpuLimiter.ModePower ? gpuState.gpuTargetW : 0;
        string[] power = MonitorText.GpuPower(s.PowerW, target, s.LimitW);
        Color tone = state.Kind == BadgeKind.Warn ? Theme.Warn : Theme.Accent;
        if (lblGpuBig.ForeColor != tone) lblGpuBig.ForeColor = tone;
        SetBig(lblGpuBig, lblGpuBigNote, power[0], power[1], FanEdge(lblGpuFanCap));
        double full = target > 0 ? target : s.LimitW;
        gpuPowerBar.BarColor = tone;
        gpuPowerBar.Set(full > 0 && s.PowerW >= 0 ? s.PowerW / full : 0);

        gpuMaxClock = s.MaxClockMhz;
        gpuVramTotalMb = s.VramTotalMb;
        rowClock.Set(s.ClockMhz, s.MaxClockMhz > 0 ? (double)s.ClockMhz / s.MaxClockMhz : 0);
        rowVram.Set(s.VramTotalMb > 0 ? s.VramUsedMb : -1,
            s.VramTotalMb > 0 ? (double)s.VramUsedMb / s.VramTotalMb : 0);

        gpuTiles[0].Value = s.MemClockMhz >= 0 ? s.MemClockMhz + " MHz" : "—";
        gpuTiles[1].Value = MonitorText.Pcie(s.PcieGen, s.PcieWidth);
        gpuTiles[2].Value = MonitorText.Percent(s.EncUtil);
        gpuTiles[3].Value = MonitorText.Percent(s.DecUtil);
        gpuHistory.Add(Math.Max(0, s.Util));
    }

    void UpdateFps()
    {
        if (fpsError != null)
        {
            ShowFps(MonitorText.Fps(new FpsSample()), false);
            lblFpsSub.ForeColor = Theme.Warn;
            SetText(lblFpsSub, fpsError);
            SetTip(lblFpsSub, fpsError);
            Strip.SetFps(null, 0, 0);
            return;
        }

        FpsSample f = frames.Read();
        bool game = f.Process.Length > 0;
        if (lblFpsSub.ForeColor == Theme.Warn) lblFpsSub.ForeColor = Theme.Muted;
        ShowFps(MonitorText.Fps(f), game);
        Strip.SetFps(game ? f.Process : null, f.Fps, f.Low1Fps);
        fpsHistory.Add(game ? f.Fps : 0);
    }

    // t: MonitorText.Fps sirasi. Uygulama yoksa kart boyunu korur: soluk "—" ve grafigin yerinde aciklama.
    void ShowFps(string[] t, bool game)
    {
        if (fpsError == null) SetText(lblFpsSub, t[1]);
        Color tone = game ? Theme.Accent : Theme.Muted;
        if (lblFpsBig.ForeColor != tone) lblFpsBig.ForeColor = tone;
        SetBig(lblFpsBig, lblFpsBigNote, t[0], game ? Lang.T("kare süresi", "frame time") : "", lblFpsRight);
        SetText(lblFpsRight, t[2].Length > 0 ? t[2] + "\n" + t[3] : "");
        fpsHistory.Visible = game;
        fpsEmpty.Visible = !game;
    }

    // ---- gosterim (20/sn): sayilar dogrudan yazilir; yalnizca cubuklar ve grafikler kayar ----

    void Animate()
    {
        foreach (MiniTile t in tiles) t.Animate();
        cpuHistory.Animate();
        topList.Animate();

        if (gpuError == null && gpuBadge != null)
        {
            gpuPowerBar.Animate();
            rowClock.Animate();
            rowVram.Animate();
            foreach (MiniTile t in gpuTiles) t.Animate();
            gpuHistory.Animate();
        }

        if (fpsError == null) fpsHistory.Animate();
        diskHistory.Animate();
        netHistory.Animate();
    }

    void UpdateMem()
    {
        mem.Sample();
        Strip.SetMem(mem.Percent, mem.UsedMb / 1024.0, mem.TotalMb / 1024.0);
    }

    void UpdateDisk(bool volumes)
    {
        disk.Sample();
        // Bos alan yavas degisir
        if (volumes || lblDiskSub.Text.Length == 0) SetText(lblDiskSub, DiskSampler.Volumes());
        string model = disk.Description + (disk.TempC > 0 ? "  ·  " + disk.TempC + " °C" : "");
        SetTip(diskCard, model);
        SetTip(lblDiskSub, model + "\n" + lblDiskSub.Text);
        SetBig(lblDiskBig, lblDiskBigNote, string.Format(Lang.Culture, Lang.T("%{0:F0} etkin", "{0:F0}% active"), disk.ActivePct), "", lblDiskRight);
        SetText(lblDiskRight, MonitorText.DiskAside(disk.ReadBps, disk.WriteBps));
        diskHistory.Add(disk.ReadBps, disk.WriteBps);
    }

    void UpdateNet()
    {
        net.Sample();
        SetText(lblNetSub, net.Detail);
        SetTip(netCard, net.Name);
        SetTip(lblNetSub, net.Name + "\n" + net.Detail);
        SetBig(lblNetBig, lblNetBigNote, "↓ " + Fmt.Bits(net.DownBps), "", lblNetRight);
        SetText(lblNetRight, MonitorText.NetAside(net.UpBps, net.SessionDown, net.SessionUp));
        netHistory.Add(net.DownBps, net.UpBps);
    }

    // Metin ayniysa dokunma (gereksiz yeniden cizim olmasin)
    static void SetText(Label l, string text)
    {
        if (l.Text != text) l.Text = text;
    }

    void SetTip(Control c, string text)
    {
        if (tips.GetToolTip(c) != text) tips.SetToolTip(c, text);
    }
}
