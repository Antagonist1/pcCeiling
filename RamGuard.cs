using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

// RAM bekcisi (Ayarlar > RAM bekcisi). Saf kural; birim testiyle sinanir.
// Bos RAM esigin altina inince en cok bellek tutandan baslayarak calisma kumeleri bosaltilir;
// on pencere, kullanici listesi ve sistem surecleri atlanir.
class ProcInfo { public int Pid; public string Name; public long WorkingSet; }

class RamGuard
{
    public const int CheckSeconds = 10, CooldownSeconds = 60, GapMb = 512;
    public const long MinBytes = 50L * 1024 * 1024;
    // Her durumda dokunulmaz: ekran cizimi, ses ve cekirdek surecleri (adlar ".exe"siz, kucuk harf)
    static readonly string[] Untouchable = { "dwm", "audiodg", "csrss", "system", "idle", "registry", "memory compression" };

    DateTime? lastTrim;
    public int StartMb = 2560, TargetMb = 3072;

    // Esigin altinda ve bekleme suresi dolduysa true. Bakis araligi cagirandadir (RefreshRate.Crossed).
    public bool Due(DateTime now, double availMb)
    {
        if (availMb >= StartMb) return false;
        return lastTrim == null || (now - lastTrim.Value).TotalSeconds >= CooldownSeconds;
    }

    public void Trimmed(DateTime now) { lastTrim = now; }   // elle bosaltma da bekleme suresini baslatir

    // Buyuk/kucuk harf ve ".exe" eki ayrimsiz karsilastirma icin ad
    public static string Norm(string name)
    {
        string n = (name ?? "").Trim().ToLowerInvariant();
        return n.EndsWith(".exe") ? n.Substring(0, n.Length - 4) : n;
    }

    // Bosaltma sirasi: calisma kumesi buyukten kucuge; on pencere, kullanici listesi, sistem listesi ve MinBytes alti atlanir.
    public static List<ProcInfo> Order(IList<ProcInfo> procs, ICollection<string> exclude, int foregroundPid)
    {
        HashSet<string> skip = new HashSet<string>(Untouchable);
        foreach (string e in exclude) skip.Add(Norm(e));
        List<ProcInfo> list = new List<ProcInfo>();
        foreach (ProcInfo p in procs)
        {
            if (p.Pid == foregroundPid || p.WorkingSet < MinBytes || skip.Contains(Norm(p.Name))) continue;
            list.Add(p);
        }
        list.Sort(delegate(ProcInfo a, ProcInfo b) { return b.WorkingSet.CompareTo(a.WorkingSet); });
        return list;
    }
}

// Bosaltici ile isletim sistemi arasindaki sinir; testte sahtesi kullanilir.
interface IMemory
{
    double AvailMb();                 // bos fiziksel RAM
    List<ProcInfo> Processes();       // calisan surecler (adlari ".exe" ile)
    int ForegroundPid();              // on penceredeki surecin kimligi (yoksa -1)
    bool Trim(int pid);               // calisma kumesini bosalt; acilamazsa false
    void Settle();                    // bosaltilan sayfalar diske yazilip bos RAM'e yansiyana kadar bekle
}

class RamResult
{
    public DateTime At;
    public double FreedMb, AvailAfterMb;
    public int Count;
    public bool Reached;   // bos RAM hedefe ulasti
}

static class RamTrim
{
    // toTarget: true ise bos RAM tahmini hedefi gecince durulur. Elle bosaltmada false (hepsi bosaltilir).
    // Windows, bosaltilan sayfalari once diske yazar; bos RAM Trim'den hemen sonra degil birkac sn sonra yukselir.
    // Bu yuzden durma karari her surecin calisma kumesinden yapilan tahminle verilir, son olcum Settle()'dan sonra alinir.
    public static RamResult Run(IMemory mem, ICollection<string> exclude, int targetMb, bool toTarget)
    {
        double before = mem.AvailMb(), estimate = before;
        int count = 0;
        foreach (ProcInfo p in RamGuard.Order(mem.Processes(), exclude, mem.ForegroundPid()))
        {
            if (toTarget && estimate >= targetMb) break;
            if (!mem.Trim(p.Pid)) continue;
            count++;
            estimate += p.WorkingSet / (1024.0 * 1024);
        }
        if (count > 0) mem.Settle();
        double after = mem.AvailMb();
        return new RamResult { At = DateTime.Now, FreedMb = Math.Max(0, after - before), AvailAfterMb = after, Count = count, Reached = after >= targetMb };
    }
}

// Ayarlar kartinin yazilari (saf; birim testiyle sinanir). Badge null: rozet yok.
class RamCardText { public string Title, Note, Badge; }

static class RamText
{
    public static string Gb(double mb) { return (mb / 1024).ToString("F1", Lang.Culture); }

    // Ayar penceresi GB ile (bir ondalik), dosya MB ile tutar; 1 GB = 1024 MB
    public static decimal ToGb(int mb) { return Math.Round(mb / 1024m, 1); }
    public static int ToMb(decimal gb) { return (int)Math.Round(gb * 1024m); }

    // Hedef, baslangictan en az 0,5 GB yuksek olmali (Settings.Parse ayni kurali MB ile uygular)
    public static bool Valid(decimal startGb, decimal targetGb) { return targetGb - startGb >= 0.5m; }

    // Anahtar satirinin aciklamasi; arkasindan "Ayarla >" baglantisi gelir
    public static string Summary(int startMb, int targetMb)
    {
        return string.Format(Lang.T("{0} GB altında, {1} GB'a kadar · ", "Below {0} GB, up to {1} GB · "), Gb(startMb), Gb(targetMb));
    }

    // Ikinci satir. trimming: boşaltma suruyor (toTarget: hedefli mi, elle hepsi mi; availMb: baslarkenki bos RAM).
    // last: son sonuc (yoksa null); today: bugunku boşaltma sayisi.
    public static RamCardText Row(bool trimming, bool toTarget, double availMb, int startMb, int targetMb, RamResult last, int today)
    {
        RamCardText t = new RamCardText();
        if (trimming)
        {
            t.Title = Lang.T("Boşaltıyor…", "Trimming…");
            t.Note = toTarget ? string.Format(Lang.T("Boş RAM {0} GB → hedef {1} GB", "Free RAM {0} GB → target {1} GB"), Gb(availMb), Gb(targetMb))
                              : Lang.T("Hepsi boşaltılıyor", "Trimming everything");
        }
        else if (last == null)
        {
            t.Title = Lang.T("Henüz boşaltmadı", "Nothing trimmed yet");
            t.Note = string.Format(Lang.T("Boş RAM {0} GB'ın altına inmedi.", "Free RAM hasn't dropped below {0} GB."), Gb(startMb));
        }
        else
        {
            t.Title = Lang.T("Son boşaltma ", "Last trim ") + last.At.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (last.Reached)
                t.Note = string.Format(Lang.T("{0} GB açıldı · {1} program · bugün {2} kez", "{0} GB freed · {1} apps · {2}"),
                    Gb(last.FreedMb), last.Count, Lang.Current == UiLang.En ? (today == 1 ? "once today" : today + " times today") : "" + today);
            else
            {
                t.Badge = Lang.T("hedefe ulaşmadı", "target not reached");
                t.Note = string.Format(Lang.T("{0} GB açıldı · {1} GB boş", "{0} GB freed · {1} GB free"), Gb(last.FreedMb), Gb(last.AvailAfterMb));
            }
        }
        return t;
    }
}

// Gercek bellek: yalniz uygulamada kullanilir, testte degil.
class WinMemory : IMemory
{
    [StructLayout(LayoutKind.Sequential)]
    class MemoryStatusEx
    {
        public uint Length = 64;
        public uint MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx status);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);

    const uint QueryLimited = 0x1000, SetQuota = 0x0100;
    const int SettleMs = 3000;   // olculdu: bos RAM ~3 sn icinde yukseliyor (tests\tools\ram-gercek.ps1)

    public double AvailMb()
    {
        MemoryStatusEx s = new MemoryStatusEx();
        return GlobalMemoryStatusEx(s) ? s.AvailPhys / (1024.0 * 1024) : double.MaxValue;   // okunamazsa bosaltma tetiklenmez
    }

    public List<ProcInfo> Processes()
    {
        List<ProcInfo> list = new List<ProcInfo>();
        int self = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcesses())
        {
            try
            {
                if (p.Id != self) list.Add(new ProcInfo { Pid = p.Id, Name = p.ProcessName + ".exe", WorkingSet = p.WorkingSet64 });
            }
            catch { }   // surec arada kapandi ya da okunamiyor
            finally { p.Dispose(); }
        }
        return list;
    }

    public int ForegroundPid()
    {
        int pid = -1;
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd != IntPtr.Zero) GetWindowThreadProcessId(hwnd, out pid);
        return pid;
    }

    public void Settle() { Thread.Sleep(SettleMs); }

    public bool Trim(int pid)
    {
        IntPtr h = OpenProcess(QueryLimited | SetQuota, false, pid);
        if (h == IntPtr.Zero) return false;
        try { return EmptyWorkingSet(h); }
        finally { CloseHandle(h); }
    }
}
