using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Ana pencereyi verilen tema ve sayfada acip goruntusunu alir, sonra kapanir.
// Kullanim: harness2.exe <dark|light> <Limit|Monitor|Settings> <cikti.png> [demo] [edited|reopen] [1|2|3]
//   demo: ekran karti kartini yetkili ve 60 W guc hedefiyle, guc grafigini uydurma orneklerle
//         dolu gosterir; karta HICBIR sey yazilmaz.
//   wide|tall: duzeni zorlar.  adv: Gelismis acik.  warn: "En iyi performans" uyarisi.
//   split: ayri sarj/pil siniri.  battery: "Yalniz pilde".
//   Guc plani SAHTE (FakePlan): islemci ayarina HICBIR sey yazilmaz.
//
// Derleme (proje kokunden; cikti scratchpad'e):
//   %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /noconfig /nostdlib+ /langversion:5
//     /codepage:65001 /target:winexe /main:Harness2 /r:mscorlib.dll /r:System.dll /r:System.Core.dll
//     /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll
//     /out:<scratchpad>\harness2.exe *.cs tests\tools\Harness2.cs
//   (/r: yollari: %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\ altindaki ayni adli dll'ler)
//
// DIKKAT: ana pencere acilirken "Windows ile baslat" kaydini (HKCU\...\Run\pcCeiling) bu exe'nin
// yoluna cevirir. Calistirmadan once degeri oku, bitince geri yaz.
static class Harness2
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);

    static object Field(MainForm f, string name)
    {
        return typeof(MainForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
    }

    static void Set(MainForm f, string name, object value)
    {
        typeof(MainForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(f, value);
    }

    static void Call(MainForm f, string method, params object[] args)
    {
        typeof(MainForm).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(f, args);
    }

    static void Demo(MainForm f)
    {
        Set(f, "elevated", true);
        Set(f, "limiter", new GpuLimiter(delegate(int cap) { return 0; }));   // sahte yazici
        Settings s = (Settings)Field(f, "settings");
        s.GpuMode = GpuLimiter.ModePower;
        s.GpuWatt = 60;
        foreach (Control c in ((Control)Field(f, "gpuSlider")).Parent.Controls) c.Enabled = true;
        ((Control)Field(f, "lblGpuCaption")).ForeColor = Theme.Text;
        ((Control)Field(f, "lblGpuValue")).ForeColor = Theme.Text;
        typeof(MainForm).GetMethod("ApplyGpu", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(f, null);
        Sparkline graph = (Sparkline)Field(f, "gpuHistory");
        for (int i = 0; i < 100; i++) graph.Add(i < 25 ? 78 - i : 57 + 5 * Math.Sin(i / 5.0));
    }

    // Surum notlari penceresi: CHANGELOG.md'deki [Unreleased] bolumu 0.12.1 yayinlanmis gibi gosterilir.
    // Ek argumanlar: sayi = secilecek satir, bottom = sag taraf en alta kayar.
    static void NotesShot(string[] args)
    {
        string md;
        using (System.IO.Stream st = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("CHANGELOG.md"))
        using (System.IO.StreamReader rd = new System.IO.StreamReader(st, System.Text.Encoding.UTF8)) md = rd.ReadToEnd();
        md = md.Replace("## [Unreleased]", "## [0.12.1] - 2026-12-05");
        ReleaseNotesForm w = new ReleaseNotesForm(ReleaseNotes.Parse(md), "0.12.1", true, new Font("Segoe UI", 9f), null);
        ThemeApplier.Apply(w, null);
        bool bottom = false;
        for (int i = 3; i < args.Length; i++)
        {
            int n;
            if (int.TryParse(args[i], out n)) w.VerList.SelectedIndex = n;
            else if (args[i] == "bottom") bottom = true;
        }
        w.StartPosition = FormStartPosition.Manual;
        w.Location = new Point(40, 40);
        Timer t = new Timer();
        int step = 0;
        t.Interval = 900;
        t.Tick += delegate
        {
            step++;
            if (step == 1 && bottom) w.RightPane.AutoScrollPosition = new Point(0, 100000);
            else if (step == 2)
            {
                using (Bitmap b = new Bitmap(w.Width, w.Height))
                {
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        IntPtr dc = g.GetHdc();
                        PrintWindow(w.Handle, dc, 2);
                        g.ReleaseHdc(dc);
                    }
                    b.Save(args[2]);
                }
                System.IO.File.WriteAllText(args[2] + ".txt", "baslik=" + w.Page.HeadingText + " icerikYuksek=" + w.Page.ContentHeight + " pencere=" + w.ClientSize);
                t.Stop();
                w.Close();
            }
        };
        w.Shown += delegate { t.Start(); };
        Application.Run(w);
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (Array.IndexOf(args, "en") >= 0) Lang.Current = UiLang.En;   // Ingilizce arayuz (README goruntuleri): shots.ps1 -extra en
        Theme.Set(args[0] == "dark");
        FakePlan.Install();
        Updates.Fetcher = delegate { return new UpdateResult { State = UpdateState.NoRelease }; };
        FakePlan.Cap[0] = FakePlan.Cap[1] = 3600;
        FakePlan.Boost[0] = FakePlan.Boost[1] = 0;
        if (Array.IndexOf(args, "warn") >= 0) FakePlan.Overlay = PowerLimit.OverlayBestPerformance;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args[1] == "Notes") { NotesShot(args); return; }
        if (Array.IndexOf(args, "reopen") >= 0)
        {
            // degisiklik acikken kapanmis gibi: acilista profil uygulanmamali (shots.ps1 ayar dosyasini geri yazar)
            Settings st = Settings.Load();
            st.LastProfile = Profile.FullName;
            st.ProfileEdited = true;
            st.Save();
        }
        MainForm f = new MainForm(false);
        ((Settings)Field(f, "settings")).ThemeMode = args[0] == "dark" ? 2 : 1;   // kullanicinin tema secimi ezmesin
        Call(f, "ApplyThemeMode");
        int forced = -1;
        bool bottom = false;
        for (int i = 3; i < args.Length; i++)
        {
            if (args[i] == "demo") Demo(f);
            else if (args[i] == "adv") { Set(f, "advOpen", true); Call(f, "LayoutCpuCard"); }
            else if (args[i] == "split")
            {
                Call(f, "SetSplit", true);
                FakePlan.Cap[1] = 2800;
                Call(f, "RefreshState", true);
            }
            else if (args[i] == "edited")
            {
                // ayar secili profilden farkli: "degisti" rozeti, canli ozet ustu cizili kayitli deger, serit acik
                FakePlan.Cap[0] = FakePlan.Cap[1] = 3200;
                Call(f, "RefreshState", true);
            }
            else if (args[i] == "battery") ((SegmentedControl)Field(f, "segWhen")).SelectedIndex = 1;
            else if (args[i] == "wide") forced = 0;
            else if (args[i] == "tall") forced = 1;
            else if (args[i] == "bottom") bottom = true;
        }
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new Point(40, 40);
        Timer t = new Timer();
        int step = 0;
        t.Interval = 1500;
        t.Tick += delegate
        {
            step++;
            if (step == 1)
            {
                Type pageType = typeof(MainForm).GetNestedType("Page", BindingFlags.NonPublic);
                object page = Enum.Parse(pageType, args[1]);
                if (forced >= 0)
                {
                    Set(f, "forcedMode", forced);
                    typeof(MainForm).GetMethod("Relayout", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(f, null);
                }
                typeof(MainForm).GetMethod("ShowPage", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(f, new object[] { page });
            }
            else if (step == 2 && bottom)
            {
                Panel pg = (Panel)Field(f, args[1] == "Monitor" ? "monitorPage" : args[1] == "Limit" ? "limitPanel" : "settingsPage");
                pg.AutoScrollPosition = new Point(0, 100000);
            }
            else if (step == 3)
            {
                using (Bitmap b = new Bitmap(f.Width, f.Height))
                {
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        IntPtr dc = g.GetHdc();
                        PrintWindow(f.Handle, dc, 2);
                        g.ReleaseHdc(dc);
                    }
                    b.Save(args[2]);
                }
                // makine okunur ozet: gorsele bakmadan durum denetlenir
                System.IO.File.WriteAllText(args[2] + ".txt", "durum=" + Field(f, "profileKind") + " son=" + ((Settings)Field(f, "settings")).LastProfile +
                    " dosyadaDegisti=" + ((Settings)Field(f, "settings")).ProfileEdited);
                t.Stop();
                typeof(MainForm).GetMethod("ExitApp", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(f, null);
            }
        };
        f.Shown += delegate { t.Start(); };
        Application.Run(f);
    }
}
