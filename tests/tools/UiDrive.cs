using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Ana pencereyi gercek Windows tiklama/tus mesajlariyla surer. Ekran kartina ve guc planina yazma SAHTE (FakePlan).
static class UiDrive
{
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetCapture();
    [DllImport("user32.dll")] static extern IntPtr GetFocus();
    [StructLayout(LayoutKind.Sequential)] struct WinRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct ComboInfo { public int Size; public WinRect Item, Button; public int State; public IntPtr Combo, Edit, List; }
    [DllImport("user32.dll")] static extern bool GetComboBoxInfo(IntPtr h, ref ComboInfo info);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out WinRect r);

    // Acik acilir kutunun liste penceresinin boyu
    static int DropListHeight(ComboBox box)
    {
        ComboInfo i = new ComboInfo();
        i.Size = Marshal.SizeOf(typeof(ComboInfo));
        WinRect r = new WinRect();
        if (!GetComboBoxInfo(box.Handle, ref i) || !GetWindowRect(i.List, out r)) return -1;
        return r.Bottom - r.Top;
    }

    static MainForm f;
    static readonly List<string> log = new List<string>();
    static readonly List<int> writes = new List<int>();
    static int fails;
    static string outDir;
    static readonly Stopwatch clock = Stopwatch.StartNew();

    const BindingFlags P = BindingFlags.NonPublic | BindingFlags.Instance;
    static T F<T>(string name)
    {
        FieldInfo fi = typeof(MainForm).GetField(name, P);
        return fi == null ? default(T) : (T)fi.GetValue(f);
    }
    static void SetF(string name, object v) { typeof(MainForm).GetField(name, P).SetValue(f, v); }

    static void Wait(int ms)
    {
        Stopwatch s = Stopwatch.StartNew();
        while (s.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
    }

    static void Click(Control c, int x, int y)
    {
        IntPtr l = (IntPtr)((y << 16) | x);
        PostMessage(c.Handle, 0x200, IntPtr.Zero, l);   // once fare uzerine gelir (hazir dugmeler ister)
        Wait(40);
        PostMessage(c.Handle, 0x201, (IntPtr)1, l);
        PostMessage(c.Handle, 0x202, IntPtr.Zero, l);
        Wait(150);
    }

    static void Key(Control c, Keys k, int times)
    {
        c.Focus();
        for (int i = 0; i < times; i++)
        {
            PostMessage(c.Handle, 0x100, (IntPtr)(int)k, (IntPtr)1);
            PostMessage(c.Handle, 0x101, (IntPtr)(int)k, (IntPtr)unchecked((int)0xC0000001));
            Wait(30);
        }
        Wait(100);
    }

    static void Expect(string what, bool ok, string got)
    {
        if (!ok) fails++;
        log.Add((ok ? "ok    " : "HATA  ") + what + "  [" + got + "] @" + (int)clock.Elapsed.TotalSeconds);
        File.WriteAllLines(Path.Combine(outDir, "drive.txt"), log.ToArray());   // takilirsa son adim gorunsun
    }

    static string T(string label)
    {
        Label l = F<Label>(label);
        return l == null ? "(alan yok)" : l.Text;
    }

    static void Go(string page)
    {
        typeof(MainForm).GetMethod("ShowPage", P).Invoke(f,
            new object[] { Enum.Parse(typeof(MainForm).GetNestedType("Page", BindingFlags.NonPublic), page) });
    }

    static bool AnimOn()
    {
        System.Windows.Forms.Timer t = F<System.Windows.Forms.Timer>("anim");
        return t != null && t.Enabled;
    }

    static int GraphSamples()
    {
        Sparkline g = F<Sparkline>("gpuHistory");
        if (g == null) return -1;
        return ((List<double>[])typeof(Sparkline).GetField("values", P).GetValue(g))[0].Count;
    }

    static double RefLine()
    {
        Sparkline g = F<Sparkline>("gpuHistory");
        return g == null ? double.NaN : g.RefLine;
    }

    // Tablodaki her dolu yuvada tam bir gorunur kart, bos yuvada gorunur kart yok; kartlarin icinde kontroller
    // tasmaz, ust uste binmez, yazilar sigar
    static void ExpectGrid(string field, LayoutMode mode, PageKind kind)
    {
        Panel page = F<Panel>(field);
        List<Control> cards = new List<Control>();
        foreach (Control c in page.Controls) if ((c is Card || c is SummaryStrip) && c.Visible) cards.Add(c);
        Rectangle[] slots = PageGrid.Slots(kind, mode);
        string bad = "";
        int filled = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty) continue;
            filled++;
            Rectangle want = slots[i];
            want.Offset(page.AutoScrollPosition);
            if (cards.FindAll(c => c.Bounds == want).Count != 1) bad += " yuva " + i;
        }
        Expect(field + " (" + mode + "): kartlar tablodaki yuvalarinda",
            cards.Count == filled && bad.Length == 0, cards.Count + " kart / " + filled + " yuva;" + bad);
        bad = "";
        if (field == "limitPanel" && F<Panel>("pnlAdv").Visible) cards.Add(F<Panel>("pnlAdv"));
        foreach (Control card in cards)
        {
            if (card is SummaryStrip) continue;   // serit kendi maddeleriyle sinanir
            List<Control> shown = new List<Control>();
            foreach (Control c in card.Controls) if (c.Visible) shown.Add(c);
            for (int i = 0; i < shown.Count; i++)
            {
                Control a = shown[i];
                string id = " | " + a.GetType().Name + " '" + a.Text + "' " + a.Bounds;
                if (!new Rectangle(Point.Empty, card.Size).Contains(a.Bounds)) bad += id + " tasiyor";
                for (int j = i + 1; j < shown.Count; j++)
                    if (a.Bounds.IntersectsWith(shown[j].Bounds)) bad += id + " ustunde '" + shown[j].Text + "' " + shown[j].Bounds;
                Label l = a as Label;
                if (l == null || l.Text.Length == 0) continue;
                if (l.AutoEllipsis && field == "monitorPage") continue;   // uzun adlar bilerek "..." ile kesilir
                Size need = TextRenderer.MeasureText(l.Text, l.Font, new Size(l.Width, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                if (need.Height > l.Height + 1 || need.Width > l.Width + 1) bad += id + " yazi sigmiyor " + need;
            }
        }
        Expect(field + ": kontroller kart icinde, ayri, yazilar sigiyor", bad.Length == 0, bad);
    }

    static Button FindButton(Control root, string textStart)
    {
        foreach (Control c in root.Controls)
        {
            Button b = c as Button;
            if (b != null && b.Text.StartsWith(textStart)) return b;
            Button inner = FindButton(c, textStart);
            if (inner != null) return inner;
        }
        return null;
    }

    static Card TopCard(MonitorPanel m)
    {
        foreach (Control c in m.Controls)
        {
            Card k = c as Card;
            if (k != null && k.Controls.Count > 0 && k.Controls[0].Text == "En çok işlemci kullananlar") return k;
        }
        return null;
    }

    // ---- izleyicinin alt kartlari ----

    static T M<T>(MonitorPanel m, string name)
    {
        FieldInfo fi = typeof(MonitorPanel).GetField(name, P);
        return fi == null ? default(T) : (T)fi.GetValue(m);
    }

    static string Mt(MonitorPanel m, string name)
    {
        Label l = M<Label>(m, name);
        return l == null ? "(alan yok)" : l.Text;
    }

    static List<Control> All(Control root)
    {
        List<Control> list = new List<Control>();
        foreach (Control c in root.Controls) { list.Add(c); list.AddRange(All(c)); }
        return list;
    }

    static List<Control> Tiles(Card c)
    {
        return c == null ? new List<Control>() : All(c).FindAll(x => x.GetType().Name == "MiniTile");
    }

    static string TileText(Control t, string field)
    {
        return "" + t.GetType().GetField(field).GetValue(t);
    }

    static string BadgeOf(MonitorPanel m, string name)
    {
        Badge b = M<Badge>(m, name);
        return b == null ? "(rozet yok)" : b.Text;
    }

    static void ExpectMonitorCards(MonitorPanel mon, LayoutMode mode)
    {
        bool wide = mode == LayoutMode.Wide;
        Sparkline cpu = M<Sparkline>(mon, "cpuHistory"), gpu = M<Sparkline>(mon, "gpuHistory"),
                  disk = M<Sparkline>(mon, "diskHistory"), net = M<Sparkline>(mon, "netHistory"), fps = M<Sparkline>(mon, "fpsHistory");
        int type1 = wide ? 184 : 246, type2 = wide ? 60 : 90;
        Expect(mode + ": tip 1 grafikleri esit", gpu != null && gpu.Visible && cpu.Height == gpu.Height && cpu.Height == type1,
            cpu.Height + " " + (gpu == null ? "yok" : gpu.Height + " " + gpu.Visible));
        Expect(mode + ": tip 2 grafikleri esit", disk.Height == net.Height && net.Height == fps.Height && fps.Height == type2,
            disk.Height + " " + net.Height + " " + fps.Height);
        string span = "";
        foreach (Control c in All(mon)) if (c is Label && c.Text.Contains("son 2 dk")) span += c.Text + ";";
        Expect(mode + ": grafik etiketlerinde sure yok", span.Length == 0, span);

        List<Control> cores = Tiles(M<Card>(mon, "cpuCard"));
        string first = cores.Count == 0 ? "" : TileText(cores[0], "Title") + " | " + TileText(cores[0], "Value") + " " + TileText(cores[0], "Unit");
        Expect(mode + ": islemcide en cok 8 cekirdek kutusu, frekans GHz ile", cores.Count > 0 && cores.Count <= 8 &&
            first.StartsWith("Çekirdek 1 | ") && first.EndsWith(" GHz") && first.Contains(","), cores.Count + " | " + first);
        string big = Mt(mon, "lblCpuBig"), badge = BadgeOf(mon, "cpuBadge");
        Expect(mode + ": islemcide buyuk deger ve tavan rozeti", big.EndsWith(" GHz") &&
            (badge.StartsWith("tavan ") || badge == BadgeText.NoLimit), big + " | " + badge);

        string titles = string.Join(",", Tiles(M<Card>(mon, "gpuCard")).ConvertAll(t => TileText(t, "Title")).ToArray());
        Expect(mode + ": ekran kartinda dort kutu", titles == "bellek saati,bağlantı,kodlayıcı,kod çözücü", titles);
        string watt = Mt(mon, "lblGpuBig"), gpuBadge = BadgeOf(mon, "gpuBadge");
        Expect(mode + ": ekran kartinda buyuk guc ve rozet", (watt.EndsWith(" W") || watt == "—") && gpuBadge.Length > 0 &&
            gpuBadge != "(rozet yok)", watt + " " + Mt(mon, "lblGpuBigNote") + " | " + gpuBadge);

        string frame = Mt(mon, "lblFpsBig");
        Label empty = M<Label>(mon, "fpsEmpty");
        if (frame == "—")
            Expect(mode + ": FPS karti kare yokken '—' ve aciklama", empty != null && empty.Visible && !fps.Visible,
                frame + " " + (empty == null ? "aciklama yok" : empty.Visible + " " + fps.Visible));
        else
            Expect(mode + ": FPS karti en kotu kare yazili", Mt(mon, "lblFpsRight").StartsWith("en kötü kare"), frame + " " + Mt(mon, "lblFpsRight"));

        Control list = M<Control>(mon, "topList");
        FieldInfo columns = list.GetType().GetField("Columns");
        Expect(mode + ": liste karti iki sutun", columns != null && (int)columns.GetValue(list) == 2, columns == null ? "alan yok" : "" + columns.GetValue(list));

        ExpectFan(mode + ": islemci karti", mon, "Cpu");
        ExpectFan(mode + ": ekran karti", mon, "Gpu");
    }

    // Fan yazisi buyuk deger satirinda, kartin sag kenarinda; soluk ek ona kadar uzanir
    static void ExpectFan(string title, MonitorPanel mon, string part)
    {
        Card card = M<Card>(mon, part.ToLower() + "Card");
        Label note = M<Label>(mon, "lbl" + part + "BigNote"), cap = M<Label>(mon, "lbl" + part + "FanCap"), val = M<Label>(mon, "lbl" + part + "Fan");
        if (cap == null || val == null) { Expect(title + ": fan yazisi var", false, "etiket yok"); return; }
        // Surus yetkisiz calisir ama formu yetkili sayar: yonetici modu kapaliysa "kapalı", aciksa BIOS okunamaz
        bool muted = val.Text == "kapalı" || val.Text == BadgeText.Unreadable;
        bool known = muted || val.Text.EndsWith(" RPM") || val.Text == "duruyor";
        Expect(title + ": fan yazisi var", cap.Visible && val.Visible && cap.Text == "fan" && known, cap.Text + " " + val.Text + " " + val.Visible);
        Expect(title + ": fan yazisi karttan tasmiyor", val.Right <= card.Width - 12 && val.Top == note.Top && cap.Right <= val.Left &&
            TextRenderer.MeasureText(val.Text, val.Font).Width <= val.Width, cap.Bounds + " " + val.Bounds + " " + card.Width);
        Expect(title + ": soluk ek fan yazisina binmiyor", note.Right <= cap.Left && note.Right >= cap.Left - 1, note.Bounds + " " + cap.Bounds);
        if (muted)
        {
            ToolTip tips = M<ToolTip>(mon, "tips");
            Expect(title + ": fan okunmuyorken ipucu nedeni yaziyor", tips.GetToolTip(cap).Length > 0 && tips.GetToolTip(val).Length > 0,
                "'" + tips.GetToolTip(val) + "'");
        }
    }

    // HP BIOS'un durumlari sahte anlik durumla: sayi, duran fan, arayuz yok
    static void FanStates(MonitorPanel m)
    {
        Card card = M<Card>(m, "cpuCard");
        Label note = M<Label>(m, "lblCpuBigNote"), cap = M<Label>(m, "lblCpuFanCap"), val = M<Label>(m, "lblCpuFan");
        if (cap == null || val == null) { Expect("fan durumlari", false, "etiket yok"); return; }
        MethodInfo set = typeof(MonitorPanel).GetMethod("SetLimits");
        set.Invoke(m, new object[] { new NowState { fanRead = FanRead.Ok, fanRpm = new int[] { 4100, 0 } }, 3600, false });
        Wait(200);
        Expect("fan sayisi yari kalin ve yazi renginde", val.Visible && val.Text == "4100 RPM" && val.Font.Bold && val.ForeColor == Theme.Text,
            val.Text + " " + val.Font.Bold);
        set.Invoke(m, new object[] { new NowState { fanRead = FanRead.Failed, fanNote = "HP BIOS yanıt vermedi" }, 3600, false });
        Wait(200);
        Expect("fan okunamayinca soluk yazar, ek binmez", val.Text == BadgeText.Unreadable && !val.Font.Bold && val.ForeColor == Theme.Muted &&
            note.Right <= cap.Left, val.Text + " " + note.Bounds + " " + cap.Bounds);
        set.Invoke(m, new object[] { new NowState { fanRead = FanRead.Absent }, 3600, false });
        Wait(1200);   // saniyelik olcum de soluk eki yeniden yerlestirir
        Expect("HP BIOS yoksa fan yazisi gorunmez, ek kart kenarina uzanir", !cap.Visible && !val.Visible && note.Right == card.Width - 12,
            cap.Visible + " " + note.Right + " " + card.Width);
        set.Invoke(m, new object[] { new NowState(), 3600, false });
    }

    // Surucu acilamazken izleyici: ekran karti karti yalniz baslik ve nedenle kalir, sayfa cokmez
    static void NoGpuMonitor()
    {
        FieldInfo open = typeof(MonitorPanel).GetField("OpenGpu", BindingFlags.Public | BindingFlags.Static);
        if (open == null) { Expect("ekran karti yokken izleyici", false, "OpenGpu yok"); return; }
        object real = open.GetValue(null);
        const string note = "NVIDIA sürücüsü yok (deneme)";
        try
        {
            open.SetValue(null, new Func<string>(() => note));
            using (Form host = new Form())
            using (MonitorPanel m = new MonitorPanel(F<CpuInfo>("cpu")))
            {
                host.Font = f.Font;
                host.ClientSize = PageGrid.SizeFor(LayoutMode.Wide);
                host.Controls.Add(m);
                host.Show();
                m.Start();
                typeof(MonitorPanel).GetMethod("SetLimits").Invoke(m, new object[] { new NowState(), 3600, false });
                Wait(1500);
                Card card = M<Card>(m, "gpuCard");
                List<Control> shown = All(card).FindAll(c => c.Visible);
                bool bare = shown.Count == 2 && shown.TrueForAll(c => c is Label) && shown.Exists(c => c.Text == note);
                Expect("ekran karti yokken izleyici: kart baslik ve nedenle kalir", card.Visible && bare && BadgeOf(m, "cpuBadge") == "tavan 3,6 GHz",
                    shown.Count + " denetim; " + BadgeOf(m, "cpuBadge"));
                FanStates(m);
                m.Stop();
                host.Close();
            }
        }
        finally { open.SetValue(null, real); }
        f.Activate();
    }

    // Su an kartindaki satir (baslik -> satir)
    static NowRow NowRowOf(string title)
    {
        NowList l = F<NowList>("nowList");
        foreach (NowRow r in l.Rows) if (r.Title == title) return r;
        return null;
    }

    // Profil listesinde i. satirin ortasina gercek tiklama
    static void ClickProfile(int index)
    {
        ListBox lst = F<ListBox>("lstProfiles");
        lst.TopIndex = 0;
        int visibleRows = Math.Max(1, lst.ClientSize.Height / lst.ItemHeight);   // serit acikken liste kisalir
        if (index >= visibleRows) lst.TopIndex = index - visibleRows + 1;
        Rectangle r = lst.GetItemRectangle(index);
        Click(lst, r.Left + 60, r.Top + r.Height / 2);
    }

    static int ProfileIndex(string name)
    {
        ListBox lst = F<ListBox>("lstProfiles");
        for (int i = 0; i < lst.Items.Count; i++) if (((Profile)lst.Items[i]).Name == name) return i;
        return -1;
    }

    // Soru kutusu (MessageBox) acilinca Evet (IDYES = 6) ile kapatir; kutu modal oldugu icin zamanlayici gerekir
    static void AnswerYes()
    {
        Timer t = new Timer();
        t.Interval = 400;
        t.Tick += delegate
        {
            IntPtr box = FindWindow("#32770", f.Text);
            if (box == IntPtr.Zero) return;
            t.Stop();
            PostMessage(box, 0x111, (IntPtr)6, IntPtr.Zero);
        };
        t.Start();
    }

    static Signature FindSignature(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is Signature) return (Signature)c;
            Signature s = FindSignature(c);
            if (s != null) return s;
        }
        return null;
    }

    static string Writes() { return string.Join(",", writes.ConvertAll(w => w.ToString()).ToArray()); }

    // Goruntu yalniz -goruntu argumaniyla alinir: sonuc drive.txt'te, goruntu ancak bir sey bozukken gerekir
    static bool goruntu;

    static void Shot(string name) { ShotOf(f, name); }

    static void ShotOf(Form form, string name)
    {
        if (!goruntu) return;
        using (Bitmap b = new Bitmap(form.Width, form.Height))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                IntPtr dc = g.GetHdc();
                PrintWindow(form.Handle, dc, 2);
                g.ReleaseHdc(dc);
            }
            b.Save(Path.Combine(outDir, name));
        }
    }

    // Serit kutularina en uzun degerleri yazip sigmayanlari sayar (zamanlayici bir sonraki saniyede gercegini yazar)
    static string StripOverflow(SummaryStrip s)
    {
        s.SetFps("deneme", 999, 999);
        s.SetCpu(100, 5990, 100);
        s.SetGpu(true, 100, 2990, 100);
        s.SetMem(100, 63.9, 63.9);
        string bad = "";
        foreach (StatBox b in new StatBox[] { s.FpsBox, s.CpuBox, s.GpuBox, s.MemBox })
            if (!b.TextFits()) bad += b.Value + " " + b.Lead + b.Sub + " (" + b.Width + " px); ";
        return bad;
    }

    // Ayarlar kartlarinda: sigmayan yazi, birbirine binen ya da karttan tasan oge
    static string SettingsProblems()
    {
        string bad = "";
        foreach (Control card in F<Panel>("settingsPage").Controls)
        {
            if (!(card is Card) || !card.Visible) continue;
            List<Control> items = new List<Control>();
            foreach (Control c in card.Controls) if (c.Visible && c.Height > 1) items.Add(c);
            foreach (Control c in items)
            {
                if (c.Right > card.Width || c.Bottom > card.Height) bad += " tasan:" + c.GetType().Name + " " + c.Text + " " + c.Bounds;
                if (c is Label && c.Text.Length > 0)
                {
                    Size need = TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width, 2000),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                    if (need.Height > c.Height + 1 || need.Width > c.Width + 1) bad += " kesik:" + c.Text + " " + need + "/" + c.Size;
                }
                if (c is Button && TextRenderer.MeasureText(c.Text, c.Font).Width > c.Width - 6) bad += " kesik dugme:" + c.Text;
                if (c is Button && TextRenderer.MeasureText(c.Text, c.Font).Height + 6 > c.Height) bad += " alcak dugme:" + c.Text + " " + c.Height + " px";
            }
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                    if (items[i].Bounds.IntersectsWith(items[j].Bounds))
                        bad += " binen:" + items[i].Text + "/" + items[j].Text + " " + items[i].Bounds + items[j].Bounds;
        }
        return bad;
    }

    // Ayarlarin yeni satirlari (docs	asarim6-12-04-ayarlar-yeni.md)
    // Surum notlari penceresi: gercek tiklama ve tus; liste CHANGELOG.md'den, kaydirma icin uzun bir ornek surumle
    static void NotesWindowChecks()
    {
        List<NoteVersion> all = ReleaseNotes.Load();
        string running = Application.ProductVersion;
        using (ReleaseNotesForm w = new ReleaseNotesForm(all, running, false, f.Font, f))
        {
            w.Show(f);
            Wait(400);
            Expect("Surum notlari: pencere 700 genislikte", w.ClientSize.Width == 700, w.ClientSize.ToString());
            Expect("Surum notlari: sol listede CHANGELOG'daki surum sayisi kadar satir", all.Count > 0 && w.VerList.Count == all.Count, w.VerList.Count + " / " + all.Count);
            string open = all.Count > 0 ? all[w.VerList.SelectedIndex].Version : "";
            Expect("Surum notlari: acilista secili satir calisan surum", open == ReleaseNotes.Heading(all, running) && w.Page.HeadingText.StartsWith(open), open + " / " + w.Page.HeadingText);
            Expect("Surum notlari: sag taraf sayfa genisliginde, hicbir parca disari tasmiyor", NotesFit(w.Page), w.Page.Width + " genislik");
            if (all.Count > 1)
            {
                Rectangle r = w.VerList.RowRect(1);
                Click(w.VerList, r.X + r.Width / 2, r.Y + r.Height / 2);
                Expect("Surum notlari: ikinci satira tik sagdaki basligi degistirir", w.VerList.SelectedIndex == 1 && w.Page.HeadingText.StartsWith(all[1].Version), w.VerList.SelectedIndex + " / " + w.Page.HeadingText);
                Key(w.VerList, Keys.Down, 1);
                Expect("Surum notlari: Asagi tusu bir sonrakini secer", all.Count < 3 || (w.VerList.SelectedIndex == 2 && w.Page.HeadingText.StartsWith(all[2].Version)), w.VerList.SelectedIndex + "");
            }
            PostMessage(w.Handle, 0x100, (IntPtr)(int)Keys.Escape, (IntPtr)1);
            Wait(300);
            Expect("Surum notlari: Esc kapatir", w.IsDisposed || !w.Visible, w.Visible + "");
        }

        // Kaydirma ve kirma: 30 maddelik uzun bir surum ve kisa bir surum
        System.Text.StringBuilder md = new System.Text.StringBuilder("## [2.0] - 2026-12-05\nUzun bir ana ozet metni; satira sigmayinca sozcuk sozcuk kirilir ve kartlarin ustunde okunur kalir.\n### Added\n");
        for (int i = 0; i < 30; i++)
            md.Append("- madde " + i + ": uzun bir ayrinti cumlesi bu satira sigmayacak kadar uzun yazildi ki alt satira kirilsin ve kart buyusun\n");
        md.Append("- " + new string('x', 150) + ": " + new string('y', 150) + "\n");
        md.Append("## [1.0]\n### Fixed\n- kisa: bir sey\n");
        List<NoteVersion> fake = ReleaseNotes.Parse(md.ToString());
        using (ReleaseNotesForm w = new ReleaseNotesForm(fake, "2.0", true, f.Font, f))
        {
            w.Show(f);
            Wait(400);
            Expect("Surum notlari: uzun surumde sag taraf kayar", w.Page.ContentHeight > w.RightPane.ClientSize.Height, w.Page.ContentHeight + " > " + w.RightPane.ClientSize.Height);
            Expect("Surum notlari: uzun surumde de hicbir parca disari tasmiyor", NotesFit(w.Page), w.Page.Width + " genislik");
            w.RightPane.AutoScrollPosition = new Point(0, 300);
            Wait(100);
            bool scrolled = -w.RightPane.AutoScrollPosition.Y > 0;
            Rectangle r = w.VerList.RowRect(1);
            Click(w.VerList, r.X + r.Width / 2, r.Y + r.Height / 2);
            Expect("Surum notlari: satir secilince sag kaydirma basa doner", scrolled && w.Page.HeadingText.StartsWith("1.0") && w.RightPane.AutoScrollPosition.Y == 0, scrolled + " / " + w.RightPane.AutoScrollPosition.Y + " / " + w.Page.HeadingText);
            w.Close();
        }
    }

    // Sagdaki sayfada her parca sayfa genisligi icinde mi, her metin kendi kutusuna sigiyor mu
    static bool NotesFit(NotesPage page)
    {
        foreach (Rectangle r in page.Rects())
            if (r.Left < 0 || r.Right > page.Width) return false;
        return page.Rects().Count > 0;
    }

    static void SettingsNewRows(Settings cfg)
    {
        ToggleSwitch heat = F<ToggleSwitch>("tgHeat");
        ThemedNumber cpuLimit = F<ThemedNumber>("numHeatCpu"), gpuLimit = F<ThemedNumber>("numHeatGpu");
        ComboBox target = F<ComboBox>("cmbHeat");
        Expect("sicaklik korumasi kapali baslar, alt satirlar tiklanmaz",
            !cfg.HeatGuard && !cpuLimit.Enabled && !gpuLimit.Enabled && !target.Enabled,
            cfg.HeatGuard + " " + cpuLimit.Enabled + gpuLimit.Enabled + target.Enabled);
        Click(heat, heat.Width / 2, heat.Height / 2);
        Expect("sicaklik korumasi: anahtara tik satirlari acar",
            cfg.HeatGuard && cpuLimit.Enabled && gpuLimit.Enabled && target.Enabled,
            cfg.HeatGuard + " " + cpuLimit.Enabled + gpuLimit.Enabled + target.Enabled);
        Click(cpuLimit, cpuLimit.Width - 8, 5);
        Expect("sicaklik siniri: ust oka tik artirir ve saklar", cfg.HeatCpu == 91 && (int)cpuLimit.Value == 91,
            cfg.HeatCpu + " " + cpuLimit.Value);
        Click(heat, heat.Width / 2, heat.Height / 2);
        Expect("sicaklik korumasi: ikinci tik kapatir", !cfg.HeatGuard && !cpuLimit.Enabled, cfg.HeatGuard + " " + cpuLimit.Enabled);

        SegmentedControl rate = F<SegmentedControl>("segRefresh");
        Click(rate, rate.Width * 5 / 6, 15);
        System.Windows.Forms.Timer main = F<System.Windows.Forms.Timer>("timer");
        MonitorPanel watch = F<MonitorPanel>("monitorPage");
        Expect("yenileme: 5 sn secilir, saklanir ve zamanlayicilara gecer", cfg.Refresh == 2 && main.Interval == 5000 && watch.Interval == 5000,
            cfg.Refresh + " " + main.Interval + " " + watch.Interval);
        Click(rate, rate.Width / 6, 15);
        Expect("yenileme: 1 sn'ye donulur", cfg.Refresh == 0 && main.Interval == 1000 && watch.Interval == 1000,
            cfg.Refresh + " " + main.Interval + " " + watch.Interval);

        // Uyku: uyanista (5 sn sonra) uykudan onceki islemci ayari yeniden yazilir
        MethodInfo power = typeof(MainForm).GetMethod("OnPower", P);
        uint before = FakePlan.Percent[0];
        power.Invoke(f, new object[] { Microsoft.Win32.PowerModes.Suspend });
        FakePlan.Percent[0] = FakePlan.Percent[1] = 55;   // uykuda plan degismis olsun
        power.Invoke(f, new object[] { Microsoft.Win32.PowerModes.Resume });
        Wait(1500);
        Expect("uyanista hemen yazilmaz", FakePlan.Percent[0] == 55, "" + FakePlan.Percent[0]);
        Wait(4500);
        Expect("uyanistan 5 sn sonra onceki islemci ayari geri yazilir", FakePlan.Percent[0] == before && FakePlan.Percent[1] == before,
            before + " -> " + FakePlan.Percent[0] + "/" + FakePlan.Percent[1]);

        HeatActions(cfg, heat, target);

        RamActions(cfg);

        UpdateRow(cfg);
        ImportExport(cfg);

        Button reset = FindButton(F<Panel>("settingsPage"), "Sıfırla");
        Expect("Sifirla tehlike yazi dugmesi", reset != null && "linkdanger".Equals(reset.Tag) && reset.ForeColor == Theme.Danger,
            reset == null ? "yok" : reset.Tag + " " + reset.ForeColor);
        ResetCancel(reset);
    }

    // Koruma uydurma sicakliklarla surulur (sahte saat; adimlar 10 sn, arada ileti dongusu donmez)
    static DateTime heatClock = new DateTime(2030, 1, 1);

    static void HeatFeed(double cpuC, int seconds)
    {
        MethodInfo tick = typeof(MainForm).GetMethod("HeatTick", P);
        for (int s = 0; s <= seconds; s += 10) tick.Invoke(f, new object[] { heatClock.AddSeconds(s), cpuC, 40 });
        heatClock = heatClock.AddSeconds(seconds);
    }

    static string PlanNow() { return string.Join(",", FakePlan.Cap) + "/" + string.Join(",", FakePlan.Boost) + "/" + string.Join(",", FakePlan.Percent); }

    static void HeatActions(Settings cfg, ToggleSwitch heat, ComboBox target)
    {
        string first = target.Items.Count > 0 ? target.Items[0].ToString() : "";
        Expect("gecilecek profil: ilk secenek yalniz bildir, Full Speed yok",
            first == "Geçme, yalnız bildir" && target.SelectedIndex == 0 && !target.Items.Contains(Profile.FullName) && target.Items.Count > 1,
            first + " / " + target.SelectedIndex + " / " + target.Items.Count);
        Click(heat, heat.Width / 2, heat.Height / 2);
        string profile = cfg.LastProfile, plan = PlanNow();
        HeatFeed(97, 20);
        Expect("sicaklik: secim yokken yalniz bildirir",
            F<string>("lastNotice") == "pcCeiling · İşlemci 97 °C | Sınırın üstünde. Profil değişmedi." && cfg.LastProfile == profile && PlanNow() == plan,
            F<string>("lastNotice") + " / " + cfg.LastProfile);
        HeatFeed(60, 130);
        string hotOne = Profile.QuietName;
        target.SelectedIndex = target.Items.IndexOf(hotOne);
        Expect("gecilecek profil saklanir", cfg.HeatProfile == hotOne, cfg.HeatProfile + " / " + hotOne);
        HeatFeed(97, 20);
        Expect("sicaklik: sinir asilinca secili profile gecer ve bildirir",
            cfg.LastProfile == hotOne && PlanNow() != plan && F<string>("lastNotice").EndsWith("Sınırın üstünde; " + hotOne + " profiline geçildi."),
            cfg.LastProfile + " " + PlanNow() + " / " + F<string>("lastNotice"));
        HeatFeed(60, 130);
        Expect("sicaklik: soguyunca onceki ayar aynen geri gelir",
            cfg.LastProfile == profile && PlanNow() == plan && F<string>("lastNotice").Contains("soğudu") && F<string>("lastNotice").Contains("dönüldü"),
            cfg.LastProfile + " " + PlanNow() + " (once " + profile + " " + plan + ") / " + F<string>("lastNotice"));
        HeatFeed(97, 20);
        typeof(MainForm).GetMethod("ApplyProfile", P).Invoke(f, new object[] { FullProfile() });
        string noticeBefore = F<string>("lastNotice");
        HeatFeed(60, 140);
        Expect("sicaklik: kullanici profil degistirirse geri donmez",
            cfg.LastProfile == Profile.FullName && F<string>("lastNotice") == noticeBefore, cfg.LastProfile + " / " + F<string>("lastNotice"));
        target.SelectedIndex = 0;
        Click(heat, heat.Width / 2, heat.Height / 2);
        typeof(MainForm).GetMethod("ApplyProfile", P).Invoke(f, new object[] { NamedProfile(profile) });
        Wait(300);
    }

    // ---- RAM bekcisi (plan Gorev 7): kart, "Ayarla" penceresi, bosaltma ----
    // Bellek ve pencereli program listesi SAHTE; gercek surece dokunulmaz.

    class DriveMem : IMemory
    {
        public double Avail = 6000;
        public List<ProcInfo> Procs = new List<ProcInfo>();
        public List<int> Trimmed = new List<int>();
        public double AvailMb() { return Avail; }
        public List<ProcInfo> Processes() { return Procs; }
        public int ForegroundPid() { return -1; }
        public void Settle() { }
        public bool Trim(int pid)
        {
            Trimmed.Add(pid);
            foreach (ProcInfo p in Procs) if (p.Pid == pid) Avail += p.WorkingSet / 1048576.0;
            return true;
        }
    }

    static ProcInfo DrivePi(int pid, string name, long mb) { return new ProcInfo { Pid = pid, Name = name, WorkingSet = mb * 1048576 }; }

    static Control Named(Control root, string name)
    {
        foreach (Control c in All(root)) if (c.Name == name) return c;
        return null;
    }

    // Adli pencere acilinca (nested modal dongude) adimlari calistirir; adimlar pencereyi kapatir. Doner: adimlarin notu.
    static string InDialog(string formName, Func<Form, string> steps, Action open)
    {
        string result = "(pencere acilmadi)";
        Timer t = new Timer();
        t.Interval = 500;
        t.Tick += delegate
        {
            foreach (Form d in Application.OpenForms)
            {
                if (d.Name != formName) continue;
                t.Stop();
                try { result = steps(d); }
                catch (Exception ex) { result = "ISTISNA " + ex.Message; if (!d.IsDisposed) d.Close(); }
                return;
            }
        };
        t.Start();
        open();
        Wait(300);
        t.Stop();
        return result;
    }

    static void RamActions(Settings cfg)
    {
        System.Windows.Forms.Timer main = F<System.Windows.Forms.Timer>("timer");
        main.Stop();   // sayac yalniz bu denemenin cagrilariyla ilerler
        object realMemory = typeof(MainForm).GetField("Memory", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
        object realApps = typeof(MainForm).GetField("RunningApps", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f);
        DriveMem mem = new DriveMem();
        mem.Procs.Add(DrivePi(11, "aaa.exe", 900));
        mem.Procs.Add(DrivePi(12, "p1.exe", 600));
        mem.Procs.Add(DrivePi(13, "p2.exe", 500));
        mem.Procs.Add(DrivePi(14, "p3.exe", 300));
        SetF("Memory", mem);
        SetF("RunningApps", (Func<List<string>>)delegate { return new List<string> { "aaa.exe", "bbb.exe" }; });
        try
        {
            ToggleSwitch tg = F<ToggleSwitch>("tgRam");
            Card card = F<Card>("ramCard");
            Label head = F<Label>("lblRamHead"), note = F<Label>("lblRamNote"), sum = F<Label>("lblRamSummary");
            Button set = F<Button>("btnRamSet"), now = F<Button>("btnRamNow");

            Expect("RAM bekcisi: kart gorunur, kapali baslar, iki satir kesilmeden sigar",
                card.Visible && !cfg.RamGuard && !tg.Checked && SettingsProblems().Length == 0, card.Visible + " " + cfg.RamGuard + " " + SettingsProblems());
            Expect("RAM bekcisi: ilk hal yazilari", sum.Text == "2,5 GB altında, 3,0 GB'a kadar ·" && head.Text == "Henüz boşaltmadı" &&
                note.Text == "Boş RAM 2,5 GB'ın altına inmedi." && !F<Badge>("ramBadge").Visible, sum.Text + " | " + head.Text + " | " + note.Text);
            Expect("RAM bekcisi: Ayarla baglantisi ozetin hemen sagindan baslar, ayni hizada",
                set.Left == sum.Right && Math.Abs((set.Top + set.Height / 2) - (sum.Top + sum.Height / 2)) <= 2, set.Bounds + " / " + sum.Bounds);
            Click(tg, tg.Width / 2, tg.Height / 2);
            Expect("RAM bekcisi: anahtar acar ve dosyaya yazar", cfg.RamGuard && File.ReadAllText(Settings.FilePathPublic).Contains("RamGuard=1"), cfg.RamGuard + "");

            // Pencere 1: sayilar, uyari, liste; Vazgec hicbir seyi degistirmez
            string cancelLog = InDialog("ramForm", delegate(Form d)
            {
                ThemedNumber ns = (ThemedNumber)Named(d, "numRamStart"), nt = (ThemedNumber)Named(d, "numRamTarget");
                Button ok = (Button)Named(d, "btnRamOk"), cancel = (Button)Named(d, "btnRamCancel"), add = (Button)Named(d, "btnRamAdd");
                ComboBox pick = (ComboBox)Named(d, "cmbRamPick");
                Control err = Named(d, "lblRamErr"), list = Named(d, "ramList");
                string log = "";
                if (!(ns.EditText == "2,5" && nt.EditText == "3,0" && ok.Enabled && !err.Visible)) log += " acilis:" + ns.EditText + "/" + nt.EditText;
                Click(ns, ns.Width - 8, 5);
                if (ns.EditText != "2,6") log += " ust ok:" + ns.EditText;
                Click(ns, ns.Width - 8, ns.Height - 5);
                if (ns.EditText != "2,5") log += " alt ok:" + ns.EditText;
                nt.Value = 2.9m;
                Wait(100);
                if (ok.Enabled || !err.Visible) log += " uyari yok:" + ok.Enabled + err.Visible;
                if (err.Text != "Hedef, başlangıçtan en az 0,5 GB yüksek olmalı.") log += " uyari yazisi:" + err.Text;
                Click(nt, nt.Width - 8, 5); Click(nt, nt.Width - 8, 5);
                if (nt.EditText != "3,1" || !ok.Enabled || err.Visible) log += " uyari kalkmadi:" + nt.EditText + ok.Enabled + err.Visible;
                if (pick.Items.Count != 2) log += " secenek:" + pick.Items.Count;
                pick.SelectedIndex = 0;
                Click(add, add.Width / 2, add.Height / 2);
                Control del = Named(d, "ramDel_aaa.exe");
                if (del == null || pick.Items.Count != 1 || !HasChildText(list, "aaa.exe")) log += " ekleme:" + (del == null) + pick.Items.Count;
                if (del != null) Click(del, del.Width / 2, del.Height / 2);
                if (Named(d, "ramDel_aaa.exe") != null || pick.Items.Count != 2 || !HasChildText(list, "Liste boş")) log += " silme";
                pick.SelectedIndex = 0;
                Click(add, add.Width / 2, add.Height / 2);
                ShotOf(d, "ram-penceresi.png");
                Click(cancel, cancel.Width / 2, cancel.Height / 2);
                Wait(200);
                return log + (d.DialogResult == DialogResult.Cancel ? "" : " Vazgec kapatmadi:" + d.DialogResult);
            }, delegate { Click(set, 10, 10); });
            Expect("RAM penceresi: sayi oklari 0,1 adim; hedef bastan 0,5 GB yuksek degilse uyari ve Kaydet kapali; secip Ekle, X ile cikar",
                cancelLog.Length == 0, cancelLog);
            Expect("RAM penceresi: Vazgec hicbir seyi degistirmez", cfg.RamStartMb == 2560 && cfg.RamTargetMb == 3072 && cfg.RamExclude.Count == 0,
                cfg.RamStartMb + "/" + cfg.RamTargetMb + "/" + cfg.RamExclude.Count);

            // Pencere 2: Kaydet
            string saveLog = InDialog("ramForm", delegate(Form d)
            {
                ThemedNumber ns = (ThemedNumber)Named(d, "numRamStart"), nt = (ThemedNumber)Named(d, "numRamTarget");
                Button ok = (Button)Named(d, "btnRamOk"), add = (Button)Named(d, "btnRamAdd");
                ComboBox pick = (ComboBox)Named(d, "cmbRamPick");
                Click(ns, ns.Width - 8, 5);   // 2,6; hedef 3,0 -> 0,4 fark
                Wait(100);
                string log = ok.Enabled ? " Kaydet acik kaldi" : "";
                Click(nt, nt.Width - 8, 5);   // 3,1
                pick.SelectedIndex = 0; Click(add, add.Width / 2, add.Height / 2);
                pick.SelectedIndex = 0; Click(add, add.Width / 2, add.Height / 2);
                Click(ok, ok.Width / 2, ok.Height / 2);
                Wait(200);
                return log + (d.DialogResult == DialogResult.OK ? "" : " Kaydet kapatmadi:" + d.DialogResult);
            }, delegate { Click(set, 10, 10); });
            Expect("RAM penceresi: Kaydet esikleri ve listeyi ayara ve dosyaya yazar", saveLog.Length == 0 && cfg.RamStartMb == 2662 && cfg.RamTargetMb == 3174 &&
                string.Join("|", cfg.RamExclude.ToArray()) == "aaa.exe|bbb.exe" && File.ReadAllText(Settings.FilePathPublic).Contains("RamExclude=aaa.exe|bbb.exe"),
                saveLog + " " + cfg.RamStartMb + "/" + cfg.RamTargetMb + "/" + string.Join("|", cfg.RamExclude.ToArray()));
            Expect("RAM penceresi: kart yeni sayilari gosterir, hala sigar", sum.Text == "2,6 GB altında, 3,1 GB'a kadar ·" && SettingsProblems().Length == 0,
                sum.Text + " " + SettingsProblems());

            // Zamanlayici yolu (OnTick, 10 sn'de bir): bos RAM esigin altinda -> hedefe varana kadar, listedekine dokunmadan
            mem.Avail = 2500;
            SetF("seconds", 0);
            for (int i = 0; i < 10; i++) typeof(MainForm).GetMethod("OnTick", P).Invoke(f, null);
            Wait(600);
            Expect("RAM bekcisi: zamanlayici esik altinda hedefe varana kadar bosaltir (listedeki ve gereksiz olana dokunmaz)",
                string.Join(",", mem.Trimmed.ConvertAll<string>(delegate(int i) { return "" + i; }).ToArray()) == "12,13", string.Join(",", mem.Trimmed.ConvertAll<string>(delegate(int i) { return "" + i; }).ToArray()));
            Expect("RAM bekcisi: kart sonucu yazar", head.Text.StartsWith("Son boşaltma ") && note.Text == "1,1 GB açıldı · 2 program · bugün 1 kez" && now.Enabled,
                head.Text + " | " + note.Text + " | " + now.Enabled);
            Expect("RAM bekcisi: sonuc satiri sigar", SettingsProblems().Length == 0, SettingsProblems());

            // 60 sn dolmadan ikinci yok; dolunca var
            mem.Avail = 2000;
            int count = mem.Trimmed.Count;
            Call("RamTick", DateTime.Now.AddSeconds(30));
            Wait(300);
            Expect("RAM bekcisi: 60 sn dolmadan ikinci bosaltma yok", mem.Trimmed.Count == count, mem.Trimmed.Count + " / " + count);
            Call("RamTick", DateTime.Now.AddSeconds(61));
            Wait(600);
            Expect("RAM bekcisi: 60 sn dolunca yeniden bosaltir", mem.Trimmed.Count > count && note.Text.EndsWith("bugün 2 kez"), mem.Trimmed.Count + " " + note.Text);

            // Elle: hedefe bakmadan listedekiler disindaki hepsi
            mem.Avail = 6000;
            mem.Trimmed.Clear();
            Click(now, now.Width / 2, now.Height / 2);
            Wait(700);
            Expect("RAM bekcisi: Simdi bosalt hedefe bakmadan listedekiler disinda hepsini bosaltir",
                string.Join(",", mem.Trimmed.ConvertAll<string>(delegate(int i) { return "" + i; }).ToArray()) == "12,13,14" && note.Text == "1,4 GB açıldı · 3 program · bugün 3 kez",
                string.Join(",", mem.Trimmed.ConvertAll<string>(delegate(int i) { return "" + i; }).ToArray()) + " | " + note.Text);

            // Bekci kapaliyken zamanlayici bosaltmaz
            Click(tg, tg.Width / 2, tg.Height / 2);
            mem.Avail = 1000;
            mem.Trimmed.Clear();
            Call("RamTick", DateTime.Now.AddSeconds(500));
            Wait(300);
            Expect("RAM bekcisi: kapaliyken zamanlayici bosaltmaz", !cfg.RamGuard && mem.Trimmed.Count == 0, cfg.RamGuard + " " + mem.Trimmed.Count);
        }
        finally
        {
            SetF("Memory", realMemory);
            SetF("RunningApps", realApps);
            cfg.RamGuard = false;
            cfg.RamStartMb = 2560;
            cfg.RamTargetMb = 3072;
            cfg.RamExclude.Clear();
            cfg.Save();
            Call("UpdateRamCard");
            main.Start();
        }
    }

    static bool HasChildText(Control root, string text)
    {
        foreach (Control c in All(root)) if (c.Text == text) return true;
        return false;
    }

    static Profile NamedProfile(string name)
    {
        return (Profile)typeof(MainForm).GetMethod("FindProfile", P).Invoke(f, new object[] { name });
    }

    static Profile FullProfile() { return NamedProfile(Profile.FullName); }

    static object Call(string method, params object[] args)
    {
        return typeof(MainForm).GetMethod(method, P).Invoke(f, args);
    }

    // Dosya pencereleri surulmez; secilen dosyayla yapilan is surulur
    static void ImportExport(Settings cfg)
    {
        string path = Path.Combine(outDir, "profiller.ini");
        int before = cfg.Custom.Count;
        Call("ExportTo", path);
        string[] lines = File.ReadAllLines(path);
        Expect("disa aktarim: kullanici profilleri dosyaya yazilir", lines.Length == before + 1 && lines[0].StartsWith("#"),
            lines.Length + " satir / " + before + " profil");
        File.WriteAllLines(path, new string[] { "Profile=Gelen|2000|0|100|2000|0|100|-1|0" });
        Call("ImportFrom", path);
        Label note = F<Label>("lblImportNote");
        ComboBox target = F<ComboBox>("cmbHeat");
        Expect("ice aktarim: profil listeye, kutuya ve gecilecek profillere gelir, sonuc yazilir",
            cfg.Custom.Count == before + 1 && ProfileIndex("Gelen") >= 0 && target.Items.Contains("Gelen") && note.Text == "1 profil eklendi",
            cfg.Custom.Count + " " + ProfileIndex("Gelen") + " " + note.Text);
        Expect("ice aktarim sonucu satira sigar", SettingsProblems().Length == 0, SettingsProblems());
        Wait(2600);
        Expect("ice aktarim sonucu 2 sn sonra aciklamaya doner", note.Text.StartsWith("Aynı adlı profil"), note.Text);
        cfg.Custom.RemoveAll(delegate(Profile q) { return q.Name == "Gelen"; });
        Call("BuildProfiles");
    }

    // Sifirla -> onay penceresi -> Esc (Vazgec): hicbir sey degismez
    static void ResetCancel(Button reset)
    {
        string ini = Settings.FilePathPublic, before = File.ReadAllText(ini);
        bool opened = false;
        string buttons = "";
        Timer t = new Timer();
        t.Interval = 700;
        t.Tick += delegate
        {
            foreach (Form d in Application.OpenForms)
            {
                if (d.Name != "resetForm") continue;
                t.Stop();
                opened = true;
                foreach (Control c in d.Controls)
                    if (c is Button) buttons += c.Text + ":" + (c.Tag ?? "-") + " " + (((Button)c).BackColor == Theme.Danger) + "; ";
                PostMessage(((Form)d).AcceptButton is Control ? ((Control)d.AcceptButton).Handle : d.Handle, 0x100, (IntPtr)(int)Keys.Escape, (IntPtr)1);
                return;
            }
        };
        t.Start();
        Click(reset, reset.Width / 2, reset.Height / 2);
        Wait(600);
        t.Stop();
        bool stillOpen = false;
        foreach (Form d in Application.OpenForms) if (d.Name == "resetForm") stillOpen = true;
        Expect("Sifirla onay sorar: son dugme dolu kirmizi", opened && buttons.Contains("Sıfırla:dangerfill True") && buttons.Contains("Vazgeç:- False"), buttons);
        Expect("onayda Esc vazgecer, ayar dosyasi ayni", opened && !stillOpen && File.ReadAllText(ini) == before, opened + " " + stillOpen);
        f.Activate();
    }

    // En sonda: sifirlama deneme klasorundeki dosyada yapilir (gercek ayar klasorune yedek birakilmaz)
    static void ResetForReal()
    {
        string dir = Path.Combine(outDir, "sifirlama");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        Settings.PathOverride = Path.Combine(dir, "settings.ini");   // surec sonuna dek: cikistaki kayit da buraya
        Settings cfg = F<Settings>("settings");
        cfg.ThemeMode = 2;
        cfg.HeatGuard = true;
        cfg.Refresh = 1;
        cfg.Save();
        bool fan = cfg.FanEnabled;
        string old = File.ReadAllText(Settings.PathOverride);
        Call("ResetToDefaults");
        Wait(600);
        Settings now = F<Settings>("settings");
        string[] backups = Directory.GetFiles(dir, "settings.ini.yedek-*");
        Expect("sifirlama: once yedek alinir, eski dosyanin aynisi", backups.Length == 1 && File.ReadAllText(backups[0]) == old,
            "" + backups.Length);
        Expect("sifirlama: profiller ve ayarlar ilk haline doner, yonetici modu kalir",
            now.Custom.Count == 0 && now.ThemeMode == 0 && !now.HeatGuard && now.Refresh == 0 && now.FanEnabled == fan &&
            now.LastProfile == Profile.QuietName && F<ListBox>("lstProfiles").Items.Count == 3,
            now.Custom.Count + " " + now.ThemeMode + " " + now.HeatGuard + " " + now.Refresh + " " + now.LastProfile + " " +
            F<ListBox>("lstProfiles").Items.Count);
        Expect("sifirlama: ekrandaki secimler de ilk halinde", F<SegmentedControl>("segTheme").SelectedIndex == 0 &&
            F<SegmentedControl>("segRefresh").SelectedIndex == 0 && !F<ToggleSwitch>("tgHeat").Checked && !F<ThemedNumber>("numHeatCpu").Enabled,
            F<SegmentedControl>("segTheme").SelectedIndex + " " + F<SegmentedControl>("segRefresh").SelectedIndex);
        Expect("sifirlama: dosyaya yazilir", File.ReadAllText(Settings.PathOverride).Contains("LastProfile=" + Profile.QuietName),
            File.ReadAllText(Settings.PathOverride));
    }

    static int fetched;
    static UpdateResult fakeUpdate = new UpdateResult { State = UpdateState.NoRelease };

    // "Guncellemeleri denetle" satiri: anahtar, arka plan denetimi (sahte) ve her sonucun gorunumu
    static void UpdateRow(Settings cfg)
    {
        ToggleSwitch toggle = F<ToggleSwitch>("tgUpdate");
        Label note = F<Label>("lblUpdate");
        Badge badge = F<Badge>("updateBadge");
        Button download = F<Button>("btnDownload");
        Expect("guncelleme kapaliyken aciklama 'Kapali', rozet yok", !cfg.UpdateCheck && note.Text.StartsWith("Kapalı.") && !badge.Visible && !download.Visible,
            cfg.UpdateCheck + " " + note.Text + " " + badge.Visible);
        cfg.UpdateLast = "";
        int calls = fetched;
        Click(toggle, toggle.Width / 2, toggle.Height / 2);
        Wait(800);
        Expect("guncelleme: acinca bir kez bakar, gunu saklar", cfg.UpdateCheck && fetched == calls + 1 && cfg.UpdateLast == Updates.Day(DateTime.Today),
            cfg.UpdateCheck + " " + (fetched - calls) + " " + cfg.UpdateLast);
        Expect("guncelleme: yayin yokken rozet 'yayin yok'", badge.Visible && badge.Text == "yayın yok" && badge.Kind == BadgeKind.Neutral && note.Text == "Henüz yayın yok.",
            badge.Text + " / " + note.Text);
        Expect("guncelleme satiri (yayin yok) sigar", SettingsProblems().Length == 0, SettingsProblems());
        Call("CheckUpdateIfDue");
        Wait(400);
        Expect("guncelleme: ayni gun ikinci kez bakmaz", fetched == calls + 1, "" + (fetched - calls));
        Call("OnUpdate", new UpdateResult { State = UpdateState.Current }, DateTime.Now);
        Expect("guncelleme: guncel rozeti ve son bakis saati", badge.Text == "güncel" && badge.Kind == BadgeKind.Ok && note.Text.StartsWith("Son bakış bugün "),
            badge.Text + " / " + note.Text);
        Expect("guncelleme satiri (guncel) sigar", SettingsProblems().Length == 0, SettingsProblems());
        Call("OnUpdate", new UpdateResult { State = UpdateState.Failed }, DateTime.Now);
        Expect("guncelleme: bakilamadi", badge.Text == "bakılamadı" && note.Text == "Bağlantı yok; yarın yeniden.", badge.Text + " / " + note.Text);
        Expect("guncelleme satiri (bakilamadi) sigar", SettingsProblems().Length == 0, SettingsProblems());
        string opened = "";
        f.OpenLink = delegate(string url) { opened = url; };
        Call("OnUpdate", new UpdateResult { State = UpdateState.Newer, Version = "0.13.0", Url = "https://github.com/x/releases/tag/v0.13.0" }, DateTime.Now);
        Expect("guncelleme: yeni surum rozeti, Indir ve bir kez bildirim", badge.Text == "0.13.0 çıktı" && badge.Kind == BadgeKind.Warn && download.Visible &&
            F<string>("lastNotice").StartsWith("pcCeiling 0.13.0 çıktı") && F<string>("lastNotice").EndsWith("Neler değiştiğini görmek ve indirmek için tıkla."), badge.Text + " " + download.Visible + " / " + F<string>("lastNotice"));
        Expect("guncelleme satiri (yeni surum) sigar", SettingsProblems().Length == 0, SettingsProblems());
        Click(download, 20, download.Height / 2);
        Expect("guncelleme: Indir yayin sayfasini acar", opened == "https://github.com/x/releases/tag/v0.13.0", opened);
        // Basarisiz bakis gunu harcamaz; saatlik zamanlayici yeniden dener
        fakeUpdate = new UpdateResult { State = UpdateState.Failed };
        cfg.UpdateLast = ""; cfg.UpdateState = "";
        int tries = fetched;
        Call("CheckUpdateIfDue");
        Wait(600);
        Call("CheckUpdateIfDue");
        Wait(600);
        Expect("guncelleme: basarisiz bakis gunu harcamaz, yeniden denenir", fetched >= tries + 2 && cfg.UpdateLast == "" && cfg.UpdateState == "" && badge.Text == "bakılamadı",
            (fetched - tries) + " [" + cfg.UpdateLast + "] [" + cfg.UpdateState + "] " + badge.Text);
        // Basarili sonuc gunu harcar ve dosyaya yazilir; program yeniden acilinca (dosyadan) ayni sonuc gorunur
        fakeUpdate = new UpdateResult { State = UpdateState.Current };
        Call("CheckUpdateIfDue");
        Wait(600);
        Expect("guncelleme: guncel sonuc gunu harcar ve dosyaya yazilir", cfg.UpdateLast == Updates.Day(DateTime.Today) && cfg.UpdateState == "Current" && badge.Text == "güncel" &&
            File.ReadAllText(Settings.FilePathPublic).Contains("UpdateState=Current"), cfg.UpdateLast + " " + cfg.UpdateState + " " + badge.Text);
        tries = fetched;
        SetF("update", new UpdateResult());
        Call("RestoreUpdate");
        Call("ShowUpdate");
        Expect("guncelleme: yeniden acinca 'guncel' rozeti ve son bakis saati dosyadan gelir", badge.Text == "güncel" && badge.Kind == BadgeKind.Ok && note.Text.StartsWith("Son bakış bugün "),
            badge.Text + " / " + note.Text);
        Call("CheckUpdateIfDue");
        Wait(400);
        Expect("guncelleme: yeniden acinca ayni gun bir daha bakmaz", fetched == tries, "" + (fetched - tries));
        // Kayitli yeni surum acilista gorunur ve tepside bir kez haber verilir
        cfg.UpdateState = "Newer"; cfg.UpdateVersion = "9.0.0"; cfg.UpdateUrl = "https://github.com/x/releases/tag/v9.0.0"; cfg.UpdateAt = "2026-12-15 10:00"; cfg.UpdateNotified = "";
        SetF("lastNotice", "");
        SetF("update", new UpdateResult());
        Call("RestoreUpdate");
        Call("ShowUpdate");
        Call("NotifyUpdateIfNew");
        Expect("guncelleme: kayitli yeni surum acilista '9.0.0 cikti' ve Indir gosterir, bir kez haber verir", badge.Text == "9.0.0 çıktı" && download.Visible &&
            F<string>("lastNotice").StartsWith("pcCeiling 9.0.0 çıktı") && cfg.UpdateNotified == "9.0.0", badge.Text + " " + download.Visible + " / " + F<string>("lastNotice") + " / " + cfg.UpdateNotified);
        Expect("guncelleme satiri (kayitli yeni surum) sigar", SettingsProblems().Length == 0, SettingsProblems());
        SetF("lastNotice", "");
        Call("NotifyUpdateIfNew");
        Expect("guncelleme: ayni surum ikinci kez haber vermez", F<string>("lastNotice") == "", F<string>("lastNotice"));
        fakeUpdate = new UpdateResult { State = UpdateState.NoRelease };
        Click(toggle, toggle.Width / 2, toggle.Height / 2);
        Expect("guncelleme: kapatinca rozet ve Indir kalkar", !cfg.UpdateCheck && !badge.Visible && !download.Visible && note.Text.StartsWith("Kapalı."),
            cfg.UpdateCheck + " " + badge.Visible + " " + note.Text);
    }

    // Genis duzende ozet seridinin profil kutusu: ad kutuda, sinirlar altinda; liste iki satirli ve kutudan genis acilabilir
    static void ProfileList(SummaryStrip strip)
    {
        Settings s = F<Settings>("settings");
        ThemedCombo box = strip.Profile;
        box.SelectedIndex = ProfileIndex("Deneme");
        Wait(1200);
        Profile sel = (Profile)box.SelectedItem;
        Expect("Wide: profilin sinirlari kutunun altinda yazar", strip.ProfileLimit.Visible && !box.InlineSub &&
            sel.Summary().Length > 0 && strip.ProfileLimit.Text == sel.Summary() && strip.ProfileLimit.Top >= box.Bottom &&
            strip.ProfileLimit.Bottom <= strip.ProfileLimit.Parent.Height,
            strip.ProfileLimit.Visible + " '" + strip.ProfileLimit.Text + "' " + strip.ProfileLimit.Bounds + " / " + box.Bounds);
        int nameWidth = TextRenderer.MeasureText(box.Text, box.Font).Width;
        Expect("Wide: profil adi kutuya sigiyor", box.Text == "Deneme" && nameWidth <= box.Width - 40, box.Text + " " + nameWidth + " / " + box.Width);
        box.SelectedIndex = ProfileIndex(Profile.FullName);
        Wait(1200);
        Expect("Full Speed seciliyken alt satir 'sinir yok'", box.Text == Profile.FullName && strip.ProfileLimit.Text == BadgeText.NoLimit,
            box.Text + " | " + strip.ProfileLimit.Text);

        Profile longOne = new Profile { Name = "Uzun adli deneme profili sessiz gece isi", Cpu = new CpuSide(2400), GpuMode = -1 };
        s.Custom.Add(longOne);
        System.Reflection.MethodInfo build = typeof(MainForm).GetMethod("BuildProfiles", P);
        build.Invoke(f, null);
        Wait(500);
        IntPtr handle = box.Handle;
        Click(box, box.Width - 15, box.Height / 2);   // ilk acilis gercek tiklamayla
        Wait(500);
        Expect("ilk tikta liste acilir ve acik kalir (kutu yeniden kurulmaz)", box.DroppedDown && box.Handle == handle,
            box.DroppedDown + " " + (box.Handle == handle));
        int listWidth = box.DropDownWidth, row = box.GetItemHeight(0), closed = box.Height;
        int listHeight = DropListHeight(box), shown = Math.Min(box.Items.Count, box.MaxDropDownItems);
        box.DroppedDown = false;
        Wait(300);
        Expect("uzun adda liste kutudan genis acilir, en cok 380", longOne.Name.Length == 40 && listWidth > box.Width && listWidth <= 380,
            listWidth + " / kutu " + box.Width);
        Expect("liste satiri iki satirlik (40), kapali kutunun boyu degismez", row == 40 && closed == F<ComboBox>("cmbMode").Height,
            row + " " + closed + " / " + F<ComboBox>("cmbMode").Height);
        Expect("acik liste satirlarin hepsini gosterir", shown >= 3 && listHeight >= shown * 40, listHeight + " px / " + shown + " satir");
        // 8'den cok profilde kaydirma cubugu cikar: en uzun ad yine tam sigmali
        List<Profile> filler = new List<Profile>();
        for (int n = 1; n <= 4; n++) filler.Add(new Profile { Name = "Dolgu " + n, GpuMode = -1 });
        s.Custom.AddRange(filler);
        build.Invoke(f, null);
        Wait(500);
        box.DroppedDown = true;
        Wait(500);
        int need;
        using (Font bold = new Font(box.Font, FontStyle.Bold))
            need = TextRenderer.MeasureText(longOne.Name, bold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        int room = box.DropDownWidth - 2 - SystemInformation.VerticalScrollBarWidth - 16;   // kenar, cubuk, satir ic boslugu
        Expect("kaydirma cubugu cikinca da uzun ad sigar", box.Items.Count > box.MaxDropDownItems && room >= need,
            box.Items.Count + " satir, yer " + room + " / ad " + need);
        box.DroppedDown = false;
        Wait(300);
        foreach (Profile q in filler) s.Custom.Remove(q);
        s.Custom.Remove(longOne);
        build.Invoke(f, null);
        box.SelectedIndex = ProfileIndex("Deneme");
        Wait(1200);
    }

    static void Run()
    {
        Wait(1500);
        // Uc sayfa: pencere boyu ve yeri hic degismez, kartlar ortak izgarada
        Rectangle area = Screen.FromControl(f).WorkingArea;
        LayoutMode cols = F<LayoutMode>("mode");
        Rectangle first = f.Bounds;
        string moved = "";
        ExpectGrid("limitPanel", cols, PageKind.Limit);
        foreach (string pageName in new string[] { "Monitor", "Settings", "Limit", "Settings", "Monitor", "Limit" })
        {
            Go(pageName);
            Wait(900);
            if (f.Bounds != first) moved += " " + pageName + " " + f.Bounds;
            if (pageName == "Monitor") ExpectGrid("monitorPage", cols, PageKind.Monitor);
            if (pageName == "Settings") ExpectGrid("settingsPage", cols, PageKind.Settings);
            Expect(pageName + ": grafik zamanlayicisi yalniz Hiz sinirinda", AnimOn() == (pageName == "Limit"), "" + AnimOn());
            Shot("drive-" + pageName.ToLower() + ".png");
        }
        Expect("sekme gezinirken pencere boyu ve yeri degismez", moved.Length == 0, first + " ->" + moved);
        Size size = PageGrid.SizeFor(cols);
        // Kisa ekranda (calisma alani boyu yetmeyen, orn. 1366x768) Wide pencere kisalir ve kaydirilir (ModeFor, 2026-12-10):
        // o zaman tasarim boyu degil, uc panelin birbiriyle ayni boyda olmasi beklenir.
        Size lim = F<Panel>("limitPanel").Size;
        bool shortScreen = area.Height < size.Height + (f.Height - f.ClientSize.Height);
        Expect("uc sayfa paneli ayni boyda", F<Panel>("monitorPage").Size == lim && F<Panel>("settingsPage").Size == lim && (shortScreen || lim == size),
            lim + " " + F<Panel>("monitorPage").Size + " " + F<Panel>("settingsPage").Size + (shortScreen ? " (kisa ekran)" : ""));
        Expect("pencere ekrana sigar", area.Contains(f.Bounds), f.Bounds + " / " + area);

        // Sekme anahtarina gercek tiklama sayfayi degistirir
        SegmentedControl tabs = F<SegmentedControl>("tabs");
        Click(tabs, tabs.Width * 5 / 6, 18);
        Expect("sekme anahtarina tik: Ayarlar", F<object>("page").ToString() == "Settings" && F<Panel>("settingsPage").Visible,
            F<object>("page").ToString());
        Click(tabs, tabs.Width / 6, 18);
        Expect("sekme anahtarina tik: Hiz siniri", F<object>("page").ToString() == "Limit" && F<Panel>("limitPanel").Visible,
            F<object>("page").ToString());

        // Ayarlar sayfasi: yedi kart, anahtar gercek tiklamayla donuyor, surum notlari penceresi acilip Esc ile kapaniyor
        Go("Settings");
        Wait(600);
        int cardsShown = 0;
        foreach (Control c in F<Panel>("settingsPage").Controls) if (c is Card && c.Visible) cardsShown++;
        Expect("Ayarlar: yedi kart gorunur", cardsShown == 7, "" + cardsShown);
        Expect("Ayarlar: yazi kesik ya da binen oge yok", SettingsProblems().Length == 0, SettingsProblems());
        Expect("Ayarlar: Hakkinda'da surumun altinda kategori satiri", All(F<Panel>("settingsPage")).Exists(c => c is Label && c.Visible && c.Text == AppInfo.Tagline), "etiket yok");
        ToggleSwitch closeSwitch = F<ToggleSwitch>("chkCloseToTray");
        Settings cfg = F<Settings>("settings");
        bool closeBefore = cfg.CloseToTray;
        Click(closeSwitch, closeSwitch.Width / 2, closeSwitch.Height / 2);
        Expect("Ayarlar: anahtara tik ayari cevirir", cfg.CloseToTray == !closeBefore && closeSwitch.Checked == !closeBefore,
            closeBefore + " -> " + cfg.CloseToTray + " / " + closeSwitch.Checked);
        Click(closeSwitch, closeSwitch.Width / 2, closeSwitch.Height / 2);
        Expect("Ayarlar: ikinci tik geri cevirir", cfg.CloseToTray == closeBefore, "" + cfg.CloseToTray);

        // Tema seciciye gercek tiklama: Koyu, Acik, sonra Otomatik'e donulur
        SegmentedControl themeSeg = F<SegmentedControl>("segTheme");
        Click(themeSeg, themeSeg.Width * 5 / 6, 15);
        Expect("Ayarlar: Koyu secilince tema koyu", cfg.ThemeMode == 2 && Theme.Dark, cfg.ThemeMode + " / " + Theme.Dark);
        Click(themeSeg, themeSeg.Width / 2, 15);
        Expect("Ayarlar: Acik secilince tema acik", cfg.ThemeMode == 1 && !Theme.Dark, cfg.ThemeMode + " / " + Theme.Dark);
        Click(themeSeg, themeSeg.Width / 6, 15);
        Expect("Ayarlar: Otomatik secilince Windows'u izler", cfg.ThemeMode == 0 && Theme.Dark == Theme.SystemPrefersDark(),
            cfg.ThemeMode + " / " + Theme.Dark);

        // Dil seciciye gercek tiklama: calisan dilden farkli secim "yeniden acilinca" rozetini ve "Simdi yeniden ac" dugmesini getirir
        SegmentedControl langSeg = F<SegmentedControl>("segLang");
        Badge langBadge = F<Badge>("langBadge");
        Button restartBtn = F<Button>("btnRestart");
        Label langNote = F<Label>("lblLangNote");
        bool winTr = Lang.WindowsIsTurkish();
        Expect("Ayarlar: Dil satiri var, rozet ve yeniden ac dugmesi baslangicta yok (Turkce calisiyor)",
            langSeg != null && cfg.Language == 0 && (winTr ? !langBadge.Visible && !restartBtn.Visible : langBadge.Visible && restartBtn.Visible),
            cfg.Language + " " + langBadge.Visible + " " + restartBtn.Visible);
        Click(langSeg, langSeg.Width * 5 / 6, 15);
        string langIni = File.Exists(Settings.FilePathPublic) ? File.ReadAllText(Settings.FilePathPublic) : "";
        Expect("Ayarlar: English secilince ayar dosyasina Language=2 yazilir", cfg.Language == 2 && langIni.Contains("Language=2"), cfg.Language + "");
        Expect("Ayarlar: English secilince 'yeniden acilinca' rozeti ve 'Simdi yeniden ac' gorunur, aciklama gizlenir",
            langBadge.Visible && restartBtn.Visible && !langNote.Visible, langBadge.Visible + " " + restartBtn.Visible + " " + langNote.Visible);
        Expect("Ayarlar: yeniden ac durumunda yazi kesik ya da binen oge yok", SettingsProblems().Length == 0, SettingsProblems());
        Click(langSeg, langSeg.Width / 2, 15);
        Expect("Ayarlar: Turkce secilince rozet kalkar, aciklama 'Windows dilinden bagimsiz'",
            cfg.Language == 1 && !langBadge.Visible && !restartBtn.Visible && langNote.Visible && langNote.Text == "Windows dilinden bağımsız.",
            cfg.Language + " " + langNote.Text);
        Click(langSeg, langSeg.Width / 6, 15);
        Expect("Ayarlar: Otomatik secilince Windows diline gore (Turkce Windows'ta rozet yok)",
            cfg.Language == 0 && (winTr ? !langBadge.Visible && langNote.Text.StartsWith("Otomatik: Windows dili") : langBadge.Visible),
            cfg.Language + " " + langBadge.Visible + " " + langNote.Text);
        Expect("Ayarlar: dil satiri yazisi kesik degil", SettingsProblems().Length == 0, SettingsProblems());

        SettingsNewRows(cfg);

        Button notesLink = FindButton(F<Panel>("settingsPage"), "Sürüm notları");
        NotePillView notesPill = F<NotePillView>("notesPill");
        Settings notesCfg = F<Settings>("settings");
        notesCfg.NotesSeen = "0.0.1";   // eski kurulum gibi: bu surumun notlari henuz gorulmedi
        Call("UpdateNotesPill");
        Expect("Ayarlar: gorulmemis surum notu icin 'yeni' hapi Surum notlari yaninda", notesPill != null && notesPill.Visible && notesLink != null && notesPill.Right <= notesLink.Right, notesPill == null ? "yok" : notesPill.Bounds.ToString());
        bool notesOpened = false;
        string notesInfo = "";
        Timer notesTimer = new Timer();
        notesTimer.Interval = 700;
        notesTimer.Tick += delegate
        {
            foreach (Form d in Application.OpenForms)
            {
                if (d == f || d.Text != "Sürüm notları") continue;
                notesTimer.Stop();
                notesOpened = true;
                notesInfo = d.ClientSize.ToString();
                PostMessage(d.Handle, 0x100, (IntPtr)(int)Keys.Escape, (IntPtr)1);
                return;
            }
        };
        notesTimer.Start();
        Expect("Ayarlar: Surum notlari dugmesi var", notesLink != null, "yok");
        Click(notesLink, notesLink.Width / 2, notesLink.Height / 2);
        Wait(500);
        notesTimer.Stop();
        bool notesStillOpen = false;
        foreach (Form d in Application.OpenForms) if (d != f && d.Text == "Sürüm notları") notesStillOpen = true;
        Expect("Surum notlari dugmesi pencereyi acar (700 genislik)", notesOpened && notesInfo.StartsWith("{Width=700,"), notesInfo);
        Expect("Esc surum notlari penceresini kapatir", notesOpened && !notesStillOpen, "acik: " + notesStillOpen);
        Expect("Surum notlari acilinca 'yeni' hapi kalkar", !notesPill.Visible, notesPill.Visible + "");
        string notesIni = File.Exists(Settings.FilePathPublic) ? File.ReadAllText(Settings.FilePathPublic) : "";
        Expect("Surum notlari acilinca ayar dosyasina bugunku surum yazilir", notesCfg.NotesSeen == Application.ProductVersion && notesIni.Contains("NotesSeen=" + Application.ProductVersion), notesCfg.NotesSeen);
        NotesWindowChecks();
        f.Activate();   // modal pencere kapaninca on plan bazen baska yere gider; sonraki gercek tiklamalar icin geri al
        Go("Limit");
        Wait(300);

        // Duzen degisince o duzende son acilan sayfa gelir (denemede duzen zorlanir)
        MethodInfo relayout = typeof(MainForm).GetMethod("Relayout", P);
        Go("Monitor");
        SetF("forcedMode", 1); relayout.Invoke(f, null); Wait(600);
        Expect("duzen Tall olunca pencere Tall boyda", F<LayoutMode>("mode") == LayoutMode.Tall &&
            F<Panel>("limitPanel").Size.Height >= 0 && f.ClientSize.Width >= PageGrid.SizeFor(LayoutMode.Tall).Width,
            F<LayoutMode>("mode") + " " + f.ClientSize);
        ExpectGrid("monitorPage", LayoutMode.Tall, PageKind.Monitor);
        Go("Settings");
        Wait(300);
        ExpectGrid("settingsPage", LayoutMode.Tall, PageKind.Settings);
        Expect("Ayarlar (uzun): yazi kesik ya da binen oge yok", SettingsProblems().Length == 0, SettingsProblems());
        SetF("forcedMode", 0); relayout.Invoke(f, null); Wait(600);
        Expect("Tall -> Wide: Wide'in son sayfasi (Izleyici) geri gelir", F<object>("page").ToString() == "Monitor",
            F<object>("page").ToString());
        SetF("forcedMode", 1); relayout.Invoke(f, null); Wait(600);
        Expect("Wide -> Tall: Tall'un son sayfasi (Ayarlar) geri gelir", F<object>("page").ToString() == "Settings",
            F<object>("page").ToString());
        SetF("forcedMode", cols == LayoutMode.Wide ? 0 : 1); relayout.Invoke(f, null); Wait(600);
        Go("Limit");
        Wait(300);
        NowList now = F<NowList>("nowList");
        NowRow gpuRow = NowRowOf("Ekran kartı");
        Expect("Su an karti 4 satir (NVIDIA var)", now.RowCount == 4 && gpuRow != null && now.Rows[0].Title == "Prizde",
            now.RowCount + " satir");
        Expect("Su an kartinda yazilar sigiyor", now.Overflow().Length == 0, now.Overflow());
        Expect("ekran karti satirinda anlik guc var", gpuRow.Sub.StartsWith("şu an"), gpuRow.Sub + " / " + gpuRow.Value);
        SegmentedControl seg = F<SegmentedControl>("segGpu");
        TrackBar bar = F<TrackBar>("gpuSlider");
        ComboBox prof = F<ComboBox>("cmbProfile");
        Settings s = F<Settings>("settings");

        Expect("acilista sinir yok", s.GpuMode == 0 && T("lblGpuValue") == "Sınırsız", s.GpuMode + " " + T("lblGpuValue"));
        Expect("acilista profil Agresif", prof.Text == "Agresif", prof.Text);
        Expect("uygulama adi: pencere basligi pcCeiling", f.Text.StartsWith("pcCeiling"), f.Text);
        Expect("uygulama adi: Hakkinda satirinda pcCeiling", All(f).Exists(c => c is Label && c.Text == "pcCeiling"), "etiket yok");

        Click(seg, seg.Width * 3 / 4, 10);
        Expect("saga tik: frekans parcasi", T("lblGpuCaption") == "Frekans tavanı" && T("lblGpuValueSub").StartsWith("en yüksek"),
            T("lblGpuCaption") + " / " + T("lblGpuValueSub"));
        Expect("not satiri frekans parcasinda gizli", !F<Label>("lblGpuNote").Visible, "" + F<Label>("lblGpuNote").Visible);

        writes.Clear();   // bastan: arayuz takilirsa yazma tus dizisi bitmeden de olabilir
        Key(bar, Keys.Home, 1);
        Key(bar, Keys.Right, 80);   // 300 + 80*15 = 1500 MHz
        Expect("ok tuslariyla 1,50 GHz", s.GpuMode == 2 && s.GpuMhz == 1500 && T("lblGpuValue").Contains("1,50"),
            s.GpuMode + " " + s.GpuMhz + " " + T("lblGpuValue"));
        Wait(900);
        Expect("yarim saniye sonra tavan yazilir", writes.Count > 0 && writes[writes.Count - 1] == 1500, Writes());
        Expect("durum: tavan uygulaniyor", T("lblGpuStatus") == "Frekans tavanı uygulanıyor" && T("lblGpuDetail") == "en fazla 1500 MHz",
            T("lblGpuStatus") + " / " + T("lblGpuDetail"));
        writes.Clear();
        typeof(MainForm).GetMethod("OnPower", P).Invoke(f, new object[] { Microsoft.Win32.PowerModes.Resume });
        Wait(5800);
        Expect("uyanista ekran karti tavani yeniden yazilir", writes.Count == 1 && writes[0] == 1500, Writes());
        Expect("Su an karti: GPU frekans tavani", NowRowOf("Ekran kartı").Value == "1500 MHz tavan", NowRowOf("Ekran kartı").Value);
        Expect("ekran kartini serbest sayan profil, ekran karti sinirlaninca secili kalir ve 'degisti' olur",
            prof.Text == "Agresif" && F<ProfileKind>("profileKind") == ProfileKind.Edited, prof.Text + " " + F<ProfileKind>("profileKind"));
        Shot("drive-clock.png");

        // kaydirici: cubuga tiklaninca deger oraya atlar (yerel TrackBar yalniz sayfa sayfa giderdi)
        Expect("kaydirici ve acilir kutular ortak bilesen", bar is ThemedSlider && prof is ThemedCombo && F<ComboBox>("cmbMode") is ThemedCombo,
            bar.GetType().Name + " " + prof.GetType().Name);
        int sliderBefore = bar.Value;
        Click(bar, bar.Width / 4, bar.Height / 2);
        double want = bar.Minimum + (bar.Maximum - bar.Minimum) * 0.25;
        Expect("kaydirici: cubuga tik degeri atlatir", Math.Abs(bar.Value - want) <= (bar.Maximum - bar.Minimum) * 0.06 && bar.Value != sliderBefore,
            sliderBefore + " -> " + bar.Value + " (beklenen ~" + (int)want + ")");

        // Gelismis bolumu kapali baslar, gercek tikla acilir
        Button adv = F<Button>("btnAdv");
        Expect("Gelismis kapali baslar", !F<Panel>("pnlAdv").Visible, "" + F<Panel>("pnlAdv").Visible);
        Click(adv, adv.Width - 30, adv.Height / 2);
        Expect("Gelismis tik acar", F<Panel>("pnlAdv").Visible && adv.Text == "Gelişmiş ⌄", F<Panel>("pnlAdv").Visible + " " + adv.Text);
        ExpectGrid("limitPanel", F<LayoutMode>("mode"), PageKind.Limit);
        // sayi kutulari: tek ortak sinif, acilir kutuyla ayni boy, oklara gercek tikla artar/azalir
        ThemedNumber mult = F<ThemedNumber>("multiplier"), pctB = F<ThemedNumber>("pctBox");
        Expect("sayi kutulari ortak bilesen", mult != null && pctB != null,
            (mult == null ? "yok" : "var") + " / " + (pctB == null ? "yok" : "var"));
        Expect("sayi kutusu acilir kutuyla ayni boyda", mult.Height == F<ComboBox>("cmbMode").Height && pctB.Height == mult.Height,
            mult.Height + " / " + F<ComboBox>("cmbMode").Height);
        SetF("syncing", true);
        int m00 = (int)mult.Value, pc00 = (int)pctB.Value;
        mult.Value = (mult.Minimum + mult.Maximum) / 2;   // uc degerde ok tiki bir sey degistirmez
        pctB.Value = 50;
        SetF("syncing", false);
        int m0 = (int)mult.Value;
        Click(mult, mult.Width - 8, 5);
        Expect("sayi kutusu: ust oka tik artirir", (int)mult.Value == m0 + 1, m0 + " -> " + mult.Value);
        Click(mult, mult.Width - 8, mult.Height - 5);
        Click(mult, mult.Width - 8, mult.Height - 5);
        Expect("sayi kutusu: alt oka tik azaltir", (int)mult.Value == m0 - 1, m0 + " -> " + mult.Value);
        TextBox multEdit = null;
        foreach (Control ch in mult.Controls) if (ch is TextBox) multEdit = (TextBox)ch;
        Expect("sayi kutusu: yazi alani dikey ortada, oklara tasmaz",
            multEdit.Top + multEdit.Height / 2 >= mult.Height / 2 - 2 && multEdit.Top + multEdit.Height / 2 <= mult.Height / 2 + 2
            && multEdit.Right <= mult.Width - ThemedNumber.SpinWidth,
            multEdit.Bounds + " / kutu " + mult.Size);
        Key(multEdit, Keys.Up, 2);
        Expect("sayi kutusu: yukari ok tusu artirir", (int)mult.Value == m0 + 1, m0 + " -> " + mult.Value);
        SetF("syncing", true);
        pctB.Value = 50;   // carpan denemeleri karti plandaki yuzdeye esitledi
        SetF("syncing", false);
        int pc0 = (int)pctB.Value;
        Click(pctB, pctB.Width - 8, 5);
        Expect("yuzde kutusu: ust oka tik artirir", (int)pctB.Value == pc0 + 1, pc0 + " -> " + pctB.Value);
        // bekleyen uygulamayi iptal et, kart sahte plana donsun
        System.Windows.Forms.Timer at = F<System.Windows.Forms.Timer>("applyTimer");
        SetF("syncing", true);
        mult.Value = m00;
        pctB.Value = pc00;
        SetF("syncing", false);
        if (at != null) at.Stop();
        FakePlan.Cap[0] = FakePlan.Cap[1] = 0;   // sure dolduysa sahte plana yazilmis olabilir
        FakePlan.Percent[0] = FakePlan.Percent[1] = 100;
        Refresh();
        Click(adv, adv.Width - 30, adv.Height / 2);
        Expect("Gelismis ikinci tik kapatir", !F<Panel>("pnlAdv").Visible, "" + F<Panel>("pnlAdv").Visible);

        writes.Clear();
        Key(bar, Keys.End, 1);
        Wait(900);
        Expect("en saga cekince sinirsiz", s.GpuMode == 0 && Writes() == "0" && T("lblGpuValue") == "Sınırsız",
            s.GpuMode + " " + Writes() + " " + T("lblGpuValue"));

        Click(seg, 20, 10);
        Wait(900);
        Expect("sol tik: guc parcasi, hic secilmediyse sinirsiz", s.GpuMode == 0 && T("lblGpuCaption") == "En fazla",
            s.GpuMode + " " + T("lblGpuCaption"));
        int limit = F<int>("gpuLimit");
        Key(bar, Keys.Home, 1);
        Expect("en sol 20 W", s.GpuWatt == 20 && s.GpuMode == 1, s.GpuWatt + " W");
        Key(bar, Keys.Right, 8);
        Wait(900);
        Expect("5 W adim: 60 W", s.GpuWatt == 60 && T("lblGpuValue") == "60 W", s.GpuWatt + " " + T("lblGpuValue"));
        Expect("en sag HP siniri", bar.Maximum * 5 <= limit && bar.Maximum * 5 > limit - 5, bar.Maximum * 5 + " / " + limit);
        Expect("bostayken hedefin altinda", T("lblGpuStatus") == "Hedefin altında", T("lblGpuStatus") + " " + T("lblGpuNow"));
        Wait(3500);
        Expect("guc grafigine ornek girer", GraphSamples() >= 2, "" + GraphSamples());
        Expect("guc grafiginde hedef cizgisi 60 W", RefLine() == 60, "" + RefLine());
        ExpectGrid("limitPanel", cols, PageKind.Limit);   // guc hedefi yazilari da sigar
        Expect("guc hedefi calisirken NVML acik", F<bool>("gpuHeld"), "" + F<bool>("gpuHeld"));

        Key(seg, Keys.Right, 1);
        Wait(900);
        Expect("secicide sag ok: onceki frekans degeri yoksa sinirsiz", seg.SelectedIndex == 1 && s.GpuMode == 0, seg.SelectedIndex + " " + s.GpuMode);
        Key(seg, Keys.Left, 1);
        Wait(900);
        Expect("secicide sol ok: 60 W geri uygulanir", s.GpuMode == 1 && s.GpuWatt == 60, s.GpuMode + " " + s.GpuWatt);

        // sayfadan cikinca guc hedefi surer
        Go("Settings");
        int samples = GraphSamples();
        Wait(2500);
        Expect("ayarlar sayfasinda guc hedefi surer", F<bool>("gpuHeld"), "" + F<bool>("gpuHeld"));
        Expect("sayfa disindayken de grafik ornek toplar", GraphSamples() > samples, samples + " -> " + GraphSamples());
        Go("Limit");
        Wait(500);

        Button clear = null;
        foreach (Control c in bar.Parent.Controls) if (c is Button) clear = (Button)c;
        writes.Clear();
        int clicks = 0;
        clear.Click += delegate { clicks++; };
        Expect("Sinirsiz dugmesi tiklanabilir", clear.Enabled && clear.Visible && clear.IsHandleCreated,
            clear.Enabled + " " + clear.Visible + " " + clear.Bounds + " " + clear.Parent.Bounds + " on plan: " +
            (GetForegroundWindow() == f.Handle) + " yakalama: " + GetCapture() + " odak: " + (Control.FromHandle(GetFocus())));
        Click(clear, 20, 10);
        Wait(300);
        Expect("Sinirsiz dugmesine tik ulasti", clicks == 1, "tik " + clicks);
        Expect("Siniri kaldir kilidi sifirlar", s.GpuMode == 0 && Writes() == "0" && T("lblGpuStatus") == "Sınır yok",
            s.GpuMode + " " + Writes() + " " + T("lblGpuStatus"));
        Expect("hedef degeri hatirlanir", s.GpuWatt == 60, "" + s.GpuWatt);
        Expect("sinir kalkinca hedef cizgisi kalkar", RefLine() == -1, "" + RefLine());

        Go("Settings");
        Wait(1500);
        Expect("sinir yokken sayfadan cikinca NVML kapanir", !F<bool>("gpuHeld"), "" + F<bool>("gpuHeld"));
        Go("Limit");
        Wait(500);

        // Yeni profil: listenin son satiri "+ Yeni profil" (gercek tiklama) ve pencere
        Key(bar, Keys.Home, 1);
        Key(bar, Keys.Right, 6);   // 50 W
        ListBox lst = F<ListBox>("lstProfiles");
        Expect("listenin son satiri '+ Yeni profil' ve profil degil", lst.Items.Count > 1 &&
            lst.Items[lst.Items.Count - 1] == (object)F<Profile>("addItem") && !F<List<Profile>>("profiles").Contains(F<Profile>("addItem")),
            lst.Items.Count + " satir");
        Timer dialog = new Timer();
        dialog.Interval = 800;
        dialog.Tick += delegate
        {
            foreach (Form d in Application.OpenForms)
            {
                if (d == f || d.Text != "Yeni profil") continue;
                dialog.Stop();
                if (goruntu) using (Bitmap b = new Bitmap(d.Width, d.Height))
                {
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        IntPtr dc = g.GetHdc();
                        PrintWindow(d.Handle, dc, 2);
                        g.ReleaseHdc(dc);
                    }
                    b.Save(Path.Combine(outDir, "drive-dialog.png"));
                }
                int rowTitles = 0;
                Button okBtn = null;
                TextBox nameBox = null;
                Label hintLabel = null;
                foreach (Control c in d.Controls)
                {
                    if (c.Text == "İşlemci" || c.Text == "Ekran kartı") rowTitles++;
                    if (c is Button && c.Text == "Ekle") okBtn = (Button)c;
                    if (c is TextBox) nameBox = (TextBox)c;
                    if (c.Name == "hint") hintLabel = (Label)c;
                }
                Expect("Yeni profil penceresi: Islemci ve Ekran karti satirlari", rowTitles == 2 && okBtn != null && nameBox != null, rowTitles + " satir");
                Expect("Yeni profil penceresi: ad bos iken Ekle kapali", !okBtn.Enabled, "" + okBtn.Enabled);
                nameBox.Text = Profile.FullName.ToLower();
                Expect("Yeni profil penceresi: Full adi yazilinca Ekle kapali", !okBtn.Enabled, "" + okBtn.Enabled);
                nameBox.Text = "sessiz";
                Expect("Yeni profil penceresi: var olan ad yazilinca Ekle kapali, ipucu yazar", !okBtn.Enabled &&
                    hintLabel != null && hintLabel.Text.StartsWith("Bu adda profil var"), okBtn.Enabled + " | " + (hintLabel == null ? "yok" : hintLabel.Text));
                nameBox.Text = "Deneme";
                Expect("Yeni profil penceresi: yeni adda Ekle acik", okBtn.Enabled, "" + okBtn.Enabled);
                Click(okBtn, 20, 10);
                if (d.Visible) okBtn.PerformClick();
                return;
            }
        };
        dialog.Start();
        ClickProfile(lst.Items.Count - 1);
        Wait(500);
        Profile saved = s.Custom.Find(p => p.Name == "Deneme");
        Expect("eklenen profil ekran karti ayarini tasir", saved != null && saved.GpuMode == 1 && saved.GpuValue == 50,
            saved == null ? "yok" : saved.ToLine());
        SummaryStrip top = F<MonitorPanel>("monitorPage").Strip;
        ProfileBar pbar = F<ProfileBar>("profileBar");
        Expect("profil kutusunda yeni ad, altinda GPU eki", prof.Text == "Deneme" && top.ProfileLimit.Text.EndsWith("GPU 50 W"),
            prof.Text + " | " + top.ProfileLimit.Text);
        Expect("eklenen profil secili ve degismemis: serit kapali", F<ProfileKind>("profileKind") == ProfileKind.Active && !pbar.Visible &&
            lst.SelectedItem == (object)saved, F<ProfileKind>("profileKind") + " " + pbar.Visible);

        // Degisiklik: profil secili kalir ve "degisti" olur; pencere acilmaz, listeye satir eklenmez
        int itemsBefore = lst.Items.Count, formsBefore = Application.OpenForms.Count;
        Key(bar, Keys.Right, 1);
        Wait(900);
        Profile live = F<Profile>("liveItem");
        Expect("GPU'lu profilde degisiklik profili secili birakir ve 'degisti' der", prof.Text == "Deneme" &&
            F<ProfileKind>("profileKind") == ProfileKind.Edited && top.ProfileLead.Text == BadgeText.Edited, prof.Text + " " + F<ProfileKind>("profileKind"));
        Expect("degisince pencere acilmaz, listeye satir eklenmez", Application.OpenForms.Count == formsBefore && lst.Items.Count == itemsBefore,
            Application.OpenForms.Count + "/" + formsBefore + " " + lst.Items.Count + "/" + itemsBefore);
        Expect("degismis ayarda serit alt satiri guncel ayari yazar", top.ProfileLimit.Text == "· " + live.Summary() &&
            top.ProfileLimit.Text.Contains("GPU 55 W"), top.ProfileLimit.Text + " / " + live.Summary());
        Expect("degismis profil listede secili, Sil gorunur", lst.SelectedItem == (object)saved && F<Button>("btnDelete").Visible,
            lst.SelectedIndex + " / " + lst.SelectedItem);
        Button revert = F<Button>("btnRevert"), saveBtn = F<Button>("btnSaveProfile"), newBtn = F<Button>("btnNewProfile");
        Expect("serit acilir: '<ad> degisti', Geri al ve Kaydet var, Yeni profil yok", pbar.Visible && pbar.Title == "Deneme değişti" &&
            revert.Visible && saveBtn.Visible && !newBtn.Visible, pbar.Visible + " " + pbar.Title + " " + revert.Visible + saveBtn.Visible + newBtn.Visible);
        Expect("serit listenin altinda, binmez; serit acikken tek ana dugme seritte", pbar.Top >= lst.Bottom && pbar.Bottom <= F<Button>("btnUp").Top &&
            lst.Bottom <= pbar.Top && saveBtn.Right <= pbar.Width, lst.Bounds + " " + pbar.Bounds);
        ExpectGrid("limitPanel", F<LayoutMode>("mode"), PageKind.Limit);
        Expect("alt yazi her zaman tiklayinca uygulanir", T("lblProfSub") == "tıklayınca uygulanır", T("lblProfSub"));
        ToolStripMenuItem editedTray = null;
        foreach (ToolStripItem it in F<ContextMenuStrip>("trayMenu").Items)
            if (it.Tag == (object)saved) editedTray = it as ToolStripMenuItem;
        Expect("tepsi menusunde degismis profil '<ad> · degisti' der, ozet canli ayar", editedTray != null && editedTray.Text == "Deneme · değişti" &&
            editedTray.ShortcutKeyDisplayString == live.Summary(), editedTray == null ? "yok" : editedTray.Text + " | " + editedTray.ShortcutKeyDisplayString);

        // Kaydet: pencere acmadan profilin ustune yazar
        Click(saveBtn, 20, 10);
        Wait(500);
        Expect("Kaydet pencere acmaz, profil yeni degeri saklar, serit kapanir", Application.OpenForms.Count == formsBefore && saved.GpuValue == 55 &&
            F<ProfileKind>("profileKind") == ProfileKind.Active && !pbar.Visible, Application.OpenForms.Count + " " + saved.GpuValue + " " + pbar.Visible);
        Expect("Kaydet ayar dosyasina yazar", Settings.Load().Custom.Find(p => p.Name == "Deneme").GpuValue == 55 && !Settings.Load().ProfileEdited,
            "dosya: " + Settings.Load().Custom.Find(p => p.Name == "Deneme").GpuValue);
        Key(bar, Keys.Left, 1);   // 50 W: yeniden degisir, yine Kaydet
        Wait(900);
        Click(saveBtn, 20, 10);
        Wait(500);
        Expect("ikinci Kaydet de profili gunceller", saved.GpuValue == 50 && F<ProfileKind>("profileKind") == ProfileKind.Active, "" + saved.GpuValue);

        // Geri al: profilin kayitli degerleri yeniden uygulanir
        Key(bar, Keys.Right, 1);
        Wait(900);
        Expect("degisince ayar dosyasi 'degisti' diye isaretlenir", Settings.Load().ProfileEdited, "" + Settings.Load().ProfileEdited);
        Click(revert, 20, 10);
        Wait(900);
        Expect("Geri al kayitli degeri geri getirir, serit kapanir", s.GpuMode == 1 && s.GpuWatt == 50 && F<ProfileKind>("profileKind") == ProfileKind.Active &&
            !pbar.Visible && !Settings.Load().ProfileEdited, s.GpuMode + " " + s.GpuWatt + " " + pbar.Visible);
        // Sayfa gizliyken ayar degisir (ornegin tepsiden profil secilince): serit sayfa acilinca yerinde olmali
        Go("Settings");
        Wait(300);
        s.GpuWatt = 55;
        s.GpuMode = 1;
        typeof(MainForm).GetMethod("UpdateProfileSelection", P).Invoke(f, null);
        Go("Limit");
        Wait(400);
        Expect("sayfa gizliyken degisen ayarda serit yerinde: listenin altinda, kartin icinde", F<ProfileKind>("profileKind") == ProfileKind.Edited &&
            pbar.Visible && pbar.Width == pbar.Parent.Width - 24 && pbar.Bottom <= F<Button>("btnUp").Top && lst.Bottom <= pbar.Top && lst.Height >= TwoLineRow.Height * 3,
            pbar.Bounds + " liste " + lst.Bounds + " kart " + pbar.Parent.Size);
        Click(revert, 20, 10);
        Wait(900);
        Expect("sayfa gizliyken degisen ayar Geri al ile duzelir", s.GpuWatt == 50 && F<ProfileKind>("profileKind") == ProfileKind.Active && !pbar.Visible,
            s.GpuWatt + " " + F<ProfileKind>("profileKind"));
        Profile unsavedItem = live;   // eski ad: ayarin canli hali listede yer almaz
        Expect("canli ayar listede yer almaz", lst.Items.IndexOf(unsavedItem) < 0 && !F<List<Profile>>("profiles").Contains(unsavedItem), "");

        // Sinirsiz profiline listede gercek tiklama GPU'yu serbest birakir
        writes.Clear();
        ClickProfile(ProfileIndex(Profile.FullName));
        Wait(1500);
        Expect("Full profili GPU kilidini kaldirir", s.GpuMode == 0 && Writes().StartsWith("0") && s.LastProfile == Profile.FullName,
            s.GpuMode + " [" + Writes() + "] " + s.LastProfile);
        Expect("Sil dugmesi Full da gorunmez", !F<Button>("btnDelete").Visible, "" + F<Button>("btnDelete").Visible);

        // Full Speed degistirilince "degisti" olur ama ustune yazilamaz: Kaydet yok, "Yeni profil..." var; Full'un degeri ayni kalir
        int customBefore = s.Custom.Count;
        Key(bar, Keys.Home, 1);
        Key(bar, Keys.Right, 6);
        Wait(900);
        Expect("Full'de degisiklik: Full secili kalir, serit Kaydet yerine Yeni profil... der", F<Profile>("activeProfile") != null &&
            F<Profile>("activeProfile").Name == Profile.FullName && F<ProfileKind>("profileKind") == ProfileKind.Edited && !saveBtn.Visible &&
            newBtn.Visible && revert.Visible && pbar.Title == Profile.FullName + " değişti", F<ProfileKind>("profileKind") + " " + saveBtn.Visible + newBtn.Visible + " " + pbar.Title);
        Expect("Full'de Kaydet tiklansa da hicbir profil degismez", s.Custom.Count == customBefore && saved.GpuValue == 50, s.Custom.Count + " " + saved.GpuValue);

        // Kaydedilen profili yeniden sec: guc hedefi geri gelir
        ClickProfile(ProfileIndex("Deneme"));
        Wait(1500);
        Expect("profil secince guc hedefi uygulanir", s.GpuMode == 1 && s.GpuWatt == 50 && F<GpuLimiter>("limiter").Value == 50,
            s.GpuMode + " " + s.GpuWatt);
        Expect("etkin profil listede secili, ustunde rozet icin etkin profil bu", lst.SelectedItem == (object)saved &&
            F<Profile>("activeProfile") == saved, "" + lst.SelectedItem);
        // Listeyi yeniden doldurmak (RefreshProfileList) profil uygulamaz
        writes.Clear();
        string before = s.LastProfile;
        typeof(MainForm).GetMethod("BuildProfiles", P).Invoke(f, null);
        Wait(800);
        Expect("liste yenilenince etkin profil ayni, yazma yok", s.LastProfile == before && Writes() == "" &&
            lst.SelectedItem == (object)F<Profile>("activeProfile"), s.LastProfile + " [" + Writes() + "]");
        // Sessiz'e tiklayinca uygulanir; hazir ama silinebilir
        ClickProfile(ProfileIndex("Sessiz"));
        Wait(1200);
        Expect("listede Sessiz'e tik: uygulandi", s.LastProfile == "Sessiz", s.LastProfile);
        Expect("Sil dugmesi Sessiz'de gorunur", F<Button>("btnDelete").Visible, "" + F<Button>("btnDelete").Visible);
        ClickProfile(ProfileIndex("Deneme"));
        Wait(1200);
        Expect("Sil dugmesi ozel profilde gorunur", F<Button>("btnDelete").Visible, "" + F<Button>("btnDelete").Visible);

        // Tepsi menusu: ad solda, ozet sagda (ShortcutKeyDisplayString)
        ToolStripMenuItem trayItem = null;
        foreach (ToolStripItem it in F<ContextMenuStrip>("trayMenu").Items)
            if (it.Tag == (object)saved) trayItem = it as ToolStripMenuItem;
        Expect("tepsi menusunde profil: ad ve sagda ozet", trayItem != null && trayItem.Text == "Deneme" &&
            trayItem.ShortcutKeyDisplayString == "GPU 50 W" && trayItem.Checked,
            trayItem == null ? "yok" : trayItem.Text + " | " + trayItem.ShortcutKeyDisplayString + " | " + trayItem.Checked);

        // Islemci kartindaki "Sinirsiz" yalniz islemciyi kaldirir; ekran karti hedefi kalir
        FindButton(F<Panel>("limitPanel"), "Sınırı kaldır").PerformClick();
        Wait(1500);
        Expect("islemci Sinirsiz'i ekran karti hedefine dokunmaz", s.GpuMode == 1 && s.GpuWatt == 50, s.GpuMode + " " + s.GpuWatt);
        ClickProfile(ProfileIndex("Deneme"));
        Wait(1200);

        // Hazir Sessiz silinir ve listeden kalkar (soru kutusu gercek tiklama gibi Evet ile kapanir)
        ClickProfile(ProfileIndex("Sessiz"));
        Wait(800);
        AnswerYes();
        F<Button>("btnDelete").PerformClick();
        Wait(1200);
        Expect("Sessiz silinince listede yok ve geri gelmez", ProfileIndex("Sessiz") == -1 && s.BaseDeleted,
            ProfileIndex("Sessiz") + " " + s.BaseDeleted);
        Expect("etkin profil silinince ayar profilsiz: serit 'Bu ayar bir profilde degil', secim bos", F<ProfileKind>("profileKind") == ProfileKind.None &&
            pbar.Visible && pbar.Title == "Bu ayar bir profilde değil" && newBtn.Visible && !revert.Visible && !saveBtn.Visible &&
            lst.SelectedIndex == -1 && prof.SelectedIndex == -1 && s.ProfileEdited,
            F<ProfileKind>("profileKind") + " " + pbar.Title + " " + lst.SelectedIndex + " " + prof.SelectedIndex);
        Expect("profilsiz durumda profil kutusu 'Profil yok' der, simge yazisi da", ((ThemedCombo)prof).Placeholder == "Profil yok" &&
            F<NotifyIcon>("notify").Text.StartsWith("Profil yok"), ((ThemedCombo)prof).Placeholder + " | " + F<NotifyIcon>("notify").Text);
        ClickProfile(ProfileIndex("Deneme"));
        Wait(1200);
        // Sistem izleyici ozet seridi: kutular dolu, profil kutusu seritte ve profil uygular, kart yuvalari duzene gore
        MonitorPanel mon = F<MonitorPanel>("monitorPage");
        SummaryStrip strip = mon.Strip;
        ComboBox sprof = strip.Profile;
        Expect("profil kutusu seritte (cmbProfile ayni kutu)", prof == sprof && strip.Controls.Count > 0 && sprof.Parent != null &&
            sprof.Parent.Parent == strip, "" + sprof.Parent);
        Go("Monitor");
        Wait(2500);
        string cpuText = strip.CpuBox.Value + " " + strip.CpuBox.Lead + strip.CpuBox.Sub;
        string gpuText = strip.GpuBox.Value + " " + strip.GpuBox.Lead + strip.GpuBox.Sub;
        Expect("serit kutulari dolu: islemci ve ekran karti ayni bicimde", strip.CpuBox.Value.StartsWith("%") && strip.CpuBox.Sub.EndsWith("GHz") &&
            strip.GpuBox.Value.StartsWith("%") && strip.GpuBox.Lead.EndsWith("°C") && strip.GpuBox.Sub.EndsWith("GHz") &&
            strip.MemBox.Value.StartsWith("%") && strip.FpsBox.Value.Length > 0,
            cpuText + " | " + gpuText + " | " + strip.MemBox.Value + " | " + strip.FpsBox.Value);
        Expect("serit: oyun yokken FPS kutusu 'oyun yok' (0 FPS degil)", strip.FpsBox.Value == "oyun yok" || strip.FpsBox.Value != "0",
            strip.FpsBox.Value);
        Expect("serit: profil kutusu etkin profili gosterir", sprof.Text.StartsWith("Deneme"), sprof.Text);
        string firstName = ((Profile)sprof.Items[0]).Name;
        writes.Clear();
        Key(sprof, Keys.Home, 1);
        Wait(1500);
        Expect("seritteki profil kutusundan secim profili uygular", s.LastProfile == firstName, s.LastProfile + " / " + firstName);
        SetF("forcedMode", 0); relayout.Invoke(f, null); Go("Monitor"); Wait(800);
        ExpectGrid("monitorPage", LayoutMode.Wide, PageKind.Monitor);
        ExpectMonitorCards(mon, LayoutMode.Wide);
        Expect("Wide: serit yazilari en uzun degerlerle sigiyor", StripOverflow(strip).Length == 0, StripOverflow(strip));
        Expect("Wide: En cok kullananlar karti gorunur", TopCard(mon).Visible, "" + TopCard(mon).Visible);
        ProfileList(strip);
        SetF("forcedMode", 1); relayout.Invoke(f, null); Go("Monitor"); Wait(800);
        ExpectGrid("monitorPage", LayoutMode.Tall, PageKind.Monitor);
        ExpectMonitorCards(mon, LayoutMode.Tall);
        NoGpuMonitor();
        Expect("Tall: profil alt satiri kutunun icinde, ayri satir gizli", !strip.ProfileLimit.Visible && strip.Profile.InlineSub,
            strip.ProfileLimit.Visible + " " + strip.Profile.InlineSub);
        Expect("Tall: serit yazilari en uzun degerlerle sigiyor", StripOverflow(strip).Length == 0, StripOverflow(strip));
        Expect("Tall: En cok kullananlar karti gorunur", TopCard(mon).Visible, "" + TopCard(mon).Visible);
        Expect("Tall: serit profil tam genislikte, 2x2 kutu", strip.Profile.Parent.Width == strip.Width &&
            strip.FpsBox.Width < strip.Width && strip.GpuBox.Top > strip.FpsBox.Top, strip.Profile.Parent.Width + " " + strip.FpsBox.Bounds);
        SetF("forcedMode", cols == LayoutMode.Wide ? 0 : 1); relayout.Invoke(f, null); Wait(800);
        Go("Limit");
        ClickProfile(ProfileIndex("Deneme"));
        Wait(1500);
        Expect("Su an karti kartlarda yazilar sigiyor", now.Overflow().Length == 0, now.Overflow());
        Shot("drive-power.png");
        // Kucultulmusken cozunurluk degisirse pencereye dokunulmaz; geri gelince duzen yenilenir
        Rectangle normal = f.Bounds;
        f.WindowState = FormWindowState.Minimized;
        Wait(600);
        Point iconic = f.Location;
        typeof(MainForm).GetMethod("OnDisplayChanged", P).Invoke(f, new object[] { null, EventArgs.Empty });
        Wait(600);
        Expect("kucultulmusken ekran degisimi pencereyi tasimaz", f.Location == iconic && f.WindowState == FormWindowState.Minimized,
            iconic + " -> " + f.Location + " " + f.WindowState);
        Expect("kucultulmusken grafik zamanlayicisi durur", !AnimOn(), "" + AnimOn());
        SetF("pageArea", Rectangle.Empty);
        f.WindowState = FormWindowState.Normal;
        Wait(600);
        Expect("geri gelince duzen yenilenir, boyut ve yer korunur", F<Rectangle>("pageArea") != Rectangle.Empty && f.Bounds == normal,
            F<Rectangle>("pageArea") + " / " + normal + " -> " + f.Bounds);
        Expect("geri gelince grafik zamanlayicisi surer", AnimOn(), "" + AnimOn());
        f.Hide();
        Wait(300);
        bool hidden = AnimOn();
        f.Show();
        Wait(300);
        Expect("tepsideyken durur, gosterilince surer", !hidden && AnimOn(), hidden + " / " + AnimOn());

        // Imza: antagonist.g tiklaninca GitHub adresi acilir (tarayici yerine kaydedilir)
        Go("Settings");
        Wait(500);
        Signature sig = FindSignature(f);
        string opened = null;
        sig.Open = delegate(string url) { opened = url; };
        Rectangle lr = sig.LinkRect;
        Click(sig, lr.Left + lr.Width / 2, lr.Top + lr.Height / 2);
        Expect("imza: antagonist.g tiklaninca GitHub adresi acilir", opened == "https://github.com/Antagonist1" && !lr.IsEmpty, opened + " " + lr);
        opened = null;
        Click(sig, 2, 2);
        Expect("imza: baglanti disina tik bir sey acmaz", opened == null, opened);
        Go("Limit");

        Expect("tepsi ipucu 63 karakteri asmaz, profil adi ve ozeti basta", F<NotifyIcon>("notify").Text.Length <= 63 && F<NotifyIcon>("notify").Text.Contains("GPU 50 W") && F<NotifyIcon>("notify").Text.StartsWith("Deneme · "),
            F<NotifyIcon>("notify").Text);

        CpuCard();
    }

    static void Refresh()
    {
        typeof(MainForm).GetMethod("RefreshState", P).Invoke(f, new object[] { true });
        Wait(200);
    }

    static void ClickPart(Control seg, int part, int parts)
    {
        Click(seg, seg.Width * (2 * part + 1) / (2 * parts), seg.Height / 2);
    }

    static string Plan()
    {
        return FakePlan.Cap[0] + "," + FakePlan.Boost[0] + " | " + FakePlan.Cap[1] + "," + FakePlan.Boost[1];
    }

    // Sade islemci karti: Ne zaman, Turbo, guc modu uyarisi, ayri sarj/pil siniri (sahte plan)
    static void CpuCard()
    {
        Settings s = F<Settings>("settings");
        Go("Limit");
        Wait(400);
        ClickProfile(ProfileIndex(Profile.FullName));
        Wait(800);
        TrackBar cap = F<TrackBar>("slider");
        int bus = F<CpuInfo>("cpu").BusMhz;
        Expect("Full: kart sinirsiz yazar", T("lblGhz") == "Sınırsız" && T("lblMult") == "tavan yok", T("lblGhz") + " / " + T("lblMult"));

        Key(cap, Keys.Home, 1);
        Key(cap, Keys.Right, 24);
        Wait(900);
        uint want = (uint)(cap.Value * bus);
        Expect("her zaman: tavan iki tarafa yazilir", FakePlan.Cap[0] == want && FakePlan.Cap[1] == want, Plan());

        SegmentedControl when = F<SegmentedControl>("segWhen");
        ClickPart(when, 1, 3);
        Wait(300);
        Expect("yalniz pilde: sarj sinirsiza yazilir", s.When == CpuWhen.BatteryOnly && FakePlan.Cap[0] == 0 && FakePlan.Cap[1] == want &&
            T("lblWhen") == CpuRules.WhenNotes[1], s.When + " " + Plan() + " / " + T("lblWhen"));
        ClickPart(when, 2, 3);
        Wait(300);
        Expect("yalniz prizde: pil sinirsiza yazilir", FakePlan.Cap[0] == want && FakePlan.Cap[1] == 0, Plan());
        ClickPart(when, 0, 3);
        Wait(300);
        Expect("her zamana donunce iki taraf ayni", FakePlan.Cap[0] == want && FakePlan.Cap[1] == want, Plan());
        ClickProfile(ProfileIndex(Profile.FullName));
        Wait(600);
        ClickPart(when, 1, 3);
        Wait(300);
        Expect("Ne zaman degisince etkin profil ayni kalir", s.LastProfile == Profile.FullName && F<Profile>("activeProfile") != null, s.LastProfile);
        ClickPart(when, 0, 3);
        Wait(300);

        ToggleSwitch turbo = F<ToggleSwitch>("tgBoost");
        Click(turbo, turbo.Width / 2 - 4, turbo.Height / 2);
        Wait(300);
        Expect("Turbo anahtari kapatir", FakePlan.Boost[0] == 0 && FakePlan.Boost[1] == 0 && T("lblBoost").StartsWith("Kapalı"),
            Plan() + " / " + T("lblBoost"));
        Click(turbo, turbo.Width / 2 - 4, turbo.Height / 2);
        Wait(300);
        Expect("Turbo acilinca Agresif secimi hatirlanir", FakePlan.Boost[0] == 2 && FakePlan.Boost[1] == 2, Plan());

        // Guc modu uyarisi yalniz "En iyi performans"ta
        NoticeBox warn = F<NoticeBox>("boxWarn");
        Expect("Dengeli'de uyari yok", !warn.Visible, "" + warn.Visible);
        FakePlan.Overlay = PowerLimit.OverlayBestPerformance;
        Refresh();
        Expect("En iyi performans'ta sari uyari, yazisi sigiyor", warn.Visible && warn.TextFits(), warn.Visible + " " + warn.TextFits());
        Button fix = FindButton(warn, "Dengeli'ye al");
        Click(fix, 20, 10);
        Wait(300);
        Expect("Dengeli'ye al dugmesi modu degistirir, uyari kalkar", FakePlan.Overlay == Guid.Empty && !warn.Visible,
            FakePlan.Overlay + " " + warn.Visible);

        // Ayri sinir
        Go("Settings");
        Wait(500);
        ToggleSwitch split = F<ToggleSwitch>("chkSplit");
        FakePlan.Writes.Clear();
        Click(split, split.Width / 2 - 4, split.Height / 2);
        Wait(300);
        Expect("ayri sinir acilir, yazma yapilmaz", s.CpuSplit && FakePlan.Writes.Count == 0, s.CpuSplit + " " + FakePlan.Writes.Count);
        Go("Limit");
        Wait(500);
        SegmentedControl side = F<SegmentedControl>("segSide");
        Expect("ayri modda sekme gorunur, Ne zaman gizli", side.Visible && !when.Visible, side.Visible + " " + when.Visible);
        ClickPart(side, 1, 2);
        Wait(300);
        uint acBefore = FakePlan.Cap[0];
        Key(cap, Keys.Home, 1);
        Key(cap, Keys.Right, 18);
        Wait(900);
        uint low = (uint)(cap.Value * bus);
        Expect("Pilde sekmesinde yalniz pil yazilir", FakePlan.Cap[1] == low && FakePlan.Cap[0] == acBefore, Plan() + " / " + low);
        Expect("alt satir diger tarafi yazar", T("lblSide").StartsWith("Şu an ") && T("lblSide").Contains("Diğer taraf: şarjda"), T("lblSide"));
        Key(cap, Keys.Right, 1);
        ClickPart(side, 0, 2);   // yarim saniye dolmadan
        Wait(900);
        Expect("beklerken sekme degisince deger eski tarafa yazilir", FakePlan.Cap[1] == low + (uint)bus && FakePlan.Cap[0] == acBefore,
            Plan() + " / " + (low + bus));

        // En kalabalik hal: ayri mod + uyari + Gelismis
        FakePlan.Overlay = PowerLimit.OverlayBestPerformance;
        Refresh();
        Button adv = F<Button>("btnAdv");
        Click(adv, adv.Width - 30, adv.Height / 2);
        ExpectGrid("limitPanel", F<LayoutMode>("mode"), PageKind.Limit);
        GraphPanel graph = F<GraphPanel>("graph");
        Expect("kalabalik halde grafik gorunur", graph.Height >= 70, "" + graph.Height);
        Shot("drive-cpu-full.png");
        FakePlan.Overlay = Guid.Empty;
        Refresh();
        Click(adv, adv.Width - 30, adv.Height / 2);

        // Ayri modda kaydet: iki taraf profile yazilir
        Timer dialog = new Timer();
        dialog.Interval = 800;
        string titles = "";
        dialog.Tick += delegate
        {
            foreach (Form d in Application.OpenForms)
            {
                if (d == f || d.Text != "Yeni profil") continue;
                dialog.Stop();
                Button okBtn = null;
                TextBox nameBox = null;
                foreach (Control c in d.Controls)
                {
                    if (c.Text.StartsWith("İşlemci")) titles += c.Text + ";";
                    if (c is Button && c.Text == "Ekle") okBtn = (Button)c;
                    if (c is TextBox) nameBox = (TextBox)c;
                }
                nameBox.Text = "Ikili";
                okBtn.PerformClick();
                return;
            }
        };
        dialog.Start();
        ClickProfile(F<ListBox>("lstProfiles").Items.Count - 1);   // "+ Yeni profil"
        Wait(600);
        Profile two = s.Custom.Find(p => p.Name == "Ikili");
        Expect("ayri modda Yeni profil penceresi iki islemci satiri", titles == "İşlemci, şarjda;İşlemci, pilde;", titles);
        Expect("ayri modda profil iki tarafi saklar", two != null && two.TwoSided && two.Ac.CapMhz == (int)FakePlan.Cap[0] &&
            two.Dc.CapMhz == (int)FakePlan.Cap[1], two == null ? "yok" : two.ToLine());

        // Kapatinca o an gecerli deger iki tarafa
        uint current = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online ? FakePlan.Cap[0] : FakePlan.Cap[1];
        Go("Settings");
        Wait(500);
        Click(split, split.Width / 2 - 4, split.Height / 2);
        Wait(400);
        Expect("ayri mod kapaninca iki taraf esitlenir", !s.CpuSplit && s.When == CpuWhen.Always && FakePlan.Cap[0] == current &&
            FakePlan.Cap[1] == current, s.CpuSplit + " " + s.When + " " + Plan() + " / " + current);

        // Iki tarafi farkli profil ayri modu kendiliginden acar
        Go("Limit");
        Wait(500);
        ClickProfile(ProfileIndex("Ikili"));
        Wait(900);
        Expect("iki tarafli profil ayri modu acar ve oldugu gibi uygular", s.CpuSplit && split.Checked && two != null &&
            FakePlan.Cap[0] == two.Ac.CapMhz && FakePlan.Cap[1] == two.Dc.CapMhz && F<Profile>("activeProfile") == two,
            s.CpuSplit + " " + Plan() + " / " + s.LastProfile);
        Shot("drive-cpu-split.png");

        // Ayri modda tek tarafin siniri kalkinca Full "son profil" olmaz: yeniden acilista obur tarafi silmesin
        Button clearCpu = FindButton(F<Panel>("limitPanel"), "Sınırı kaldır");
        ClickPart(side, 0, 2);
        Wait(300);
        Click(clearCpu, 20, 10);
        Wait(500);
        Expect("ayri modda obur taraf sinirliyken Full son profil olmaz", FakePlan.Cap[1] != 0 && s.LastProfile != Profile.FullName,
            Plan() + " / '" + s.LastProfile + "'");
        ClickPart(side, 1, 2);
        Wait(300);
        Click(clearCpu, 20, 10);
        Wait(500);
        Expect("iki taraf da serbestse Full etkin", FakePlan.Cap[0] == 0 && FakePlan.Cap[1] == 0 && s.LastProfile == Profile.FullName,
            Plan() + " / '" + s.LastProfile + "'");

        // Grafik iki duzende de, Gelismis acilip kapanirken de kartin altina oturur
        MethodInfo relayout = typeof(MainForm).GetMethod("Relayout", P);
        LayoutMode cols = F<LayoutMode>("mode");
        Button more = F<Button>("btnAdv");
        string off = "";
        foreach (int m in new int[] { 1, 0, 1 })
        {
            SetF("forcedMode", m);
            relayout.Invoke(f, null);
            Wait(400);
            for (int i = 0; i < 2; i++)
            {
                more.PerformClick();
                Wait(200);
                if (graph.Bottom != graph.Parent.Height - 12) off += " " + m + (F<Panel>("pnlAdv").Visible ? " acik " : " kapali ") + graph.Bounds + " / " + graph.Parent.Height;
            }
        }
        Expect("grafik iki duzende kartin altina oturur", off.Length == 0, off);
        SetF("forcedMode", cols == LayoutMode.Wide ? 0 : 1);
        relayout.Invoke(f, null);
        Wait(400);
    }

    // ---- Ingilizce tur (-en): kisa ve ayri; Turkce turun maddeleri kosmaz ----
    const string TurkishLetters = "çğıöşüÇĞİÖŞÜ";

    static bool HasTr(string s) { return s != null && s.IndexOfAny(TurkishLetters.ToCharArray()) >= 0; }

    // "Türkçe" dilin kendi adi: iki dilde de Turkce yazilir (Tests.cs AllowedTurkishLiterals ile ayni)
    static void ScanStr(string where, string s, ref string bad)
    {
        if (HasTr(s) && s != "Türkçe") bad += " " + where + ":'" + s + "'";
    }

    // Bir nesnenin dize alanlari (string, string[], liste); bir seviye icteki uygulama nesneleri de taranir
    static void ScanFields(string where, object o, Type stop, int depth, ref string bad)
    {
        if (o == null || depth > 2) return;
        for (Type t = o.GetType(); t != null && t != stop && t != typeof(object); t = t.BaseType)
            foreach (FieldInfo fi in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                object v = fi.GetValue(o);
                if (v == null) continue;
                string at = where + "." + fi.Name;
                if (v is string) ScanStr(at, (string)v, ref bad);
                else if (v is System.Collections.IEnumerable && !(v is Control))
                {
                    foreach (object item in (System.Collections.IEnumerable)v)
                    {
                        if (item is string) ScanStr(at, (string)item, ref bad);
                        else if (item != null && item.GetType().Assembly == typeof(MainForm).Assembly && !(item is Control))
                            ScanFields(at, item, null, depth + 1, ref bad);
                    }
                }
            }
    }

    // Kontrol agacinda (gorunsun gorunmesin) kalan Turkce harf: Text, liste ogeleri, ozel cizen denetimlerin dize alanlari
    static string TurkishLeft(Control root)
    {
        string bad = "";
        List<Control> all = All(root);
        all.Add(root);
        foreach (Control c in all)
        {
            ScanStr(c.GetType().Name + ".Text", c.Text, ref bad);
            ListBox lb = c as ListBox;
            if (lb != null) foreach (object o in lb.Items) ScanStr("ListBox", "" + o, ref bad);
            ComboBox cb = c as ComboBox;
            if (cb != null) foreach (object o in cb.Items) ScanStr("ComboBox", "" + o, ref bad);
            if (c.GetType().Assembly == typeof(MainForm).Assembly) ScanFields(c.GetType().Name, c, typeof(Control), 0, ref bad);
        }
        return bad;
    }

    static string MenuTurkish(ToolStripItemCollection items)
    {
        string bad = "";
        foreach (ToolStripItem i in items)
        {
            ScanStr("menu", i.Text, ref bad);
            ToolStripDropDownItem d = i as ToolStripDropDownItem;
            if (d != null) bad += MenuTurkish(d.DropDownItems);
        }
        return bad;
    }

    // Sayfa ya da pencere icinde: karttan/ebeveynden tasan, sigmayan yazili, binen ogeler (kaydirilan kaplar haric)
    static string LayoutProblems(Control root)
    {
        string bad = "";
        List<Control> parents = All(root).FindAll(c => c.Visible && c.Controls.Count > 0);
        parents.Add(root);
        foreach (Control p in parents)
        {
            ScrollableControl sc = p as ScrollableControl;
            bool scrolls = sc != null && sc.AutoScroll;
            List<Control> items = new List<Control>();
            foreach (Control c in p.Controls) if (c.Visible && c.Height > 1 && c.Width > 1) items.Add(c);
            foreach (Control c in items)
            {
                if (!scrolls && (c.Right > p.ClientSize.Width || c.Bottom > p.ClientSize.Height))
                    bad += " tasan:" + c.GetType().Name + " '" + c.Text + "' " + c.Bounds + " / " + p.ClientSize;
                if (c is Label && c.Text.Length > 0)
                {
                    Size need = TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width, 2000), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                    if (need.Height > c.Height + 1 || need.Width > c.Width + 1) bad += " kesik:'" + c.Text + "' " + need + "/" + c.Size;
                }
                if (c is Button && TextRenderer.MeasureText(c.Text, c.Font).Width > c.Width - 6) bad += " kesik dugme:'" + c.Text + "'";
                ComboBox cb = c as ComboBox;
                if (cb != null)
                    foreach (object item in cb.Items)
                        if (TextRenderer.MeasureText("" + item, cb.Font).Width > cb.Width - 34) bad += " kesik secenek:'" + item + "' " + cb.Width + " px";
                if (c is Button && TextRenderer.MeasureText(c.Text, c.Font).Height + 6 > c.Height) bad += " alcak dugme:'" + c.Text + "' " + c.Height + " px";
            }
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                    if (items[i].Bounds.IntersectsWith(items[j].Bounds))
                        bad += " binen:'" + items[i].Text + "'/'" + items[j].Text + "' " + items[i].Bounds + items[j].Bounds;
        }
        return bad;
    }

    // Ozel cizen yazilar: Su an satirlari, cekirdek/ekran karti kutulari, serit kutulari
    static string DrawnTextProblems()
    {
        string bad = "";
        foreach (Control c in All(f))
        {
            SegmentedControl seg = c as SegmentedControl;
            if (seg != null && seg.Visible && !seg.TextFits()) bad += " segment:" + seg.Name + " " + seg.Width + " px";
            GraphPanel gp = c as GraphPanel;
            if (gp != null && gp.Visible && !gp.LegendFits()) bad += " grafik basligi ve lejant binisir:" + gp.Width + " px";
        }
        NowList now = F<NowList>("nowList");
        if (now != null && now.Visible) bad += now.Overflow();
        MonitorPanel mon = F<MonitorPanel>("monitorPage");
        if (mon != null && mon.Visible)
        {
            foreach (Control t in All(mon))
            {
                if (t.GetType().Name != "MiniTile" || !t.Visible) continue;
                MethodInfo m = t.GetType().GetMethod("TextFits");
                if (m != null && !(bool)m.Invoke(t, null)) bad += " kutu:" + TileText(t, "Title") + " " + TileText(t, "Value");
            }
            bad += StripOverflow(mon.Strip);
        }
        return bad;
    }

    static void EnPage(string tag, string page, string field)
    {
        Go(page);
        Wait(800);
        Panel p = F<Panel>(field);
        string lay = LayoutProblems(p), tr = TurkishLeft(p), drawn = DrawnTextProblems();
        Expect("en " + tag + " " + page + ": yazi kesik ya da binen yok", lay.Length == 0, lay);
        Expect("en " + tag + " " + page + ": Turkce harf yok", tr.Length == 0, tr);
        Expect("en " + tag + " " + page + ": ozel cizilen yazilar sigar", drawn.Length == 0, drawn);
        Shot("en-" + tag.Replace(' ', '-') + "-" + page.ToLower() + ".png");
    }

    // Bir pencereyi (Text'i verilen) tetikleyiciyle ac, olc, kapat
    static void EnDialog(string what, string title, string name, Action open)
    {
        string lay = "", tr = "", seen = "";
        Timer t = new Timer();
        t.Interval = 700;
        t.Tick += delegate
        {
            foreach (Form d in Application.OpenForms)
            {
                if (d == f || (title != null && d.Text != title) || (name != null && d.Name != name)) continue;
                t.Stop();
                seen = d.Text;
                lay = LayoutProblems(d);
                tr = TurkishLeft(d) + (HasTr(d.Text) ? " baslik:" + d.Text : "");
                Shot("en-" + what.Replace(' ', '-') + ".png");
                d.Close();
                return;
            }
        };
        t.Start();
        open();
        Wait(600);
        t.Stop();
        Expect("en " + what + ": pencere acildi", seen.Length > 0, "(" + seen + ")");
        Expect("en " + what + ": yazi kesik ya da binen yok", lay.Length == 0, lay);
        Expect("en " + what + ": Turkce harf yok", tr.Length == 0, tr);
        f.Activate();
    }

    static void RunEn()
    {
        Wait(1500);
        LayoutMode cols = F<LayoutMode>("mode");
        MethodInfo relayout = typeof(MainForm).GetMethod("Relayout", P);
        Settings cfg = F<Settings>("settings");
        Expect("en: arayuz dili Ingilizce", Lang.Current == UiLang.En, "" + Lang.Current);
        Expect("en: sekme yazilari Ingilizce", HasText("Speed limit") && HasText("System monitor") && HasText("Settings"), "sekmeler");

        SegmentedControl themeSeg = null;
        foreach (string theme in new string[] { "acik", "koyu" })
        {
            Go("Settings");
            Wait(500);
            themeSeg = F<SegmentedControl>("segTheme");
            Click(themeSeg, theme == "koyu" ? themeSeg.Width * 5 / 6 : themeSeg.Width / 2, 15);
            Expect("en: tema " + theme, cfg.ThemeMode == (theme == "koyu" ? 2 : 1) && Theme.Dark == (theme == "koyu"), cfg.ThemeMode + " / " + Theme.Dark);
            foreach (int m in new int[] { 0, 1 })
            {
                SetF("forcedMode", m); relayout.Invoke(f, null); Wait(700);
                string tag = (m == 0 ? "Wide" : "Tall") + " " + theme;
                EnPage(tag, "Limit", "limitPanel");
                EnPage(tag, "Monitor", "monitorPage");
                EnPage(tag, "Settings", "settingsPage");
            }
        }

        // Sozluk: birkac gorunen kilit yazi Ingilizce
        Go("Settings"); Wait(500);
        Expect("en: Ayarlar kart basliklari Ingilizce", HasText("Startup and tray") && HasText("Appearance") && HasText("Behavior") && HasText("About"), "kartlar");

        // Dil satiri: Ingilizce arayuzdeyken Turkce secilince "yeniden acilinca" durumu (rozet + dugme) sigar, Turkce harfi yalniz dil adinda tasir
        Go("Settings"); Wait(500);
        SegmentedControl segLang = F<SegmentedControl>("segLang");
        Click(segLang, segLang.Width / 2, 15);
        Expect("en: Turkce secilince ayar Turkce", cfg.Language == 1, "" + cfg.Language);
        Expect("en: dil satiri 'yeniden ac' durumunda yazi kesik ya da binen yok", SettingsProblems().Length == 0 && LayoutProblems(F<Panel>("settingsPage")).Length == 0,
            SettingsProblems() + LayoutProblems(F<Panel>("settingsPage")));
        Expect("en: dil satiri 'yeniden ac' durumunda Turkce harf yok", TurkishLeft(F<Panel>("settingsPage")).Length == 0, TurkishLeft(F<Panel>("settingsPage")));
        Shot("en-dil-yeniden-ac.png");
        Click(segLang, segLang.Width * 5 / 6, 15);
        Expect("en: English secilince ayar English, satir yine sigar", cfg.Language == 2 && SettingsProblems().Length == 0, cfg.Language + " " + SettingsProblems());

        // Tepsi: menu ogeleri ve ipucu (63 harf), Turkce harf yok
        ContextMenuStrip tray = F<ContextMenuStrip>("trayMenu");
        string menu = tray == null ? "(menu yok)" : MenuTurkish(tray.Items);
        Expect("en: tepsi menusunde Turkce harf yok", menu.Length == 0 && tray != null && tray.Items.Count > 0, menu);
        NotifyIcon ni = F<NotifyIcon>("notify");
        Expect("en: tepsi ipucu <= 63 harf ve Turkce harf yok", ni != null && ni.Text.Length <= 63 && !HasTr(ni.Text), ni == null ? "yok" : ni.Text.Length + " '" + ni.Text + "'");

        // Pencereler: Yeni profil, Sifirla onayi, Surum notlari
        SetF("forcedMode", cols == LayoutMode.Wide ? 0 : 1); relayout.Invoke(f, null); Wait(600);
        Go("Limit"); Wait(500);
        EnDialog("yeni profil penceresi", "New profile", null, delegate { ClickProfile(F<ListBox>("lstProfiles").Items.Count - 1); });
        Go("Settings"); Wait(500);
        Card ramCard = F<Card>("ramCard");
        Expect("en: RAM karti Ingilizce, sigar, Turkce harf yok", HasText("RAM guard") && FindButton(ramCard, "Trim now") != null && FindButton(ramCard, "Settings") != null &&
            SettingsProblems().Length == 0 && TurkishLeft(ramCard).Length == 0, SettingsProblems() + TurkishLeft(ramCard));
        Button ramSet = F<Button>("btnRamSet");
        EnDialog("RAM penceresi", null, "ramForm", delegate { Click(ramSet, 10, 10); });
        Button reset = FindButton(F<Panel>("settingsPage"), "Reset");
        Expect("en: Reset dugmesi var", reset != null, reset == null ? "yok" : reset.Text);
        if (reset != null) EnDialog("sifirla onayi", null, "resetForm", delegate { Click(reset, reset.Width / 2, reset.Height / 2); });
        NotesEn();
    }

    // Etiket ya da sekme/segment anahtarinin ogelerinden biri (segment yazilari Text'te degil, items dizisinde)
    static bool HasText(string text)
    {
        foreach (Control c in All(f))
        {
            if (c.Visible && c.Text == text) return true;
            SegmentedControl sc = c as SegmentedControl;
            if (sc != null && Array.IndexOf((string[])typeof(SegmentedControl).GetField("items", P).GetValue(sc), text) >= 0) return true;
        }
        return false;
    }

    static void NotesEn()
    {
        List<NoteVersion> all = ReleaseNotes.Load();
        List<NoteVersion> tr = ReleaseNotes.Load(UiLang.Tr);
        Expect("en: surum notlari Turkce dosyayla ayni surumleri sayar", all.Count > 0 && all.Count == tr.Count, all.Count + " / " + tr.Count);
        using (ReleaseNotesForm w = new ReleaseNotesForm(all, Application.ProductVersion, false, f.Font, f))
        {
            w.Show(f);
            Wait(500);
            string lay = LayoutProblems(w), trl = TurkishLeft(w);
            Expect("en: surum notlari penceresi sayfaya sigar", NotesFit(w.Page), w.Page.Width + " genislik");
            Expect("en: surum notlari penceresinde Turkce harf yok", trl.Length == 0 && !HasTr(w.Text), trl + " | " + w.Text);
            string body = "";
            foreach (NoteVersion v in all) { ScanStr("surum " + v.Version, v.Summary, ref body); foreach (NoteGroup g in v.Groups) { ScanStr("grup", g.Name, ref body); foreach (NoteItem it in g.Items) { ScanStr("madde", it.Title, ref body); ScanStr("madde", it.Detail, ref body); } } }
            Expect("en: Ingilizce surum notlari metninde Turkce harf yok", body.Length == 0, body.Length > 400 ? body.Substring(0, 400) : body);
            Shot("en-surum-notlari.png");
            w.Close();
        }
        f.Activate();
    }

    [STAThread]
    static int Main(string[] args)
    {
        outDir = args[0];
        goruntu = Array.IndexOf(args, "-goruntu") >= 0;
        bool en = Array.IndexOf(args, "-en") >= 0;
        if (en) Lang.Current = UiLang.En;
        // Ileti dongusundeki hata iletisim kutusunda takilmasin, surec hata ile cikssin
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Theme.Set(false);
        FakePlan.Install();
        Updates.Fetcher = delegate { fetched++; return fakeUpdate; };   // deneme aga cikmaz
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        f = new MainForm(false);
        SetF("elevated", true);
        SetF("limiter", new GpuLimiter(delegate(int cap) { writes.Add(cap); return 0; }));
        foreach (Control c in F<TrackBar>("gpuSlider").Parent.Controls) c.Enabled = true;
        f.Shown += delegate
        {
            f.BeginInvoke((MethodInvoker)delegate
            {
                // Dugme ve anahtarlar Click'i yalniz fare noktasinda kendi pencereleri en ustteyse uretir
                f.TopMost = true;
                f.Activate();
                try { if (en) RunEn(); else { Run(); ResetForReal(); } }
                catch (Exception ex) { fails++; log.Add("HATA  istisna: " + ex); }
                log.Add(fails == 0 ? "TUMU GECTI" : "BASARISIZ: " + fails);
                File.WriteAllLines(Path.Combine(outDir, "drive.txt"), log.ToArray());
                typeof(MainForm).GetMethod("ExitApp", P).Invoke(f, null);
            });
        };
        Application.Run(f);
        return fails;
    }
}
