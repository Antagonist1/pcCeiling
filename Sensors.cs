using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Sistem izleyici icin bellek, depolama ve ag okumalari (yonetici gerekmez;
// yalnizca SSD sicakligi yonetici ister ve o durumda gosterilir).

static class Fmt
{
    public static string Gb(double mb)
    {
        return (mb / 1024.0).ToString("F1", Lang.Culture) + " GB";
    }

    // Disk hizi: bayt/sn
    public static string Bytes(double perSec)
    {
        if (perSec >= 1024 * 1024) return (perSec / (1024 * 1024)).ToString("F1", Lang.Culture) + " MB/s";
        return (perSec / 1024).ToString("F0", Lang.Culture) + " KB/s";
    }

    // Ag hizi: bit/sn (ag hizlari geleneksel olarak bit cinsinden)
    public static string Bits(double bitsPerSec)
    {
        if (bitsPerSec >= 1e9) return (bitsPerSec / 1e9).ToString("F2", Lang.Culture) + " Gbps";
        if (bitsPerSec >= 1e6) return (bitsPerSec / 1e6).ToString("F1", Lang.Culture) + " Mbps";
        return (bitsPerSec / 1e3).ToString("F0", Lang.Culture) + " Kbps";
    }

    // Toplam veri: bayt
    public static string Total(double bytes)
    {
        if (bytes >= 1024.0 * 1024 * 1024) return (bytes / (1024.0 * 1024 * 1024)).ToString("F2", Lang.Culture) + " GB";
        return (bytes / (1024.0 * 1024)).ToString("F0", Lang.Culture) + " MB";
    }
}

// ---- bellek ----------------------------------------------------------------

class MemSampler
{
    [StructLayout(LayoutKind.Sequential)]
    class MemoryStatusEx
    {
        public uint Length = 64;
        public uint MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx status);

    public double TotalMb, UsedMb, AvailMb, Percent, CommitMb, CommitLimitMb;
    public readonly string Description;

    public MemSampler()
    {
        Description = ReadModules();
        Sample();
    }

    public void Sample()
    {
        MemoryStatusEx s = new MemoryStatusEx();
        if (!GlobalMemoryStatusEx(s)) return;
        const double Mb = 1024.0 * 1024;
        TotalMb = s.TotalPhys / Mb;
        AvailMb = s.AvailPhys / Mb;
        UsedMb = TotalMb - AvailMb;
        Percent = TotalMb > 0 ? UsedMb / TotalMb * 100 : 0;
        // "Ayrilan" (commit): bellek + sayfa dosyasi uzerinden programlara soz verilen
        CommitLimitMb = s.TotalPageFile / Mb;
        CommitMb = (s.TotalPageFile - s.AvailPageFile) / Mb;
    }

    // "16 GB DDR5-5600 · 2 modül · Hynix"
    static string ReadModules()
    {
        try
        {
            double totalGb = 0;
            int count = 0, speed = 0, type = 0;
            string maker = "";
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                "SELECT Capacity, ConfiguredClockSpeed, Speed, SMBIOSMemoryType, Manufacturer FROM Win32_PhysicalMemory"))
            {
                foreach (ManagementBaseObject o in s.Get())
                {
                    count++;
                    totalGb += Convert.ToDouble(o["Capacity"]) / (1024.0 * 1024 * 1024);
                    int sp = ToInt(o["ConfiguredClockSpeed"]);
                    if (sp <= 0) sp = ToInt(o["Speed"]);
                    speed = Math.Max(speed, sp);
                    type = ToInt(o["SMBIOSMemoryType"]);
                    if (maker.Length == 0 && o["Manufacturer"] != null) maker = Convert.ToString(o["Manufacturer"]).Trim();
                }
            }
            if (count == 0) return "";
            List<string> parts = new List<string>();
            string kind = MemoryType(type);
            parts.Add(totalGb.ToString("0.#", Lang.Culture) + " GB" + (kind.Length > 0 ? " " + kind + (speed > 0 ? "-" + speed : "") : ""));
            parts.Add(count + Lang.T(" modül", count == 1 ? " module" : " modules"));
            if (maker.Length > 0 && maker != "Unknown") parts.Add(maker);
            return string.Join("  ·  ", parts.ToArray());
        }
        catch (Exception)
        {
            return "";
        }
    }

    // SMBIOS bellek turu kodlari
    static string MemoryType(int t)
    {
        switch (t)
        {
            case 24: return "DDR3";
            case 26: return "DDR4";
            case 29: return "LPDDR3";
            case 30: return "LPDDR4";
            case 34: return "DDR5";
            case 35: return "LPDDR5";
            default: return "";
        }
    }

    static int ToInt(object o)
    {
        try
        {
            return o == null ? 0 : Convert.ToInt32(o);
        }
        catch (Exception)
        {
            return 0;
        }
    }
}

// ---- depolama --------------------------------------------------------------

class DiskSampler : IDisposable
{
    PerformanceCounter idle, read, write;
    public double ActivePct, ReadBps, WriteBps;
    public int TempC = -1;          // yalnizca yonetici; yoksa -1
    public readonly string Description;

    readonly bool elevated;
    int tempBusy;                   // arka plan sorgusu suruyor mu (0/1)
    bool tempUnavailable;
    readonly Stopwatch tempClock = new Stopwatch();

    public DiskSampler(bool elevated)
    {
        this.elevated = elevated;
        Description = ReadModel();
        try
        {
            idle = new PerformanceCounter("PhysicalDisk", "% Idle Time", "_Total");
            read = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
            write = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");
            idle.NextValue();
            read.NextValue();
            write.NextValue();
        }
        catch (Exception)
        {
            idle = read = write = null;
        }
    }

    public void Sample()
    {
        if (idle != null)
        {
            try
            {
                // Gorev Yoneticisi'ndeki "etkin sure": 100 - bosta kalma
                ActivePct = Math.Max(0, Math.Min(100, 100 - idle.NextValue()));
                ReadBps = read.NextValue();
                WriteBps = write.NextValue();
            }
            catch (Exception)
            {
            }
        }

        // SSD sicakligi: WMI sorgusu yavas olabilir, arka planda 15 sn'de bir
        if (elevated && !tempUnavailable && (!tempClock.IsRunning || tempClock.Elapsed.TotalSeconds >= 15) &&
            Interlocked.CompareExchange(ref tempBusy, 1, 0) == 0)
        {
            tempClock.Restart();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int best = -1;
                    using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                        @"root\Microsoft\Windows\Storage", "SELECT Temperature FROM MSFT_StorageReliabilityCounter"))
                    {
                        foreach (ManagementBaseObject o in s.Get())
                        {
                            int t = o["Temperature"] == null ? -1 : Convert.ToInt32(o["Temperature"]);
                            if (t > 0 && t < 150) best = Math.Max(best, t);
                        }
                    }
                    TempC = best;
                    if (best < 0) tempUnavailable = true;
                }
                catch (Exception)
                {
                    tempUnavailable = true;
                }
                finally
                {
                    Interlocked.Exchange(ref tempBusy, 0);
                }
            });
        }
    }

    // Sabit surucelerdeki bos alan: "C: 312 / 476 GB boş"
    public static string Volumes()
    {
        List<string> parts = new List<string>();
        try
        {
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                parts.Add(string.Format(Lang.Culture, Lang.T("{0} {1:F0} / {2:F0} GB boş", "{0} {1:F0} / {2:F0} GB free"), d.Name.TrimEnd('\\'),
                    d.AvailableFreeSpace / 1073741824.0, d.TotalSize / 1073741824.0));
            }
        }
        catch (Exception)
        {
        }
        return string.Join("  ·  ", parts.ToArray());
    }

    // "WD PC SN810 · 1 TB NVMe SSD"
    static string ReadModel()
    {
        try
        {
            string model = "";
            double sizeGb = 0;
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Model, Size, Index FROM Win32_DiskDrive"))
            {
                foreach (ManagementBaseObject o in s.Get())
                {
                    if (Convert.ToInt32(o["Index"]) != 0 && model.Length > 0) continue;
                    model = Convert.ToString(o["Model"]).Trim();
                    sizeGb = Convert.ToDouble(o["Size"]) / 1e9;
                }
            }

            // Ortam/baglanti turu (NVMe, SSD) Storage WMI'dan
            string kind = "";
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage", "SELECT MediaType, BusType FROM MSFT_PhysicalDisk WHERE DeviceId = '0'"))
                {
                    foreach (ManagementBaseObject o in s.Get())
                    {
                        int media = Convert.ToInt32(o["MediaType"]), bus = Convert.ToInt32(o["BusType"]);
                        kind = (bus == 17 ? "NVMe " : bus == 11 ? "SATA " : "") + (media == 4 ? "SSD" : media == 3 ? "HDD" : "");
                    }
                }
            }
            catch (Exception)
            {
            }

            // Uretici kodunu (SDCPNRY-1T00-1006 gibi) kisalt
            int dash = model.IndexOf(" SDC", StringComparison.Ordinal);
            if (dash > 0) model = model.Substring(0, dash);
            string size = sizeGb >= 900 ? (sizeGb / 1000).ToString("0.#", Lang.Culture) + " TB" : sizeGb.ToString("F0", Lang.Culture) + " GB";
            return model + "  ·  " + size + (kind.Trim().Length > 0 ? " " + kind.Trim() : "");
        }
        catch (Exception)
        {
            return "";
        }
    }

    public void Dispose()
    {
        if (idle != null) idle.Dispose();
        if (read != null) read.Dispose();
        if (write != null) write.Dispose();
    }
}

// ---- ag ----------------------------------------------------------------------

class NetSampler : IDisposable
{
    NetworkInterface nic;
    long lastRx, lastTx;
    readonly Stopwatch clock = new Stopwatch();
    int reselect;

    public double DownBps, UpBps;             // bit/sn
    public double SessionDown, SessionUp;     // bayt (sayfa acildigindan beri)
    public string Name = "", Detail = "";
    public readonly Wlan Wifi = new Wlan();

    public void Sample()
    {
        // Baglanti degisebilir (Wi-Fi <-> kablo): 10 sn'de bir yeniden sec
        if (nic == null || reselect++ % 10 == 0 || nic.OperationalStatus != OperationalStatus.Up)
        {
            NetworkInterface pick = Pick();
            if (pick == null || nic == null || pick.Id != nic.Id)
            {
                nic = pick;
                clock.Reset();
            }
        }
        if (nic == null)
        {
            Name = Lang.T("bağlantı yok", "not connected");
            Detail = "";
            DownBps = UpBps = 0;
            return;
        }

        try
        {
            IPInterfaceStatistics st = nic.GetIPStatistics();
            long rx = st.BytesReceived, tx = st.BytesSent;
            if (clock.IsRunning)
            {
                double sec = clock.Elapsed.TotalSeconds;
                if (sec > 0)
                {
                    DownBps = Math.Max(0, rx - lastRx) * 8 / sec;
                    UpBps = Math.Max(0, tx - lastTx) * 8 / sec;
                    SessionDown += Math.Max(0, rx - lastRx);
                    SessionUp += Math.Max(0, tx - lastTx);
                }
            }
            lastRx = rx;
            lastTx = tx;
            clock.Restart();
        }
        catch (Exception)
        {
        }

        Describe();
    }

    // Varsayilan agi olan (IPv4 gecidi tanimli) etkin baglanti
    static NetworkInterface Pick()
    {
        NetworkInterface fallback = null;
        try
        {
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up) continue;
                if (n.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                foreach (GatewayIPAddressInformation g in n.GetIPProperties().GatewayAddresses)
                    if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.ToString().Equals("0.0.0.0"))
                        return n;
                if (fallback == null) fallback = n;
            }
        }
        catch (Exception)
        {
        }
        return fallback;
    }

    void Describe()
    {
        bool wifi = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
        List<string> head = new List<string>();
        List<string> detail = new List<string>();

        if (wifi && Wifi.Query())
        {
            head.Add(Wifi.Standard.Length > 0 ? Wifi.Standard : "Wi-Fi");   // "Wi-Fi 6"
            if (Wifi.Ssid.Length > 0) head.Add(Wifi.Ssid);
            head.Add(Lang.T("sinyal %" + Wifi.Signal, "signal " + Wifi.Signal + "%"));
        }
        else
        {
            head.Add(wifi ? "Wi-Fi" : nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : nic.Name);
        }

        if (nic.Speed > 0) detail.Add(Lang.T("bağlantı ", "link ") + Fmt.Bits(nic.Speed));
        try
        {
            foreach (UnicastIPAddressInformation a in nic.GetIPProperties().UnicastAddresses)
                if (a.Address.AddressFamily == AddressFamily.InterNetwork)
                {
                    detail.Add(a.Address.ToString());
                    break;
                }
        }
        catch (Exception)
        {
        }

        Name = string.Join("  ·  ", head.ToArray());
        Detail = string.Join("  ·  ", detail.ToArray());
    }

    public void Dispose()
    {
        Wifi.Dispose();
    }
}

// Wi-Fi bilgisi (Native WiFi API, yonetici gerekmez): ag adi, sinyal, standart
class Wlan : IDisposable
{
    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(uint version, IntPtr reserved, out uint negotiated, out IntPtr handle);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr handle, IntPtr reserved);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr handle, ref Guid iface, int opcode, IntPtr reserved,
        out uint size, out IntPtr data, IntPtr valueType);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr memory);

    const int OpcodeCurrentConnection = 7;
    // WLAN_INTERFACE_INFO_LIST: 8 bayt baslik + 532 baytlik ogeler (GUID 16, aciklama 512, durum 4)
    const int ListHeader = 8, ItemSize = 532, ItemState = 528, StateConnected = 1;
    // WLAN_CONNECTION_ATTRIBUTES icinde: SSID uzunlugu +520, SSID +524, PHY turu +568, sinyal +576
    const int SsidLength = 520, SsidBytes = 524, PhyType = 568, SignalQuality = 576;

    IntPtr handle;
    bool failed;

    public string Ssid = "", Standard = "";
    public int Signal;

    public bool Query()
    {
        if (failed) return false;
        try
        {
            if (handle == IntPtr.Zero)
            {
                uint negotiated;
                if (WlanOpenHandle(2, IntPtr.Zero, out negotiated, out handle) != 0)
                {
                    failed = true;
                    return false;
                }
            }

            IntPtr list;
            if (WlanEnumInterfaces(handle, IntPtr.Zero, out list) != 0) return false;
            try
            {
                int count = Marshal.ReadInt32(list, 0);
                for (int i = 0; i < count; i++)
                {
                    IntPtr item = new IntPtr(list.ToInt64() + ListHeader + i * ItemSize);
                    if (Marshal.ReadInt32(item, ItemState) != StateConnected) continue;

                    byte[] guid = new byte[16];
                    Marshal.Copy(item, guid, 0, 16);
                    Guid g = new Guid(guid);
                    uint size;
                    IntPtr data;
                    if (WlanQueryInterface(handle, ref g, OpcodeCurrentConnection, IntPtr.Zero, out size, out data, IntPtr.Zero) != 0)
                        continue;
                    try
                    {
                        int len = Math.Max(0, Math.Min(32, Marshal.ReadInt32(data, SsidLength)));
                        byte[] ssid = new byte[len];
                        Marshal.Copy(new IntPtr(data.ToInt64() + SsidBytes), ssid, 0, len);
                        Ssid = Encoding.UTF8.GetString(ssid);
                        Signal = Marshal.ReadInt32(data, SignalQuality);
                        Standard = PhyName(Marshal.ReadInt32(data, PhyType));
                        return true;
                    }
                    finally
                    {
                        WlanFreeMemory(data);
                    }
                }
            }
            finally
            {
                WlanFreeMemory(list);
            }
        }
        catch (Exception)
        {
            failed = true;   // wlanapi yok (masaustu, Wi-Fi'siz)
        }
        return false;
    }

    // DOT11_PHY_TYPE
    static string PhyName(int phy)
    {
        switch (phy)
        {
            case 7: return "Wi-Fi 4";
            case 8: return "Wi-Fi 5";
            case 10: return "Wi-Fi 6";
            case 11: return "Wi-Fi 7";
            default: return "";
        }
    }

    public void Dispose()
    {
        if (handle != IntPtr.Zero)
        {
            WlanCloseHandle(handle, IntPtr.Zero);
            handle = IntPtr.Zero;
        }
    }
}
