using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

// CPU frekans tavani + turbo boost ayarlayici - WinForms, .NET Framework 4.5 / C# 5
//
// Windows guc planindaki "En yuksek islemci frekansi" (PROCFREQMAX) ve
// "Islemci performansini artirma modu" (PERFBOOSTMODE) ayarlarini degistirir.
// Islemci tavan frekansin ustune (boost dahil) cikmaz.
//
// Arguman: --tray  -> pencere acmadan tepside baslar.
// Acilista son secili kayitli profil uygulanir; ozel (kaydedilmemis) ayardaysa Sessiz.
//
// Sürüm notları: CHANGELOG.md (kökte, exe'ye gömülü; okuyucu ReleaseNotes.cs, pencere ReleaseNotesView.cs; Ayarlar › Hakkında › Sürüm notları ›)
//
// Numara: dönem.büyük.yayın.GünDerleme (ortak sürüm indeksi, İş Günlüğü ile aynı). Eskiden 1.0.0 / 1.0.1 / 1.1.0 / 1.2.0
// denen sürümler dönem 0'a alındığında 0.10.0 / 0.10.1 / 0.11.0 / 0.12.0 oldu (üstteki 0.2-0.9 zaten büyük numaralarıydı).
// Numarayı tools\yayinla.ps1 verir ve Version.cs'e yazar; elle değiştirilmez. Yeni yayın maddesi CHANGELOG.md'de [Unreleased] altına ÖNCE yazılır; yayinla.ps1 onu sürüme taşır.

[assembly: System.Reflection.AssemblyTitle(AppInfo.Name)]
[assembly: System.Reflection.AssemblyProduct(AppInfo.Name)]
[assembly: System.Reflection.AssemblyDescription(AppInfo.Category)]
[assembly: System.Reflection.AssemblyCompany("antagonist.g")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 antagonist.g")]
// Sürüm numarası (AssemblyVersion, AssemblyFileVersion, AssemblyInformationalVersion): Version.cs

static class Program
{
    [STAThread]
    // --tray        : pencere acmadan tepside basla
    // --enable-fan  : (UAC ile yukseltilmis) fan icin zamanlanmis gorevi kur
    // --elevated    : zamanlanmis gorevden (yonetici olarak) baslatildi
    // --restart     : dil degisince program kendini yeniden acti; eski ornek kapanana kadar bekler
    // --reset       : pencere acmadan islemci ve ekran karti sinirini, Windows ile baslat kaydini ve yonetici gorevini geri al, cik
    static void Main(string[] args)
    {
        CommandLine cl = CommandLine.Parse(args);
        bool tray = cl.Tray;
        bool enableFan = cl.EnableFan;
        bool fromTask = cl.FromTask;
        bool elevated = Elevation.IsElevated();

        // Dil: ayardan (dosya yoksa ya da okunamazsa Windows dili); sonraki her yazi bunu kullanir.
        Settings settings = Settings.Load();
        Lang.Current = Lang.Resolve(settings.Language, Lang.WindowsIsTurkish());

        // --reset: pencere acmadan her siniri geri alir ve cikar (kaldirici cagirir). Ekran karti kilidi yonetici ister.
        if (cl.Reset)
        {
            if (!elevated)
            {
                Elevation.RelaunchElevated("--reset");
                return;
            }
            Environment.ExitCode = ResetEverything();
            return;
        }

        // Gorevden baslatildiysa tepside mi acilacagini yetkisiz ornek dosyaya yazmistir.
        if (fromTask && settings.HandoffTray)
        {
            tray = true;
            settings.HandoffTray = false;
            settings.Save();
        }

        // Exe tasindiysa gorev eski konumu baslatir; o durumda gorev kullanilmaz.
        bool taskMoved = settings.FanEnabled && settings.TaskExePath.Length > 0 &&
                         !Elevation.SamePath(settings.TaskExePath, Application.ExecutablePath);

        // Yonetici olarak calisiyorsak gorevi bu exe'ye gore yeniden kur (sessizce).
        if (settings.FanEnabled && elevated && !enableFan &&
            !Elevation.SamePath(settings.TaskExePath, Application.ExecutablePath))
        {
            if (Elevation.CreateTask() == null)
            {
                settings.TaskExePath = Application.ExecutablePath;
                settings.Save();
                taskMoved = false;
            }
        }

        // Fan acik ve yetki yoksa: gorev uzerinden (UAC sormadan) yonetici olarak yeniden basla.
        if (settings.FanEnabled && !taskMoved && !elevated && cl.MayRunTask && !AlreadyRunning())
        {
            settings.HandoffTray = tray;
            settings.Save();
            if (Elevation.RunTask()) return;
            settings.HandoffTray = false;
            settings.Save();
        }

        if (enableFan && elevated)
        {
            string error = Elevation.CreateTask();
            if (error == null)
            {
                settings.FanEnabled = true;
                settings.TaskExePath = Application.ExecutablePath;
                settings.Save();
            }
            else
            {
                MessageBox.Show(Lang.T("Yönetici görevi oluşturulamadı:\n", "Couldn't create the admin task:\n") + error, AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // Yeniden baslatmada onceki ornek kapanana kadar beklenir.
        bool handoff = cl.Handoff;
        System.Threading.Mutex mutex = null;
        bool owned = false;
        try
        {
            mutex = new System.Threading.Mutex(false, MutexName);
            try
            {
                owned = mutex.WaitOne(handoff ? 10000 : 0);
            }
            catch (System.Threading.AbandonedMutexException)
            {
                owned = true;
            }
        }
        catch (UnauthorizedAccessException)
        {
            // yonetici olarak calisan bir ornek mutex'i tutuyor
        }

        if (!owned)
        {
            if (!tray)
                MessageBox.Show(AppInfo.Name + Lang.T(" zaten çalışıyor.\nSistem tepsisine bakın.", " is already running.\nCheck the system tray."), AppInfo.Name);
            return;
        }

        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(tray));
        }
        finally
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }

    const string MutexName = "Local\\" + AppInfo.Name + ".SingleInstance";

    // Cikis kodu: 0 hepsi tamam, 1 en az bir adim olmadi
    static int ResetEverything()
    {
        int stuck = UndoLimits.CloseOthers(AppInfo.Name);
        List<string> failed = UndoLimits.Run(UnlockGpu, delegate { AutoStart.Set(false); }, Elevation.DeleteTask);
        return stuck == 0 && failed.Count == 0 ? 0 : 1;
    }

    // Ekran karti yoksa ya da surucu kilidi desteklemiyorsa geri alinacak bir sey yoktur (NVML 3 = desteklenmiyor)
    static int UnlockGpu()
    {
        if (NvGpu.Open() != null) return 0;
        int code = NvGpu.ResetLockedClocks();
        NvGpu.Close();
        return code == 3 ? 0 : code;
    }

    static bool AlreadyRunning()
    {
        try
        {
            using (System.Threading.Mutex m = System.Threading.Mutex.OpenExisting(MutexName))
                return true;
        }
        catch (System.Threading.WaitHandleCannotBeOpenedException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }
}

// ---- yonetici yetkisi (fan okuma icin) -------------------------------------
//
// Uygulama normalde yetkisiz calisir. Kullanici fan bilgisini actiginda bir kez UAC
// sorulur ve "en yuksek yetkiyle" calisan bir zamanlanmis gorev kurulur; sonraki
// acilislar bu gorev uzerinden UAC sormadan yonetici olarak baslar.

static class Elevation
{
    public const string TaskName = AppInfo.Name + "Elevated";

    public static bool IsElevated()
    {
        try
        {
            using (System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent())
                return new System.Security.Principal.WindowsPrincipal(id)
                    .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch (Exception)
        {
            return false;
        }
    }

    // UAC ile kendini yonetici olarak baslatir; kullanici iptal ederse false.
    public static bool RelaunchElevated(string arguments)
    {
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath, arguments);
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            Process.Start(psi);
            return true;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;   // UAC reddedildi
        }
    }

    public static bool SamePath(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static bool TaskExists()
    {
        return Schtasks("/query /tn \"" + TaskName + "\"") == 0;
    }

    public static bool RunTask()
    {
        return TaskExists() && Schtasks("/run /tn \"" + TaskName + "\"") == 0;
    }

    public static void DeleteTask()
    {
        Schtasks("/delete /tn \"" + TaskName + "\" /f");
    }

    // Yonetici olarak cagrilmali. Hata yoksa null.
    public static string CreateTask()
    {
        string sid;
        using (System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent())
            sid = id.User.Value;

        string xml =
            "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
            "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
            "  <RegistrationInfo><Description>" + AppInfo.Name + Lang.T(" - yonetici modu", " - admin mode") + "</Description></RegistrationInfo>\r\n" +
            "  <Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId>" +
            "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
            "  <Settings>\r\n" +
            "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
            "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
            "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
            "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
            "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
            "    <Priority>5</Priority>\r\n" +
            "  </Settings>\r\n" +
            "  <Actions Context=\"Author\"><Exec>" +
            "<Command>\"" + System.Security.SecurityElement.Escape(Application.ExecutablePath) + "\"</Command>" +
            "<Arguments>--elevated</Arguments></Exec></Actions>\r\n" +
            "</Task>\r\n";

        string file = Path.Combine(Path.GetTempPath(), AppInfo.Name + "_task.xml");
        try
        {
            File.WriteAllText(file, xml, Encoding.Unicode);
            string output;
            int exit = Schtasks("/create /tn \"" + TaskName + "\" /xml \"" + file + "\" /f", out output);
            return exit == 0 ? null : Lang.T("schtasks kod ", "schtasks code ") + exit + "\n" + output.Trim();
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
        finally
        {
            try { File.Delete(file); } catch (Exception) { }
        }
    }

    static int Schtasks(string arguments)
    {
        string output;
        return Schtasks(arguments, out output);
    }

    static int Schtasks(string arguments, out string output)
    {
        output = "";
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", arguments);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }
        catch (Exception ex)
        {
            output = ex.Message;
            return -1;
        }
    }
}

// ---- HP fan hizi (BIOS WMI, yonetici gerekir) ------------------------------
//
// HP Omen/Victus BIOS'unun WMI arayuzu (root\wmi hpqBIntM). Sadece okuma komutlari:
// 0x2D = fan seviyeleri (bayt basina bir fan, birim 100 RPM).

static class HpFan
{
    const uint CmdGaming = 0x20008;
    const uint TypeFanLevel = 0x2D;

    public static string BiosClass = "hpqBIntM";   // testler olmayan bir sinif verir

    static ManagementObject bios;
    static bool unavailable;

    // HP BIOS arayuzu hic yok (ilk yetkili okumada anlasilir)
    public static bool Unavailable { get { return unavailable; } }

    // RPM dizisi; okunamazsa null.
    public static int[] Read()
    {
        if (unavailable) return null;
        try
        {
            if (bios == null)
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\wmi", "SELECT * FROM " + BiosClass))
                    foreach (ManagementObject o in s.Get())
                    {
                        bios = o;
                        break;
                    }
                if (bios == null)
                {
                    unavailable = true;   // HP BIOS arayuzu yok
                    return null;
                }
            }

            ManagementObject input = new ManagementClass("root\\wmi", "hpqBDataIn", null).CreateInstance();
            input["Sign"] = new byte[] { 0x53, 0x45, 0x43, 0x55 };   // "SECU"
            input["Command"] = CmdGaming;
            input["CommandType"] = TypeFanLevel;
            input["Size"] = 4u;
            input["hpqBData"] = new byte[4];

            ManagementBaseObject args = bios.GetMethodParameters("hpqBIOSInt128");
            args["InData"] = input;
            ManagementBaseObject result = bios.InvokeMethod("hpqBIOSInt128", args, null);
            ManagementBaseObject output = (ManagementBaseObject)result["OutData"];
            if (Convert.ToUInt32(output["rwReturnCode"]) != 0) return null;

            byte[] data = (byte[])output["Data"];
            int count = Math.Min(2, data.Length);   // Victus/Omen: 2 fan
            int[] rpm = new int[count];
            for (int i = 0; i < count; i++) rpm[i] = data[i] * 100;
            return rpm;
        }
        catch (ManagementException ex)
        {
            if (ex.ErrorCode == ManagementStatus.InvalidClass) unavailable = true;   // HP olmayan bilgisayar
            bios = null;   // yetki yok ya da gecici hata
            return null;
        }
        catch (Exception)
        {
            bios = null;
            return null;
        }
    }
}

// ---- guc plani (powercfg) -------------------------------------------------

static class PowerLimit
{
    const string SubProcessor = "54533251-82be-4824-96c1-47b60b740d00";
    public const string FreqMax = "75b0ae3f-bce0-45a7-8c89-c9611c25e100";
    public const string BoostMode = "be337238-0d82-4146-a960-4f3749d470c7";
    public const string ThrottleMax = "bc5038f7-23e0-4960-96da-33abaf5935ec";
    public const string ThrottleMin = "893dee8e-2bef-41e0-89c6-b55d0929964c";
    // "Islemci guc verimliligi sinifi 1" kopyalari (hibrit Intel'de performans cekirdekleri)
    const string FreqMax1 = "75b0ae3f-bce0-45a7-8c89-c9611c25e101";
    const string ThrottleMax1 = "bc5038f7-23e0-4960-96da-33abaf5935ed";
    const string ThrottleMin1 = "893dee8e-2bef-41e0-89c6-b55d0929964d";
    const uint MinStateFloor = 5;

    // Kart bu temsilcilerden okur ve yazar: deneme araclari gercek guc planina dokunmasin diye degistirir.
    public static CpuReadFn Reader = Read;
    public static CpuWriteFn Writer = WriteAll;
    public static Func<Guid?> OverlayReader = ActiveOverlay;
    public static Func<Guid, bool> OverlayWriter = SetOverlay;

    // powercfg ciktisi yerellestirildigi icin etiketlere bakmiyoruz:
    // son iki 0x........ degeri AC ve DC indeksidir.
    public static bool Read(string setting, out uint ac, out uint dc)
    {
        ac = 0;
        dc = 0;
        string output;
        if (Run("/qh SCHEME_CURRENT " + SubProcessor + " " + setting, out output) != 0) return false;

        MatchCollection m = Regex.Matches(output, "0x[0-9a-fA-F]{8}");
        if (m.Count < 2) return false;

        ac = Convert.ToUInt32(m[m.Count - 2].Value.Substring(2), 16);
        dc = Convert.ToUInt32(m[m.Count - 1].Value.Substring(2), 16);
        return true;
    }

    // capMhz: 0 = sinirsiz, -1 = degistirme.  boost: mod (0 kapali, 1 etkin, 2 agresif), -1 = degistirme.
    // Hata varsa mesaj, yoksa null doner.
    // percent: "En yuksek islemci durumu" (10-100), -1 = degistirme.
    public static string WriteAll(int capMhz, int boost, int percent, bool ac, bool dc)
    {
        // Sinir isteniyorsa "En iyi performans" modu sinirlari ezmesin.
        bool limiting = capMhz > 0 || (percent >= 0 && percent < 100);
        if (limiting && ActiveOverlay() == OverlayBestPerformance)
            SetOverlay(Guid.Empty);

        string error;
        // "En dusuk islemci durumu" yuksekse (bazi planlarda %80) islemci o tabanin altina
        // inemez ve tavan tutmaz; sinir uygulanirken Windows varsayilanina (%5) cekilir.
        uint minAc, minDc;
        if (limiting && Read(ThrottleMin, out minAc, out minDc))
        {
            if ((error = Set(ThrottleMin, MinStateFloor, ac && minAc > MinStateFloor, dc && minDc > MinStateFloor)) != null)
                return error;
        }
        if (limiting && Read(ThrottleMin1, out minAc, out minDc))
            Set(ThrottleMin1, MinStateFloor, ac && minAc > MinStateFloor, dc && minDc > MinStateFloor);

        if (capMhz >= 0 && (error = Set(FreqMax, (uint)capMhz, ac, dc)) != null) return error;
        if (boost >= 0 && (error = Set(BoostMode, (uint)boost, ac, dc)) != null) return error;
        if (percent >= 0 && (error = Set(ThrottleMax, (uint)percent, ac, dc)) != null) return error;

        // P/E cekirdekli (hibrit) islemcilerde ayni ayarin "sinif 1" kopyasi performans
        // cekirdeklerine uygulanir; yazilmazsa yalnizca verimlilik cekirdekleri sinirlanir.
        // Hibrit olmayan islemcilerde etkisizdir; eski Windows'ta ayar yoksa hata yok sayilir.
        if (capMhz >= 0) Set(FreqMax1, (uint)capMhz, ac, dc);
        if (percent >= 0) Set(ThrottleMax1, (uint)percent, ac, dc);

        return Exec("/setactive SCHEME_CURRENT");
    }

    // ---- Windows 11 guc modu (overlay) ----
    // Ayarlar > Guc > Guc modu. Overlay plan ayarlarinin ustune yazilir: "En iyi performans"
    // (AC'de) en dusuk islemci durumunu %100'e cekiyor, o zaman islemci nominal hizin altina
    // inemez ve MHz tavani / yuzde ayari etkisiz kalir. Sinir uygulanirken Dengeli'ye alinir.
    public static readonly Guid OverlayBestPerformance = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");
    public static readonly Guid OverlayBestEfficiency = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");

    [System.Runtime.InteropServices.DllImport("powrprof.dll")]
    static extern uint PowerGetEffectiveOverlayScheme(out Guid overlay);

    [System.Runtime.InteropServices.DllImport("powrprof.dll")]
    static extern uint PowerSetActiveOverlayScheme(Guid overlay);

    // Overlay okunamazsa (eski Windows) null doner.
    public static Guid? ActiveOverlay()
    {
        try
        {
            Guid g;
            return PowerGetEffectiveOverlayScheme(out g) == 0 ? g : (Guid?)null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static bool SetOverlay(Guid overlay)
    {
        try
        {
            return PowerSetActiveOverlayScheme(overlay) == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string OverlayName(Guid? overlay)
    {
        if (overlay == null) return "?";
        if (overlay.Value == Guid.Empty) return Lang.T("Dengeli", "Balanced");
        if (overlay.Value == OverlayBestPerformance) return Lang.T("En iyi performans", "Best performance");
        if (overlay.Value == OverlayBestEfficiency) return Lang.T("En iyi güç verimliliği", "Best power efficiency");
        return Lang.T("özel", "custom");
    }

    public static string ActivePlanName()
    {
        string output;
        if (Run("/getactivescheme", out output) != 0) return "?";
        Match m = Regex.Match(output.Trim(), @"\(([^)]+)\)\s*$");
        return m.Success ? m.Groups[1].Value : "?";
    }

    static string Set(string setting, uint value, bool ac, bool dc)
    {
        string error;
        if (ac && (error = Exec("/setacvalueindex SCHEME_CURRENT " + SubProcessor + " " + setting + " " + value)) != null)
            return error;
        if (dc && (error = Exec("/setdcvalueindex SCHEME_CURRENT " + SubProcessor + " " + setting + " " + value)) != null)
            return error;
        return null;
    }

    static string Exec(string arguments)
    {
        string output;
        int exit = Run(arguments, out output);
        if (exit == 0) return null;
        return Lang.T("powercfg başarısız (kod ", "powercfg failed (code ") + exit + ").\n" + output.Trim();
    }

    static int Run(string arguments, out string output)
    {
        ProcessStartInfo psi = new ProcessStartInfo("powercfg.exe", arguments);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);

        using (Process p = Process.Start(psi))
        {
            string o = p.StandardOutput.ReadToEnd();
            string e = p.StandardError.ReadToEnd();
            p.WaitForExit();
            output = o + e;
            return p.ExitCode;
        }
    }
}

// ---- profil ve ayarlar ----------------------------------------------------

class Profile
{
    public string Name;
    public CpuSide Ac = new CpuSide(), Dc = new CpuSide();   // sarj ve pil tarafi
    public CpuSide Cpu { set { Ac = value; Dc = value; } }   // iki tarafa ayni deger
    public bool TwoSided { get { return !Ac.Same(Dc); } }
    public int GpuMode = -1;    // -1 = ekran kartina dokunma; GpuLimiter.Mode*
    public int GpuValue;        // guc modunda watt, frekans modunda MHz
    public int Order;           // siralama (BuildProfiles icinde)
    public bool BuiltIn;        // hazir profil (Full, Sessiz)
    public bool Locked;         // silinemez (yalniz Full)

    public const string FullName = "Full Speed";
    public const string QuietName = "Sessiz";

    // Ekranda gorunen ad: hazir Sessiz dile gore (Quiet); dosyaya hep Name yazilir. Uzerine kaydedilmis (kullanici) Sessiz oldugu gibi kalir.
    public string DisplayName { get { return BuiltIn && Name == QuietName ? Lang.T("Sessiz", "Quiet") : Name; } }

    public override string ToString()
    {
        return DisplayName;
    }

    // ad|sarjTavan|sarjBoost|sarjYuzde|pilTavan|pilBoost|pilYuzde|gpuMod|gpuDeger; baska bicimde null.
    public static Profile Parse(string line)
    {
        string[] parts = line.Split('|');
        if (parts.Length != 9 || parts[0].Length == 0) return null;
        Profile p = new Profile();
        p.Name = parts[0];
        p.Ac = ParseSide(parts, 1);
        p.Dc = ParseSide(parts, 4);
        int mode = Settings.ToInt(parts[7], -1);
        if (mode >= GpuLimiter.ModeNone && mode <= GpuLimiter.ModeClock)
        {
            p.GpuMode = mode;
            p.GpuValue = Math.Max(0, Settings.ToInt(parts[8], 0));
        }
        return p;
    }

    static CpuSide ParseSide(string[] parts, int at)
    {
        int boost = Settings.ToInt(parts[at + 1], -1);
        return new CpuSide(Math.Max(0, Settings.ToInt(parts[at], 0)),
            boost >= 0 && boost <= 2 ? boost : -1,
            Math.Max(10, Math.Min(100, Settings.ToInt(parts[at + 2], 100))));
    }

    public string ToLine()
    {
        return Name + "|" + SideLine(Ac) + "|" + SideLine(Dc) + "|" + GpuMode + "|" + GpuValue;
    }

    static string SideLine(CpuSide c)
    {
        return c.CapMhz + "|" + c.Boost + "|" + c.Percent;
    }

    // 2400 -> "2,4 GHz" (Turkce ondalik, tek basamak).
    public static string Ghz1(int mhz)
    {
        return (mhz / 1000.0).ToString("F1", Lang.Culture) + " GHz";
    }

    // Tek yazim: "CPU 2,4 GHz · %80 · GPU 50 W"; yalniz siniri olan taraf, hic yoksa "". Boost yazilmaz.
    // Sarj ve pil farkliysa hangi kaynakta oldugu yazilir.
    public string Summary()
    {
        List<string> parts = new List<string>();
        string ac = Ac.Text(), dc = Dc.Text();
        if (ac != dc)
            parts.Add(ac.Length == 0 ? "CPU " + Lang.T("pilde ", "on battery ") + dc
                    : dc.Length == 0 ? "CPU " + Lang.T("şarjda ", "plugged in ") + ac
                    : "CPU " + Lang.T("şarjda ", "plugged in ") + ac + ", " + Lang.T("pilde ", "on battery ") + dc);
        else if (ac.Length > 0) parts.Add("CPU " + ac);
        if (GpuMode == GpuLimiter.ModePower) parts.Add("GPU " + GpuValue + " W");
        else if (GpuMode == GpuLimiter.ModeClock) parts.Add("GPU " + Ghz1(GpuValue));
        return string.Join(" · ", parts.ToArray());
    }

    // Bu profil, secili ekran karti ayariyla uyusuyor mu?
    public bool GpuMatches(int mode, int watt, int mhz)
    {
        if (GpuMode < 0) return true;
        if (GpuMode != mode) return false;
        return mode == GpuLimiter.ModeNone || GpuValue == (mode == GpuLimiter.ModePower ? watt : mhz);
    }
}

// Profil listelerinin iki satiri (ustte ad, altta sinirlar) ve acilir listenin eni.
static class ProfileText
{
    const int ListPad = 26, ListMax = 380;

    public static string Sub(Profile p)
    {
        string s = p.Summary();
        return s.Length == 0 ? BadgeText.NoLimit : s;
    }

    // Degismis profilde alt satir canli ayarin ozeti olur (kayitli deger ayrica ustu cizili cizilir)
    public static string Sub(Profile saved, Profile live, bool edited)
    {
        return Sub(edited && live != null ? live : saved);
    }

    // En uzun satir + ic bosluk: en az kutu eni, en cok 380 px ve ekranin sag kenarina kalan yer
    public static int ListWidth(int widest, int boxWidth, int screenRoom)
    {
        return Math.Max(boxWidth, Math.Min(widest + ListPad, Math.Min(ListMax, screenRoom)));
    }
}

// Tepsi simgesinin yazisi (NotifyIcon en cok 63 harf): "ad · ozet" + "CPU 58 °C · GPU 71 °C".
static class TrayTip
{
    public const int MaxLength = 63;
    public static string NoProfileName { get { return Lang.T("Profil yok", "No profile"); } }

    // profileName == null: ayar hicbir profilde degil. edited: profil secili ama ayar ondan farkli
    // ("<ad> · değişti"). Okunamayan sicaklik (NaN / -1) yazilmaz.
    public static string Build(string profileName, bool edited, string summary, double cpuTempC, int gpuTempC)
    {
        string name = profileName == null ? NoProfileName : edited ? profileName + " · " + BadgeText.Edited : profileName;
        string first = name + " · " + (summary.Length == 0 ? BadgeText.NoLimit : summary);
        List<string> temps = new List<string>();
        if (!double.IsNaN(cpuTempC)) temps.Add("CPU " + cpuTempC.ToString("F0", CultureInfo.InvariantCulture) + " °C");
        if (gpuTempC >= 0) temps.Add("GPU " + gpuTempC + " °C");
        string tip = temps.Count == 0 ? first : first + "\n" + string.Join(" · ", temps.ToArray());
        if (tip.Length <= MaxLength) return tip;
        // once ikinci satir atilir, sonra birinci satir kesilir
        if (first.Length <= MaxLength) return first;
        return first.Substring(0, MaxLength - 1) + "…";
    }
}

// Profilin ayarla iliskisi: uyuyor (etkin), farkli (degisti) ya da ayar hicbir profilde degil. Hesaplanir, saklanmaz.
enum ProfileKind { Active, Edited, None }

static class ProfileState
{
    public static ProfileKind Of(Profile cur, bool matches)
    {
        if (cur == null) return ProfileKind.None;
        return matches ? ProfileKind.Active : ProfileKind.Edited;
    }
}

// Yeni profil adi: dosya bicimini bozan | ve = silinir; hazir adlar ve var olanlar alinamaz (tr-TR, buyuk-kucuk fark etmez).
enum NameCheck { Free, Empty, Reserved, Exists }

static class ProfileNames
{
    public static string Clean(string name)
    {
        return (name ?? "").Replace('|', ' ').Replace('=', ' ').Trim();
    }

    public static NameCheck Check(string name, bool baseDeleted, List<Profile> custom)
    {
        string n = Clean(name);
        if (n.Length == 0) return NameCheck.Empty;
        CultureInfo tr = CultureInfo.GetCultureInfo("tr-TR");
        if (string.Compare(n, Profile.FullName, true, tr) == 0) return NameCheck.Reserved;
        if (!baseDeleted && (string.Compare(n, Profile.QuietName, true, tr) == 0 || string.Equals(n, "Quiet", StringComparison.OrdinalIgnoreCase)))
            return NameCheck.Exists;   // hazir Sessiz iki dilde de dolu
        foreach (Profile c in custom)
            if (string.Compare(c.Name, n, true, tr) == 0) return NameCheck.Exists;
        return NameCheck.Free;
    }
}

// Acilista ne yapilacak: ApplyLast son profili uygular; Keep degismis ayari oldugu gibi birakir
// (yalniz ekran karti dosyadan uygulanir); ApplyBase Sessiz'i uygular (eski dosya); Nothing hicbirini.
enum StartupAction { ApplyLast, Keep, ApplyBase, Nothing }

static class Startup
{
    public static StartupAction Choose(bool lastProfileExists, bool edited, bool baseExists)
    {
        if (edited) return StartupAction.Keep;
        if (lastProfileExists) return StartupAction.ApplyLast;
        return baseExists ? StartupAction.ApplyBase : StartupAction.Nothing;
    }
}

class Settings
{
    public string LastProfile = "";   // son secilen profilin adi; "" = ayar hicbir profilde degil (ya da eski dosya)
    public bool ProfileEdited;        // kapanirken ayar secili profilden farkliydi (ya da profil yoktu): acilista profil uygulanmaz
    public int PeakMhz;               // olculen en yuksek hiz
    public CpuWhen When;          // islemci siniri hangi guc kaynaginda (her zaman / yalniz pilde / prizde)
    public bool CpuSplit;         // sarj ve pil icin ayri sinir (Ayarlar > Davranis)
    public bool FanEnabled;       // fan bilgisi acik (yonetici gorevi kurulu)
    public bool HandoffTray;      // gorevden baslayan ornek tepside acilsin
    public bool TrayEnabled = true;   // tepside calis (simge); kapaliysa normal pencere gibi
    public bool CloseToTray = true;   // X tepsiye indirir, kucult gorev cubuguna; false: kucult tepsiye, X kapatir
    public List<string> ProfileOrder = new List<string>();   // kullanicinin profil sirasi (adlar)
    public string TaskExePath = "";   // yonetici gorevinin baslattigi exe (tasinma kontrolu)
    public List<Profile> Custom = new List<Profile>();
    public int GpuMode;           // secili ekran karti siniri (GpuLimiter.Mode*)
    public int GpuWatt;           // son guc hedefi (0 = hic secilmedi)
    public int GpuMhz;            // son frekans tavani (0 = hic secilmedi)
    public int LastPageWide = 0;  // genis duzende son acilan sayfa (0 Hiz siniri, 1 Izleyici, 2 Ayarlar)
    public int LastPageTall = 1;  // uzun duzende son acilan sayfa
    public bool BaseDeleted;      // hazir Sessiz profili silindi (geri gelmez)
    public int ThemeMode;         // 0 Windows'a uyar, 1 hep acik, 2 hep koyu
    public int Language;          // 0 Windows diline uyar, 1 Turkce, 2 English (Lang.Resolve)
    public bool HeatGuard;        // sicaklik korumasi acik
    public int HeatCpu = 90;      // islemci siniri (derece, 60-105)
    public int HeatGpu = 85;      // ekran karti siniri
    public string HeatProfile = "";   // asilinca gecilecek profil; "" = yalniz bildir
    public bool RamGuard;         // RAM bekcisi acik
    public int RamStartMb = 2560; // bos RAM bunun altina inince bosalt (MB, 512 - 7680)
    public int RamTargetMb = 3072;   // bos RAM bu degere cikana kadar bosalt (MB, en az baslangic + 512)
    public List<string> RamExclude = new List<string>();   // bosaltilmayacak program adlari
    public int Refresh;           // yenileme hizi: 0, 1, 2 -> 1, 2, 5 sn
    public bool UpdateCheck = true;   // guncellemeleri denetle
    public string UpdateLast = "";    // son BASARILI denetim gunu (yyyy-MM-dd)
    public string UpdateState = "", UpdateVersion = "", UpdateUrl = "", UpdateAt = "";   // son basarili sonuc ve saati (yyyy-MM-dd HH:mm); acilista geri gelir
    public string UpdateNotified = "";   // tepsi haberi en son bu surum icin verildi
    public string NotesSeen = "";     // surum notlari penceresi en son bu surumde acildi ("" = hic / eski dosya)
    public string NotesAnnounced = "";   // "guncellendi" bildirimi bu surum icin gosterildi

    public const int HeatMin = 60, HeatMax = 105;
    public const int RamMinMb = 512, RamMaxMb = 8192;

    public static string FilePathPublic { get { return FilePath; } }
    public static string PathOverride = null;   // yalniz deneme araci: sifirlama gercek klasore yazmasin

    static string FilePath
    {
        get
        {
            return PathOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                AppInfo.Name, "settings.ini");
        }
    }

    public static int ToInt(string s, int fallback)
    {
        int v;
        return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
    }

    public static Settings Parse(IEnumerable<string> lines)
    {
        Settings s = new Settings();
        foreach (string line in lines)
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim();
            string val = line.Substring(eq + 1).Trim();

            if (key == "LastProfile") s.LastProfile = val;
            else if (key == "ProfileEdited") s.ProfileEdited = val == "1";
            else if (key == "PeakMhz") s.PeakMhz = Math.Max(0, ToInt(val, 0));
            else if (key == "CpuWhen") s.When = (CpuWhen)Math.Max(0, Math.Min(2, ToInt(val, 0)));
            else if (key == "CpuSplit") s.CpuSplit = val == "1";
            else if (key == "FanEnabled") s.FanEnabled = val == "1";
            else if (key == "HandoffTray") s.HandoffTray = val == "1";
            else if (key == "TrayEnabled") s.TrayEnabled = val != "0";
            else if (key == "CloseToTray") s.CloseToTray = val != "0";
            else if (key == "ProfileOrder" && val.Length > 0) s.ProfileOrder.AddRange(val.Split('|'));
            else if (key == "TaskExePath") s.TaskExePath = val;
            else if (key == "GpuMode") s.GpuMode = Math.Max(0, Math.Min(GpuLimiter.ModeClock, ToInt(val, 0)));
            else if (key == "GpuWatt") s.GpuWatt = Math.Max(0, ToInt(val, 0));
            else if (key == "GpuMhz") s.GpuMhz = Math.Max(0, ToInt(val, 0));
            else if (key == "LastPageWide") s.LastPageWide = Math.Max(0, Math.Min(2, ToInt(val, 0)));
            else if (key == "LastPageTall") s.LastPageTall = Math.Max(0, Math.Min(2, ToInt(val, 1)));
            else if (key == "BaseDeleted") s.BaseDeleted = val == "1";
            else if (key == "ThemeMode") s.ThemeMode = Math.Max(0, Math.Min(2, ToInt(val, 0)));
            else if (key == "Language") s.Language = Math.Max(0, Math.Min(2, ToInt(val, 0)));
            else if (key == "HeatGuard") s.HeatGuard = val == "1";
            else if (key == "HeatCpu") s.HeatCpu = Math.Max(HeatMin, Math.Min(HeatMax, ToInt(val, 90)));
            else if (key == "HeatGpu") s.HeatGpu = Math.Max(HeatMin, Math.Min(HeatMax, ToInt(val, 85)));
            else if (key == "HeatProfile") s.HeatProfile = val;
            else if (key == "RamGuard") s.RamGuard = val == "1";
            else if (key == "RamStartMb") s.RamStartMb = Math.Max(RamMinMb, Math.Min(RamMaxMb - global::RamGuard.GapMb, ToInt(val, 2560)));
            else if (key == "RamTargetMb") s.RamTargetMb = Math.Min(RamMaxMb, ToInt(val, 3072));
            else if (key == "RamExclude") s.RamExclude = RamNames(val);
            else if (key == "Refresh") s.Refresh = Math.Max(0, Math.Min(2, ToInt(val, 0)));
            else if (key == "UpdateCheck") s.UpdateCheck = val != "0";
            else if (key == "UpdateLast") s.UpdateLast = val;
            else if (key == "UpdateState") s.UpdateState = val;
            else if (key == "UpdateVersion") s.UpdateVersion = val;
            else if (key == "UpdateUrl") s.UpdateUrl = val;
            else if (key == "UpdateAt") s.UpdateAt = val;
            else if (key == "UpdateNotified") s.UpdateNotified = val;
            else if (key == "NotesSeen") s.NotesSeen = val;
            else if (key == "NotesAnnounced") s.NotesAnnounced = val;
            else if (key == "Profile")
            {
                Profile p = Profile.Parse(val);
                if (p != null) s.Custom.Add(p);
            }
        }
        s.RamTargetMb = Math.Max(s.RamTargetMb, s.RamStartMb + global::RamGuard.GapMb);   // satir sirasi fark etmesin
        DropReserved(s);
        return s;
    }

    // "a.exe|b" -> tekrarsiz, bossuz liste (buyuk/kucuk harf ve ".exe" farki sayilmaz; ilk yazilis kalir)
    static List<string> RamNames(string val)
    {
        List<string> names = new List<string>();
        HashSet<string> seen = new HashSet<string>();
        foreach (string n in val.Split('|'))
            if (n.Trim().Length > 0 && seen.Add(global::RamGuard.Norm(n))) names.Add(n.Trim());
        return names;
    }

    public static bool SameName(string a, string b)
    {
        return string.Compare(a, b, true, CultureInfo.GetCultureInfo("tr-TR")) == 0;
    }

    // Hazir profile ait ad (Sessiz yalniz silinmemisse hazirdir)
    public static bool IsReserved(Settings s, string name)
    {
        return SameName(name, Profile.FullName) || (!s.BaseDeleted && SameName(name, Profile.QuietName));
    }

    // "Varsayilanlara don": bu bilgisayara ait olanlar korunur (yonetici modu ve gorevi, olculen tepe hiz)
    public static Settings ResetKeeping(Settings old)
    {
        return new Settings
        {
            FanEnabled = old.FanEnabled, TaskExePath = old.TaskExePath, HandoffTray = old.HandoffTray, PeakMhz = old.PeakMhz,
            NotesSeen = old.NotesSeen, NotesAnnounced = old.NotesAnnounced, Language = old.Language
        };
    }

    // Hazir adlari tasiyan kullanici profilleri atilir.
    public static void DropReserved(Settings s)
    {
        s.Custom.RemoveAll(delegate(Profile p) { return IsReserved(s, p.Name); });
    }

    public List<string> ToLines()
    {
        List<string> lines = new List<string>();
        lines.Add("LastProfile=" + LastProfile);
        lines.Add("ProfileEdited=" + (ProfileEdited ? "1" : "0"));
        lines.Add("PeakMhz=" + PeakMhz);
        lines.Add("CpuWhen=" + (int)When);
        lines.Add("CpuSplit=" + (CpuSplit ? "1" : "0"));
        lines.Add("FanEnabled=" + (FanEnabled ? "1" : "0"));
        lines.Add("HandoffTray=" + (HandoffTray ? "1" : "0"));
        lines.Add("TrayEnabled=" + (TrayEnabled ? "1" : "0"));
        lines.Add("CloseToTray=" + (CloseToTray ? "1" : "0"));
        if (ProfileOrder.Count > 0) lines.Add("ProfileOrder=" + string.Join("|", ProfileOrder.ToArray()));
        lines.Add("TaskExePath=" + TaskExePath);
        lines.Add("GpuMode=" + GpuMode);
        lines.Add("GpuWatt=" + GpuWatt);
        lines.Add("GpuMhz=" + GpuMhz);
        lines.Add("LastPageWide=" + LastPageWide);
        lines.Add("LastPageTall=" + LastPageTall);
        if (BaseDeleted) lines.Add("BaseDeleted=1");
        lines.Add("ThemeMode=" + ThemeMode);
        lines.Add("Language=" + Language);
        lines.Add("HeatGuard=" + (HeatGuard ? "1" : "0"));
        lines.Add("HeatCpu=" + HeatCpu);
        lines.Add("HeatGpu=" + HeatGpu);
        lines.Add("HeatProfile=" + HeatProfile);
        lines.Add("RamGuard=" + (RamGuard ? "1" : "0"));
        lines.Add("RamStartMb=" + RamStartMb);
        lines.Add("RamTargetMb=" + RamTargetMb);
        lines.Add("RamExclude=" + string.Join("|", RamExclude.ToArray()));
        lines.Add("Refresh=" + Refresh);
        lines.Add("UpdateCheck=" + (UpdateCheck ? "1" : "0"));
        lines.Add("UpdateLast=" + UpdateLast);
        lines.Add("UpdateState=" + UpdateState);
        lines.Add("UpdateVersion=" + UpdateVersion);
        lines.Add("UpdateUrl=" + UpdateUrl);
        lines.Add("UpdateAt=" + UpdateAt);
        lines.Add("UpdateNotified=" + UpdateNotified);
        lines.Add("NotesSeen=" + NotesSeen);
        lines.Add("NotesAnnounced=" + NotesAnnounced);
        foreach (Profile p in Custom)
            lines.Add("Profile=" + p.ToLine());
        return lines;
    }

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath)) return Parse(File.ReadAllLines(FilePath, Encoding.UTF8));
        }
        catch (Exception)
        {
            // bozuk/okunamayan dosyada varsayilanlarla devam et
        }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllLines(FilePath, ToLines().ToArray(), new UTF8Encoding(false));
        }
        catch (Exception)
        {
            // kaydedilemezse bu oturumda gecerli kalir
        }
    }
}

// Windows Oyun Modu. Acikken oyunlarda PPM "GameMode" profili devreye girer; bu
// makinede (AMD/HP saglayici paketi) o profil tavani 0 (sinirsiz), en dusuk durumu %100
// yapar ve plan ayarlarimizi ezer. Kapatilirsa tavan oyunlarda da gecerli kalir.
static class GameModeSetting
{
    const string KeyPath = @"Software\Microsoft\GameBar";
    const string ValueName = "AutoGameModeEnabled";

    // Deger yoksa Windows varsayilani: acik.
    public static bool IsEnabled()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                object v = k == null ? null : k.GetValue(ValueName);
                return v == null || Convert.ToInt32(v) != 0;
            }
        }
        catch (Exception)
        {
            return true;
        }
    }

    public static void Set(bool enabled)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
            k.SetValue(ValueName, enabled ? 1 : 0, RegistryValueKind.DWord);
    }
}

static class AutoStart
{
    const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = AppInfo.Name;

    public static bool IsEnabled()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                return k != null && k.GetValue(ValueName) != null;
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void Set(bool enabled)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath, true))
        {
            if (k == null) throw new InvalidOperationException(Lang.T("Run anahtarı açılamadı.", "Couldn't open the Run key."));
            if (enabled) k.SetValue(ValueName, Command);
            else k.DeleteValue(ValueName, false);
        }
    }

    static string Command
    {
        get { return "\"" + Application.ExecutablePath + "\" --tray"; }
    }

    // Exe tasindiysa kayit eski konumu gosterir; acikken bu exe'ye guncellenir.
    public static void RepairPath()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath, true))
            {
                object v = k == null ? null : k.GetValue(ValueName);
                if (v != null && !string.Equals(Convert.ToString(v), Command, StringComparison.OrdinalIgnoreCase))
                    k.SetValue(ValueName, Command);
            }
        }
        catch (Exception)
        {
            // yazilamazsa eski kayit kalir
        }
    }
}

// ---- islemci bilgisi ------------------------------------------------------

class CpuInfo
{
    public string Name = "?";
    public int BusMhz = 100;
    public int BaseMhz;          // nominal (temel) frekans
    public int Cores, Threads;
    public int L2Kb, L3Kb;

    public static CpuInfo Read()
    {
        CpuInfo c = new CpuInfo();
        c.Threads = Environment.ProcessorCount;
        try
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                "SELECT Name, ExtClock, MaxClockSpeed, NumberOfCores, NumberOfLogicalProcessors, " +
                "L2CacheSize, L3CacheSize FROM Win32_Processor"))
            {
                foreach (ManagementBaseObject o in s.Get())
                {
                    c.Name = Convert.ToString(o["Name"]).Trim();
                    int ext = ToInt(o["ExtClock"]);
                    if (ext > 0) c.BusMhz = ext;
                    c.BaseMhz = ToInt(o["MaxClockSpeed"]);
                    c.Cores = ToInt(o["NumberOfCores"]);
                    int logical = ToInt(o["NumberOfLogicalProcessors"]);
                    if (logical > 0) c.Threads = logical;
                    c.L2Kb = ToInt(o["L2CacheSize"]);
                    c.L3Kb = ToInt(o["L3CacheSize"]);
                    break;
                }
            }
        }
        catch (Exception)
        {
            // WMI okunamazsa varsayilanlarla devam et
        }
        return c;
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

    public static string Size(int kb)
    {
        return kb >= 1024 ? (kb / 1024.0).ToString("0.#", Lang.Culture) + " MB" : kb + " KB";
    }
}

// ---- gorunum yardimcilari -------------------------------------------------

// Renkler: Windows temasina gore acik ya da koyu palet (Fluent notr tonlari).
// Ozel cizilen kontroller renkleri cizim aninda buradan okur; hazir kontroller
// (etiket, panel vb.) tema degisince ThemeApplier ile yeniden boyanir.
static class Theme
{
    public static bool Dark { get; private set; }

    // Temaya gore degisen renkler
    public static Color Back, Card, Border, Text, Muted, Track, Grid, Tile, TileHot, BaseLine, Input, Accent, Warn, Danger, Good;

    // Iki temada da ayni (dolgu/cizgi rengi, buyuk yazi)
    public static readonly Color Cap = Color.FromArgb(220, 60, 60);
    public static readonly Color Core = Color.FromArgb(234, 120, 20);
    public static readonly Color Caution = Color.FromArgb(217, 119, 6);

    static Theme()
    {
        Set(SystemPrefersDark());
    }

    // Ayarlar > Kisisellestirme > Renkler > "Uygulama modu"
    public static bool SystemPrefersDark()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                return v != null && Convert.ToInt32(v) == 0;
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Kullanici secimi (0 Windows'a uyar, 1 acik, 2 koyu) ve Windows'un modundan koyu mu olacagi
    public static bool Resolve(int mode, bool systemDark)
    {
        return mode == 2 || (mode != 1 && systemDark);
    }

    // Paleti degistirir; eski renk -> yeni renk eslemesi doner (kontrolleri yeniden boyamak icin).
    // Input haric tutulur: acik temada Card ile ayni oldugu icin eslemeyi bozardi; hazir giris
    // kontrolleri turune gore ayrica boyanir.
    public static Dictionary<int, Color> Set(bool dark)
    {
        Color[] before = Slots();
        Dark = dark;
        if (dark)
        {
            Back = Color.FromArgb(32, 32, 32);
            Card = Color.FromArgb(43, 43, 43);
            Border = Color.FromArgb(60, 60, 60);
            Text = Color.FromArgb(243, 243, 243);
            Muted = Color.FromArgb(160, 160, 160);
            Track = Color.FromArgb(72, 72, 72);
            Grid = Color.FromArgb(54, 54, 54);
            Tile = Color.FromArgb(50, 50, 50);
            TileHot = Color.FromArgb(62, 44, 28);
            BaseLine = Color.FromArgb(122, 122, 122);
            Input = Color.FromArgb(56, 56, 56);
            Accent = Color.FromArgb(96, 165, 250);
            Warn = Color.FromArgb(255, 122, 92);
            Danger = Color.FromArgb(240, 82, 71);
            Good = Color.FromArgb(74, 196, 120);
        }
        else
        {
            Back = Color.FromArgb(243, 244, 246);
            Card = Color.White;
            Border = Color.FromArgb(222, 225, 230);
            Text = Color.FromArgb(32, 33, 36);
            Muted = Color.FromArgb(110, 115, 125);
            Track = Color.FromArgb(226, 230, 236);
            Grid = Color.FromArgb(236, 238, 241);
            Tile = Color.FromArgb(248, 249, 251);
            TileHot = Color.FromArgb(255, 247, 237);
            BaseLine = Color.FromArgb(150, 155, 165);
            Input = Color.White;
            Accent = Color.FromArgb(37, 99, 235);
            Warn = Color.FromArgb(200, 70, 40);
            Danger = Color.FromArgb(217, 45, 32);
            Good = Color.FromArgb(22, 135, 75);
        }

        Dictionary<int, Color> map = new Dictionary<int, Color>();
        Color[] after = Slots();
        for (int i = 0; i < before.Length; i++)
            if (before[i].ToArgb() != after[i].ToArgb() && !map.ContainsKey(before[i].ToArgb()))
                map[before[i].ToArgb()] = after[i];
        return map;
    }

    static Color[] Slots()
    {
        return new Color[] { Back, Card, Border, Text, Muted, Track, Grid, Tile, TileHot, BaseLine, Accent, Warn, Danger, Good };
    }

    // Sicaklik rengi: 80 alti normal yazi rengi, 80 ve ustu dikkat
    public static Color ForTemp(double t)
    {
        return t >= 80 ? Warn : Text;
    }
}

// Tema degisince kontrol agacini yeniden boyar ve hazir Windows kontrollerini temaya uydurur.
static class ThemeApplier
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

    const int DwmUseImmersiveDarkMode = 20;   // Windows 10 20H1+ / 11

    // Baslik cubugunu temaya gore koyu/acik yap
    public static void TitleBar(Form f)
    {
        if (!f.IsHandleCreated) return;
        try
        {
            int on = Theme.Dark ? 1 : 0;
            DwmSetWindowAttribute(f.Handle, DwmUseImmersiveDarkMode, ref on, 4);
        }
        catch (Exception)
        {
            // eski Windows: baslik cubugu sistem renginde kalir
        }
    }

    // map: Theme.Set'in dondurdugu eski -> yeni renk eslemesi (ilk boyamada bos olabilir)
    public static void Apply(Control root, Dictionary<int, Color> map)
    {
        Recolor(root, map);
        root.Invalidate(true);
    }

    static void Recolor(Control c, Dictionary<int, Color> map)
    {
        Color nc;
        if (map != null && map.TryGetValue(c.BackColor.ToArgb(), out nc)) c.BackColor = nc;
        if (map != null && map.TryGetValue(c.ForeColor.ToArgb(), out nc)) c.ForeColor = nc;

        // Kontrol alanlari once yerel degiskene alinir (CS1690: MarshalByRef alan uyarisi)
        Sparkline s = c as Sparkline;
        if (s != null && map != null)
        {
            Color l1 = s.LineColor, l2 = s.LineColor2;
            if (map.TryGetValue(l1.ToArgb(), out nc)) s.LineColor = nc;
            if (map.TryGetValue(l2.ToArgb(), out nc)) s.LineColor2 = nc;
        }
        StyleNative(c);
        foreach (Control child in c.Controls) Recolor(child, map);
    }

    // Hazir Windows kontrolleri: acik temada sistem gorunumu, koyu temada duz koyu gorunum
    public static void StyleNative(Control c)
    {
        if (c is Button)
        {
            Button b = (Button)c;
            if (Theme.Dark)
            {
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = Theme.Border;
                b.FlatAppearance.MouseOverBackColor = Theme.Tile;
                b.BackColor = Theme.Input;
                b.ForeColor = Theme.Text;
            }
            else
            {
                b.FlatStyle = FlatStyle.Standard;
                b.BackColor = SystemColors.Control;
                b.ForeColor = SystemColors.ControlText;
                b.UseVisualStyleBackColor = true;
            }
            if ("danger".Equals(b.Tag)) b.ForeColor = Theme.Danger;   // tehlike dugmesi: kirmizi yazi
            if ("dangerfill".Equals(b.Tag))
            {
                // silme onayindaki son dugme: dolu kirmizi
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.BackColor = Theme.Danger;
                b.ForeColor = Color.White;
            }
            if ("primary".Equals(b.Tag))
            {
                // ana dugme: marka renginde dolu
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.BackColor = Theme.Accent;
                b.ForeColor = Color.White;
            }
            if ("link".Equals(b.Tag) || "linkdanger".Equals(b.Tag))
            {
                // metin dugmesi: zeminsiz, marka renginde yazi
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Theme.Tile;
                b.FlatAppearance.MouseDownBackColor = Theme.Tile;
                b.BackColor = Theme.Card;
                b.ForeColor = "linkdanger".Equals(b.Tag) ? Theme.Danger : Theme.Accent;
            }
        }
        else if (c is ComboBox)
        {
            // Windows'un kendi koyu acilir kutu temasi (ok dugmesi ve liste dahil)
            ComboBox cb = (ComboBox)c;
            cb.FlatStyle = FlatStyle.Standard;
            cb.BackColor = Theme.Dark ? Theme.Input : SystemColors.Window;
            cb.ForeColor = Theme.Dark ? Theme.Text : SystemColors.WindowText;
            WindowTheme(cb, Theme.Dark ? "DarkMode_CFD" : null);
            cb.Invalidate();
        }
        else if (c is ThemedNumber)
        {
            c.BackColor = Theme.Input;
            c.ForeColor = Theme.Text;
            c.Invalidate();
        }
        else if (c is NumericUpDown || c is TextBox)
        {
            c.BackColor = Theme.Dark ? Theme.Input : SystemColors.Window;
            c.ForeColor = Theme.Dark ? Theme.Text : SystemColors.WindowText;
            ScrollBars(c);
            // NumericUpDown'in yukari/asagi oklari ayri bir alt pencere
            foreach (Control child in c.Controls) ScrollBars(child);
        }
        else if (c is TrackBar)
        {
            c.BackColor = Theme.Card;
            c.Invalidate();
        }
        else if (c is ListBox)
        {
            ScrollBars(c);   // profil listesi serit acikken kayar: koyu temada kaydirma cubugu da koyu
        }
        else if (c is ScrollableControl && ((ScrollableControl)c).AutoScroll)
        {
            ScrollBars(c);
        }
    }

    // Kaydirma cubuklari ve yukari/asagi oklari icin koyu Windows temasi
    public static void ScrollBars(Control c)
    {
        WindowTheme(c, Theme.Dark ? "DarkMode_Explorer" : "Explorer");
    }

    // Tutamak henuz yoksa olusunca uygulanir. name == null: varsayilan tema.
    static void WindowTheme(Control c, string name)
    {
        if (!c.IsHandleCreated)
        {
            c.HandleCreated += delegate { WindowTheme(c, name); };
            return;
        }
        try
        {
            SetWindowTheme(c.Handle, name, null);
        }
        catch (Exception)
        {
        }
    }
}

// Menu ve tepsi menusu renkleri (acik/koyu)
class ThemeColorTable : ProfessionalColorTable
{
    public override Color MenuStripGradientBegin { get { return Theme.Back; } }
    public override Color MenuStripGradientEnd { get { return Theme.Back; } }
    public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
    public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
    public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
    public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
    public override Color MenuBorder { get { return Theme.Border; } }
    public override Color MenuItemBorder { get { return Theme.Border; } }
    public override Color MenuItemSelected { get { return Theme.Tile; } }
    public override Color MenuItemSelectedGradientBegin { get { return Theme.Tile; } }
    public override Color MenuItemSelectedGradientEnd { get { return Theme.Tile; } }
    public override Color MenuItemPressedGradientBegin { get { return Theme.Tile; } }
    public override Color MenuItemPressedGradientEnd { get { return Theme.Tile; } }
    public override Color SeparatorDark { get { return Theme.Border; } }
    public override Color SeparatorLight { get { return Theme.Border; } }
    public override Color CheckBackground { get { return Theme.Tile; } }
    public override Color CheckSelectedBackground { get { return Theme.Tile; } }
}

class ThemeRenderer : ToolStripProfessionalRenderer
{
    public ThemeRenderer() : base(new ThemeColorTable())
    {
        RoundedEdges = false;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        ToolStripMenuItem mi = e.Item as ToolStripMenuItem;
        bool shortcut = mi != null && !string.IsNullOrEmpty(mi.ShortcutKeyDisplayString) && e.Text == mi.ShortcutKeyDisplayString;
        e.TextColor = e.Item.Enabled && !shortcut ? Theme.Text : Theme.Muted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.Text;
        base.OnRenderArrow(e);
    }
}

// Windows 11 tarzi ac/kapa anahtari (CheckBox yerine). Text varsa anahtarin sagina yazilir.
// Klavye: Tab ile odaklanir, Bosluk ile degisir; odakta kenarlik gosterir.
class ToggleSwitch : Control
{
    const int TrackW = 40, TrackH = 20;
    bool isChecked, hover;
    float knob;   // 0 = kapali, 1 = acik (animasyonlu)
    readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer();

    public event EventHandler CheckedChanged;

    public string SubText = "";   // yazinin altindaki kucuk soluk satir

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = true;
        Cursor = Cursors.Hand;
        anim.Interval = 15;
        anim.Tick += delegate
        {
            float target = isChecked ? 1f : 0f;
            knob += Math.Sign(target - knob) * 0.2f;
            if (Math.Abs(target - knob) < 0.2f) { knob = target; anim.Stop(); }
            Invalidate();
        };
    }

    public bool Checked
    {
        get { return isChecked; }
        set
        {
            if (value == isChecked) return;
            isChecked = value;
            if (IsHandleCreated && Visible) anim.Start();
            else knob = value ? 1f : 0f;
            Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!Enabled) return;
        Focus();
        Checked = !Checked;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode == Keys.Space && Enabled) Checked = !Checked;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) anim.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        RectangleF track = new RectangleF(1.5f, (Height - TrackH) / 2f, TrackW, TrackH);
        Color accent = Enabled ? Theme.Accent : Theme.Track;
        Color off = Enabled ? (hover ? Theme.Text : Theme.Muted) : Theme.Track;

        using (GraphicsPath path = Pill(track))
        {
            if (isChecked)
            {
                using (Brush b = new SolidBrush(accent)) g.FillPath(b, path);
            }
            else
            {
                using (Pen p = new Pen(off, 1.2f)) g.DrawPath(p, path);
            }
        }

        // Topuz: acikken dolgu ustunde zit renk, kapaliyken cizgi renginde ve biraz kucuk
        float d = isChecked ? 12f : 10f;
        float x = track.Left + 4 + knob * (TrackW - 8 - d) + (isChecked ? 0 : 1);
        float y = track.Top + (TrackH - d) / 2f;
        Color knobColor = isChecked ? (Theme.Dark ? Color.Black : Color.White) : off;
        using (Brush b = new SolidBrush(knobColor)) g.FillEllipse(b, x, y, d, d);

        if (Focused && ShowFocusCues)
        {
            RectangleF ring = RectangleF.Inflate(track, 3, 3);
            using (GraphicsPath path = Pill(ring))
            using (Pen p = new Pen(Theme.Text, 1.5f)) g.DrawPath(p, path);
        }

        if (Text.Length > 0)
        {
            using (Brush b = new SolidBrush(Enabled ? Theme.Text : Theme.Muted))
            using (Brush muted = new SolidBrush(Theme.Muted))
            using (Font small = new Font(Font.FontFamily, 8f))
            {
                float h = g.MeasureString(Text, Font).Height;
                float all = SubText.Length > 0 ? h + g.MeasureString(SubText, small).Height - 2 : h;
                float top = (Height - all) / 2f;
                g.DrawString(Text, Font, b, TrackW + 10, top);
                if (SubText.Length > 0) g.DrawString(SubText, small, muted, TrackW + 10, top + h - 2);
            }
        }
    }

    static GraphicsPath Pill(RectangleF r)
    {
        GraphicsPath p = new GraphicsPath();
        float d = r.Height;
        p.AddArc(r.Left, r.Top, d, d, 90, 180);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 180);
        p.CloseFigure();
        return p;
    }
}

// Yan yana secenekler (iki parcali secici): secili parca vurgu rengiyle dolu.
// Klavye: Tab ile odaklanir, sol/sag ok ile secer.
class SegmentedControl : Control
{
    readonly string[] items;

    int selected, hot = -1;

    public event EventHandler SelectedIndexChanged;

    public SegmentedControl(params string[] items)
    {
        this.items = items;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    public int SelectedIndex
    {
        get { return selected; }
        set
        {
            if (value == selected || value < 0 || value >= items.Length) return;
            selected = value;
            Invalidate();
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }
    }

    public int IndexAt(int x)
    {
        return Math.Max(0, Math.Min(items.Length - 1, x * items.Length / Math.Max(1, Width)));
    }

    public bool HandleKey(Keys key)
    {
        if (key != Keys.Left && key != Keys.Right) return false;
        SelectedIndex = selected + (key == Keys.Right ? 1 : -1);
        return true;
    }

    // Oklar odagi baska kontrole tasimasin
    protected override bool IsInputKey(Keys keyData)
    {
        return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (HandleKey(e.KeyCode)) e.Handled = true;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        SelectedIndex = IndexAt(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int at = IndexAt(e.X);
        if (at != hot) { hot = at; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

    // Her seçenek kendi parçasına (kalın yazıyla, iki yandan 4 px payla) tek satırda sığıyor mu; deneme sorar
    public bool TextFits()
    {
        using (Font bold = new Font(Font, FontStyle.Bold))
            for (int i = 0; i < items.Length; i++)
            {
                int part = (i + 1) * Width / items.Length - i * Width / items.Length;
                if (TextRenderer.MeasureText(items[i], bold, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width > part - 8)
                    return false;
            }
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Card);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using (StringFormat center = new StringFormat())
        using (Font bold = new Font(Font, FontStyle.Bold))
        using (Pen border = new Pen(Theme.Border))
        {
            center.Alignment = StringAlignment.Center;
            center.LineAlignment = StringAlignment.Center;
            for (int i = 0; i < items.Length; i++)
            {
                int left = i * Width / items.Length, right = (i + 1) * Width / items.Length;
                Rectangle r = new Rectangle(left, 0, right - left, Height);
                bool on = i == selected;
                Color back = on ? (Enabled ? Theme.Accent : Theme.Track)
                                : (Enabled && i == hot ? Theme.Tile : Theme.Card);
                Color fore = !Enabled ? Theme.Muted : !on ? Theme.Text : Theme.Dark ? Color.Black : Color.White;
                using (Brush b = new SolidBrush(back)) g.FillRectangle(b, r);
                using (Brush b = new SolidBrush(fore)) g.DrawString(items[i], on ? bold : Font, b, r, center);
                if (on && Focused && ShowFocusCues)
                    using (Pen p = new Pen(fore))
                    {
                        p.DashStyle = DashStyle.Dot;
                        g.DrawRectangle(p, r.Left + 3, 3, r.Width - 7, Height - 7);
                    }
            }
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }
    }
}

// Durum rozeti: tek sozluk, dort renk (BadgeText sabitleri). Kart sagda Anchor = Top | Right verir.
enum BadgeKind { Ok, Warn, Neutral, Danger }

static class BadgeText
{
    public static string Active { get { return Lang.T("etkin", "active"); } }
    public static string Edited { get { return Lang.T("değişti", "edited"); } }
    public static string OnTarget { get { return Lang.T("hedefte", "on target"); } }
    public static string OverTarget { get { return Lang.T("hedefin üstünde", "over target"); } }
    public static string UnderTarget { get { return Lang.T("hedefin altında", "under target"); } }
    public static string NoLimit { get { return Lang.T("sınır yok", "no limit"); } }
    public static string GameLimited { get { return Lang.T("sınır geçerli", "limit applies"); } }
    public static string GameIgnored { get { return Lang.T("oyunlarda yok sayılıyor", "ignored in games"); } }
    public static string Unreadable { get { return Lang.T("okunamadı", "unreadable"); } }
    public static string Attention { get { return Lang.T("dikkat", "attention"); } }
    public static string NeedsAdmin { get { return Lang.T("yönetici gerekli", "admin required"); } }
    public static string NotApplied { get { return Lang.T("uygulanamadı", "not applied"); } }
}

class Badge : Control
{
    public const int BadgeHeight = 20, Pad = 8;
    BadgeKind kind;

    public Badge()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Height = BadgeHeight;
        Font = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public BadgeKind Kind { get { return kind; } set { kind = value; Invalidate(); } }

    public override string Text
    {
        get { return base.Text; }
        set { base.Text = value; Width = Measure(value, Font).Width; Invalidate(); }
    }

    public static Size Measure(string text, Font f)
    {
        Size t = TextRenderer.MeasureText(text, f, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        return new Size(t.Width + 2 * Pad, BadgeHeight);
    }

    public static Color ColorOf(BadgeKind k)
    {
        return k == BadgeKind.Ok ? Theme.Good : k == BadgeKind.Warn ? Theme.Warn
             : k == BadgeKind.Danger ? Theme.Danger : Theme.Muted;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        Draw(e.Graphics, ClientRectangle, kind, Text, Font);
    }

    // Rozeti verilen dikdortgene cizer (NowList gibi denetimler de kullanir)
    public static void Draw(Graphics g, Rectangle bounds, BadgeKind kind, string text, Font font)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color c = ColorOf(kind);
        Rectangle r = new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
        using (GraphicsPath path = new GraphicsPath())
        using (Brush b = new SolidBrush(Color.FromArgb(41, c)))   // yuzde 16 saydam zemin
        {
            int d = r.Height;
            path.AddArc(r.Left, r.Top, d, d, 90, 180);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 180);
            path.CloseFigure();
            g.FillPath(b, path);
        }
        TextRenderer.DrawText(g, text, font, r, c,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

// Beyaz, ince kenarli bolum kutusu
class Card : Panel
{
    public Card()
    {
        BackColor = Theme.Card;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (Pen p = new Pen(Theme.Border))
            e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }
}

// Sari uyari kutusu: "dikkat" rozeti, altinda tek satir aciklama; sagina dugme konur.
class NoticeBox : Panel
{
    public const int ButtonArea = 118;   // sagdaki dugmeye ayrilan pay

    public NoticeBox()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (Brush fill = new SolidBrush(Color.FromArgb(20, Theme.Warn)))
        using (Pen border = new Pen(Color.FromArgb(115, Theme.Warn)))
        {
            g.FillRectangle(fill, r);
            g.DrawRectangle(border, r);
        }
        using (Font pill = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            Size size = Badge.Measure(BadgeText.Attention, pill);
            Badge.Draw(g, new Rectangle(8, 6, size.Width, size.Height), BadgeKind.Warn, BadgeText.Attention, pill);
        }
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (Font small = new Font("Segoe UI", 8f))
        using (Brush text = new SolidBrush(Theme.Text))
            g.DrawString(Text, small, text, 6, 30);
    }

    // Aciklama dugmenin altina girmeden sigiyor mu? Deneme (UiDrive) bunu sorar.
    public bool TextFits()
    {
        using (Font small = new Font("Segoe UI", 8f))
            return TextRenderer.MeasureText(Text, small, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width
                   <= Width - ButtonArea - 8;
    }
}

// Profiller kartinin degisiklik seridi: solda "<ad> degisti" + aciklama, sagda dugmeler (Geri al, Kaydet / Yeni profil...).
// Dikkat cerceveli, yari saydam zemin (NoticeBox ile ayni dil). Yazi, en soldaki gorunur dugmenin soluna kadar uzanir.
class ProfileBar : Panel
{
    public const int BarHeight = 56;
    public string Title = "", Note = "";

    public ProfileBar()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Card;
    }

    // Yazinin kullanabilecegi sag sinir
    public int TextRight()
    {
        int right = Width - 10;
        foreach (Control c in Controls)
            if (c.Visible && c.Left < right) right = c.Left - 8;
        return right;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (Brush fill = new SolidBrush(Color.FromArgb(20, Theme.Warn)))
        using (Pen border = new Pen(Color.FromArgb(115, Theme.Warn)))
        {
            g.FillRectangle(fill, r);
            g.DrawRectangle(border, r);
        }
        int right = TextRight();
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.EndEllipsis;
        using (Font bold = new Font("Segoe UI", 9f, FontStyle.Bold))
            TextRenderer.DrawText(g, Title, bold, new Rectangle(10, 7, Math.Max(0, right - 10), 18), Theme.Text, flags | TextFormatFlags.SingleLine);
        using (Font small = new Font("Segoe UI", 8f))
            TextRenderer.DrawText(g, Note, small, new Rectangle(10, 25, Math.Max(0, right - 10), 28), Theme.Muted, flags | TextFormatFlags.WordBreak);
    }
}

// Imza (Butce Takip'teki gibi): iki yanda solan cizginin ortasinda italik serif CLII, altinda "created by antagonist.g".
// Renkler cizim aninda Theme'den okunur; tema degisince kartla birlikte yeniden boyanir.
class Signature : Control
{
    // antagonist.g tiklanabilir baglanti (ortak kural: ~\.claude\CLAUDE.md "Imza"); adres tek yerde durur
    public const string Url = "https://github.com/Antagonist1";
    public Action<string> Open = delegate(string url) { Process.Start(url); };   // deneme araci degistirebilir
    Rectangle linkRect;
    bool hover;

    public Rectangle LinkRect { get { return linkRect; } }

    public Signature()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        const string letters = "CLII";
        int emblemHeight = 24;
        using (Font f = new Font("Georgia", 14f, FontStyle.Italic, GraphicsUnit.Point))
        {
            // Harf aralığı elle: her harf ayrı ölçülür, aralarına .34 em eklenir
            float gap = f.Size * 1.3333f * 0.34f;
            float[] w = new float[letters.Length];
            float total = 0;
            for (int i = 0; i < letters.Length; i++)
            {
                w[i] = TextRenderer.MeasureText(g, letters[i].ToString(), f, new Size(100, 100),
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                total += w[i] + (i < letters.Length - 1 ? gap : 0);
            }
            float startX = (Width - total) / 2f, x = startX;
            Color accent = Color.FromArgb(190, Theme.Accent);   // ~%75
            for (int i = 0; i < letters.Length; i++)
            {
                TextRenderer.DrawText(g, letters[i].ToString(), f, new Point((int)Math.Round(x), 0), accent,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                x += w[i] + gap;
            }
            // Iki yanda ortaya dogru gorunur olan ince cizgiler
            float lineY = emblemHeight / 2f + 1;
            float left = startX - 10, right = startX + total + 10;
            DrawFade(g, 0, left, lineY, true);
            DrawFade(g, right, Width, lineY, false);
        }
        using (Font small = new Font(Font.FontFamily, 8.25f))
        {
            Size a = TextRenderer.MeasureText(g, "created by ", small, new Size(300, 30), TextFormatFlags.NoPadding);
            using (Font bold = new Font(small, hover ? FontStyle.Bold | FontStyle.Underline : FontStyle.Bold))
            {
                Size b = TextRenderer.MeasureText(g, "antagonist.g", bold, new Size(300, 30), TextFormatFlags.NoPadding);
                int x0 = (Width - a.Width - b.Width) / 2, y0 = emblemHeight + 4;
                TextRenderer.DrawText(g, "created by ", small, new Point(x0, y0), Theme.Muted, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, "antagonist.g", bold, new Point(x0 + a.Width, y0), Theme.Accent, TextFormatFlags.NoPadding);
                linkRect = new Rectangle(x0 + a.Width, y0, b.Width, b.Height);
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHover(linkRect.Contains(e.Location));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(false);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left && linkRect.Contains(e.Location))
        {
            try { Open(Url); }
            catch (Exception) { }   // tarayici acilamadiysa sessizce gec
        }
    }

    void SetHover(bool on)
    {
        if (hover == on) return;
        hover = on;
        Cursor = on ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    static void DrawFade(Graphics g, float x1, float x2, float y, bool fadeIn)
    {
        if (x2 - x1 < 4) return;
        using (System.Drawing.Drawing2D.LinearGradientBrush br = new System.Drawing.Drawing2D.LinearGradientBrush(
            new PointF(x1, y), new PointF(x2, y),
            fadeIn ? Color.FromArgb(0, Theme.Border) : Theme.Border,
            fadeIn ? Theme.Border : Color.FromArgb(0, Theme.Border)))
        using (Pen p = new Pen(br, 1f))
            g.DrawLine(p, x1, y, x2, y);
    }
}

// ---- canli grafik ---------------------------------------------------------

class GraphPanel : Control
{
    const int MaxSamples = 120;
    readonly List<double> samples = new List<double>();   // yumusatilmis MHz
    readonly List<double> loads = new List<double>();     // CPU kullanimi %
    readonly List<double> recent = new List<double>();    // ham son 3 ornek (medyan icin)
    readonly List<double> cores = new List<double>();     // en hizli cekirdek (yumusatilmis)
    readonly List<double> recentCore = new List<double>();
    double smooth;

    public double CapMhz;    // 0 = tavan yok
    public double BaseMhz;   // temel frekans cizgisi
    public double PeakMhz;   // olcek icin

    public GraphPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
    }

    // Frekans milisaniyeler icinde zipladigi icin cizim icin
    // son 3 ornegin medyani alinir, ustune hafif ustel ortalama uygulanir.
    // coreMhz: en hizli tek cekirdek (0 = bilinmiyor; ortalama kullanilir)
    public void Add(double mhz, double load, double coreMhz)
    {
        smooth = samples.Count == 0 ? Median(recent, mhz) : smooth * 0.5 + Median(recent, mhz) * 0.5;
        samples.Add(smooth);
        loads.Add(Math.Max(0, Math.Min(100, load)));
        // Tek cekirdek zaten sivri; sadece medyan (gecikme olmasin)
        cores.Add(coreMhz > 0 ? Median(recentCore, coreMhz) : smooth);
        if (samples.Count > MaxSamples)
        {
            samples.RemoveAt(0);
            loads.RemoveAt(0);
            cores.RemoveAt(0);
        }
        Invalidate();
    }

    static double Median(List<double> window, double value)
    {
        window.Add(value);
        if (window.Count > 3) window.RemoveAt(0);
        List<double> sorted = new List<double>(window);
        sorted.Sort();
        return sorted[sorted.Count / 2];
    }

    static string Ghz(double mhz)
    {
        return (mhz / 1000.0).ToString("F2", Lang.Culture) + " GHz";
    }

    const int MinLabelGap = 14;   // olcek yazilari arasinda en az bu kadar piksel
    const int RoomForBaseText = 60;

    // Izgara adimi (MHz): grafik kisaldikca yazilar ust uste binmesin diye seyrelir
    public static double GridStep(double top, int plotHeight)
    {
        double step = top > 6000 ? 2000 : 1000;
        while (step < top && step / top * plotHeight < MinLabelGap) step *= 2;
        return step;
    }

    // Egrinin cizildigi alan (guc grafigi ayni banda hizalanir)
    public static Rectangle PlotArea(Size size)
    {
        return new Rectangle(40, 30, size.Width - 52, size.Height - 52);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using (Font bold = new Font(Font, FontStyle.Bold))
        using (Brush text = new SolidBrush(Theme.Text))
        using (Brush muted = new SolidBrush(Theme.Muted))
        {
            g.DrawString(Lang.T("Frekans", "Frequency"), bold, text, 10, 6);
            DrawLegend(g, muted);

            Rectangle r = PlotArea(Size);
            if (r.Width < 20 || r.Height < 20) return;

            // Olcek: sabit kalsin diye tepe/temel/tavan uzerinden, tam GHz'e yuvarlanir
            double top = Math.Max(1000, Math.Max(PeakMhz, Math.Max(BaseMhz, CapMhz)));
            foreach (double s in samples) if (s > top) top = s;
            foreach (double s in cores) if (s > top) top = s;
            top = Math.Ceiling(top * 1.08 / 1000.0) * 1000.0;
            double step = GridStep(top, r.Height);

            // Izgara
            using (Pen grid = new Pen(Theme.Grid))
            {
                for (double v = 0; v <= top + 1; v += step)
                {
                    float y = Y(r, v, top);
                    g.DrawLine(grid, r.Left, y, r.Right, y);
                    string lbl = (v / 1000).ToString("0");
                    SizeF sz = g.MeasureString(lbl, Font);
                    g.DrawString(lbl, Font, muted, r.Left - sz.Width - 4, y - sz.Height / 2);
                }
            }
            g.DrawString("GHz", Font, muted, 4, r.Bottom + 4);

            float dx = (float)r.Width / (MaxSamples - 1);

            // CPU kullanimi: soluk sutunlar (0-100% tam yukseklik)
            using (Brush bar = new SolidBrush(Color.FromArgb(28, 120, 130, 150)))
            {
                for (int i = 0; i < loads.Count; i++)
                {
                    float x = r.Right - (loads.Count - 1 - i) * dx;
                    float h = (float)(loads[i] / 100.0 * r.Height);
                    g.FillRectangle(bar, x - dx / 2, r.Bottom - h, Math.Max(1f, dx - 1), h);
                }
            }

            // Temel frekans
            if (BaseMhz > 0)
            {
                float by = Y(r, BaseMhz, top);
                using (Pen p = new Pen(Theme.BaseLine, 1f))
                {
                    p.DashStyle = DashStyle.Dot;
                    g.DrawLine(p, r.Left, by, r.Right, by);
                }
                // Tavan cizgisi yakinsa: ustteki cizginin yazisi ustune, alttakininki altina.
                float capY = Y(r, CapMhz, top);
                bool below = CapMhz > 0 && Math.Abs(capY - by) < 18 && capY <= by;
                // kisa grafikte yalniz cizgi: yazi tavan yazisiyla sikisir
                if (r.Height >= RoomForBaseText)
                    g.DrawString(Lang.T("temel ", "base ") + Ghz(BaseMhz), Font, muted, r.Left + 4, below ? by + 2 : by - 16);
            }

            // Tavan
            if (CapMhz > 0)
            {
                float cy = Y(r, CapMhz, top);
                using (Pen p = new Pen(Theme.Cap, 1.5f))
                using (Brush b = new SolidBrush(Theme.Cap))
                {
                    p.DashStyle = DashStyle.Dash;
                    g.DrawLine(p, r.Left, cy, r.Right, cy);
                    string lbl = Lang.T("tavan ", "ceiling ") + Ghz(CapMhz);
                    SizeF sz = g.MeasureString(lbl, Font);
                    float by = BaseMhz > 0 ? Y(r, BaseMhz, top) : float.MaxValue;
                    bool below = Math.Abs(cy - by) < 18 && cy > by;
                    float ly = below ? cy + 2 : cy - 16;
                    // Solda: sagdaki anlik deger etiketiyle cakismasin (temel yazisiyla dikeyde ayrilir)
                    g.DrawString(lbl, Font, b, r.Left + 4, ly);
                }
            }

            // Frekans egrisi + dolgu
            if (samples.Count > 1)
            {
                PointF[] pts = new PointF[samples.Count];
                for (int i = 0; i < samples.Count; i++)
                    pts[i] = new PointF(r.Right - (samples.Count - 1 - i) * dx, Y(r, samples[i], top));

                using (GraphicsPath area = new GraphicsPath())
                {
                    area.AddLine(pts[0].X, r.Bottom, pts[0].X, pts[0].Y);
                    area.AddCurve(pts, 0.4f);
                    area.AddLine(pts[pts.Length - 1].X, pts[pts.Length - 1].Y, pts[pts.Length - 1].X, r.Bottom);
                    area.CloseFigure();
                    using (LinearGradientBrush fill = new LinearGradientBrush(
                        new RectangleF(r.Left, r.Top - 1, r.Width, r.Height + 2),
                        Color.FromArgb(70, Theme.Accent), Color.FromArgb(4, Theme.Accent), 90f))
                    {
                        g.FillPath(fill, area);
                    }
                }
                // En hizli tek cekirdek: ince turuncu cizgi
                PointF[] cpts = new PointF[cores.Count];
                for (int i = 0; i < cores.Count; i++)
                    cpts[i] = new PointF(r.Right - (cores.Count - 1 - i) * dx, Y(r, cores[i], top));
                using (Pen cl = new Pen(Theme.Core, 1.5f))
                {
                    cl.LineJoin = LineJoin.Round;
                    g.DrawCurve(cl, cpts, 0.3f);
                }

                using (Pen line = new Pen(Theme.Accent, 2f))
                {
                    line.LineJoin = LineJoin.Round;
                    g.DrawCurve(line, pts, 0.4f);
                }

                // Son nokta ve degeri
                PointF last = pts[pts.Length - 1];
                using (Brush dot = new SolidBrush(Theme.Accent))
                using (Pen ring = new Pen(Theme.Card, 2f))
                {
                    g.FillEllipse(dot, last.X - 4, last.Y - 4, 8, 8);
                    g.DrawEllipse(ring, last.X - 4, last.Y - 4, 8, 8);
                }
                string val = Ghz(samples[samples.Count - 1]);
                SizeF vs = g.MeasureString(val, bold);
                float vy = Math.Max(r.Top, Math.Min(r.Bottom - vs.Height, last.Y - vs.Height - 4));
                RectangleF box = new RectangleF(last.X - vs.Width - 8, vy, vs.Width + 4, vs.Height);
                using (Brush bg = new SolidBrush(Color.FromArgb(230, Theme.Card)))
                    g.FillRectangle(bg, box);
                using (Brush acc = new SolidBrush(Theme.Accent))
                    g.DrawString(val, bold, acc, box.X + 2, box.Y);
            }

            using (Pen border = new Pen(Theme.Border))
                g.DrawLine(border, r.Left, r.Bottom, r.Right, r.Bottom);

            SizeF nz = g.MeasureString(Lang.T("şimdi", "now"), Font);
            g.DrawString(Lang.T("şimdi", "now"), Font, muted, r.Right - nz.Width, r.Bottom + 4);
        }
    }

    // Dizilen lejantin sol kenarini dondurur (en soldaki ogenin ornek cizgisi bu x'ten 10 px sagda baslar)
    float DrawLegend(Graphics g, Brush muted)
    {
        float x = Width - 10;
        x = LegendItem(g, Font, muted, x, Lang.T("yük", "load"), 2);
        x = LegendItem(g, Font, muted, x, Lang.T("tavan", "ceiling"), 1);
        x = LegendItem(g, Font, muted, x, Lang.T("tek çekirdek", "core"), 3);
        return LegendItem(g, Font, muted, x, Lang.T("ortalama", "average"), 0);
    }

    // Baslik ("Frekans" / "Frequency") ile lejant yan yana sigiyor mu (en az 6 px bosluk); deneme sorar
    public bool LegendFits()
    {
        using (Bitmap bmp = new Bitmap(Math.Max(1, Width), 30))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Font bold = new Font(Font, FontStyle.Bold))
        using (Brush muted = new SolidBrush(Theme.Muted))
        {
            float left = DrawLegend(g, muted) + 10;
            return left >= 10 + g.MeasureString(Lang.T("Frekans", "Frequency"), bold).Width + 6;
        }
    }

    // Sagdan sola dizer, yeni sol kenari dondurur.
    public static float LegendItem(Graphics g, Font font, Brush muted, float right, string label, int kind)
    {
        SizeF sz = g.MeasureString(label, font);
        float tx = right - sz.Width;
        g.DrawString(label, font, muted, tx, 7);
        float sx = tx - 16, sy = 7 + sz.Height / 2;
        if (kind == 0)
        {
            using (Pen p = new Pen(Theme.Accent, 2f)) g.DrawLine(p, sx, sy, sx + 12, sy);
        }
        else if (kind == 3)
        {
            using (Pen p = new Pen(Theme.Core, 1.5f)) g.DrawLine(p, sx, sy, sx + 12, sy);
        }
        else if (kind == 1)
        {
            using (Pen p = new Pen(Theme.Cap, 1.5f))
            {
                p.DashStyle = DashStyle.Dash;
                g.DrawLine(p, sx, sy, sx + 12, sy);
            }
        }
        else
        {
            using (Brush b = new SolidBrush(Color.FromArgb(60, 120, 130, 150)))
                g.FillRectangle(b, sx + 2, sy - 5, 8, 10);
        }
        return sx - 10;
    }

    static float Y(Rectangle r, double v, double top)
    {
        return r.Bottom - (float)(Math.Min(v, top) / top * r.Height);
    }
}

// ---- ana pencere ----------------------------------------------------------

class MainForm : Form
{
    const int MinMultiplier = 4;
    const int MaxMultiplier = 60;

    static string[] ModeNames { get { return new string[] { Lang.T("Dengeli", "Balanced"), Lang.T("En iyi performans", "Best performance"), Lang.T("En iyi güç verimliliği", "Best power efficiency") }; } }
    static readonly Guid[] ModeGuids = { Guid.Empty, PowerLimit.OverlayBestPerformance, PowerLimit.OverlayBestEfficiency };

    readonly CpuInfo cpu;
    bool startHidden;
    bool syncing;
    int seconds;   // calisma suresi (tik araligi degisse de saniye sayilir)
    string planName = "?";
    bool limitsKnown, boostKnown, pctKnown;
    uint capAc, capDc, boostAc, boostDc, pctAc, pctDc;
    bool peakDirty;

    // Kartta gorunen tarafin degeri ve hangi kaynaga ait oldugu. Kaydirici/yuzde degisince kisa bir
    // beklemeden sonra uygulanir (applyTimer; her adimda powercfg calismasin).
    CpuSide view = new CpuSide(-1, -1, -1);
    bool viewAc = true;

    Settings settings;
    List<Profile> profiles = new List<Profile>();
    readonly Profile liveItem = new Profile { Name = Lang.T("Ayar", "Setting") };      // ayarin o anki hali (UpdateLive); listede yer almaz
    readonly Profile addItem = new Profile { Name = Lang.T("+ Yeni profil", "+ New profile") };   // listenin son satiri; profil degil, bir islem
    ProfileKind profileKind;                // secili profilin ayarla iliskisi (UpdateProfileSelection hesaplar)
    bool started;                           // acilis karari verildi; ondan once ProfileEdited dosyaya yazilmaz

    TrackBar slider;
    ThemedNumber multiplier, pctBox;
    Label lblGhz, lblMult, lblProfSub;
    // islemci karti: yerlesim LayoutCpuCard'da, gizlenen bolumler icin kendi bayraklari
    Card cpuCard;
    Label lblCapTitle, lblSide, lblWhenTitle, lblWhen, lblBoostTitle, lblBoost;
    SegmentedControl segSide, segWhen, segBoost;
    ToggleSwitch tgBoost, chkSplit;
    NoticeBox boxWarn;
    Button btnClear, btnAdv;
    Panel pnlAdv;
    bool advOpen, warnShown;
    NowList nowList;
    Profile activeProfile;                  // secili profil (ayar degismis olsa da); hicbir profilde degilse null
    string fanText, fanNote;                // Su an kartinin fan satiri (fanText null = okunamadi)
    FanRead fanRead;                        // ayni okuma, Sistem izleyici kartlari icin
    int[] fanRpm;
    bool gameLimited;
    ToggleSwitch chkAuto, chkFan, chkGame, chkTray, chkCloseToTray;
    readonly bool elevated = Elevation.IsElevated();
    ComboBox cmbProfile, cmbMode;
    Button btnDelete;
    GraphPanel graph;
    System.Windows.Forms.Timer timer, applyTimer;
    NotifyIcon notify;
    ContextMenuStrip trayMenu;
    Icon appIcon;
    PerformanceCounter cntPerf, cntCpu;
    readonly List<PerformanceCounter> cntCores = new List<PerformanceCounter>();   // mantiksal islemci basina
    readonly List<int> coreIds = new List<int>();
    readonly List<PerformanceCounter> cntTemp = new List<PerformanceCounter>();
    double lastTemp = double.NaN, maxTemp = double.NaN;   // bu oturum

    // Ekran karti siniri (NVIDIA yoksa yerine nedeni yazan soluk kartlar durur)
    const int WattStep = 5, MinWatt = 20;
    readonly GpuLimiter limiter = new GpuLimiter(WriteGpuCap);
    bool gpuPresent, gpuHeld;
    string gpuMissing;   // kart yoksa neden
    GpuSample gpu = new GpuSample();
    int gpuMax = 3000, gpuLimit = -1;     // en yuksek cekirdek saati; HP'nin o anki guc siniri
    int gpuView = GpuLimiter.ModePower;   // secicide acik parca
    SegmentedControl segGpu;
    TrackBar gpuSlider;
    Label lblGpuCaption, lblGpuValue, lblGpuValueSub, lblGpuDot, lblGpuStatus, lblGpuDetail, lblGpuNote;
    Sparkline gpuHistory;
    System.Windows.Forms.Timer gpuTimer, anim;

    public MainForm(bool startHidden)
    {
        settingsExisted = File.Exists(Settings.FilePathPublic);
        settings = Settings.Load();
        // Yeni kurulum: ilk surumde "guncellendi" haberi ve "yeni" hapi cikmaz
        if (!settingsExisted) settings.NotesSeen = settings.NotesAnnounced = Application.ProductVersion;
        bool editedAtOpen = settings.ProfileEdited;   // acilis karari bunu okur; UpdateProfileSelection yazmadan once
        Theme.Set(Theme.Resolve(settings.ThemeMode, Theme.SystemPrefersDark()));
        // Tepsi kapaliysa "tepside basla" yerine gorev cubugunda kucultulmus baslar
        this.startHidden = startHidden && settings.TrayEnabled;
        if (startHidden && !settings.TrayEnabled) WindowState = FormWindowState.Minimized;
        cpu = CpuInfo.Read();

        InitCounters();
        appIcon = MakeIcon();
        DetectGpu();

        BuildUi();
        BuildProfiles();

        // Degisiklik acikken kapandiysa profil uygulanmaz (ayar oldugu gibi kalir, ekran karti dosyadan uygulanir).
        // Degilse son profil; o yoksa Sessiz; o da silinmisse hicbiri, ekran karti son secimi surer.
        Profile last = FindProfile(settings.LastProfile), quiet = FindProfile(BaseProfile);
        StartupAction action = Startup.Choose(last != null, editedAtOpen, quiet != null);
        Profile start = action == StartupAction.ApplyLast ? last : action == StartupAction.ApplyBase ? quiet : null;
        // Profil ekran kartina dokunmuyorsa son ekran karti secimi surdurulur
        if (settings.GpuMode != GpuLimiter.ModeNone && (start == null || start.GpuMode < 0)) ApplyGpu();
        if (start != null) ApplyProfile(start);
        else RefreshState(true);   // uygulanacak profil yok: kart guncel plani gostersin
        UpdateFan();
        UpdateLive();
        started = true;
        UpdateProfileSelection();
        ApplyInterval();
    }

    // ---- pencere davranisi --------------------------------------------------

    protected override void SetVisibleCore(bool value)
    {
        if (startHidden)
        {
            value = false;
            if (!IsHandleCreated) CreateHandle();
        }
        base.SetVisibleCore(value);
    }

    // Pencere davranisi (Secenekler menusu):
    //   tepsi kapali        : kucult -> gorev cubugu, X -> cikis
    //   tepsi + CloseToTray : kucult -> gorev cubugu, X -> tepsi
    //   tepsi, CloseToTray degil: kucult -> tepsi, X -> cikis
    bool exiting, wasMinimized;

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateAnim();
        ApplyInterval();
        if (WindowState == FormWindowState.Minimized)
        {
            wasMinimized = true;
            if (settings.TrayEnabled && !settings.CloseToTray) Hide();
        }
        else if (wasMinimized)
        {
            // Kucukken ekran degismis olabilir (o sirada duzen yapilmaz)
            wasMinimized = false;
            if (monitorPage != null && Screen.FromControl(this).WorkingArea != pageArea) Relayout();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!exiting && e.CloseReason == CloseReason.UserClosing && settings.TrayEnabled && settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    // Gercek cikis (tepsi menusu, yeniden baslatma): X'in tepsiye indirmesini atlar
    void ExitApp()
    {
        exiting = true;
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (applyTimer.Enabled) ApplyCpu();
        if (gpuTimer.Enabled) ApplyGpu();
        timer.Stop();
        anim.Dispose();
        anim = null;
        HoldGpu(false);   // frekans kilidi bilincli olarak yerinde kalir
        if (peakDirty) settings.Save();
        notify.Visible = false;
        notify.Dispose();
        monitorPage.Dispose();
        base.OnFormClosed(e);
    }

    void ShowWindow()
    {
        startHidden = false;
        Show();
        WindowState = FormWindowState.Normal;
        Relayout();
        Activate();
    }

    // ---- arayuz -------------------------------------------------------------

    static Label AddLabel(Control parent, string text, int x, int y, int w, int h)
    {
        Label l = new Label();
        l.Text = text;
        l.ForeColor = Theme.Text;
        l.SetBounds(x, y, w, h);
        parent.Controls.Add(l);
        return l;
    }

    // Kucuk soluk yan bilgi satiri
    static Label AddSub(Control parent, int x, int y, int w, int h = 15)
    {
        Label l = AddLabel(parent, "", x, y, w, h);
        l.Font = new Font("Segoe UI", 8f);
        l.ForeColor = Theme.Muted;
        return l;
    }

    static Label AddHeader(Control parent, string text, int w = 300)
    {
        Label l = AddLabel(parent, text, 12, 10, w, 20);
        l.Font = new Font(parent.Font, FontStyle.Bold);
        return l;
    }

    // Ortak izgaranin bir yuvasi boyunda kart (konumu LayoutPages verir)
    static Card AddSlotCard(Panel page, Card[] cards, int slot, Size? start = null)
    {
        Card c = new Card();
        c.Size = start ?? new Size(PageGrid.Width, 200);
        page.Controls.Add(c);
        cards[slot] = c;
        return c;
    }

    Card LimitCard(int slot)
    {
        return AddSlotCard(limitPanel, limitCards, slot, PageGrid.Slots(PageKind.Limit, LayoutMode.Wide)[slot].Size);
    }

    void BuildUi()
    {
        Text = elevated ? AppInfo.Name + Lang.T(" — yönetici", " — admin") : AppInfo.Name;
        Font = new Font("Segoe UI", 9f);
        Icon = appIcon;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Back;
        // Hiz siniri sayfasi: kartlar ortak izgarada (PageGrid); boyut ve kaydirma LayoutPages'te
        limitPanel = new Panel();
        limitPanel.BackColor = Theme.Back;
        Controls.Add(limitPanel);

        // Yuva sirasi: [islemci, ekran karti, profiller, su an]. Kartlar Wide boyunda kurulur;
        // iclerindeki Anchor'lu denetimler Tall'da kartla birlikte uzar.
        BuildCpuCard(LimitCard(0));
        if (gpuPresent) BuildGpuCard(LimitCard(1)); else BuildNoGpuCard(LimitCard(1));
        BuildProfileCard(LimitCard(2));
        BuildNowCard(LimitCard(3));

        // Tepsi
        trayMenu = new ContextMenuStrip();
        trayMenu.Renderer = new ThemeRenderer();
        notify = new NotifyIcon();
        notify.Icon = appIcon;
        notify.Text = AppInfo.Name;
        notify.ContextMenuStrip = trayMenu;
        notify.DoubleClick += delegate { ShowWindow(); };
        notify.BalloonTipClicked += delegate { OnNoticeClicked(); };
        noticeTimer = new System.Windows.Forms.Timer();
        noticeTimer.Interval = 10000;
        noticeTimer.Tick += delegate { noticeTimer.Stop(); notify.Visible = settings.TrayEnabled; };
        notify.Visible = settings.TrayEnabled;

        applyTimer = new System.Windows.Forms.Timer();
        applyTimer.Interval = 500;
        applyTimer.Tick += delegate { ApplyCpu(); };

        gpuTimer = new System.Windows.Forms.Timer();
        gpuTimer.Interval = 500;
        gpuTimer.Tick += delegate { ApplyGpu(); };

        anim = new System.Windows.Forms.Timer();
        anim.Interval = 50;
        anim.Tick += delegate { gpuHistory.Animate(); };

        timer = new System.Windows.Forms.Timer();
        timer.Interval = 1000;
        timer.Tick += delegate { OnTick(); };
        timer.Start();

        // Acilistan 30 sn sonra, sonra saatte bir "bugun bakildi mi" (program gunlerce acik kalabilir)
        updateTimer = new System.Windows.Forms.Timer();
        updateTimer.Interval = 30000;
        updateTimer.Tick += delegate { updateTimer.Interval = 3600000; NotifyUpdateIfNew(); CheckUpdateIfDue(); };
        updateTimer.Start();

        // Guncellemeden sonraki ilk acilista tek bir "guncellendi" haberi (pencere kendiliginden acilmaz)
        noticeStartTimer = new System.Windows.Forms.Timer();
        noticeStartTimer.Interval = 3000;
        noticeStartTimer.Tick += delegate { noticeStartTimer.Stop(); AnnounceUpdated(); };
        noticeStartTimer.Start();

        resumeTimer = new System.Windows.Forms.Timer();
        resumeTimer.Interval = ResumeDelayMs;
        resumeTimer.Tick += delegate { AfterResume(); };

        BuildMenu();
    }

    // ---- Hiz siniri kartlari (koordinatlar kart icine gore) ---------------------

    const int CpuGraphTop = 310;   // varsayilan halde grafigin ustu; ekran karti grafigi buna hizalanir
    const int AdvHeight = 202, SideWidth = 338;

    void BuildCpuCard(Card c)
    {
        cpuCard = c;
        AddHeader(c, Lang.T("İşlemci", "CPU"), 96);
        Label cpuName = AddSub(c, 112, 13, 238);
        cpuName.Text = System.Text.RegularExpressions.Regex.Replace(cpu.Name, @"\s+w/.*$| Processor$", "");   // kisa ad: kart basligina sigsin
        cpuName.TextAlign = ContentAlignment.MiddleRight;
        cpuName.AutoEllipsis = true;

        // Ayri mod: hangi tarafin ayarlandigi
        segSide = AddSegments(c, Lang.T("Şarjda", "Plugged in"), Lang.T("Pilde", "On battery"));
        segSide.SelectedIndex = OnAc() ? 0 : 1;
        segSide.SelectedIndexChanged += delegate { if (!syncing) OnSideChosen(); };
        lblSide = AddSub(c, 12, 0, SideWidth, 30);

        lblCapTitle = AddLabel(c, Lang.T("Frekans tavanı", "Frequency ceiling"), 12, 0, 120, 20);
        lblGhz = AddLabel(c, "", 190, 0, 160, 30);
        lblGhz.Font = new Font(Font.FontFamily, 16f, FontStyle.Bold);
        lblGhz.ForeColor = Theme.Accent;
        lblGhz.TextAlign = ContentAlignment.MiddleRight;
        lblMult = AddSub(c, 190, 0, 160);
        lblMult.TextAlign = ContentAlignment.MiddleRight;

        slider = new ThemedSlider();
        slider.Minimum = MinMultiplier;
        slider.Maximum = MaxMultiplier;
        slider.TickFrequency = 4;
        slider.BackColor = Theme.Card;
        slider.Size = new Size(350, 45);
        slider.ValueChanged += delegate { if (!syncing) OnCapChanged(slider.Value); };
        c.Controls.Add(slider);

        lblWhenTitle = AddLabel(c, Lang.T("Ne zaman", "When"), 12, 0, 120, 18);
        segWhen = AddSegments(c, Lang.T("Her zaman", "Always"), Lang.T("Yalnız pilde", "Battery only"), Lang.T("Yalnız prizde", "Plugged in only"));
        segWhen.SelectedIndex = (int)settings.When;
        segWhen.SelectedIndexChanged += delegate { if (!syncing) OnWhenChosen(); };
        lblWhen = AddSub(c, 12, 0, SideWidth);

        lblBoostTitle = AddLabel(c, "Turbo Boost", 12, 0, 120, 18);
        tgBoost = new ToggleSwitch();
        tgBoost.Size = new Size(46, 22);
        tgBoost.CheckedChanged += delegate { if (!syncing) OnBoostToggled(); };
        c.Controls.Add(tgBoost);
        lblBoost = AddSub(c, 12, 0, SideWidth, 30);

        boxWarn = new NoticeBox();
        boxWarn.Text = Lang.T("“En iyi performans” tavanı ezer.", "“Best performance” overrides the ceiling.");
        boxWarn.Size = new Size(SideWidth, 52);
        Button fix = new Button();
        fix.Text = Lang.T("Dengeli'ye al", "Use Balanced");
        fix.SetBounds(SideWidth - NoticeBox.ButtonArea + 8, 9, NoticeBox.ButtonArea - 16, 34);
        fix.Click += delegate { SetOverlayMode(Guid.Empty); };
        boxWarn.Controls.Add(fix);
        c.Controls.Add(boxWarn);

        btnClear = new Button();
        btnClear.Text = Lang.T("Sınırı kaldır", "Remove limit");
        btnClear.Size = new Size(120, 34);
        btnClear.Click += delegate { ClearLimit(); };
        c.Controls.Add(btnClear);

        btnAdv = new Button();
        btnAdv.Tag = "link";
        btnAdv.TextAlign = ContentAlignment.MiddleRight;
        btnAdv.Size = new Size(110, 34);
        btnAdv.Click += delegate { advOpen = !advOpen; LayoutCpuCard(); };
        c.Controls.Add(btnAdv);

        BuildAdvanced(c);

        graph = new GraphPanel();
        graph.Font = Font;
        graph.SetBounds(6, CpuGraphTop, 350, c.Height - CpuGraphTop - 12);
        graph.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        graph.BaseMhz = cpu.BaseMhz;
        graph.PeakMhz = settings.PeakMhz;
        c.Controls.Add(graph);

        new ToolTip().SetToolTip(slider, Lang.T("Kaydırınca yarım saniye içinde uygulanır.", "Applies half a second after you move the slider."));
        LayoutCpuCard();
    }

    // "Gelismis": nadiren gereken ayarlar, her birinin altinda tek satir aciklama
    void BuildAdvanced(Card c)
    {
        pnlAdv = new Panel();
        pnlAdv.BackColor = Theme.Tile;
        pnlAdv.Size = new Size(SideWidth, AdvHeight);
        c.Controls.Add(pnlAdv);

        AddLabel(pnlAdv, Lang.T("Çarpan", "Multiplier"), 10, 8, 200, 18);
        AddSub(pnlAdv, 10, 26, 238).Text = Lang.T("Kaydırıcıyla aynı değer.", "Same value as the slider.");
        multiplier = new ThemedNumber();
        multiplier.Minimum = MinMultiplier;
        multiplier.Maximum = MaxMultiplier;
        multiplier.SetBounds(SideWidth - 10 - 72, 12, 72, ThemedNumber.BoxHeight);
        multiplier.ValueChanged += delegate { if (!syncing) OnCapChanged((int)multiplier.Value); };
        pnlAdv.Controls.Add(multiplier);

        AddLabel(pnlAdv, Lang.T("Turbo davranışı", "Turbo behavior"), 10, 50, 180, 18);
        AddSub(pnlAdv, 10, 68, 186).Text = Lang.T("Agresif: hemen en yükseğe çıkar.", "Aggressive: jumps to the maximum right away.");
        segBoost = AddSegments(pnlAdv, Lang.T("Normal", "Normal"), Lang.T("Agresif", "Aggressive"));
        segBoost.SetBounds(SideWidth - 10 - 124, 53, 124, 28);
        segBoost.SelectedIndexChanged += delegate { if (!syncing) OnBoostKindChosen(); };

        AddLabel(pnlAdv, Lang.T("En yüksek işlemci durumu", "Maximum processor state"), 10, 92, 240, 18);
        AddSub(pnlAdv, 10, 110, 240).Text = Lang.T("%99 turbo'yu da kapatır.", "99% also turns turbo off.");
        pctBox = new ThemedNumber();
        pctBox.Minimum = 10;
        pctBox.Maximum = 100;
        pctBox.Value = 100;
        pctBox.SetBounds(SideWidth - 10 - 58, 96, 58, ThemedNumber.BoxHeight);
        pctBox.ValueChanged += delegate { if (!syncing) OnPercentChanged(); };
        pnlAdv.Controls.Add(pctBox);

        AddLabel(pnlAdv, Lang.T("Windows güç modu", "Windows power mode"), 10, 134, 240, 18);
        AddSub(pnlAdv, 10, 152, 318).Text = Lang.T("Sınır konurken Dengeli'ye alınır.", "Switched to Balanced when a limit is set.");
        cmbMode = new ThemedCombo();
        cmbMode.Items.AddRange(ModeNames);
        cmbMode.SetBounds(10, 170, 200, 24);
        cmbMode.SelectedIndexChanged += delegate { OnModeSelected(); };
        pnlAdv.Controls.Add(cmbMode);
    }

    static SegmentedControl AddSegments(Control parent, params string[] items)
    {
        SegmentedControl s = new SegmentedControl(items);
        s.Size = new Size(SideWidth, 30);
        parent.Controls.Add(s);
        return s;
    }

    // Kartin bolumlerini yukaridan asagi dizer; gizli bolum yer tutmaz, kalan yer grafigin
    void LayoutCpuCard()
    {
        Card c = cpuCard;
        c.SuspendLayout();
        bool split = settings.CpuSplit;
        int y = 40;

        segSide.Visible = lblSide.Visible = split;
        if (split)
        {
            segSide.Location = new Point(12, y);
            lblSide.Location = new Point(12, y + 34);
            y += 70;
        }

        lblCapTitle.Location = new Point(12, y + 2);
        lblGhz.Location = new Point(190, y - 2);
        lblMult.Location = new Point(190, y + 28);
        slider.Location = new Point(6, y + 44);
        y += 92;

        lblWhenTitle.Visible = segWhen.Visible = lblWhen.Visible = !split;
        if (!split)
        {
            lblWhenTitle.Location = new Point(12, y);
            segWhen.Location = new Point(12, y + 20);
            lblWhen.Location = new Point(12, y + 54);
            y += 78;
        }

        lblBoostTitle.Location = new Point(12, y + 2);
        tgBoost.Location = new Point(304, y);
        lblBoost.Location = new Point(12, y + 24);
        y += 60;

        boxWarn.Visible = warnShown;
        if (warnShown)
        {
            boxWarn.Location = new Point(12, y);
            y += 60;
        }

        btnClear.Location = new Point(12, y);
        btnAdv.Location = new Point(240, y);
        btnAdv.Text = advOpen ? Lang.T("Gelişmiş ⌄", "Advanced ⌄") : Lang.T("Gelişmiş ›", "Advanced ›");
        y += 40;

        pnlAdv.Visible = advOpen;
        if (advOpen)
        {
            pnlAdv.Location = new Point(12, y);
            y += AdvHeight + 8;
        }

        graph.SetBounds(6, y, 350, c.Height - y - 12);
        c.ResumeLayout();
    }

    ProfileBar profileBar;
    Button btnRevert, btnSaveProfile, btnNewProfile;
    // Serit ve dugmelerin istenen gorunurlugu. Yerlesim bunlari okur: Visible, sayfa gizliyken hep false doner.
    bool barOpen, saveOn, newOn;

    void BuildProfileCard(Card c)
    {
        AddHeader(c, Lang.T("Profiller", "Profiles"), 100);
        lblProfSub = AddSub(c, 112, 13, 238);
        lblProfSub.TextAlign = ContentAlignment.MiddleRight;

        const int note = 30, buttons = 34;
        int noteTop = c.Height - 12 - note, buttonTop = noteTop - 6 - buttons;
        AnchorStyles topSides = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        lstProfiles = new ListBox();
        lstProfiles.DrawMode = DrawMode.OwnerDrawFixed;
        lstProfiles.ItemHeight = TwoLineRow.Height;
        lstProfiles.IntegralHeight = false;
        lstProfiles.BorderStyle = BorderStyle.None;
        lstProfiles.BackColor = Theme.Tile;
        lstProfiles.SetBounds(12, 40, c.Width - 24, buttonTop - 8 - 40);
        lstProfiles.Anchor = topSides;   // boyunu LayoutProfileCard verir (serit acikken kisalir)
        lstProfiles.DrawItem += DrawProfileItem;
        lstProfiles.SelectedIndexChanged += delegate
        {
            UpdateProfileButtons();
            if (syncing) return;   // yeniden doldurma ya da disaridan esitleme: profil uygulanmaz
            Profile p = lstProfiles.SelectedItem as Profile;
            if (p != null && p != addItem) ApplyProfile(p);   // "+ Yeni profil" satiri islemdir: fare ya da Enter ile
        };
        lstProfiles.MouseUp += delegate(object sender, MouseEventArgs e)
        {
            // Satir kismen gorunuyorsa tiklayinca liste kayar ve fare baska satirda birakilir: yalniz secili satir
            // "+ Yeni profil" ise ve fare de onun uzerindeyse acilir
            int at = lstProfiles.IndexFromPoint(e.Location);
            if (e.Button == MouseButtons.Left && at >= 0 && lstProfiles.Items[at] == addItem && lstProfiles.SelectedItem == addItem) AddFromList();
        };
        lstProfiles.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && lstProfiles.SelectedItem == addItem)
            {
                e.Handled = true;
                AddFromList();
            }
        };
        c.Controls.Add(lstProfiles);

        AnchorStyles bottomLeft = AnchorStyles.Bottom | AnchorStyles.Left;
        btnUp = ProfileButton(c, "↑", 12, buttonTop, 40, bottomLeft, delegate { MoveProfile(-1); });
        btnDown = ProfileButton(c, "↓", 56, buttonTop, 40, bottomLeft, delegate { MoveProfile(1); });
        btnDelete = ProfileButton(c, Lang.T("Sil", "Delete"), c.Width - 12 - 72, buttonTop, 72, AnchorStyles.Bottom | AnchorStyles.Right,
            delegate { DeleteProfile(lstProfiles.SelectedItem as Profile); });
        btnDelete.Tag = "danger";

        Label hint = AddSub(c, 12, noteTop, c.Width - 24, note);
        hint.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        hint.Text = Lang.T("Full Speed silinmez. Sıra tepsi menüsünde de geçerli.", "Full Speed can't be deleted. The order also applies in the tray menu.");

        // Degisiklik seridi: ayar secili profilden farkliyken (ya da profil yokken) listenin altinda acilir
        profileBar = new ProfileBar();
        profileBar.Anchor = topSides;
        profileBar.Visible = false;
        btnRevert = BarButton(Lang.T("Geri al", "Revert"), 76, delegate { RevertCurrent(); });
        btnSaveProfile = BarButton(Lang.T("Kaydet", "Save"), 76, delegate { SaveCurrent(); });
        btnSaveProfile.Tag = "primary";
        btnNewProfile = BarButton(Lang.T("Yeni profil…", "New profile…"), 112, delegate { AddProfile(); });
        btnNewProfile.Tag = "primary";
        c.Controls.Add(profileBar);
        c.Resize += delegate { LayoutProfileCard(); };
    }

    Button BarButton(string text, int width, EventHandler click)
    {
        Button b = new Button();
        b.Text = text;
        b.SetBounds(0, 11, width, 34);
        b.Click += click;
        profileBar.Controls.Add(b);
        return b;
    }

    // "+ Yeni profil" satiri: pencere kapaninca secim bulunulan profile doner
    void AddFromList()
    {
        AddProfile();
        UpdateProfileSelection();
    }

    // Seridin yazisi, dugmeleri ve gorunurlugu secili profilin durumundan gelir
    void UpdateProfileBar()
    {
        if (profileBar == null) return;
        bool none = profileKind == ProfileKind.None, edited = profileKind == ProfileKind.Edited;
        bool locked = activeProfile != null && activeProfile.Locked;
        profileBar.Title = none || activeProfile == null ? Lang.T("Bu ayar bir profilde değil", "This setting isn't in a profile") : activeProfile.DisplayName + " " + BadgeText.Edited;
        profileBar.Note = none ? Lang.T("Ayar çalışıyor; saklamak için yeni profil ekle.", "The setting is active; add a new profile to keep it.")
            : locked ? Lang.T("Full Speed değişmez; yeni profil ekleyebilirsin.", "Full Speed can't be changed; you can add a new profile.")
            : Lang.T("Kaydet'e basmadıkça profil eski hâlinde kalır.", "The profile stays as it was until you press Save.");
        barOpen = profileKind != ProfileKind.Active;
        saveOn = edited && !locked;
        newOn = none || locked;
        btnRevert.Visible = edited;
        btnSaveProfile.Visible = saveOn;
        btnNewProfile.Visible = newOn;
        profileBar.Visible = barOpen;
        LayoutProfileCard();
        profileBar.Invalidate();
    }

    // Liste ile alt sira arasindaki yeri paylasir: serit acikken liste kisalir, kartin boyu degismez
    void LayoutProfileCard()
    {
        if (profileBar == null || lstProfiles.Parent == null) return;
        Control c = lstProfiles.Parent;
        int w = c.Width - 24;
        int buttonTop = c.Height - 12 - 30 - 6 - 34;
        int bottom = buttonTop - 8;
        if (barOpen)
        {
            profileBar.SetBounds(12, bottom - ProfileBar.BarHeight, w, ProfileBar.BarHeight);
            bottom -= ProfileBar.BarHeight + 8;
        }
        lstProfiles.SetBounds(12, 40, w, Math.Max(TwoLineRow.Height, bottom - 40));

        int right = w - 10;
        Button main = saveOn ? btnSaveProfile : btnNewProfile;
        main.Left = right - main.Width;
        right = main.Left - 8;
        btnRevert.Left = right - btnRevert.Width;
    }

    static Button ProfileButton(Card c, string text, int x, int y, int w, AnchorStyles anchor, EventHandler click)
    {
        Button b = new Button();
        b.Text = text;
        b.SetBounds(x, y, w, 34);
        b.Anchor = anchor;
        b.Click += click;
        c.Controls.Add(b);
        return b;
    }

    void BuildNowCard(Card c)
    {
        AddHeader(c, Lang.T("Şu an", "Now"));
        nowList = new NowList();
        nowList.Font = Font;
        nowList.SetBounds(12, 40, c.Width - 24, c.Height - 40 - 12);
        nowList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        c.Controls.Add(nowList);
    }

    // Su an kartini anlik durumdan yeniler (saniyede bir; satirlar degismediyse cizilmez)
    void UpdateNow()
    {
        if (nowList == null) return;
        NowState st = new NowState();
        st.capUnknown = !limitsKnown;
        st.capAc = (int)capAc;
        st.capDc = (int)capDc;
        st.gpuPresent = gpuPresent;
        st.gpuNeedsAdmin = gpuPresent && !elevated;
        st.gpuError = gpuPresent && elevated && limiter.Error != 0;
        st.gpuMode = settings.GpuMode;
        st.gpuTargetW = settings.GpuWatt;
        st.gpuCapMhz = settings.GpuMhz;
        st.gpuNowW = gpu.PowerW < 0 ? double.NaN : gpu.PowerW;
        st.gameLimited = gameLimited;
        st.fanText = fanText;
        st.fanNote = fanNote;
        st.fanRead = fanRead;
        st.fanRpm = fanRpm;
        nowList.SetRows(NowRows(st));
        if (monitorPage != null) monitorPage.SetLimits(st, (int)(OnAc() ? capAc : capDc), !limitsKnown);
    }

    public static List<NowRow> NowRows(NowState s)
    {
        return NowText.Rows(s);
    }

    // ---- sayfalar (ust menu sekme gibi) ---------------------------------------
    //
    // Tek pencere, uc sayfa: "Hiz siniri" (mevcut kontroller), "Sistem izleyici", "Ayarlar".
    // Yerlesim mutlak koordinatli oldugu icin sayfa kontrolleri menu yuksekligi kadar asagi kaydirilir.

    enum Page { Limit, Monitor, Settings }

    Panel limitPanel;
    readonly Card[] limitCards = new Card[4], settingsCards = new Card[7];   // yuva sirasiyla
    int forcedMode = -1;   // yalnizca denemeler (Harness2): -1 ekrana gore, 0 Wide, 1 Tall
    LayoutMode mode = LayoutMode.Wide;
    const int TabStrip = 56;   // sekme seridinin boyu: panel bunun altindan baslar
    MonitorPanel monitorPage;
    Panel settingsPage;
    SegmentedControl tabs;
    Page page = Page.Limit;

    bool showingMonitor
    {
        get { return page == Page.Monitor; }
    }

    void BuildMenu()
    {
        tabs = new SegmentedControl(Lang.T("Hız sınırı", "Speed limit"), Lang.T("Sistem izleyici", "System monitor"), Lang.T("Ayarlar", "Settings"));
        tabs.Bounds = new Rectangle(PageGrid.Margin, 10, 360, 36);
        tabs.SelectedIndexChanged += delegate { ShowPage((Page)tabs.SelectedIndex); };

        int offset = TabStrip;
        limitPanel.Location = new Point(0, offset);

        monitorPage = new MonitorPanel(cpu);
        cmbProfile = monitorPage.Strip.Profile;   // profil kutusu ozet seridinde
        monitorPage.Strip.Profile.SubText = o => ProfileText.Sub((Profile)o, liveItem, IsEdited(o));
        monitorPage.Strip.Profile.SubLead = o => IsEdited(o) ? BadgeText.Edited : "";
        cmbProfile.SelectedIndexChanged += delegate { OnProfileSelected(); };
        monitorPage.Location = new Point(0, offset);
        monitorPage.Visible = false;
        Controls.Add(monitorPage);

        settingsPage = BuildSettingsPage();
        settingsPage.Location = new Point(0, offset);
        settingsPage.Visible = false;
        Controls.Add(settingsPage);

        Controls.Add(tabs);
        LayoutPages();
    }

    // ---- Ayarlar sayfasi ----
    //
    // Windows 11 Ayarlar gibi: bolum kartlari, her satirda baslik + aciklama solda, anahtar sagda.

    ListBox lstProfiles;
    Button btnUp, btnDown;
    SegmentedControl segTheme, segRefresh;
    ToggleSwitch tgHeat, tgUpdate;
    Badge updateBadge;
    NotePillView notesPill;   // Hakkinda: "Surum notlari" yaninda "yeni"
    Button btnDownload;
    ThemedNumber numHeatCpu, numHeatGpu;
    SegmentedControl segLang;
    Label lblLangNote, lblLangTitle;
    Badge langBadge;
    Button btnRestart;
    ThemedCombo cmbHeat;
    List<string> heatTargets = new List<string>();   // cmbHeat satirlarinin (ilk satirdan sonra) profil adlari
    Card heatCard, ramCard;
    ToggleSwitch tgRam;
    Label lblRamSummary, lblRamHead, lblRamNote;
    Badge ramBadge;
    Button btnRamSet, btnRamNow;
    Label lblThemeNote, lblUpdate, lblImportNote;

    Panel BuildSettingsPage()
    {
        Panel p = new Panel();
        p.BackColor = Theme.Back;

        Card start = SettingsCard(p, 0, Lang.T("Başlangıç ve tepsi", "Startup and tray"));
        chkAuto = SettingRow(start, 0, Lang.T("Windows ile başlat", "Start with Windows"), "");
        AutoStart.RepairPath();
        chkAuto.Checked = AutoStart.IsEnabled();
        chkAuto.CheckedChanged += delegate { OnAutoStartChanged(); };
        chkTray = SettingRow(start, 1, Lang.T("Tepside çalış", "Run in tray"), Lang.T("Sistem tepsisinde simge; profil değiştirme ve çıkış oradan.", "Tray icon; switch profiles and exit from there."));
        chkTray.Checked = settings.TrayEnabled;
        chkTray.CheckedChanged += delegate { if (!syncing) SetTray(chkTray.Checked); };
        chkCloseToTray = SettingRow(start, 2, Lang.T("X tepsiye indirsin", "X hides to tray"),
            Lang.T("Açık: X tepsiye indirir, küçült görev çubuğuna. Kapalı: küçült tepsiye, X kapatır.", "On: X hides to tray, minimize to taskbar. Off: minimize to tray, X quits."));
        chkCloseToTray.Checked = settings.CloseToTray;
        chkCloseToTray.CheckedChanged += delegate { if (!syncing) SetCloseToTray(chkCloseToTray.Checked); };

        Card view = SettingsCard(p, 1, Lang.T("Görünüm", "Appearance"));
        lblThemeNote = SettingText(view, 0, Lang.T("Tema", "Theme"), ThemeNotes[settings.ThemeMode], 200);
        segTheme = new SegmentedControl(Lang.T("Otomatik", "Auto"), Lang.T("Açık", "Light"), Lang.T("Koyu", "Dark"));
        segTheme.Name = "segTheme";
        segTheme.SetBounds(view.Width - 16 - 200, 40 + 17, 200, 30);
        segTheme.SelectedIndex = settings.ThemeMode;
        segTheme.SelectedIndexChanged += delegate { OnThemeModeChosen(); };
        view.Controls.Add(segTheme);
        // Dil: secim hemen kaydedilir; program yeniden acilinca gecerli olur (aciklama satiri: UpdateLangNote)
        string langTitle = Lang.T("Dil", "Language");
        lblLangNote = SettingText(view, 1, langTitle, " ", 200);
        segLang = new SegmentedControl(Lang.T("Otomatik", "Auto"), "Türkçe", "English");
        segLang.Name = "segLang";
        segLang.SetBounds(view.Width - 16 - 200, 40 + RowHeight + 17, 200, 30);
        segLang.SelectedIndex = settings.Language;
        segLang.SelectedIndexChanged += delegate { OnLangChosen(); };
        view.Controls.Add(segLang);
        langBadge = new Badge();
        langBadge.Name = "langBadge";
        langBadge.Kind = BadgeKind.Warn;
        langBadge.Text = Lang.T("yeniden açılınca", "after restart");
        langBadge.Location = new Point(16, 40 + RowHeight + 21);   // aciklama yerine: rozet, altinda "Simdi yeniden ac" (UpdateLangNote basligi 4 px yukari alir)
        foreach (Control t in view.Controls) if ("title".Equals(t.Tag) && t.Text == langTitle) { t.Height = 17; lblLangTitle = (Label)t; }
        view.Controls.Add(langBadge);
        btnRestart = new Button();
        btnRestart.Name = "btnRestart";
        btnRestart.Text = Lang.T("Şimdi yeniden aç ›", "Restart now ›");
        btnRestart.Tag = "link";
        btnRestart.TextAlign = ContentAlignment.MiddleLeft;
        btnRestart.SetBounds(12, 40 + RowHeight + 41, 124, 22);   // Flat dugme yaziyi ~22 px'ten az yukseklikte kirpiyor (UiDrive "alcak dugme" yakalar)
        btnRestart.Click += delegate { RestartNow(); };
        view.Controls.Add(btnRestart);
        UpdateLangNote();
        SettingText(view, 2, Lang.T("Yenileme", "Refresh"), Lang.T("İzleyici ve grafikler. Pilde, pencere kapalıyken seyrekleşir.", "Monitor and graphs. Slower on battery while hidden."), 132);
        segRefresh = new SegmentedControl(Lang.T("1 sn", "1 s"), Lang.T("2 sn", "2 s"), Lang.T("5 sn", "5 s"));
        segRefresh.SetBounds(view.Width - 16 - 132, 40 + 2 * RowHeight + 17, 132, 30);
        segRefresh.SelectedIndex = settings.Refresh;
        segRefresh.SelectedIndexChanged += delegate { OnRefreshChosen(); };
        view.Controls.Add(segRefresh);

        Card behavior = SettingsCard(p, 2, Lang.T("Davranış", "Behavior"));
        chkFan = SettingRow(behavior, 0, Lang.T("Yönetici modu", "Admin mode"),
            Lang.T("Fan hızı ve ekran kartı tavanı için gerekli; ilk açılışta bir kez sorulur.", "Needed for fan speed and the GPU ceiling; asked once."));
        chkFan.Checked = settings.FanEnabled;
        chkFan.CheckedChanged += delegate { OnFanToggled(); };
        chkGame = SettingRow(behavior, 1, Lang.T("Oyunlarda da sınırla", "Limit in games too"),
            Lang.T("Windows Oyun Modu'nu kapatır; açıkken oyunlarda tavan yok sayılıyor.", "Turns off Windows Game Mode, which ignores the ceiling in games."));
        gameLimited = !GameModeSetting.IsEnabled();
        chkGame.Checked = gameLimited;
        chkGame.CheckedChanged += delegate { OnGameToggled(); };
        chkSplit = SettingRow(behavior, 2, Lang.T("Şarj ve pil için ayrı sınır", "Separate limits for plugged in and battery"),
            Lang.T("Açıkken işlemci kartında iki taraf ayrı ayarlanır.", "When on, the CPU card sets each side separately."));
        chkSplit.Checked = settings.CpuSplit;
        chkSplit.CheckedChanged += delegate { if (!syncing) SetSplit(chkSplit.Checked); };
        SettingText(behavior, 3, Lang.T("Ekran kartı hedefi", "GPU target"), gpuPresent
            ? Lang.T("Yalnız program açıkken uygulanır; uykudan dönünce yeniden uygulanır.", "Applies only while the app runs; re-applied after sleep.") : Lang.T("NVIDIA ekran kartı bulunamadı.", "No NVIDIA GPU found."), 0);

        heatCard = SettingsCard(p, 3, Lang.T("Sıcaklık koruması", "Temperature protection"));
        tgHeat = SettingRow(heatCard, 0, Lang.T("Sıcaklık koruması", "Temperature protection"), Lang.T("Sınır 10 sn aşılırsa bildirir, istersen profil değiştirir.", "Warns after 10 s over the limit; can switch profile."));
        tgHeat.Checked = settings.HeatGuard;
        tgHeat.CheckedChanged += delegate { if (!syncing) OnHeatToggled(); };
        numHeatCpu = HeatNumber(heatCard, 1, Lang.T("İşlemci sınırı", "CPU limit"), settings.HeatCpu);
        numHeatCpu.ValueChanged += delegate { if (!syncing) { settings.HeatCpu = (int)numHeatCpu.Value; settings.Save(); } };
        numHeatGpu = HeatNumber(heatCard, 2, Lang.T("Ekran kartı sınırı", "GPU limit"), settings.HeatGpu);
        numHeatGpu.ValueChanged += delegate { if (!syncing) { settings.HeatGpu = (int)numHeatGpu.Value; settings.Save(); } };
        SettingText(heatCard, 3, Lang.T("Geçilecek profil", "Switch to profile"), Lang.T("Soğuyunca eski profile döner.", "Returns to the old profile once cooled."), 160);
        cmbHeat = new ThemedCombo();
        cmbHeat.SetBounds(heatCard.Width - 16 - 160, 40 + 3 * RowHeight + 16, 160, 32);
        cmbHeat.SelectedIndexChanged += delegate { if (!syncing) OnHeatProfileChosen(); };
        heatCard.Controls.Add(cmbHeat);

        // RAM bekcisi: ust satir anahtar + ozet + "Ayarla >", alt satir son sonuc + "Simdi bosalt >" (UpdateRamCard doldurur)
        ramCard = SettingsCard(p, 6, Lang.T("RAM bekçisi", "RAM guard"));
        lblRamSummary = SettingText(ramCard, 0, Lang.T("RAM bekçisi", "RAM guard"), " ");
        tgRam = new ToggleSwitch();
        tgRam.Name = "tgRam";
        tgRam.SetBounds(ramCard.Width - 16 - 46, 40 + 18, 46, 28);
        tgRam.Checked = settings.RamGuard;
        tgRam.CheckedChanged += delegate { if (!syncing) OnRamToggled(); };
        ramCard.Controls.Add(tgRam);
        btnRamSet = new Button();
        btnRamSet.Name = "btnRamSet";
        btnRamSet.Text = Lang.T("Ayarla ›", "Settings ›");
        btnRamSet.Tag = "link";
        btnRamSet.TextAlign = ContentAlignment.MiddleLeft;
        btnRamSet.Click += delegate { ShowRamSettings(); };
        ramCard.Controls.Add(btnRamSet);
        lblRamNote = SettingText(ramCard, 1, " ", " ", 100);
        foreach (Control t in ramCard.Controls) if ("title".Equals(t.Tag) && t.Top == 40 + RowHeight + 8) lblRamHead = (Label)t;
        ramBadge = new Badge();
        ramBadge.Name = "ramBadge";
        ramBadge.Kind = BadgeKind.Warn;
        ramCard.Controls.Add(ramBadge);
        btnRamNow = AddLinkButton(ramCard, 1, Lang.T("Şimdi boşalt ›", "Trim now ›"), delegate { TrimNow(); });
        btnRamNow.Name = "btnRamNow";
        btnRamNow.SetBounds(ramCard.Width - 16 - 112, 40 + RowHeight + 4, 112, 22);   // 22 px: ust satirda, alttaki not satirina binmez
        UpdateRamCard();

        Card data = SettingsCard(p, 4, Lang.T("Profiller ve ayar dosyası", "Profiles and settings file"));
        SettingText(data, 0, Lang.T("Dışa aktar", "Export"), Lang.T("Tüm profiller tek dosyaya.", "All profiles into one file."), 112);
        AddLinkButton(data, 0, Lang.T("Kaydet… ›", "Save… ›"), ExportProfiles);
        lblImportNote = SettingText(data, 1, Lang.T("İçe aktar", "Import"), ImportNote, 112);
        AddLinkButton(data, 1, Lang.T("Dosya seç… ›", "Choose file… ›"), ImportProfiles);
        SettingText(data, 2, Lang.T("Ayar dosyası", "Settings file"), "%APPDATA%\\" + AppInfo.Name, 112);
        AddLinkButton(data, 2, Lang.T("Klasörü aç ›", "Open folder ›"), OpenSettingsFolder);
        SettingText(data, 3, Lang.T("Varsayılanlara dön", "Reset to defaults"), Lang.T("Profiller ve ayarlar ilk hâline döner; önce yedek alınır.", "Profiles and settings return to their first state; a backup is made first."), 112);
        AddLinkButton(data, 3, Lang.T("Sıfırla", "Reset"), AskReset, true).Name = "btnReset";

        Card about = SettingsCard(p, 5, Lang.T("Hakkında", "About"));
        Label aboutVer = SettingText(about, 0, AppInfo.Name, Lang.T("sürüm ", "version ") + Application.ProductVersion, 160);
        aboutVer.Height = 16;   // alttaki söz satırına yer: söz kartın tam genişliğinde, düğmenin altında durur
        AddLabel(about, AppInfo.Tagline, 16, 40 + 27 + 16, about.Width - 32, 16).ForeColor = Theme.Muted;
        Button notesLink = AddLinkButton(about, 0, Lang.T("Sürüm notları ›", "Release notes ›"), ShowReleaseNotes);
        // Düğme yazısı kadar dar: "yeni" hapı hiçbir kutuya binmeden hemen solunda durur
        int notesW = TextRenderer.MeasureText(notesLink.Text, Font, new Size(int.MaxValue, 34), TextFormatFlags.NoPadding).Width + 24;
        notesLink.SetBounds(about.Width - 16 - notesW, 40 + 4, notesW, notesLink.Height);   // satırın üstüne yaslı: söz satırı altından geçer
        notesPill = new NotePillView(Lang.T("yeni", "new"));
        notesPill.Location = new Point(notesLink.Left - 2 - notesPill.Width, notesLink.Top + (notesLink.Height - NotePill.Height) / 2);
        about.Controls.Add(notesPill);
        UpdateNotesPill();
        lblUpdate = SettingText(about, 1, Lang.T("Güncellemeleri denetle", "Check for updates"), Lang.T("Yeni sürüm çıkınca haber verir.", "Tells you when a new version is out."));
        tgUpdate = new ToggleSwitch();
        tgUpdate.SetBounds(about.Width - 16 - 46, 40 + RowHeight + 18, 46, 28);
        tgUpdate.Checked = settings.UpdateCheck;
        tgUpdate.CheckedChanged += delegate { if (!syncing) OnUpdateToggled(); };
        about.Controls.Add(tgUpdate);
        updateBadge = new Badge();
        updateBadge.Location = new Point(16, 40 + RowHeight + 28);
        about.Controls.Add(updateBadge);
        btnDownload = new Button();
        btnDownload.Text = Lang.T("İndir ›", "Download ›");
        btnDownload.Tag = "link";
        btnDownload.TextAlign = ContentAlignment.MiddleLeft;
        btnDownload.Size = new Size(70, 22);
        btnDownload.Click += delegate { OpenRelease(); };
        about.Controls.Add(btnDownload);
        RestoreUpdate();
        ShowUpdate();
        Signature signature = new Signature();
        signature.SetBounds(16, 40 + 2 * RowHeight + 8, about.Width - 32, 48);
        about.Controls.Add(signature);

        UpdateSettingsPage();
        return p;
    }

    static string ImportNote { get { return Lang.T("Aynı adlı profil yenisiyle değişir; diğerleri kalır.", "A profile with the same name is replaced; others stay."); } }

    // Sicaklik sinirinin satiri: baslik solda, sayi kutusu ve "°C" sagda
    ThemedNumber HeatNumber(Card card, int row, string title, int value)
    {
        SettingText(card, row, title, "", 88);
        ThemedNumber n = new ThemedNumber();
        n.Minimum = Settings.HeatMin;
        n.Maximum = Settings.HeatMax;
        n.Value = value;
        n.SetBounds(card.Width - 16 - 26 - 58, 40 + row * RowHeight + 16, 58, 32);
        card.Controls.Add(n);
        Label unit = AddLabel(card, "°C", card.Width - 16 - 24, 40 + row * RowHeight + 24, 24, 18);
        unit.ForeColor = Theme.Muted;
        return n;
    }

    // Koruma kapaliyken alttaki satirlar soluk ve tiklanmaz
    void UpdateHeatRows()
    {
        bool on = settings.HeatGuard;
        foreach (Control c in heatCard.Controls)
        {
            if (c.Top < 40 + RowHeight) continue;
            if (c is ThemedNumber || c is ThemedCombo) c.Enabled = on && (c != numHeatGpu || gpuPresent);
            else if ("title".Equals(c.Tag)) c.ForeColor = on ? Theme.Text : Theme.Muted;
        }
    }

    void OnHeatToggled()
    {
        settings.HeatGuard = tgHeat.Checked;
        settings.Save();
        heat.Reset();
        heatBefore = null;
        UpdateHeatRows();
    }

    static string HeatOnlyNotify { get { return Lang.T("Geçme, yalnız bildir", "Notify only"); } }

    void OnHeatProfileChosen()
    {
        settings.HeatProfile = cmbHeat.SelectedIndex <= 0 || cmbHeat.SelectedIndex > heatTargets.Count ? "" : heatTargets[cmbHeat.SelectedIndex - 1];
        settings.Save();
    }

    // Yalniz BuildProfiles cagirir: silinen profil secimden duser
    void RefreshHeatProfiles()
    {
        if (cmbHeat == null) return;
        string target = HeatGuard.Target(settings.HeatProfile, profiles);
        if (target != settings.HeatProfile)
        {
            settings.HeatProfile = target;
            settings.Save();
        }
        bool was = syncing;
        syncing = true;
        cmbHeat.Items.Clear();
        cmbHeat.Items.Add(HeatOnlyNotify);
        heatTargets = HeatGuard.Targets(profiles);   // dosyadaki adlar; listede gorunen ad dile gore olabilir
        foreach (string name in heatTargets) cmbHeat.Items.Add(FindProfile(name).DisplayName);
        cmbHeat.DropDownWidth = 220;
        cmbHeat.SelectedIndex = target.Length == 0 ? 0 : heatTargets.IndexOf(target) + 1;
        syncing = was;
    }

    // ---- RAM bekcisi ---------------------------------------------------------

    readonly RamGuard ram = new RamGuard();
    internal IMemory Memory = new WinMemory();   // deneme araci sahtesini koyabilsin
    bool ramTrimming, ramToTarget;
    double ramRunAvail;                          // boşaltma baslarkenki bos RAM (kartta "Bosaltiyor..." satiri)
    RamResult ramLast;                           // son sonuc; dosyaya yazilmaz
    int ramToday;                                // bugunku boşaltma sayisi
    DateTime ramTodayOn;

    // ---- RAM bekcisi penceresi ("Ayarla >") ------------------------------------
    // Esikler ve dokunulmayan programlar; her sey Kaydet'e kadar gecici kopyada durur, Vazgec hicbir seyi degistirmez.

    internal Func<List<string>> RunningApps = WindowedApps;   // deneme araci sahtesini koyabilsin

    // Penceresi olan programlarin dosya adlari: sirali, tekrarsiz
    static List<string> WindowedApps()
    {
        List<string> names = new List<string>();
        foreach (Process p in Process.GetProcesses())
        {
            try { if (p.MainWindowHandle != IntPtr.Zero) names.Add(p.ProcessName + ".exe"); }
            catch (Exception) { }   // surec arada kapandi ya da okunamiyor
            finally { p.Dispose(); }
        }
        names.Sort(StringComparer.OrdinalIgnoreCase);
        List<string> unique = new List<string>();
        foreach (string n in names)
            if (unique.Count == 0 || RamGuard.Norm(unique[unique.Count - 1]) != RamGuard.Norm(n)) unique.Add(n);
        return unique;
    }

    // Sayi satiri: solda ad, ortada ondalikli kutu, sagda birim
    ThemedNumber RamNumber(Control parent, int y, string label, string unit, string name, decimal min, decimal max, decimal value)
    {
        AddLabel(parent, label, 20, y + 10, 120, 20);
        ThemedNumber n = new ThemedNumber();
        n.Name = name;
        n.Decimals = 1;
        n.Increment = 0.1m;
        n.Minimum = min;
        n.Maximum = max;
        n.Value = value;
        n.SetBounds(150, y + 4, 76, 32);
        parent.Controls.Add(n);
        AddLabel(parent, unit, 236, y + 10, 144, 20).ForeColor = Theme.Muted;
        return n;
    }

    void ShowRamSettings()
    {
        List<string> excluded = new List<string>(settings.RamExclude);
        List<string> running = RunningApps();
        using (Form f = new Form())
        {
            f.Name = "ramForm";
            f.Text = Lang.T("RAM bekçisi", "RAM guard");
            f.Font = Font;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.ShowInTaskbar = false;
            f.ClientSize = new Size(400, 476);
            f.BackColor = Theme.Card;
            Font small = new Font(Font.FontFamily, 8f);

            AddLabel(f, Lang.T("RAM bekçisi", "RAM guard"), 20, 14, 360, 20).Font = new Font(Font, FontStyle.Bold);
            ThemedNumber numStart = RamNumber(f, 42, Lang.T("Başla", "Start"), Lang.T("GB boşun altında", "GB free or less"),
                "numRamStart", 0.5m, 7.5m, RamText.ToGb(settings.RamStartMb));
            ThemedNumber numTarget = RamNumber(f, 82, Lang.T("Hedef", "Target"), Lang.T("GB boşa kadar", "GB free"),
                "numRamTarget", 1.0m, 8.0m, RamText.ToGb(settings.RamTargetMb));
            Label err = AddLabel(f, Lang.T("Hedef, başlangıçtan en az 0,5 GB yüksek olmalı.", "Target must be at least 0.5 GB above start."), 20, 124, 360, 16);
            err.Name = "lblRamErr";
            err.Font = small;
            err.ForeColor = Theme.Danger;
            err.Visible = false;
            Label how = AddLabel(f, Lang.T("En çok bellek tutan programdan başlar, hedefe varınca durur. En fazla dakikada bir.",
                "Starts with the app using the most memory, stops at the target. At most once a minute."), 20, 144, 360, 30);
            how.Font = small;
            how.ForeColor = Theme.Muted;

            AddLabel(f, Lang.T("Dokunulmayan programlar", "Never trimmed"), 20, 182, 360, 20);
            Panel list = new Panel();
            list.Name = "ramList";
            list.BorderStyle = BorderStyle.FixedSingle;
            list.BackColor = Theme.Card;
            list.AutoScroll = true;
            list.SetBounds(20, 204, 360, 90);
            f.Controls.Add(list);

            ThemedCombo pick = new ThemedCombo();
            pick.Name = "cmbRamPick";
            pick.Placeholder = Lang.T("Çalışan programdan seç", "Pick a running app");
            pick.SetBounds(20, 302, 266, 32);
            f.Controls.Add(pick);
            Button add = new Button();
            add.Name = "btnRamAdd";
            add.Text = Lang.T("Ekle", "Add");
            add.SetBounds(294, 302, 86, 32);
            f.Controls.Add(add);

            AddLabel(f, Lang.T("O an önde duran program ile Windows'un ekran ve ses süreçleri her zaman dokunulmaz.",
                "The app in front and Windows' display and audio processes are always skipped."), 20, 342, 360, 30).Font = small;
            AddLabel(f, Lang.T("RAM kazandırmaz; boştaki programlara dönünce bir an ağır açılabilirler.",
                "Adds no RAM; idle apps may be slow for a moment when you return to them."), 20, 376, 360, 30).Font = small;

            Button ok = new Button();
            ok.Name = "btnRamOk";
            ok.Text = Lang.T("Kaydet", "Save");
            ok.Tag = "primary";
            ok.SetBounds(380 - 96, 476 - 16 - 34, 96, 34);
            Button cancel = new Button();
            cancel.Name = "btnRamCancel";
            cancel.Text = Lang.T("Vazgeç", "Cancel");
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(380 - 96 - 8 - 96, 476 - 16 - 34, 96, 34);
            f.Controls.Add(ok);
            f.Controls.Add(cancel);
            f.AcceptButton = ok;
            f.CancelButton = cancel;

            Action rebuild = null;
            Action fillPick = delegate
            {
                pick.Items.Clear();
                foreach (string n in running)
                    if (!excluded.Exists(delegate(string e) { return RamGuard.Norm(e) == RamGuard.Norm(n); })) pick.Items.Add(n);
                pick.SelectedIndex = -1;
                pick.DropDownWidth = 266;
            };
            rebuild = delegate
            {
                Control[] old = new Control[list.Controls.Count];
                list.Controls.CopyTo(old, 0);
                foreach (Control c in old) c.Dispose();
                list.Controls.Clear();
                if (excluded.Count == 0)
                    AddLabel(list, Lang.T("Liste boş", "Empty list"), 8, 6, 300, 20).ForeColor = Theme.Muted;
                for (int i = 0; i < excluded.Count; i++)
                {
                    string name = excluded[i];
                    AddLabel(list, name, 8, i * 28 + 4, 270, 20);
                    Button x = new Button();
                    x.Name = "ramDel_" + name;
                    x.Text = "✕";
                    x.Tag = "link";
                    x.SetBounds(310, i * 28, 28, 28);
                    x.Click += delegate { excluded.Remove(name); rebuild(); fillPick(); };
                    list.Controls.Add(x);
                }
                ThemeApplier.Apply(list, null);
            };
            add.Click += delegate
            {
                if (pick.SelectedIndex < 0) return;
                excluded.Add((string)pick.SelectedItem);
                rebuild();
                fillPick();
            };
            Action validate = delegate
            {
                bool good = RamText.Valid(numStart.Value, numTarget.Value);
                err.Visible = !good;
                ok.Enabled = good;
            };
            numStart.ValueChanged += delegate { validate(); };
            numTarget.ValueChanged += delegate { validate(); };
            ok.Click += delegate
            {
                ok.Focus();   // yazilmakta olan sayi kutusu degerini once islesin
                if (!RamText.Valid(numStart.Value, numTarget.Value)) return;
                settings.RamStartMb = RamText.ToMb(numStart.Value);
                settings.RamTargetMb = RamText.ToMb(numTarget.Value);
                settings.RamExclude = new List<string>(excluded);
                settings.Save();
                UpdateRamCard();
                f.DialogResult = DialogResult.OK;
            };

            f.HandleCreated += delegate { ThemeApplier.TitleBar(f); };
            ThemeApplier.Apply(f, null);
            rebuild();
            fillPick();
            validate();
            f.ShowDialog(this);
        }
    }

    void OnRamToggled()
    {
        settings.RamGuard = tgRam.Checked;
        settings.Save();
    }

    // Ana zamanlayici 10 sn'de bir buraya gelir: esigin altindaysa ve bekleme suresi dolduysa hedefe kadar bosaltir
    void RamTick(DateTime now)
    {
        if (!settings.RamGuard || ramTrimming) return;
        ram.StartMb = settings.RamStartMb;
        ram.TargetMb = settings.RamTargetMb;
        double avail = Memory.AvailMb();
        if (ram.Due(now, avail)) StartTrim(true);
    }

    void TrimNow()
    {
        if (!ramTrimming) StartTrim(false);
    }

    // Arka planda calisir, arayuz donmaz; ayni anda tek boşaltma
    void StartTrim(bool toTarget)
    {
        ramTrimming = true;
        ramToTarget = toTarget;
        ramRunAvail = Memory.AvailMb();
        ram.Trimmed(DateTime.Now);
        UpdateRamCard();
        IMemory mem = Memory;
        List<string> exclude = new List<string>(settings.RamExclude);
        int target = settings.RamTargetMb;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            RamResult r = null;
            try { r = RamTrim.Run(mem, exclude, target, toTarget); }
            catch (Exception) { }
            try { if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { OnTrimmed(r); }); }
            catch (Exception) { }   // pencere kapandi
        });
    }

    void OnTrimmed(RamResult r)
    {
        ramTrimming = false;
        if (r != null)
        {
            ramLast = r;
            if (ramTodayOn != r.At.Date) { ramTodayOn = r.At.Date; ramToday = 0; }
            ramToday++;
            ram.Trimmed(r.At);
        }
        UpdateRamCard();
    }

    // Kartin iki satiri: ozet ve "Ayarla >", son sonuc ve "Simdi bosalt >"
    void UpdateRamCard()
    {
        if (ramCard == null) return;
        string summary = RamText.Summary(settings.RamStartMb, settings.RamTargetMb).TrimEnd();
        lblRamSummary.Text = summary;
        int w = TextRenderer.MeasureText(summary, lblRamSummary.Font).Width + 12;   // kenar payi dahil: sigmazsa etiket kirilir
        lblRamSummary.SetBounds(16, 40 + 30, w, 18);   // yazi, yandaki 22 px dugmenin yazisiyla ayni hizada
        int bw = TextRenderer.MeasureText(btnRamSet.Text, btnRamSet.Font, new Size(int.MaxValue, 22), TextFormatFlags.NoPadding).Width + 24;
        btnRamSet.SetBounds(16 + w, 40 + 27, bw, 22);

        RamCardText t = RamText.Row(ramTrimming, ramToTarget, ramRunAvail, settings.RamStartMb, settings.RamTargetMb, ramLast,
                                    ramTodayOn == DateTime.Today ? ramToday : 0);
        lblRamHead.Text = t.Title;
        bool badge = t.Badge != null;
        ramBadge.Visible = badge;
        if (badge)
        {
            ramBadge.Text = t.Badge;
            ramBadge.Location = new Point(16, 40 + RowHeight + 28);
        }
        int left = badge ? ramBadge.Right + 8 : 16;
        lblRamNote.SetBounds(left, 40 + RowHeight + (badge ? 30 : 27), ramCard.Width - 16 - left, badge ? 17 : 32);
        lblRamNote.Text = t.Note;
        btnRamNow.Enabled = !ramTrimming;
    }

    // ---- sicaklik korumasi ---------------------------------------------------

    // Korumanin profil degistirmeden onceki hali (degismis ayar dahil); sogununca aynen geri yazilir
    class HeatSnapshot
    {
        public CpuSide Ac, Dc;
        public bool Split;
        public CpuWhen When;
        public string Profile, Target;
        public int GpuMode, GpuWatt, GpuMhz;
    }

    readonly HeatGuard heat = new HeatGuard();
    HeatSnapshot heatBefore;   // null: koruma profil degistirmedi
    int gpuReadAt = -100;      // ekran karti sicakligi en son hangi saniyede okundu

    void HeatTick(DateTime now, double cpuC, int gpuC)
    {
        if (!settings.HeatGuard) return;
        heat.CpuLimit = settings.HeatCpu;
        heat.GpuLimit = settings.HeatGpu;
        bool changed = heatBefore != null &&
                       !(settings.LastProfile == heatBefore.Target && FindProfile(heatBefore.Target) != null && Matches(FindProfile(heatBefore.Target)));
        if (changed) heatBefore = null;
        HeatEvent e = heat.Step(now, cpuC, gpuC, changed);
        if (e == HeatEvent.Hot) OnHot(cpuC, gpuC);
        else if (e == HeatEvent.Cooled) OnCooled(cpuC, gpuC);
    }

    static string CpuDegrees(double c) { return Lang.T("İşlemci ", "CPU ") + c.ToString("F0", CultureInfo.InvariantCulture) + " °C"; }

    void OnHot(double cpuC, int gpuC)
    {
        string reading = !double.IsNaN(cpuC) && cpuC > settings.HeatCpu ? CpuDegrees(cpuC) : Lang.T("Ekran kartı ", "GPU ") + gpuC + " °C";
        Profile target = FindProfile(HeatGuard.Target(settings.HeatProfile, profiles));
        if (target == null || (settings.LastProfile == target.Name && Matches(target)))
        {
            Notify(AppInfo.Name + " · " + reading, Lang.T("Sınırın üstünde. Profil değişmedi.", "Over the limit. Profile unchanged."));
            return;
        }
        if (applyTimer.Enabled) ApplyCpu();
        if (gpuTimer.Enabled) ApplyGpu();
        HeatSnapshot before = new HeatSnapshot
        {
            Ac = Actual(true), Dc = Actual(false), Split = settings.CpuSplit, When = settings.When,
            Profile = settings.LastProfile, Target = target.Name,
            GpuMode = settings.GpuMode, GpuWatt = settings.GpuWatt, GpuMhz = settings.GpuMhz
        };
        ApplyProfile(target);
        heatBefore = before;
        Notify(AppInfo.Name + " · " + reading, string.Format(Lang.T("Sınırın üstünde; {0} profiline geçildi.", "Over the limit; switched to {0}."), target.DisplayName));
    }

    void OnCooled(double cpuC, int gpuC)
    {
        HeatSnapshot b = heatBefore;
        heatBefore = null;
        if (b == null) return;   // yalniz bildirilmisti: geri donulecek bir sey yok

        settings.CpuSplit = b.Split;
        settings.When = b.When;
        bool was = syncing;
        syncing = true;
        chkSplit.Checked = b.Split;
        syncing = was;
        LayoutCpuCard();
        settings.LastProfile = b.Profile;
        if (gpuPresent)
        {
            settings.GpuMode = b.GpuMode;
            settings.GpuWatt = b.GpuWatt;
            settings.GpuMhz = b.GpuMhz;
            if (b.GpuMode != GpuLimiter.ModeNone) gpuView = b.GpuMode;
            ApplyGpu();
        }
        WriteCpu(b.Ac, b.Dc);
        RefreshState(true);

        string reading = !double.IsNaN(cpuC) ? CpuDegrees(cpuC) : Lang.T("Ekran kartı ", "GPU ") + gpuC + " °C";
        Notify(AppInfo.Name + Lang.T(" · soğudu", " · cooled down"), reading + "; " +
            (FindProfile(b.Profile) != null ? string.Format(Lang.T("{0} profiline dönüldü.", "back to {0}."), FindProfile(b.Profile).DisplayName) : Lang.T("eski ayara dönüldü.", "back to the previous setting.")));
    }

    // ---- bildirim --------------------------------------------------------------

    string lastNotice = "", noticeUrl;
    Action noticeAction;
    readonly bool settingsExisted;   // acilista settings.ini vardi (yeni kurulum ayrimi)
    System.Windows.Forms.Timer noticeStartTimer;
    public Action<string> OpenLink = delegate(string url) { Process.Start(url); };   // deneme araci degistirebilir
    System.Windows.Forms.Timer noticeTimer;

    // Tepsi balonu; tepsi kapaliysa simge bildirim suresince gorunur. Tiklaninca: onClick varsa o, yoksa url acilir, o da yoksa pencere.
    void Notify(string title, string text, string url = null, Action onClick = null)
    {
        lastNotice = title + " | " + text;
        noticeUrl = url;
        noticeAction = onClick;
        if (!settings.TrayEnabled)
        {
            notify.Visible = true;
            noticeTimer.Stop();
            noticeTimer.Start();
        }
        notify.ShowBalloonTip(10000, title, text, ToolTipIcon.Info);
    }

    void OnNoticeClicked()
    {
        if (noticeAction != null) { noticeAction(); return; }
        if (noticeUrl == null) { ShowWindow(); return; }
        try { OpenLink(noticeUrl); }
        catch (Exception) { }
    }

    void OnRefreshChosen()
    {
        settings.Refresh = segRefresh.SelectedIndex;
        settings.Save();
        ApplyInterval();
    }

    static string ProfileFilter { get { return Lang.T("Profil dosyası (*.ini)|*.ini|Tüm dosyalar|*.*", "Profile file (*.ini)|*.ini|All files|*.*"); } }

    void ExportProfiles()
    {
        using (SaveFileDialog d = new SaveFileDialog())
        {
            d.Filter = ProfileFilter;
            d.FileName = AppInfo.Name + Lang.T("-profiller.ini", "-profiles.ini");
            if (d.ShowDialog(this) == DialogResult.OK) ExportTo(d.FileName);
        }
    }

    void ExportTo(string path)
    {
        try
        {
            List<Profile> own = profiles.FindAll(delegate(Profile p) { return !p.BuiltIn; });
            File.WriteAllLines(path, ProfileFile.Write(own).ToArray(), new UTF8Encoding(false));
            ShowImportNote(string.Format(Lang.T("{0} profil kaydedildi", "{0} saved"), own.Count));
        }
        catch (Exception ex)
        {
            MessageBox.Show(Lang.T("Profiller kaydedilemedi: ", "Couldn't save the profiles: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void ImportProfiles()
    {
        using (OpenFileDialog d = new OpenFileDialog())
        {
            d.Filter = ProfileFilter;
            if (d.ShowDialog(this) == DialogResult.OK) ImportFrom(d.FileName);
        }
    }

    void ImportFrom(string path)
    {
        string[] lines;
        try { lines = File.ReadAllLines(path, Encoding.UTF8); }
        catch (Exception ex)
        {
            MessageBox.Show(Lang.T("Dosya okunamadı: ", "Couldn't read the file: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        ImportCount n = ProfileFile.Merge(settings, lines);
        settings.Save();
        BuildProfiles();
        ShowImportNote(ProfileFile.Note(n));
    }

    System.Windows.Forms.Timer importNoteTimer;

    // Sonuc 2 sn "Ice aktar" satirinin altinda durur, sonra aciklama geri gelir
    void ShowImportNote(string text)
    {
        if (importNoteTimer == null)
        {
            importNoteTimer = new System.Windows.Forms.Timer();
            importNoteTimer.Interval = 2000;
            importNoteTimer.Tick += delegate { importNoteTimer.Stop(); lblImportNote.Text = ImportNote; };
        }
        lblImportNote.Text = text;
        importNoteTimer.Stop();
        importNoteTimer.Start();
    }

    void AskReset()
    {
        if (ConfirmReset()) ResetToDefaults();
    }

    bool ConfirmReset()
    {
        using (Form f = new Form())
        {
            f.Name = "resetForm";
            f.Text = Lang.T("Varsayılanlara dön", "Reset to defaults");
            f.Font = Font;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.ShowInTaskbar = false;
            f.ClientSize = new Size(380, 176);
            f.BackColor = Theme.Card;

            Label head = AddLabel(f, Lang.T("Varsayılanlara dönülsün mü?", "Reset to defaults?"), 16, 14, 348, 20);
            head.Font = new Font(Font, FontStyle.Bold);
            AddLabel(f, Lang.T("Profillerin silinir, ayarlar ilk hâline döner. Önce ayar klasörüne yedek alınır.", "Your profiles are deleted and settings return to their first state. A backup goes to the settings folder first."), 16, 44, 348, 32)
                .ForeColor = Theme.Muted;
            AddLabel(f, Lang.T("Windows ile başlat, yönetici modu ve dil değişmez.", "Start with Windows, admin mode and language stay the same."), 16, 84, 348, 18).ForeColor = Theme.Muted;

            Button ok = new Button();
            ok.Text = Lang.T("Sıfırla", "Reset");
            ok.Tag = "dangerfill";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(364 - 96, 176 - 14 - 44, 96, 44);
            Button cancel = new Button();
            cancel.Text = Lang.T("Vazgeç", "Cancel");
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(364 - 96 - 8 - 96, 176 - 14 - 44, 96, 44);
            f.Controls.Add(ok);
            f.Controls.Add(cancel);
            f.AcceptButton = cancel;   // yanlislikla Enter silmesin
            f.CancelButton = cancel;

            f.HandleCreated += delegate { ThemeApplier.TitleBar(f); };
            ThemeApplier.Apply(f, null);
            return f.ShowDialog(this) == DialogResult.OK;
        }
    }

    // Once yedek; yedek alinamazsa hicbir sey silinmez
    void ResetToDefaults()
    {
        string path = Settings.FilePathPublic;
        try
        {
            if (File.Exists(path)) File.Copy(path, path + ".yedek-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Lang.T("Yedek alınamadı, ayarlar değiştirilmedi: ", "Couldn't make a backup, settings not changed: ") + ex.Message, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        applyTimer.Stop();
        gpuTimer.Stop();
        settings = Settings.ResetKeeping(settings);
        heat.Reset();
        heatBefore = null;
        gpuView = GpuLimiter.ModePower;
        ShowSettings();
        if (gpuPresent) ApplyGpu();
        settings.Save();
        BuildProfiles();
        // Ilk acilistaki yol: Sessiz uygulanir
        ApplyProfile(FindProfile(BaseProfile));
    }

    // ---- guncelleme denetimi --------------------------------------------------

    UpdateResult update = new UpdateResult();   // son sonuc (acilista ayar dosyasindan, sonra yeni bakistan)
    DateTime updateAt;
    bool updateBusy;                            // bir bakis suruyor: saatlik zamanlayici ve anahtar ust uste bakmasin
    System.Windows.Forms.Timer updateTimer;

    // Gunde en cok bir basarili bakis, arka planda. Gun yalniz sonuc gelince harcanir (OnUpdate); basarisiz bakis saatlik yeniden denenir.
    // Kayitli sonuc yoksa (eski dosya) gun harcanmis olsa da bakilir.
    void CheckUpdateIfDue()
    {
        if (!settings.UpdateCheck || updateBusy) return;
        if (!Updates.Due(settings.UpdateLast, DateTime.Today) && update.State != UpdateState.NotChecked) return;
        updateBusy = true;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            UpdateResult r = Updates.Fetcher();
            try { BeginInvoke((MethodInvoker)delegate { updateBusy = false; OnUpdate(r, DateTime.Now); }); }
            catch (InvalidOperationException) { }   // pencere kapanmis
        });
    }

    // Yeni sonuc: basarili ise gunu harcar ve ayara yazar (program kapanip acilinca da gorunur); basarisiz sonuc kaydi bozmaz
    void OnUpdate(UpdateResult r, DateTime at)
    {
        if (!settings.UpdateCheck) return;
        update = r;
        updateAt = at;
        if (Updates.Remember(settings, r, at)) settings.Save();
        ShowUpdate();
        NotifyUpdateIfNew();
    }

    // Ayar dosyasindaki son sonucu geri getirir (Ayarlar sayfasi kurulurken)
    void RestoreUpdate()
    {
        update = Updates.Recall(settings, Application.ProductVersion, out updateAt);
    }

    // Yeni surum icin tepsi haberi, her surum icin bir kez (ayara yazilir)
    void NotifyUpdateIfNew()
    {
        if (!settings.UpdateCheck || !Updates.ShouldNotify(update, settings.UpdateNotified)) return;
        settings.UpdateNotified = update.Version;
        settings.Save();
        Notify(AppInfo.Name + " " + update.Version + Lang.T(" çıktı", " is out"), Lang.T("Neler değiştiğini görmek ve indirmek için tıkla.", "Click to see what changed and download."), update.Url);
    }

    void OnUpdateToggled()
    {
        settings.UpdateCheck = tgUpdate.Checked;
        settings.Save();
        ShowUpdate();
        CheckUpdateIfDue();
    }

    void OpenRelease()
    {
        try { OpenLink(update.Url); }
        catch (Exception) { }
    }

    // "Guncellemeleri denetle" satirinin altı: rozet, yanında yazi ya da "Indir ›"
    void ShowUpdate()
    {
        string badge = null, text;
        BadgeKind kind = BadgeKind.Neutral;
        UpdateState state = settings.UpdateCheck ? update.State : UpdateState.NotChecked;
        switch (state)
        {
            case UpdateState.Current:
                badge = Lang.T("güncel", "up to date"); kind = BadgeKind.Ok;
                text = Lang.T("Son bakış bugün ", "Checked today ") + updateAt.ToString("HH:mm");
                if (updateAt.Date != DateTime.Today) text = Lang.T("Son bakış ", "Checked ") + updateAt.ToString(Lang.T("dd.MM HH:mm", "MM/dd HH:mm"), CultureInfo.InvariantCulture);
                break;
            case UpdateState.Newer:
                badge = update.Version + Lang.T(" çıktı", " is out"); kind = BadgeKind.Warn;
                text = "";
                break;
            case UpdateState.NoRelease:
                badge = Lang.T("yayın yok", "no release"); text = Lang.T("Henüz yayın yok.", "No release yet.");
                break;
            case UpdateState.Failed:
                badge = Lang.T("bakılamadı", "not checked"); text = Lang.T("Bağlantı yok; yarın yeniden.", "No connection; trying again tomorrow.");
                break;
            default:
                text = !settings.UpdateCheck ? Lang.T("Kapalı. Sürüm notlarından elle bakabilirsin.", "Off. You can check by hand in the release notes.")
                     : Lang.T("Yeni sürüm çıkınca haber verir.", "Tells you when a new version is out.");
                break;
        }
        updateBadge.Visible = badge != null;
        if (badge != null)
        {
            updateBadge.Kind = kind;
            updateBadge.Text = badge;
        }
        int left = badge == null ? 16 : updateBadge.Right + 8, top = 40 + RowHeight;
        btnDownload.Visible = state == UpdateState.Newer;
        btnDownload.Location = new Point(left, top + 27);
        lblUpdate.Visible = text.Length > 0;
        lblUpdate.SetBounds(left, top + (badge == null ? 27 : 30), 288 - left, badge == null ? 32 : 17);
        lblUpdate.Text = text;
    }

    // Ayarlar sayfasini ve ayara bagli gorunumu eldeki ayara esitler
    void ShowSettings()
    {
        bool was = syncing;
        syncing = true;
        segTheme.SelectedIndex = settings.ThemeMode;
        segLang.SelectedIndex = settings.Language;
        segRefresh.SelectedIndex = settings.Refresh;
        chkSplit.Checked = settings.CpuSplit;
        segWhen.SelectedIndex = (int)settings.When;
        tgHeat.Checked = settings.HeatGuard;
        numHeatCpu.Value = settings.HeatCpu;
        numHeatGpu.Value = settings.HeatGpu;
        tgRam.Checked = settings.RamGuard;
        tgUpdate.Checked = settings.UpdateCheck;
        syncing = was;
        UpdateRamCard();
        lblThemeNote.Text = ThemeNotes[settings.ThemeMode];
        UpdateLangNote();
        notify.Visible = settings.TrayEnabled;
        UpdateSettingsPage();
        ShowUpdate();
        LayoutCpuCard();
        ApplyThemeMode();
        ApplyInterval();
    }

    void DrawProfileItem(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        Profile p = (Profile)lstProfiles.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        Graphics g = e.Graphics;
        using (Brush bg = new SolidBrush(selected ? Color.FromArgb(Theme.Dark ? 90 : 40, Theme.Accent) : Theme.Tile))
            g.FillRectangle(bg, e.Bounds);
        if (selected)
        {
            // secili satirin solunda Fluent tarzi vurgu cizgisi
            using (Brush accent = new SolidBrush(Theme.Accent))
                g.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top + 8, 3, e.Bounds.Height - 16);
        }
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        if (p == addItem)
        {
            // islem satiri: profil degil; marka renginde tek satir
            TextRenderer.DrawText(g, p.DisplayName, Font, new Rectangle(e.Bounds.Left + 14, e.Bounds.Top, e.Bounds.Width - 24, e.Bounds.Height),
                Theme.Accent, TwoLineRow.OneLine);
            return;
        }
        // Saginda rozet: secili profilde "etkin", ayar ondan farkliysa "degisti"
        int right = e.Bounds.Right - 10;
        bool cur = p == activeProfile;
        bool edited = cur && profileKind == ProfileKind.Edited;
        if (cur)
        {
            string badge = edited ? BadgeText.Edited : BadgeText.Active;
            using (Font f = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                Size sz = Badge.Measure(badge, f);
                Badge.Draw(g, new Rectangle(right - sz.Width, e.Bounds.Top + (e.Bounds.Height - sz.Height) / 2, sz.Width, sz.Height),
                    edited ? BadgeKind.Warn : BadgeKind.Ok, badge, f);
                right -= sz.Width + 8;
            }
        }
        int left = e.Bounds.Left + 14;
        // degismis profilde alt satir: yeni (canli) deger, ardindan kayitli deger ustu cizili
        TwoLineRow.Draw(g, new Rectangle(left, e.Bounds.Top, right - left, e.Bounds.Height), p.DisplayName,
            ProfileText.Sub(p, liveItem, edited), Font, edited ? Theme.Muted : Theme.Text, false, false, "", edited ? ProfileText.Sub(p) : "");
    }

    // Yalniz BuildProfiles cagirir; secimi UpdateProfileSelection geri koyar
    void RefreshProfileList()
    {
        if (lstProfiles == null) return;
        bool was = syncing;
        syncing = true;   // doldurma profil uygulamaz
        lstProfiles.BeginUpdate();
        lstProfiles.Items.Clear();
        foreach (Profile p in profiles) lstProfiles.Items.Add(p);
        lstProfiles.Items.Add(addItem);   // son satir: "+ Yeni profil"
        lstProfiles.EndUpdate();
        syncing = was;
        UpdateProfileButtons();
    }

    void UpdateProfileButtons()
    {
        Profile p = lstProfiles.SelectedItem as Profile;
        int i = p == null ? -1 : profiles.IndexOf(p);   // "+ Yeni profil" satiri sirada degil
        btnUp.Enabled = i > 0;
        btnDown.Enabled = i >= 0 && i < profiles.Count - 1;
        btnDelete.Visible = p != null && p != addItem && !p.Locked;
    }

    const int RowHeight = 64;

    // Yuva boyunda, baslikli bolum karti
    Card SettingsCard(Panel parent, int slot, string title)
    {
        Card c = AddSlotCard(parent, settingsCards, slot);
        AddLabel(c, title, 16, 12, 300, 20).Font = new Font(Font, FontStyle.Bold);
        return c;
    }

    // Satir: baslik + aciklama solda; donen anahtar sagda
    ToggleSwitch SettingRow(Card card, int row, string title, string description)
    {
        SettingText(card, row, title, description);
        ToggleSwitch t = new ToggleSwitch();
        t.SetBounds(card.Width - 16 - 46, 40 + row * RowHeight + 18, 46, 28);
        card.Controls.Add(t);
        return t;
    }

    // rightReserve: sagdaki denetimin kapladigi genislik (anahtar 46)
    Label SettingText(Card card, int row, string title, string description, int rightReserve = 46)
    {
        int top = 40 + row * RowHeight;
        int width = card.Width - 16 - rightReserve - 16 - 12;   // sagdaki denetimin ustune binmesin
        if (row > 0)
        {
            // satirlar arasi ince cizgi
            Label line = new Label();
            line.BackColor = Theme.Border;
            line.SetBounds(16, top - 1, card.Width - 32, 1);
            card.Controls.Add(line);
        }
        bool hasDesc = description.Length > 0;
        AddLabel(card, title, 16, top + (hasDesc ? 8 : 22), width, hasDesc ? 19 : 20).Tag = "title";
        Label d = null;
        if (hasDesc)
        {
            d = AddLabel(card, description, 16, top + 27, width, 32);
            d.ForeColor = Theme.Muted;
        }
        return d;
    }

    // Metin dugmesi: zeminsiz, marka renginde yazi (kucuk baglanti; danger: tehlike, kirmizi yazi). Satirin saginda.
    Button AddLinkButton(Card card, int row, string text, Action onClick, bool danger = false)
    {
        Button b = new Button();
        b.Text = text;
        b.Tag = danger ? "linkdanger" : "link";
        b.TextAlign = ContentAlignment.MiddleRight;
        b.SetBounds(card.Width - 16 - 112, 40 + row * RowHeight + 15, 112, 34);
        b.Click += delegate { onClick(); };
        card.Controls.Add(b);
        return b;
    }

    void OpenSettingsFolder()
    {
        string dir = Path.GetDirectoryName(Settings.FilePathPublic);
        try
        {
            Directory.CreateDirectory(dir);
            Process.Start("explorer.exe", "\"" + dir + "\"");
        }
        catch (Exception) { }
    }

    // Surum notlari penceresi (ReleaseNotesView.cs): solda surum listesi, sagda secili surum; Esc kapatir
    void ShowReleaseNotes()
    {
        string current = Application.ProductVersion;
        bool isNew = NotesNews.ShowNewPill(settingsExisted, settings.NotesSeen, current);   // pencerede "yeni" hapi, acilmadan once okunur
        using (ReleaseNotesForm f = new ReleaseNotesForm(ReleaseNotes.Load(), current, isNew, Font, this))
        {
            ThemeApplier.Apply(f, null);
            MarkNotesSeen();
            f.ShowDialog(this);
        }
    }

    // Pencere acildi: bu surum gorulmus sayilir, Ayarlar'daki "yeni" hapi kalkar
    void MarkNotesSeen()
    {
        string current = Application.ProductVersion;
        if (!string.IsNullOrEmpty(settings.NotesSeen) && ReleaseNotes.Compare(settings.NotesSeen, current) >= 0) { UpdateNotesPill(); return; }
        settings.NotesSeen = current;
        settings.Save();
        UpdateNotesPill();
    }

    void UpdateNotesPill()
    {
        if (notesPill != null) notesPill.Visible = NotesNews.ShowNewPill(settingsExisted, settings.NotesSeen, Application.ProductVersion);
    }

    // Guncellemeden sonraki ilk acilista bir kez: tiklayinca notlar penceresi acilir
    void AnnounceUpdated()
    {
        string current = Application.ProductVersion;
        if (!NotesNews.ShouldAnnounce(settingsExisted, settings.NotesSeen, settings.NotesAnnounced, current)) return;
        settings.NotesAnnounced = current;
        settings.Save();
        Notify(NotesNews.UpdatedTitle(AppInfo.Name, current), Lang.T("Yenilikleri görmek için tıkla.", "Click to see what's new."), null, ShowReleaseNotes);
    }

    void UpdateSettingsPage()
    {
        bool was = syncing;
        syncing = true;
        chkTray.Checked = settings.TrayEnabled;
        chkCloseToTray.Checked = settings.CloseToTray;
        syncing = was;
        // Tepsi kapaliysa X davranisi secimi anlamsiz: kucult gorev cubuguna, X kapatir
        chkCloseToTray.Enabled = settings.TrayEnabled;
        UpdateHeatRows();
    }

    void SetTray(bool enabled)
    {
        settings.TrayEnabled = enabled;
        settings.Save();
        notify.Visible = enabled;
        UpdateSettingsPage();
    }

    void SetCloseToTray(bool closeToTray)
    {
        settings.CloseToTray = closeToTray;
        settings.Save();
        UpdateSettingsPage();
    }


    void ShowPage(Page next)
    {
        if (next == page) return;
        page = next;

        SuspendLayout();
        limitPanel.Visible = next == Page.Limit;
        monitorPage.Visible = next == Page.Monitor;
        settingsPage.Visible = next == Page.Settings;
        ResumeLayout();

        if (next == Page.Monitor && Visible) monitorPage.Start();
        else monitorPage.Stop();
        tabs.SelectedIndex = (int)next;
        if (mode == LayoutMode.Wide) settings.LastPageWide = (int)next; else settings.LastPageTall = (int)next;
        settings.Save();
        UpdateAnim();
    }

    // Guc grafigi yalnizca ekrandayken kayar
    void UpdateAnim()
    {
        if (anim != null)
            anim.Enabled = gpuPresent && Visible && WindowState != FormWindowState.Minimized && page == Page.Limit;
    }

    // Sayfalari pencerenin bulundugu ekrana gore yeniden duzenle
    void Relayout()
    {
        // Kucultulmus pencerede boyut/konum olculeri anlamsiz; geri gelince OnResize duzenler
        if (WindowState == FormWindowState.Minimized) return;
        LayoutPages();
        KeepOnScreen();
    }

    // Uc sayfa hep ayni boyda: ekran genisligine sigan en cok sutun (dikey monitorde 2);
    // yukseklik sigmazsa ucu de ayni sekilde kaydirilir.
    void LayoutPages()
    {
        // Tutamak yokken Screen.FromControl tutamagi erken olusturur; farenin ekrani kullanilir
        Rectangle area = IsHandleCreated ? Screen.FromControl(this).WorkingArea
                                         : Screen.FromPoint(Cursor.Position).WorkingArea;
        pageArea = area;
        LayoutMode old = mode;
        LayoutMode cols = forcedMode >= 0 ? (LayoutMode)forcedMode
            : PageGrid.ModeFor(area, new Size(Width - ClientSize.Width, (Height - ClientSize.Height) + TabStrip));
        mode = cols;
        Size size = PageGrid.SizeFor(cols);
        int max = area.Height - (Height - ClientSize.Height) - limitPanel.Top;
        bool scroll = size.Height > max;
        Size view = new Size(size.Width + (scroll ? SystemInformation.VerticalScrollBarWidth : 0),
                             scroll ? max : size.Height);

        foreach (Panel p in new Panel[] { limitPanel, monitorPage, settingsPage })
        {
            // Kaydirma sifirlanmadan kartlar tasinirsa konumlar kayar
            p.AutoScroll = false;
            p.AutoScrollPosition = Point.Empty;
            if (p == monitorPage) monitorPage.Arrange(cols);
            else PageGrid.Arrange(p, p == limitPanel ? limitCards : settingsCards, PageGrid.Slots(p == limitPanel ? PageKind.Limit : PageKind.Settings, cols));
            p.Size = view;
            p.AutoScrollMinSize = scroll ? new Size(0, size.Height) : Size.Empty;
            p.AutoScroll = scroll;
            if (scroll) ThemeApplier.ScrollBars(p);
        }
        ClientSize = new Size(view.Width, limitPanel.Top + view.Height);
        // Duzen degisince o duzende son acilan sayfaya don
        if (cols != old) ShowPage((Page)(cols == LayoutMode.Wide ? settings.LastPageWide : settings.LastPageTall));
    }

    // Boyut degisince pencere ekranin disina tasmasin
    void KeepOnScreen()
    {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        int x = Math.Max(area.Left, Math.Min(Left, area.Right - Width));
        int y = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
        if (x != Left || y != Top) Location = new Point(x, y);
    }

    // Pencere baska bir ekrana tasinip birakilinca duzeni o ekrana gore yenile
    // (ayni ekranda kaydirmak duzeni ve kaydirma konumunu bozmasin)
    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        if (monitorPage == null) return;
        if (Screen.FromControl(this).WorkingArea != pageArea) Relayout();
    }

    Rectangle pageArea;   // son duzenin yapildigi calisma alani

    // Tepsiye inince izleyici okumayi birakir (ekran karti uyuyabilsin), geri gelince surdurur.
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        UpdateAnim();
        ApplyInterval();
        if (monitorPage == null) return;
        if (Visible && showingMonitor) monitorPage.Start();
        else monitorPage.Stop();
    }

    // Ctrl+M: hiz siniri <-> sistem izleyici
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.M))
        {
            ShowPage(showingMonitor ? Page.Limit : Page.Monitor);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void OpenMonitor()
    {
        ShowWindow();
        ShowPage(Page.Monitor);
    }

    // ---- tema ----

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ThemeApplier.TitleBar(this);
        ThemeApplier.Apply(this, null);   // hazir kontroller (koyu temada duz gorunum)
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    // Cozunurluk/olcek degisince (or. uzak masaustu) sayfa yeni ekrana sigdirilir
    void OnDisplayChanged(object sender, EventArgs e)
    {
        BeginInvoke((MethodInvoker)delegate { if (monitorPage != null) Relayout(); });
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        base.OnHandleDestroyed(e);
    }

    // Windows'ta uygulama modu (acik/koyu) degisince aninda uygula
    void OnUserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category != Microsoft.Win32.UserPreferenceCategory.General) return;
        BeginInvoke((MethodInvoker)ApplyThemeMode);
    }

    // Secime ve Windows'un moduna gore paleti uygular; degisen bir sey yoksa dokunmaz
    void ApplyThemeMode()
    {
        bool dark = Theme.Resolve(settings.ThemeMode, Theme.SystemPrefersDark());
        if (dark == Theme.Dark) return;
        Dictionary<int, Color> map = Theme.Set(dark);
        ThemeApplier.TitleBar(this);
        ThemeApplier.Apply(this, map);
        tabs.Invalidate();
    }

    static string[] ThemeNotes
    {
        get { return new string[] { Lang.T("Windows'u izler.", "Follows Windows."), Lang.T("Hep açık.", "Always light."), Lang.T("Hep koyu.", "Always dark.") }; }
    }

    // Dil secimi yeni dilde acilincaya kadar su an calisan dilde kalir: sari rozet ve "Simdi yeniden ac" ya da aciklama
    void UpdateLangNote()
    {
        if (lblLangNote == null) return;
        bool winTr = Lang.WindowsIsTurkish();
        Lang.NoteKind kind = Lang.LangNote(settings.Language, winTr, Lang.Current);
        bool restart = kind == Lang.NoteKind.Restart;
        langBadge.Visible = restart;
        lblLangTitle.Top = 40 + RowHeight + (restart ? 4 : 8);   // rozet ve dugme icin yer: baslik 4 px yukari
        btnRestart.Visible = restart;
        lblLangNote.Visible = !restart;
        lblLangNote.Text = Lang.LangNoteText(kind, winTr);
    }

    void OnLangChosen()
    {
        if (syncing) return;
        settings.Language = segLang.SelectedIndex;
        settings.Save();
        UpdateLangNote();
    }

    // Programi yeni dilde yeniden acar: yeni ornek eskisinin kilidi birakmasini bekler (--restart). Sinirlar geri alinmaz, cikis her zamankiyle ayni.
    void RestartNow()
    {
        try { Process.Start(Application.ExecutablePath, "--restart"); }
        catch (Exception) { return; }
        ExitApp();
    }

    void OnThemeModeChosen()
    {
        settings.ThemeMode = segTheme.SelectedIndex;
        settings.Save();
        lblThemeNote.Text = ThemeNotes[settings.ThemeMode];
        ApplyThemeMode();
    }

    // Kaydirici, carpan kutusu ve GHz etiketi ayni degeri gostersin (olay tetiklemeden). En yuksek deger sinirsiz.
    void SyncFrom(int value)
    {
        value = Math.Max(MinMultiplier, Math.Min(MaxMultiplier, value));
        bool free = value >= MaxMultiplier;
        bool was = syncing;
        syncing = true;
        slider.Value = value;
        multiplier.Value = value;
        lblGhz.Text = free ? Lang.T("Sınırsız", "Unlimited") : Ghz(value * cpu.BusMhz);
        lblGhz.ForeColor = free ? Theme.Muted : Theme.Accent;
        lblMult.Text = free ? Lang.T("tavan yok", "no ceiling") : Lang.T("çarpan x", "multiplier x") + value;
        syncing = was;
    }

    // Kartin denetimlerini ve notlarini gorunen degere (view) esitler
    void ShowView()
    {
        bool was = syncing;
        syncing = true;
        if (view.CapMhz == 0) SyncFrom(MaxMultiplier);
        else if (view.CapMhz > 0) SyncFrom((int)Math.Round((double)view.CapMhz / cpu.BusMhz));
        if (view.Percent >= pctBox.Minimum && view.Percent <= pctBox.Maximum) pctBox.Value = view.Percent;
        tgBoost.Enabled = view.Boost >= 0;
        tgBoost.Checked = view.Boost != 0;
        // Turbo kapaliyken "davranis" secimi hatirlanir
        if (view.Boost > 0) segBoost.SelectedIndex = view.Boost == 2 ? 1 : 0;
        lblBoost.Text = CpuRules.BoostNote(view.Boost, cpu.BaseMhz);
        segWhen.SelectedIndex = (int)settings.When;
        lblWhen.Text = CpuRules.WhenNotes[(int)settings.When];
        lblSide.Text = CpuRules.SideNote(OnAc(), viewAc, Actual(!viewAc));
        syncing = was;
    }

    // ---- uygulama -----------------------------------------------------------

    static bool OnAc()
    {
        return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
    }

    // Guc planindan son okunan deger; okunamayan alan -1
    CpuSide Actual(bool ac)
    {
        return new CpuSide(limitsKnown ? (int)(ac ? capAc : capDc) : -1,
                           boostKnown ? (int)(ac ? boostAc : boostDc) : -1,
                           pctKnown ? (int)(ac ? pctAc : pctDc) : -1);
    }

    // Kaydirici / yuzde: hemen gorunur, kisa beklemeden sonra uygulanir
    void ChangeLater(CpuSide next)
    {
        view = next;
        ShowView();
        applyTimer.Stop();
        applyTimer.Start();
        UpdateProfileSelection();   // bekleyen uygulamada ekrandaki degerle karsilastirir
    }

    // Anahtar / secici: hemen uygulanir
    void ChangeNow(CpuSide next)
    {
        view = next;
        ShowView();
        ApplyCpu();   // ardindan RefreshState profil durumunu yeniler
    }

    void OnCapChanged(int value)
    {
        ChangeLater(view.WithCap(CpuRules.CapFor(value, MaxMultiplier, cpu.BusMhz)));
    }

    void OnPercentChanged()
    {
        ChangeLater(view.WithPercent((int)pctBox.Value));
    }

    void OnBoostToggled()
    {
        ChangeNow(view.WithBoost(tgBoost.Checked ? (segBoost.SelectedIndex == 1 ? 2 : 1) : 0));
    }

    // Turbo kapaliyken yalniz secim hatirlanir
    void OnBoostKindChosen()
    {
        if (view.Boost > 0) ChangeNow(view.WithBoost(segBoost.SelectedIndex == 1 ? 2 : 1));
    }

    // Gorunen degeri uygular: ayri modda yalniz gorunen tarafa, degilse "Ne zaman" secimine gore iki tarafa
    void ApplyCpu()
    {
        CpuSide ac, dc;
        if (settings.CpuSplit)
        {
            ac = viewAc ? view : null;
            dc = viewAc ? null : view;
        }
        else CpuRules.Spread(view, settings.When, out ac, out dc);
        WriteCpu(ac, dc);
    }

    void WriteCpu(CpuSide ac, CpuSide dc)
    {
        applyTimer.Stop();
        sleepAc = sleepDc = null;
        string error = CpuRules.Write(ac, dc, PowerLimit.Writer);
        if (error != null)
        {
            MessageBox.Show(error + "\n\n" + Lang.T("Yönetici olarak çalıştırmayı deneyin.", "Try running as administrator."), Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        settings.Save();
        RefreshState(false);
    }

    // "Ne zaman" degisince gorunen deger yeni secime gore yeniden yazilir; etkin profil degismez
    void OnWhenChosen()
    {
        settings.When = (CpuWhen)segWhen.SelectedIndex;
        ApplyCpu();
    }

    // Ayri modda sekme degisimi. Bekleyen degisiklik once eski tarafa yazilir (viewAc henuz eski).
    void OnSideChosen()
    {
        if (applyTimer.Enabled) ApplyCpu();
        else RefreshState(true);
    }

    // Acilinca yazma yok, sekme o anki kaynakta. Kapatilinca o an gecerli deger iki tarafa yazilir.
    void SetSplit(bool on)
    {
        if (applyTimer.Enabled) ApplyCpu();
        if (on)
        {
            ShowSplit();
            settings.Save();
            RefreshState(true);
            return;
        }
        RefreshState(true);   // plandaki guncel iki taraf okunsun
        view = CpuRules.Merge(Actual(true), Actual(false), OnAc());
        settings.CpuSplit = false;
        settings.When = CpuWhen.Always;
        LayoutCpuCard();
        ApplyCpu();
    }

    void ShowSplit()
    {
        bool was = syncing;
        syncing = true;
        settings.CpuSplit = true;
        chkSplit.Checked = true;
        segSide.SelectedIndex = OnAc() ? 0 : 1;
        syncing = was;
        LayoutCpuCard();
    }

    // Guc modu o anki kaynak (priz/pil) icin degisir; Windows ikisini ayri tutar.
    void OnModeSelected()
    {
        if (syncing || cmbMode.SelectedIndex < 0) return;
        SetOverlayMode(ModeGuids[cmbMode.SelectedIndex]);
    }

    void SetOverlayMode(Guid overlay)
    {
        if (!PowerLimit.OverlayWriter(overlay))
            MessageBox.Show(Lang.T("Güç modu değiştirilemedi.", "Couldn't change the power mode."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        RefreshState(false);
    }

    // Acilinca: yetki varsa gorevi kur; yoksa UAC ile yonetici olarak yeniden basla
    // (yeni ornek gorevi kurar, bu ornek kapanir). Kapatilinca gorev silinir.
    void OnFanToggled()
    {
        if (syncing) return;

        if (chkFan.Checked)
        {
            if (elevated)
            {
                string error = Elevation.CreateTask();
                if (error != null)
                {
                    MessageBox.Show(Lang.T("Yönetici görevi oluşturulamadı:\n", "Couldn't create the admin task:\n") + error, Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    SetFanCheck(false);
                    return;
                }
                settings.FanEnabled = true;
                settings.TaskExePath = Application.ExecutablePath;
                settings.Save();
            }
            else
            {
                if (applyTimer.Enabled) ApplyCpu();
                if (Elevation.RelaunchElevated("--enable-fan"))
                {
                    ExitApp();
                    return;
                }
                MessageBox.Show(Lang.T("Yönetici izni verilmedi; Yönetici modu kapalı kaldı.", "Admin permission wasn't granted; Admin mode stays off."), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetFanCheck(false);
                return;
            }
        }
        else
        {
            settings.FanEnabled = false;
            settings.Save();
            Elevation.DeleteTask();   // yetkisizse silinemeyebilir; FanEnabled kapali oldugu icin kullanilmaz
        }
        UpdateFan();
    }

    void OnGameToggled()
    {
        if (syncing) return;
        try
        {
            GameModeSetting.Set(!chkGame.Checked);
            gameLimited = chkGame.Checked;
            UpdateNow();
            if (chkGame.Checked)
                MessageBox.Show(Lang.T("Windows Oyun Modu kapatıldı; tavan oyunlarda da geçerli olacak.\nŞu an açık olan bir oyun varsa yeniden başlatın.",
                                       "Windows Game Mode is off; the ceiling now applies in games too.\nRestart any game that is open right now."), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Lang.T("Oyun Modu ayarı değiştirilemedi: ", "Couldn't change the Game Mode setting: ") + ex.Message, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            syncing = true;
            chkGame.Checked = !GameModeSetting.IsEnabled();
            syncing = false;
        }
    }

    void SetFanCheck(bool value)
    {
        syncing = true;
        chkFan.Checked = value;
        syncing = false;
    }

    void SetFan(string text, string note)
    {
        fanText = text;
        fanNote = note;
        UpdateNow();
    }

    bool TaskMoved()
    {
        return settings.TaskExePath.Length > 0 &&
               !Elevation.SamePath(settings.TaskExePath, Application.ExecutablePath);
    }

    void UpdateFan()
    {
        bool on = settings.FanEnabled && elevated;
        fanRpm = on ? HpFan.Read() : null;
        fanRead = MonitorText.FanState(on, fanRpm, HpFan.Unavailable);

        if (!settings.FanEnabled)
        {
            SetFan(null, Lang.T("Kapalı · Ayarlar › Yönetici modu", "Off · Settings › Admin mode"));
            return;
        }
        if (!elevated)
        {
            SetFan(null, TaskMoved() ? Lang.T("Program taşınmış · yönetici modunu yenileyin", "App was moved · renew Admin mode") : Lang.T("Yönetici izni gerekli", "Admin permission required"));
            return;
        }

        int[] rpm = fanRpm;
        if (rpm == null || rpm.Length == 0)
        {
            SetFan(null, Lang.T("HP BIOS yanıt vermedi", "HP BIOS didn't respond"));
            return;
        }
        List<string> parts = new List<string>();
        for (int i = 0; i < rpm.Length; i++) parts.Add(rpm[i].ToString());
        SetFan(string.Join(" · ", parts.ToArray()) + " RPM", "");
    }

    // ---- ekran karti siniri --------------------------------------------------

    // Karta tavan yazar (0 = kilidi kaldir). Donus: NVML hata kodu.
    static int WriteGpuCap(int capMhz)
    {
        if (NvGpu.Open() != null) return 1;
        int code = capMhz > 0 ? NvGpu.SetLockedClocks(0, capMhz) : NvGpu.ResetLockedClocks();
        NvGpu.Close();
        return code;
    }

    void DetectGpu()
    {
        gpuMissing = NvGpu.Open();
        if (gpuMissing != null) return;
        gpuPresent = true;
        ReadGpu(NvGpu.Read());
        NvGpu.Close();
        if (settings.GpuMode != GpuLimiter.ModeNone) gpuView = settings.GpuMode;
    }

    void ReadGpu(GpuSample s)
    {
        gpu = s;
        if (s.MaxClockMhz > 0) gpuMax = s.MaxClockMhz;
        if (s.LimitW > 0) gpuLimit = (int)Math.Round(s.LimitW);
    }

    void HoldGpu(bool need)
    {
        if (need && !gpuHeld) gpuHeld = NvGpu.Open() == null;
        else if (!need && gpuHeld)
        {
            NvGpu.Close();
            gpuHeld = false;
        }
    }

    void PeekGpu()
    {
        if (NvGpu.Open() != null) return;
        ReadGpu(NvGpu.Read());
        gpuReadAt = seconds;
        NvGpu.Close();
    }

    // Her tikte. NVML yalnizca kart ekrandayken ya da guc hedefi calisirken acik tutulur
    // (sorgu uykudaki ekran kartini uyandirir).
    void PollGpu()
    {
        if (!gpuPresent) return;
        bool watching = Visible && WindowState != FormWindowState.Minimized && page == Page.Limit;
        bool loop = elevated && limiter.NeedsPolling;
        HoldGpu(watching || loop);
        if (!gpuHeld)
        {
            // Sicaklik korumasi: 5 sn'de bir kisa okuma, sonra birakilir (kart uyuyabilsin)
            if (settings.HeatGuard && seconds - gpuReadAt >= 5) PeekGpu();
            return;
        }

        ReadGpu(NvGpu.Read());
        gpuReadAt = seconds;
        if (loop) limiter.Step(gpu.PowerW, gpu.ClockMhz, gpuMax);
        // Surucu yanit vermiyorsa (or. uyku sonrasi) baglanti bir sonraki saniyede yenilensin
        if (gpu.ClockMhz < 0 && gpu.PowerW < 0) HoldGpu(false);
        if (gpu.PowerW >= 0) gpuHistory.Add(gpu.PowerW);
        if (watching)
        {
            RefreshGpuCard();
            UpdateNow();
        }
    }

    void BuildGpuCard(Card c)
    {
        AddHeader(c, Lang.T("Ekran kartı", "GPU"), 100);
        Label gpuName = AddSub(c, 112, 13, 238);
        gpuName.Text = gpu.Name;
        gpuName.TextAlign = ContentAlignment.MiddleRight;
        gpuName.AutoEllipsis = true;

        segGpu = new SegmentedControl(Lang.T("Güç hedefi", "Power target"), Lang.T("Frekans tavanı", "Clock cap"));
        segGpu.SetBounds(12, 40, 240, 28);
        segGpu.SelectedIndexChanged += delegate { if (!syncing) OnGpuViewSelected(); };
        c.Controls.Add(segGpu);

        lblGpuCaption = AddLabel(c, "", 12, 84, 136, 20);
        lblGpuValue = AddLabel(c, "", 150, 80, 200, 22);
        lblGpuValue.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold);
        lblGpuValue.TextAlign = ContentAlignment.MiddleRight;
        lblGpuValueSub = AddSub(c, 150, 103, 200);
        lblGpuValueSub.TextAlign = ContentAlignment.MiddleRight;

        gpuSlider = new ThemedSlider();
        gpuSlider.BackColor = Theme.Card;
        gpuSlider.SetBounds(6, 121, 350, 32);
        gpuSlider.ValueChanged += delegate { if (!syncing) OnGpuSlider(); };
        c.Controls.Add(gpuSlider);

        lblGpuDot = AddLabel(c, "●", 10, 160, 16, 18);
        lblGpuStatus = AddLabel(c, "", 28, 160, 322, 18);
        lblGpuDetail = AddSub(c, 28, 178, 322);

        lblGpuNote = AddSub(c, 12, 200, 200, 45);
        lblGpuNote.Text = Lang.T("Kısa sıçramalarda 1–2 saniye hedefin üstüne çıkabilir; ortalama hedefte kalır.", "Short spikes can exceed the target for 1–2 seconds; the average stays on target.");

        Button clear = new Button();
        clear.Text = Lang.T("Sınırı kaldır", "Remove limit");
        clear.SetBounds(224, 204, 126, 26);
        clear.Click += delegate { ClearGpuLimit(); };
        c.Controls.Add(clear);

        // Guc grafigi: cizim alani islemci grafigininkiyle ayni dikey bantta
        Rectangle frame = PowerFrame(c), plot = GraphPanel.PlotArea(frame.Size);
        gpuHistory = new Sparkline { LineColor = Theme.Core };
        gpuHistory.Font = Font;
        gpuHistory.SetBounds(12, frame.Top + plot.Top - 2, 338, plot.Height + 4);
        gpuHistory.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        c.Controls.Add(gpuHistory);
        c.Paint += PaintPowerLabels;

        // Yetkisizken kart soluk ve pasif (kart paneli pasiflestirilmez: koyu temada yazilar okunmaz olur)
        if (!elevated)
        {
            segGpu.Enabled = gpuSlider.Enabled = clear.Enabled = false;
            lblGpuCaption.ForeColor = lblGpuValue.ForeColor = Theme.Muted;
        }

        RefreshGpuCard();
    }

    // Islemci grafiginin varsayilan cercevesi (Gelismis acilsa da guc grafigi kaymaz)
    static Rectangle PowerFrame(Control card)
    {
        return new Rectangle(6, CpuGraphTop, 350, card.Height - CpuGraphTop - 12);
    }

    // Guc grafiginin basligi, aciklamasi ve zaman yazilari: GraphPanel'deki yerlerinde
    void PaintPowerLabels(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Rectangle frame = PowerFrame((Control)sender);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.TranslateTransform(frame.Left, frame.Top);
        using (Font bold = new Font(Font, FontStyle.Bold))
        using (Brush text = new SolidBrush(Theme.Text))
        using (Brush muted = new SolidBrush(Theme.Muted))
        {
            g.DrawString(Lang.T("Güç", "Power"), bold, text, 10, 6);
            float x = GraphPanel.LegendItem(g, Font, muted, frame.Width - 10, Lang.T("hedef", "target"), 1);
            GraphPanel.LegendItem(g, Font, muted, x, Lang.T("güç", "power"), 3);

            float y = GraphPanel.PlotArea(frame.Size).Bottom + 4;
            g.DrawString(Lang.T("şimdi", "now"), Font, muted, gpuHistory.Right - frame.Left - g.MeasureString(Lang.T("şimdi", "now"), Font).Width, y);
        }
        g.ResetTransform();
    }

    void BuildNoGpuCard(Card c)
    {
        string missing = Lang.T("NVIDIA ekran kartı bulunamadı", "No NVIDIA GPU found");
        AddHeader(c, Lang.T("Ekran kartı", "GPU")).ForeColor = Theme.Muted;
        AddLabel(c, missing, 12, 40, 338, 18).ForeColor = Theme.Muted;
        if (gpuMissing != missing) AddSub(c, 12, 62, 338, 45).Text = gpuMissing;
    }

    // Secili sinirin degeri: guc modunda watt, frekans modunda MHz
    int GpuSelectedValue()
    {
        return settings.GpuMode == GpuLimiter.ModePower ? settings.GpuWatt
             : settings.GpuMode == GpuLimiter.ModeClock ? settings.GpuMhz : 0;
    }

    void RefreshGpuCard()
    {
        if (!gpuPresent) return;
        bool power = gpuView == GpuLimiter.ModePower;
        bool set = settings.GpuMode == gpuView;
        int limit = gpuLimit > 0 ? gpuLimit : 120;
        int min = power ? MinWatt / WattStep : GpuLimiter.MinCapMhz / GpuLimiter.StepMhz;
        int max = power ? Math.Max(min, limit / WattStep)
                        : (gpuMax + GpuLimiter.StepMhz - 1) / GpuLimiter.StepMhz;   // en sag = sinirsiz
        int value = !set ? max
                  : power ? settings.GpuWatt / WattStep : settings.GpuMhz / GpuLimiter.StepMhz;

        bool was = syncing;
        syncing = true;
        segGpu.SelectedIndex = power ? 0 : 1;
        if (gpuSlider.Minimum != min || gpuSlider.Maximum != max)
        {
            gpuSlider.SetRange(min, max);
            gpuSlider.TickFrequency = power ? 1 : 20;
        }
        gpuSlider.Value = Math.Max(min, Math.Min(max, value));
        syncing = was;

        lblGpuCaption.Text = power ? Lang.T("En fazla", "Max") : Lang.T("Frekans tavanı", "Clock cap");
        lblGpuValue.Text = !set ? Lang.T("Sınırsız", "Unlimited") : power ? settings.GpuWatt + " W" : Ghz(settings.GpuMhz);
        lblGpuValueSub.Text = !power ? Lang.T("en yüksek ", "max ") + Ghz(gpuMax)
                            : gpuLimit > 0 ? Lang.T("HP sınırı ", "HP limit ") + gpuLimit + " W" : Lang.T("HP sınırı okunamıyor", "HP limit unreadable");
        lblGpuNote.Visible = power;

        gpuHistory.FixedMax = limit;
        gpuHistory.RefLine = settings.GpuMode == GpuLimiter.ModePower ? settings.GpuWatt : -1;
        gpuHistory.Invalidate();

        string title, detail;
        Color dot = Theme.Good;
        if (!elevated)
        {
            title = Lang.T("Yönetici modu gerekli", "Admin mode required");
            detail = TaskMoved() ? Lang.T("Ayarlar'da Yönetici modunu kapatıp açın", "Turn Admin mode off and on in Settings") : Lang.T("Ayarlar'dan açın", "Turn it on in Settings");
            dot = Theme.Warn;
        }
        else if (limiter.Error != 0)
        {
            title = Lang.T("Uygulanamadı", "Not applied");
            detail = GpuLimiter.ErrorText(limiter.Error, limiter.NeedsRetry);
            dot = Theme.Warn;
        }
        else if (limiter.Mode == GpuLimiter.ModeClock && limiter.CapMhz > 0)
        {
            title = Lang.T("Frekans tavanı uygulanıyor", "Clock cap applied");
            detail = Lang.T("en fazla ", "max ") + limiter.CapMhz + " MHz";
        }
        else if (limiter.Mode == GpuLimiter.ModePower && gpu.PowerW < 0)
        {
            title = Lang.T("Güç okunamıyor", "Can't read power");
            detail = Lang.T("frekans tavanı değiştirilmiyor", "clock cap isn't changed");
            dot = Theme.Muted;
        }
        else if (limiter.Mode == GpuLimiter.ModePower && limiter.CapMhz > 0)
        {
            title = Lang.T("Hedefte tutuluyor", "Holding the target");
            detail = Lang.T("otomatik frekans tavanı ", "automatic clock cap ") + limiter.CapMhz + Lang.T(" MHz, saniyede bir ayarlanır", " MHz, adjusted every second");
        }
        else if (limiter.Mode == GpuLimiter.ModePower)
        {
            title = Lang.T("Hedefin altında", "Under target");
            detail = Lang.T("frekans tavanı yok", "no clock cap");
            dot = Theme.Muted;
        }
        else
        {
            title = Lang.T("Sınır yok", "No limit");
            detail = Lang.T("kart hızını kendisi yönetiyor", "the card manages its own speed");
            dot = Theme.Muted;
        }
        lblGpuStatus.Text = title;
        lblGpuDetail.Text = detail;
        lblGpuDot.ForeColor = dot;
    }

    // Parca degisince o modun son degeri uygulanir (hic secilmediyse sinirsiz): kartta
    // gorunen her zaman uygulanan ayardir.
    void OnGpuViewSelected()
    {
        gpuView = segGpu.SelectedIndex == 0 ? GpuLimiter.ModePower : GpuLimiter.ModeClock;
        int value = gpuView == GpuLimiter.ModePower ? settings.GpuWatt : settings.GpuMhz;
        settings.GpuMode = value > 0 ? gpuView : GpuLimiter.ModeNone;
        OnGpuChanged();
    }

    void OnGpuSlider()
    {
        if (gpuView == GpuLimiter.ModePower)
        {
            settings.GpuWatt = gpuSlider.Value * WattStep;
            settings.GpuMode = GpuLimiter.ModePower;
        }
        else
        {
            bool unlimited = gpuSlider.Value >= gpuSlider.Maximum;
            settings.GpuMhz = unlimited ? 0 : gpuSlider.Value * GpuLimiter.StepMhz;
            settings.GpuMode = unlimited ? GpuLimiter.ModeNone : GpuLimiter.ModeClock;
        }
        OnGpuChanged();
    }

    void ClearGpuLimit()
    {
        settings.GpuMode = GpuLimiter.ModeNone;
        UpdateProfileSelection();
        ApplyGpu();
    }

    // Kaydirici/secici: yarim saniye sonra uygulanir
    void OnGpuChanged()
    {
        UpdateProfileSelection();
        gpuTimer.Stop();
        gpuTimer.Start();
        RefreshGpuCard();
        UpdateNow();
    }

    // Secili siniri karta uygular. Yetkisizken yalnizca saklanir.
    void ApplyGpu()
    {
        gpuTimer.Stop();
        if (!gpuPresent) return;
        if (elevated) limiter.Apply(settings.GpuMode, GpuSelectedValue(), gpuMax);
        settings.Save();
        RefreshGpuCard();
        UpdateNow();
    }

    void OnAutoStartChanged()
    {
        if (syncing) return;
        try
        {
            AutoStart.Set(chkAuto.Checked);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Lang.T("Başlangıç ayarı değiştirilemedi: ", "Couldn't change the startup setting: ") + ex.Message, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            syncing = true;
            chkAuto.Checked = AutoStart.IsEnabled();
            syncing = false;
        }
    }

    // ---- profiller ----------------------------------------------------------

    int Snap(double mhz)
    {
        return Math.Max(MinMultiplier, (int)Math.Round(mhz / cpu.BusMhz)) * cpu.BusMhz;
    }

    // Ayarin o anki hali: guc planindaki iki taraf (bekleyen degisiklik varsa ekrandaki) ve ekran karti ayari.
    // Degismis profilin alt satiri ve tepsi yazisi bundan yazilir.
    // Bu profil secili ve ayar ondan farkli mi (alt yazisi canli ayari gosterir)
    bool IsEdited(object item)
    {
        return item == activeProfile && profileKind == ProfileKind.Edited;
    }

    void UpdateLiveItem()
    {
        if (limitsKnown)
        {
            CpuSide ac, dc;
            ShownSides(out ac, out dc);
            liveItem.Ac = ac;
            liveItem.Dc = dc;
        }
        else liveItem.Cpu = view;
        liveItem.GpuMode = gpuPresent && elevated ? settings.GpuMode : -1;
        liveItem.GpuValue = liveItem.GpuMode == GpuLimiter.ModePower ? settings.GpuWatt
                          : liveItem.GpuMode == GpuLimiter.ModeClock ? settings.GpuMhz : 0;
    }

    // Ekrandaki ayar: bekleyen degisiklik varsa gorunen taraf ekrandaki degerle, oteki ve bekleyen yoksa plandaki deger
    void ShownSides(out CpuSide ac, out CpuSide dc)
    {
        bool pending = applyTimer != null && applyTimer.Enabled;
        if (!pending)
        {
            ac = Actual(true);
            dc = Actual(false);
        }
        else if (settings.CpuSplit)
        {
            ac = viewAc ? view : Actual(true);
            dc = viewAc ? Actual(false) : view;
        }
        else CpuRules.Spread(view, settings.When, out ac, out dc);
    }

    Profile FindProfile(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        foreach (Profile p in profiles)
            if (p.Name == name) return p;
        return null;
    }

    // Hazir profiller: Sessiz (temel frekans) ve Sinirsiz; ikisi de silinemez.
    // Digerlerini kullanici ekler. Siralama kullanicinin (Ayarlar > Profiller).
    const string BaseProfile = Profile.QuietName;
    const string UnlimitedProfile = Profile.FullName;

    void BuildProfiles()
    {
        profiles.Clear();

        int nominal = cpu.BaseMhz > 0 ? cpu.BaseMhz : 1600;
        List<Profile> all = new List<Profile>();
        // Hazir profiller iki tarafi da belirler: ekran karti yoksa (-1) ona dokunulmaz.
        int freeGpu = gpuPresent ? GpuLimiter.ModeNone : -1;
        if (!settings.BaseDeleted)
            all.Add(new Profile { Name = BaseProfile, Cpu = new CpuSide(Snap(nominal), 0, 100), GpuMode = freeGpu, BuiltIn = true });
        all.Add(new Profile { Name = UnlimitedProfile, Cpu = new CpuSide(0, 2, 100), GpuMode = freeGpu, BuiltIn = true, Locked = true });
        all.AddRange(settings.Custom);

        // Kayitli siraya gore diz; sirada olmayanlar (yeni eklenenler) sona, eklenme sirasiyla
        for (int i = 0; i < all.Count; i++)
        {
            int at = settings.ProfileOrder.IndexOf(all[i].Name);
            all[i].Order = at >= 0 ? at : settings.ProfileOrder.Count + i;
        }
        all.Sort((a, b) => a.Order.CompareTo(b.Order));
        profiles.AddRange(all);

        bool was = syncing;
        syncing = true;
        cmbProfile.Items.Clear();
        foreach (Profile p in profiles) cmbProfile.Items.Add(p);
        syncing = was;

        BuildTrayMenu();
        RefreshProfileList();
        UpdateProfileSelection();
        RefreshHeatProfiles();
    }

    // Siralamayi kaydet: profil listesi, profil kutusu ve tepsi menusu bu sirayi izler
    void MoveProfile(int delta)
    {
        Profile p = lstProfiles.SelectedItem as Profile;
        if (p == null) return;
        int i = profiles.IndexOf(p), j = i + delta;
        if (i < 0 || j < 0 || j >= profiles.Count) return;
        profiles.RemoveAt(i);
        profiles.Insert(j, p);
        settings.ProfileOrder.Clear();
        foreach (Profile q in profiles) settings.ProfileOrder.Add(q.Name);
        settings.Save();
        BuildProfiles();   // secimi UpdateProfileSelection geri koyar
    }
    void BuildTrayMenu()
    {
        trayMenu.Items.Clear();
        trayMenu.Items.Add(Lang.T("Aç", "Open"), null, delegate { ShowWindow(); });
        trayMenu.Items.Add(Lang.T("Sistem izleyici", "System monitor"), null, delegate { OpenMonitor(); });
        trayMenu.Items.Add(new ToolStripSeparator());

        foreach (Profile p in profiles)
        {
            Profile captured = p;
            ToolStripMenuItem item = new ToolStripMenuItem(p.DisplayName, null, delegate { ApplyProfile(captured); });
            item.ShortcutKeyDisplayString = p.Summary();   // sagda, soluk
            item.Tag = p;
            trayMenu.Items.Add(item);
        }

        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(Lang.T("Çıkış", "Exit"), null, delegate { ExitApp(); });
    }

    void OnProfileSelected()
    {
        if (syncing) return;
        monitorPage.Strip.ShowLimit();
        Profile p = cmbProfile.SelectedItem as Profile;
        if (p == null) return;
        ApplyProfile(p);
    }

    void ApplyProfile(Profile p)
    {
        if (p == null) return;
        applyTimer.Stop();
        settings.LastProfile = p.Name;
        // Iki tarafi farkli profil ancak ayri modda oldugu gibi gosterilebilir: veri dusmesin
        if (p.TwoSided && !settings.CpuSplit) ShowSplit();
        CpuSide ac, dc;
        CpuRules.ProfileTargets(p, settings.CpuSplit, settings.When, out ac, out dc);
        viewAc = CpuRules.ShowsAc(settings.CpuSplit, segSide.SelectedIndex == 0, settings.When, OnAc());
        view = settings.CpuSplit ? (viewAc ? ac : dc) : p.Ac;
        ShowView();
        if (gpuPresent && p.GpuMode >= 0)
        {
            settings.GpuMode = p.GpuMode;
            if (p.GpuMode == GpuLimiter.ModePower) settings.GpuWatt = p.GpuValue;
            if (p.GpuMode == GpuLimiter.ModeClock) settings.GpuMhz = p.GpuValue;
            if (p.GpuMode != GpuLimiter.ModeNone) gpuView = p.GpuMode;
            ApplyGpu();
        }
        WriteCpu(ac, dc);
    }

    // Yalniz islemci sinirini kaldirir (ayri modda gorunen tarafin); ekran kartina dokunmaz.
    // Bulunulan profil secili kalir ("degisti" olur); sonuc Full ile gercekten ayniysa Full etkin olur.
    void ClearLimit()
    {
        view = view.WithCap(0).WithPercent(100);
        ShowView();
        ApplyCpu();
        Profile full = FindProfile(UnlimitedProfile);
        if (full == null || !Matches(full)) return;
        settings.LastProfile = full.Name;
        settings.Save();
        UpdateProfileSelection();
    }

    // Iki taraf birden karsilastirilir: priz takilip cikinca etkin profil degismez.
    // Bekleyen uygulama varken gorunen taraf ekrandaki degerle karsilastirilir.
    bool Matches(Profile p)
    {
        if (!limitsKnown || !pctKnown) return false;
        if (p.TwoSided && !settings.CpuSplit) return false;
        CpuSide ac, dc, shownAc, shownDc;
        CpuRules.ProfileTargets(p, settings.CpuSplit, settings.When, out ac, out dc);
        ShownSides(out shownAc, out shownDc);
        return CpuRules.Fits(ac, shownAc) && CpuRules.Fits(dc, shownDc) &&
               (!gpuPresent || p.GpuMatches(settings.GpuMode, settings.GpuWatt, settings.GpuMhz));
    }

    // Secili profili ayardan ayri tutar: ayar degisince profil secili kalir ("degisti"), profil yoksa secim bos.
    // Durum her seferinde hesaplanir; dosyaya yalniz acilista ne yapilacagi icin ProfileEdited yazilir.
    void UpdateProfileSelection()
    {
        Profile cur = FindProfile(settings.LastProfile);
        ProfileKind state = ProfileState.Of(cur, cur != null && Matches(cur));
        UpdateLiveItem();
        profileKind = state;
        activeProfile = cur;

        bool was = syncing;
        syncing = true;
        int at = cur == null ? -1 : profiles.IndexOf(cur);
        cmbProfile.SelectedIndex = at;
        // klavyeyle "+ Yeni profil" satirina gelen, Enter'a basana kadar orada kalir
        if (!(lstProfiles.Focused && lstProfiles.SelectedItem == addItem)) lstProfiles.SelectedIndex = at;
        monitorPage.Strip.ShowLimit();   // degismis ayarin ozeti degismis olabilir
        lstProfiles.Invalidate();
        lblProfSub.Text = Lang.T("tıklayınca uygulanır", "click to apply");
        syncing = was;
        UpdateProfileButtons();
        UpdateProfileBar();

        // Acilista acik kalan degisiklik silinmesin diye; acilis karari verilene kadar dosyaya dokunulmaz
        bool dirty = state != ProfileKind.Active;
        if (started && settings.ProfileEdited != dirty)
        {
            settings.ProfileEdited = dirty;
            settings.Save();
        }

        bool edited = state == ProfileKind.Edited;
        foreach (ToolStripItem item in trayMenu.Items)
        {
            ToolStripMenuItem mi = item as ToolStripMenuItem;
            Profile tp = mi == null ? null : mi.Tag as Profile;
            if (tp == null) continue;
            bool isCur = tp == cur;
            mi.Checked = isCur;
            mi.Text = isCur && edited ? tp.DisplayName + " · " + BadgeText.Edited : tp.DisplayName;
            mi.ShortcutKeyDisplayString = isCur && edited ? liveItem.Summary() : tp.Summary();
        }
        UpdateTrayTip();
    }

    // Bekleyen uygulamalar (kaydirici, ekran karti zamanlayicisi) once yazilir; kaydedilecek deger plandaki gercek deger
    Profile BuildNow(out bool card)
    {
        if (applyTimer.Enabled) ApplyCpu();
        if (gpuTimer.Enabled) ApplyGpu();
        card = gpuPresent && elevated;   // yetkisizken ekran karti ayari bilinmez

        // Kaydedilecek degerler: ayri modda plandaki iki taraf, degilse karttaki deger iki tarafa
        Profile now = new Profile();
        if (settings.CpuSplit && limitsKnown)
        {
            now.Ac = Actual(true).Saved();
            now.Dc = Actual(false).Saved();
        }
        else now.Cpu = view.Saved();
        now.GpuMode = card ? settings.GpuMode : -1;
        now.GpuValue = card ? GpuSelectedValue() : 0;
        return now;
    }

    // Seridteki Kaydet: secili profilin ustune pencere acmadan yazar. Full yazilamaz.
    void SaveCurrent()
    {
        Profile cur = activeProfile;
        if (cur == null || cur.Locked) return;
        bool card;
        Profile now = BuildNow(out card);
        if (cur.BuiltIn)
        {
            // Sessiz'in ustune kaydetmek onu silinebilir kullanici profiline cevirir
            settings.BaseDeleted = true;
            cur = new Profile { Name = cur.Name };
            settings.Custom.Add(cur);
        }
        cur.Ac = now.Ac;
        cur.Dc = now.Dc;
        if (card)
        {
            cur.GpuMode = now.GpuMode;
            cur.GpuValue = now.GpuValue;
        }
        settings.LastProfile = cur.Name;
        settings.Save();
        BuildProfiles();
    }

    // Geri al: profilin kayitli degerleri yeniden uygulanir
    void RevertCurrent()
    {
        if (activeProfile != null) ApplyProfile(activeProfile);
    }

    // "+ Yeni profil": o anki ayar yeni adla eklenir ve secilir
    void AddProfile()
    {
        bool card;
        Profile now = BuildNow(out card);
        List<string[]> rows = new List<string[]>();   // baslik, deger ("" = sinir yok)
        if (now.Ac.Text() == now.Dc.Text()) rows.Add(new string[] { Lang.T("İşlemci", "CPU"), CpuValue(now.Ac) });
        else
        {
            rows.Add(new string[] { Lang.T("İşlemci, şarjda", "CPU, plugged in"), CpuValue(now.Ac) });
            rows.Add(new string[] { Lang.T("İşlemci, pilde", "CPU, on battery"), CpuValue(now.Dc) });
        }
        if (card) rows.Add(new string[] { Lang.T("Ekran kartı", "GPU"), new Profile { GpuMode = now.GpuMode, GpuValue = now.GpuValue }.Summary() });

        string name = AskProfile(rows, now.Summary().Length == 0);
        if (name == null) return;
        name = ProfileNames.Clean(name);
        if (ProfileNames.Check(name, settings.BaseDeleted, settings.Custom) != NameCheck.Free) return;

        Profile p = new Profile { Name = name, Ac = now.Ac, Dc = now.Dc };
        if (card)
        {
            p.GpuMode = now.GpuMode;
            p.GpuValue = now.GpuValue;
        }
        settings.Custom.Add(p);
        settings.LastProfile = name;
        settings.Save();
        BuildProfiles();
    }

    static string CpuValue(CpuSide c)
    {
        string text = c.Text();
        return text.Length == 0 ? "" : "CPU " + text;
    }

    // Full silinemez; hazir Sessiz silinebilir (geri gelmez). Silinen profil uygulanmissa ayar degismez,
    // profil yok durumuna gecilir.
    void DeleteProfile(Profile p)
    {
        if (p == null || p == addItem || p.Locked) return;
        if (MessageBox.Show(string.Format(Lang.T("\"{0}\" profili silinsin mi?", "Delete the profile \"{0}\"?"), p.DisplayName), Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        if (p.BuiltIn && p.Name == BaseProfile) settings.BaseDeleted = true;
        else settings.Custom.Remove(p);
        settings.ProfileOrder.Remove(p.Name);
        if (settings.LastProfile == p.Name) settings.LastProfile = "";
        settings.Save();
        BuildProfiles();
    }

    // "Yeni profil" penceresi: ad kutusu, deger satirlari (baslik, deger), ad degistikce guncellenen ipucu.
    // Var olan ya da hazir bir ad yazilinca Ekle kapanir. Doner: yazilan ad ya da null (vazgecildi).
    string AskProfile(List<string[]> values, bool noLimit)
    {
        using (Form f = new Form())
        {
            f.Text = Lang.T("Yeni profil", "New profile");
            f.Font = Font;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.ShowInTaskbar = false;
            int rows = values.Count;
            f.ClientSize = new Size(380, 150 + rows * 26 + 40);

            Label l = new Label();
            l.Text = Lang.T("Profil adı:", "Profile name:");
            l.SetBounds(12, 12, 356, 20);

            TextBox t = new TextBox();
            t.SetBounds(12, 36, 356, 24);
            t.Text = "";

            List<Control> list = new List<Control>();
            list.Add(l);
            list.Add(t);
            for (int i = 0; i < rows; i++)
            {
                int y = 74 + i * 26;
                Label k = new Label();
                k.Text = values[i][0];
                k.SetBounds(12, y, 110, 20);
                k.ForeColor = Theme.Muted;
                Label v = new Label();
                bool none = values[i][1].Length == 0;
                v.Text = none ? BadgeText.NoLimit : values[i][1];
                v.SetBounds(124, y, 244, 20);
                v.Font = new Font(Font, none ? FontStyle.Regular : FontStyle.Bold);
                v.ForeColor = none ? Theme.Muted : Theme.Text;
                list.Add(k);
                list.Add(v);
            }

            Label h = new Label();
            h.Name = "hint";
            h.Font = new Font(Font.FontFamily, 8f);
            h.ForeColor = Theme.Muted;
            h.SetBounds(12, 74 + rows * 26 + 6, 356, 32);
            list.Add(h);

            Button ok = new Button();
            ok.Text = Lang.T("Ekle", "Add");
            ok.Name = "ok";
            ok.Tag = "primary";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(368 - 96, f.ClientSize.Height - 12 - 34, 96, 34);
            Button cancel = new Button();
            cancel.Text = Lang.T("Vazgeç", "Cancel");
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(368 - 96 - 8 - 96, f.ClientSize.Height - 12 - 34, 96, 34);
            list.Add(ok);
            list.Add(cancel);

            EventHandler refresh = delegate
            {
                NameCheck check = ProfileNames.Check(t.Text, settings.BaseDeleted, settings.Custom);
                ok.Enabled = check == NameCheck.Free;
                h.Text = check == NameCheck.Reserved ? Lang.T("Bu ad hazır profile ait.", "This name belongs to a built-in profile.")
                    : check == NameCheck.Exists ? Lang.T("Bu adda profil var; üstüne yazmak için o profili seçip Kaydet'e bas.", "A profile with this name exists; to overwrite it, select it and press Save.")
                    : noLimit ? Lang.T("Hiç sınır yok; bunun için Full Speed zaten var.", "No limit is set; Full Speed already covers that.")
                    : Lang.T("Turbo ve yüzde de olduğu gibi saklanır.", "Turbo and the percentage are saved as they are.");
            };
            t.TextChanged += refresh;

            f.Name = "newProfileForm";
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            f.Controls.AddRange(list.ToArray());
            f.BackColor = Theme.Card;
            l.ForeColor = Theme.Text;
            f.HandleCreated += delegate { ThemeApplier.TitleBar(f); };
            ThemeApplier.Apply(f, null);
            refresh(null, EventArgs.Empty);
            return f.ShowDialog(this) == DialogResult.OK ? t.Text.Trim() : null;
        }
    }

    string Ask(string title, string prompt, string hint)
    {
        using (Form f = new Form())
        {
            f.Text = title;
            f.Font = Font;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.ShowInTaskbar = false;
            f.ClientSize = new Size(360, 124);

            Label l = new Label();
            l.Text = prompt;
            l.SetBounds(12, 12, 336, 20);

            TextBox t = new TextBox();
            t.SetBounds(12, 36, 336, 24);

            Label h = new Label();
            h.Text = hint;
            h.Font = new Font(Font.FontFamily, 8f);
            h.SetBounds(12, 64, 336, 16);

            Button ok = new Button();
            ok.Text = Lang.T("Tamam", "OK");
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(190, 90, 76, 26);

            Button cancel = new Button();
            cancel.Text = Lang.T("İptal", "Cancel");
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(272, 90, 76, 26);

            f.AcceptButton = ok;
            f.CancelButton = cancel;
            f.Controls.AddRange(new Control[] { l, t, h, ok, cancel });

            f.BackColor = Theme.Card;
            l.ForeColor = Theme.Text;
            h.ForeColor = Theme.Muted;
            f.HandleCreated += delegate { ThemeApplier.TitleBar(f); };
            ThemeApplier.Apply(f, null);
            return f.ShowDialog(this) == DialogResult.OK ? t.Text.Trim() : null;
        }
    }

    // ---- durum --------------------------------------------------------------

    string DescribeCap(uint mhz)
    {
        if (mhz == 0) return Lang.T("sınırsız", "unlimited");
        return string.Format("{0} MHz", mhz);
    }

    static string Ghz(double mhz)
    {
        return (mhz / 1000.0).ToString("F2", Lang.Culture) + " GHz";
    }

    // powercfg okumalari (surec baslatir) - saniyede degil, aralikli cagrilir.
    // syncControls: karti gercek degerlere esitle (degilse bekleyen degisiklik korunur).
    void RefreshState(bool syncControls)
    {
        limitsKnown = PowerLimit.Reader(PowerLimit.FreqMax, out capAc, out capDc);
        boostKnown = PowerLimit.Reader(PowerLimit.BoostMode, out boostAc, out boostDc);
        pctKnown = PowerLimit.Reader(PowerLimit.ThrottleMax, out pctAc, out pctDc);
        planName = PowerLimit.ActivePlanName();

        gameLimited = !GameModeSetting.IsEnabled();
        UpdateNow();

        uint cap = OnAc() ? capAc : capDc;
        graph.CapMhz = (limitsKnown && cap > 0) ? cap : 0;
        graph.Invalidate();

        bool was = syncing;
        syncing = true;
        Guid? overlay = PowerLimit.OverlayReader();
        cmbMode.SelectedIndex = overlay == null ? -1 : Array.IndexOf(ModeGuids, overlay.Value);
        cmbMode.Enabled = overlay != null;
        syncing = was;
        bool warn = overlay == PowerLimit.OverlayBestPerformance;
        if (warn != warnShown)
        {
            warnShown = warn;
            LayoutCpuCard();
        }

        if (syncControls || !applyTimer.Enabled)
        {
            viewAc = CpuRules.ShowsAc(settings.CpuSplit, segSide.SelectedIndex == 0, settings.When, OnAc());
            view = Actual(viewAc);
            ShowView();
        }

        UpdateProfileSelection();

    }

    // Simge yazisi: profil adi ("<ad> · degisti" / "Profil yok"), ozeti ve sicakliklar
    void UpdateTrayTip()
    {
        if (notify == null) return;
        bool trayEdited = profileKind == ProfileKind.Edited;
        notify.Text = TrayTip.Build(activeProfile == null ? null : activeProfile.DisplayName, trayEdited,
            (trayEdited || activeProfile == null ? liveItem : activeProfile).Summary(), lastTemp, gpuPresent ? gpu.TempC : -1);
    }

    // Islemci canli kartinin frekans satiri (0 = bilinmiyor / tavan yok)
    public static string FreqText(int baseMhz, int peakMhz, int capMhz)
    {
        List<string> parts = new List<string>();
        if (baseMhz > 0) parts.Add(Lang.T("Temel ", "Base ") + Ghz(baseMhz));
        if (peakMhz > 0) parts.Add(Lang.T("En yüksek görülen ", "Highest seen ") + Ghz(peakMhz));
        parts.Add(Lang.T("Tavan ", "Ceiling ") + (capMhz > 0 ? Ghz(capMhz) : Lang.T("yok", "none")));
        return string.Join(" · ", parts.ToArray());   // dar kartta tek satir
    }

    // ---- canli hiz ----------------------------------------------------------

    void InitCounters()
    {
        try
        {
            cntPerf = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total");
            cntCpu = new PerformanceCounter("Processor Information", "% Processor Time", "_Total");
            cntPerf.NextValue();
            cntCpu.NextValue();

            // Nominal WMI'dan (MaxClockSpeed) gelir; okunamadiysa frekans sayacina bakilir.
            if (cpu.BaseMhz <= 0)
            {
                using (PerformanceCounter f = new PerformanceCounter("Processor Information", "Processor Frequency", "_Total"))
                    cpu.BaseMhz = (int)f.NextValue();
            }
        }
        catch (Exception)
        {
            cntPerf = null;
            cntCpu = null;
        }

        // Mantiksal islemci basina performans sayaci; ornek adi "grup,numara" (or. "0,5").
        try
        {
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
                PerformanceCounter c = new PerformanceCounter("Processor Information", "% Processor Performance", f.Value);
                c.NextValue();
                cntCores.Add(c);
                coreIds.Add(f.Key);
            }
        }
        catch (Exception)
        {
            cntCores.Clear();
            coreIds.Clear();
        }

        // ACPI termal bolgeleri (admin/surucu gerekmez). Bazi bolgeler bos (0 K) ya da
        // sabit sahte degerdir; CPU genelde en sicak bolge oldugu icin en yuksek gecerli deger alinir.
        try
        {
            PerformanceCounterCategory tz = new PerformanceCounterCategory("Thermal Zone Information");
            foreach (string inst in tz.GetInstanceNames())
            {
                PerformanceCounter c = new PerformanceCounter("Thermal Zone Information", "High Precision Temperature", inst);
                c.NextValue();
                cntTemp.Add(c);
            }
        }
        catch (Exception)
        {
            cntTemp.Clear();
        }
    }

    // Derece C, okunamazsa NaN.
    double CpuTemp()
    {
        double best = double.NaN;
        foreach (PerformanceCounter c in cntTemp)
        {
            try
            {
                double t = c.NextValue() / 10.0 - 273.15;   // onda bir Kelvin
                if (t > 5 && t < 125 && (double.IsNaN(best) || t > best)) best = t;
            }
            catch (Exception)
            {
            }
        }
        return best;
    }

    // Gercek hiz = nominal x "% Processor Performance" / 100 (boost'ta %100'un ustu),
    // Gorev Yoneticisi'yle ayni formul. "Processor Frequency" sabit nominal DEGIL
    // (AMD/CPPC'de istenen frekansla oynar); onunla carpmak hizi iki kez olcekler.
    double LiveMhz()
    {
        if (cntPerf == null || cpu.BaseMhz <= 0) return 0;
        try
        {
            return cpu.BaseMhz * cntPerf.NextValue() / 100.0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    // En hizli mantiksal islemcinin anlik frekansi (MHz); index = "CPU n". Okunamazsa 0.
    double FastestCore(out int index)
    {
        index = -1;
        double best = 0;
        for (int i = 0; i < cntCores.Count; i++)
        {
            try
            {
                double v = cpu.BaseMhz * cntCores[i].NextValue() / 100.0;
                if (v > best)
                {
                    best = v;
                    index = coreIds[i];
                }
            }
            catch (Exception)
            {
            }
        }
        return best;
    }

    void OnTick()
    {
        int before = seconds;
        seconds += timer.Interval / 1000;
        UpdateLive();
        if (RefreshRate.Crossed(before, seconds, 2)) UpdateFan();
        PollGpu();
        HeatTick(DateTime.Now, lastTemp, gpuPresent && seconds - gpuReadAt <= 6 ? gpu.TempC : -1);
        if (RefreshRate.Crossed(before, seconds, 10)) RefreshState(false);
        if (RefreshRate.Crossed(before, seconds, RamGuard.CheckSeconds)) RamTick(DateTime.Now);
        ApplyInterval();   // priz ve ekran karti dongusu degismis olabilir
    }

    // Ana zamanlayici ve izleyici Ayarlar'daki hizda; pilde ve pencere kapaliyken seyrekler
    void ApplyInterval()
    {
        if (timer == null) return;
        bool visible = Visible && WindowState != FormWindowState.Minimized;
        int ms = RefreshRate.TickMs(settings.Refresh, visible, OnAc(), elevated && limiter.NeedsPolling);
        if (timer.Interval != ms) timer.Interval = ms;
        if (gpuHistory != null) gpuHistory.IntervalMs = ms;
        if (monitorPage != null) monitorPage.Interval = RefreshRate.TickMs(settings.Refresh, true, true, false);
    }

    // ---- uyku ---------------------------------------------------------------
    // Uyanista Windows ya da surucu sinirlari unutabilir: uykudan onceki iki taraf ve ekran karti
    // kilidi kisa bir beklemeden sonra yeniden yazilir. Arada kullanici bir sey uygularsa onunki kalir.

    const int ResumeDelayMs = 5000;
    System.Windows.Forms.Timer resumeTimer;
    CpuSide sleepAc, sleepDc;

    void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        BeginInvoke((MethodInvoker)delegate { OnPower(e.Mode); });
    }

    void OnPower(Microsoft.Win32.PowerModes mode)
    {
        if (mode == Microsoft.Win32.PowerModes.Suspend)
        {
            if (applyTimer.Enabled) ApplyCpu();
            RememberSides();
        }
        else if (mode == Microsoft.Win32.PowerModes.Resume)
        {
            if (sleepAc == null) RememberSides();
            resumeTimer.Stop();
            resumeTimer.Start();
        }
    }

    // Son okunan plan degerleri (henuz yeniden okunmadan)
    void RememberSides()
    {
        sleepAc = Actual(true);
        sleepDc = Actual(false);
    }

    void AfterResume()
    {
        resumeTimer.Stop();
        if (gpuPresent && elevated) limiter.Reapply();
        if (sleepAc != null) WriteCpu(sleepAc, sleepDc);
        else RefreshState(false);
    }

    void UpdateLive()
    {
        double mhz = LiveMhz();
        double usage = -1;
        try
        {
            if (cntCpu != null) usage = cntCpu.NextValue();
        }
        catch (Exception)
        {
        }

        int coreIndex;
        double coreMhz = FastestCore(out coreIndex);

        if (mhz > 0)
        {
            graph.Add(mhz, Math.Max(0, usage), coreMhz);

            // Tepe tek cekirdekten (yoksa ortalamadan); sayac hatasi kaynakli ucuk degerler sayilmasin
            double top = coreMhz > 0 ? coreMhz : mhz;
            if (top > settings.PeakMhz && top < cpu.BaseMhz * 2)
            {
                settings.PeakMhz = (int)top;
                graph.PeakMhz = top;
                peakDirty = true;
            }
        }

        lastTemp = CpuTemp();
        if (!double.IsNaN(lastTemp) && (double.IsNaN(maxTemp) || lastTemp > maxTemp)) maxTemp = lastTemp;
    }

    // ---- yardimcilar --------------------------------------------------------

    // Harici ikon dosyasi gerekmesin diye isleme basit bir cip cizilir.
    static Icon MakeIcon()
    {
        using (Bitmap bmp = new Bitmap(32, 32))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            using (Pen pin = new Pen(Theme.Accent, 2f))
            using (Brush body = new SolidBrush(Theme.Accent))
            using (Brush core = new SolidBrush(Color.White))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                for (int i = 0; i < 4; i++)
                {
                    int p = 8 + i * 5;
                    g.DrawLine(pin, p, 2, p, 8);
                    g.DrawLine(pin, p, 24, p, 30);
                    g.DrawLine(pin, 2, p, 8, p);
                    g.DrawLine(pin, 24, p, 30, p);
                }
                g.FillRectangle(body, 6, 6, 20, 20);
                g.FillRectangle(core, 11, 11, 10, 10);
            }
            return (Icon)Icon.FromHandle(bmp.GetHicon()).Clone();
        }
    }
}
