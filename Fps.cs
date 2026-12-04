using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// Anlik FPS: Windows olay izleme (ETW) ile uygulamalarin "Present" (kareyi ekrana ver)
// cagrilari sayilir. PresentMon / RTSS ile ayni yontem.
// Iki kaynak: DXGI/D3D9 (DirectX) ve DxgKrnl Present_Info (cekirdek; OpenGL/Vulkan dahil
// her API). DirectX uygulamalari ikisini de urettigi icin uygulama basina ikisi ayri sayilir,
// cok olani kullanilir (ayni kare iki kez sayilmaz).

class FpsSample
{
    public string Process = "";   // bos = cizim yapan uygulama yok
    public double Fps, FrameMs, Low1Fps;
    public double WorstMs;        // son saniyenin en uzun kare suresi (takilma)
}

class FrameCounter
{
    const string SessionName = AppInfo.Name + "Fps";

    // Microsoft-Windows-DXGI: Present_Start (42), PresentMultiplaneOverlay_Start (55)
    static readonly Guid DxgiProvider = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    // Microsoft-Windows-D3D9: Present_Start (1)
    static readonly Guid D3d9Provider = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    // Microsoft-Windows-DxgKrnl: Present_Info (184); yalnizca "Present" anahtar kelimesi (az olay)
    static readonly Guid KrnlProvider = new Guid("802EC45A-1E99-4B83-9920-87C98277BA9D");
    const ulong KrnlPresentKeyword = 0x8000000;

    // EVENT_TRACE_PROPERTIES (120 bayt) + oturum adi; EVENT_TRACE_LOGFILEW (x64'te 448 bayt)
    const int PropsSize = 120 + 1024;
    const int LogfileSize = 448;
    const int LogfileLoggerName = 8, LogfileMode = 28, LogfileCallback = 424;

    const uint RealTimeMode = 0x100;                 // EVENT_TRACE_REAL_TIME_MODE
    const uint ProcessRealTime = 0x100;              // PROCESS_TRACE_MODE_REAL_TIME
    const uint ProcessEventRecord = 0x10000000;      // PROCESS_TRACE_MODE_EVENT_RECORD
    const uint ControlStop = 1;
    const int ErrorAccessDenied = 5, ErrorAlreadyExists = 183;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void EventRecordCallback(IntPtr record);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int StartTraceW(out long handle, string name, IntPtr properties);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int ControlTraceW(long handle, string name, IntPtr properties, uint code);
    [DllImport("advapi32.dll")]
    static extern int EnableTraceEx2(long handle, ref Guid provider, uint code, byte level,
        ulong matchAny, ulong matchAll, uint timeout, IntPtr parameters);
    [DllImport("advapi32.dll")]
    static extern ulong OpenTraceW(IntPtr logfile);
    [DllImport("advapi32.dll")]
    static extern int ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);
    [DllImport("advapi32.dll")]
    static extern int CloseTrace(ulong handle);

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);

    // Saglayici GUID'leri iki 64 bitlik parca olarak (olay basina dizi ayirmamak icin)
    static readonly long DxgiLo = BitConverter.ToInt64(DxgiProvider.ToByteArray(), 0);
    static readonly long DxgiHi = BitConverter.ToInt64(DxgiProvider.ToByteArray(), 8);
    static readonly long D3d9Lo = BitConverter.ToInt64(D3d9Provider.ToByteArray(), 0);
    static readonly long D3d9Hi = BitConverter.ToInt64(D3d9Provider.ToByteArray(), 8);
    static readonly long KrnlLo = BitConverter.ToInt64(KrnlProvider.ToByteArray(), 0);
    static readonly long KrnlHi = BitConverter.ToInt64(KrnlProvider.ToByteArray(), 8);

    // Uygulama basina iki kaynagin kare zamanlari (QPC): [0] DirectX, [1] cekirdek
    readonly object gate = new object();
    readonly Dictionary<int, List<long>[]> stamps = new Dictionary<int, List<long>[]>();
    readonly Dictionary<int, string> names = new Dictionary<int, string>();
    readonly int selfPid = Process.GetCurrentProcess().Id;
    readonly long freq = Stopwatch.Frequency;

    long session;
    ulong trace;
    IntPtr props, logfile, loggerName;
    Thread thread;
    EventRecordCallback callback;   // yerel koda verildigi icin canli tutulmali

    public bool Running { get { return session != 0; } }

    // Hata yoksa null, varsa kullaniciya gosterilecek neden.
    public string Start()
    {
        if (Running) return null;

        props = Zeroed(PropsSize);
        FillProps();
        int rc = StartTraceW(out session, SessionName, props);
        if (rc == ErrorAlreadyExists)
        {
            // Onceki calismadan (or. cokme) kalan oturum: durdurup yeniden kur
            ControlTraceW(0, SessionName, props, ControlStop);
            FillProps();
            rc = StartTraceW(out session, SessionName, props);
        }
        if (rc != 0)
        {
            session = 0;
            Free();
            return rc == ErrorAccessDenied ? Lang.T("FPS için yönetici izni gerekli", "FPS needs admin permission")
                                           : Lang.T("FPS izleme başlatılamadı, kod ", "Couldn't start FPS tracking, code ") + rc;
        }

        Guid dxgi = DxgiProvider, d3d9 = D3d9Provider, krnl = KrnlProvider;
        EnableTraceEx2(session, ref dxgi, 1, 4, 0, 0, 0, IntPtr.Zero);
        EnableTraceEx2(session, ref d3d9, 1, 4, 0, 0, 0, IntPtr.Zero);
        EnableTraceEx2(session, ref krnl, 1, 4, KrnlPresentKeyword, 0, 0, IntPtr.Zero);

        callback = OnEvent;
        logfile = Zeroed(LogfileSize);
        loggerName = Marshal.StringToHGlobalUni(SessionName);
        Marshal.WriteIntPtr(logfile, LogfileLoggerName, loggerName);
        Marshal.WriteInt32(logfile, LogfileMode, unchecked((int)(ProcessRealTime | ProcessEventRecord)));
        Marshal.WriteIntPtr(logfile, LogfileCallback, Marshal.GetFunctionPointerForDelegate(callback));

        trace = OpenTraceW(logfile);
        if (trace == ulong.MaxValue || trace == 0xFFFFFFFF)
        {
            trace = 0;
            Stop();
            return Lang.T("FPS izleme açılamadı", "Couldn't open FPS tracking");
        }

        ulong h = trace;
        thread = new Thread(() => ProcessTrace(new ulong[] { h }, 1, IntPtr.Zero, IntPtr.Zero));
        thread.IsBackground = true;
        thread.Start();
        return null;
    }

    public void Stop()
    {
        if (session != 0)
        {
            ControlTraceW(session, null, props, ControlStop);   // ProcessTrace geri doner
            session = 0;
        }
        if (trace != 0)
        {
            CloseTrace(trace);
            trace = 0;
        }
        if (thread != null)
        {
            thread.Join(2000);
            thread = null;
        }
        Free();
        lock (gate) stamps.Clear();
    }

    void FillProps()
    {
        byte[] zero = new byte[PropsSize];
        Marshal.Copy(zero, 0, props, PropsSize);
        Marshal.WriteInt32(props, 0, PropsSize);        // Wnode.BufferSize
        Marshal.WriteInt32(props, 40, 1);               // Wnode.ClientContext: QPC zaman damgasi
        Marshal.WriteInt32(props, 44, 0x20000);         // Wnode.Flags: WNODE_FLAG_TRACED_GUID
        Marshal.WriteInt32(props, 48, 64);              // BufferSize (KB)
        Marshal.WriteInt32(props, 64, (int)RealTimeMode);
        Marshal.WriteInt32(props, 68, 1);               // FlushTimer: saniyede bir teslim
        Marshal.WriteInt32(props, 116, 120);            // LoggerNameOffset
    }

    static IntPtr Zeroed(int size)
    {
        IntPtr p = Marshal.AllocHGlobal(size);
        Marshal.Copy(new byte[size], 0, p, size);
        return p;
    }

    void Free()
    {
        if (props != IntPtr.Zero) { Marshal.FreeHGlobal(props); props = IntPtr.Zero; }
        if (logfile != IntPtr.Zero) { Marshal.FreeHGlobal(logfile); logfile = IntPtr.Zero; }
        if (loggerName != IntPtr.Zero) { Marshal.FreeHGlobal(loggerName); loggerName = IntPtr.Zero; }
    }

    // EVENT_RECORD.EventHeader: ProcessId +12, TimeStamp +16, ProviderId +24, EventDescriptor.Id +40
    void OnEvent(IntPtr record)
    {
        long lo = Marshal.ReadInt64(record, 24), hi = Marshal.ReadInt64(record, 32);
        int id = (ushort)Marshal.ReadInt16(record, 40);
        int source;
        if ((lo == DxgiLo && hi == DxgiHi && (id == 42 || id == 55)) || (lo == D3d9Lo && hi == D3d9Hi && id == 1))
            source = 0;
        else if (lo == KrnlLo && hi == KrnlHi && id == 184)
            source = 1;
        else
            return;

        int pid = Marshal.ReadInt32(record, 12);
        long ts = Marshal.ReadInt64(record, 16);
        lock (gate)
        {
            List<long>[] both;
            if (!stamps.TryGetValue(pid, out both))
            {
                both = new List<long>[] { new List<long>(), new List<long>() };
                stamps[pid] = both;
            }
            List<long> list = both[source];
            list.Add(ts);
            // Son 10 saniye tutulur (%1 dusuk icin)
            long keep = ts - freq * 10;
            int drop = 0;
            while (drop < list.Count && list[drop] < keep) drop++;
            if (drop > 0) list.RemoveRange(0, drop);
        }
    }

    // On plandaki uygulama kare ciziyorsa o; degilse en cok kare cizen uygulama (bu program ve DWM haric).
    public FpsSample Read()
    {
        FpsSample s = new FpsSample();
        long now = Stopwatch.GetTimestamp();
        long oneSec = now - freq;

        int fg = -1;
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd != IntPtr.Zero) GetWindowThreadProcessId(hwnd, out fg);

        List<long> target = null;
        int targetPid = -1;
        lock (gate)
        {
            int bestCount = 0;
            List<int> stale = new List<int>();
            foreach (KeyValuePair<int, List<long>[]> kv in stamps)
            {
                // Iki kaynaktan son saniyede daha cok kare goreni
                List<long> a = kv.Value[0], k = kv.Value[1];
                List<long> l = CountSince(k, oneSec) > CountSince(a, oneSec) ? k : a;
                long last = Math.Max(a.Count > 0 ? a[a.Count - 1] : 0, k.Count > 0 ? k[k.Count - 1] : 0);
                if (last < now - freq * 3) { stale.Add(kv.Key); continue; }
                if (kv.Key == selfPid || NameOf(kv.Key) == "dwm") continue;

                int recent = CountSince(l, oneSec);
                if (recent == 0) continue;
                if (kv.Key == fg) { target = l; targetPid = kv.Key; break; }
                if (recent > bestCount) { bestCount = recent; target = l; targetPid = kv.Key; }
            }
            foreach (int pid in stale) stamps.Remove(pid);
            if (target != null) target = new List<long>(target);
        }
        if (target == null || target.Count < 2) return s;

        s.Process = NameOf(targetPid);

        // Son 1 saniyedeki kareler
        int first = target.Count - 1;
        while (first > 0 && target[first - 1] >= oneSec) first--;
        int frames = target.Count - 1 - first;
        if (frames > 0)
        {
            double span = (double)(target[target.Count - 1] - target[first]) / freq;
            s.Fps = span > 0 ? frames / span : 0;
            s.FrameMs = s.Fps > 0 ? 1000.0 / s.Fps : 0;
        }
        s.WorstMs = WorstMs(target, oneSec, freq);

        // %1 dusuk: son 10 sn'deki kare surelerinin en kotu %1'i (99. yuzdelik)
        List<double> ms = new List<double>();
        for (int i = 1; i < target.Count; i++)
            ms.Add((target[i] - target[i - 1]) * 1000.0 / freq);
        ms.Sort();
        double worst = ms[Math.Min(ms.Count - 1, (int)(ms.Count * 0.99))];
        s.Low1Fps = worst > 0 ? 1000.0 / worst : 0;
        return s;
    }

    // since ve sonrasindaki zaman damgalari arasindaki en buyuk fark (ms); iki damgadan azsa 0
    public static double WorstMs(List<long> stamps, long since, long freq)
    {
        double worst = 0;
        for (int i = stamps.Count - 1; i > 0 && stamps[i - 1] >= since; i--)
        {
            double d = (stamps[i] - stamps[i - 1]) * 1000.0 / freq;
            if (d > worst) worst = d;
        }
        return worst;
    }

    static int CountSince(List<long> l, long since)
    {
        int n = 0;
        for (int i = l.Count - 1; i >= 0 && l[i] >= since; i--) n++;
        return n;
    }

    string NameOf(int pid)
    {
        string n;
        if (names.TryGetValue(pid, out n)) return n;
        try
        {
            using (Process p = Process.GetProcessById(pid)) n = p.ProcessName;
        }
        catch (Exception)
        {
            n = "pid " + pid;
        }
        names[pid] = n;
        return n;
    }
}
