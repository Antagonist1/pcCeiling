using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

// Sistem izleyicinin ozet seridi: profil kutusu + FPS, islemci, ekran karti, bellek.
// Metinler (SummaryText) saf, birim testiyle sinanir; renkler cizim aninda Theme'den okunur.

static class SummaryText
{
    // {deger, alt yazi}. Oyun yoksa 0 FPS yazilmaz.
    public static string[] Fps(string game, double fps, double low1)
    {
        if (game == null) return new string[] { Lang.T("oyun yok", "no game"), "" };
        return new string[] { fps.ToString("F0", CultureInfo.InvariantCulture), Lang.T("%1 düşük ", "1% low ") + low1.ToString("F0", CultureInfo.InvariantCulture) };
    }

    // Islemci ve ekran karti ayni bicim: {buyuk yazi (kullanim), yan yazinin sicaklik parcasi, kalani (frekans)}.
    // Okunamayan sicaklik ya da frekans (NaN, eksi, 0 MHz) yazilmaz; okunamayan kullanim cizgi olur.
    public static string[] Cpu(double tempC, double mhz, double usePct)
    {
        string use = usePct >= 0 ? Lang.Pct(usePct.ToString("F0", CultureInfo.InvariantCulture)) : "—";
        string temp = tempC >= 0 ? tempC.ToString("F0", CultureInfo.InvariantCulture) + " °C" : "";
        string freq = mhz > 0 ? (mhz / 1000.0).ToString("F2", Lang.Culture) + " GHz" : "";
        if (temp.Length > 0 && freq.Length > 0) freq = " · " + freq;
        return new string[] { use, temp, freq };
    }

    public static string[] Gpu(bool present, double tempC, double mhz, double usePct)
    {
        return present ? Cpu(tempC, mhz, usePct) : new string[] { Lang.T("yok", "none"), "", "" };
    }
}

enum StatTone { Text, Accent, Muted, Warn }

// Tek kutu: ustte soluk etiket, altta kalin deger, yaninda yan yazi. Yan yazi iki parca: kendi rengi olan
// on parca (sicaklik) ve arkasindaki alt yazi. Deger hic sarmaz.
class StatBox : Control
{
    const int Pad = 12, SideGap = 8;
    const TextFormatFlags Measure = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

    string caption = "", value = "", lead = "", sub = "";
    StatTone tone = StatTone.Text, leadTone = StatTone.Muted, subTone = StatTone.Muted;
    readonly Font captionFont, valueFont;

    public StatBox(string caption)
    {
        this.caption = caption;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        TabStop = false;
        captionFont = new Font("Segoe UI", 12.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        valueFont = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Point);
    }

    public string Value { get { return value; } }
    public string Lead { get { return lead; } }
    public string Sub { get { return sub; } }
    public StatTone Tone { get { return tone; } }
    public StatTone LeadTone { get { return leadTone; } }
    public StatTone SubTone { get { return subTone; } }

    public void Set(string newValue, string newSub, StatTone newTone, StatTone newSubTone, string newLead = "", StatTone newLeadTone = StatTone.Muted)
    {
        if (value == newValue && sub == newSub && tone == newTone && subTone == newSubTone && lead == newLead && leadTone == newLeadTone) return;
        value = newValue; sub = newSub; tone = newTone; subTone = newSubTone; lead = newLead; leadTone = newLeadTone;
        Invalidate();
    }

    int WidthOf(string text, Font font)
    {
        return text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, new Size(1000, 100), Measure).Width;
    }

    // Deger ve yan yazinin tamami kutuya kesilmeden siger mi
    public bool TextFits()
    {
        int side = WidthOf(lead + sub, Font);
        return WidthOf(value, valueFont) + (side > 0 ? SideGap + side : 0) <= Width - 2 * Pad;
    }

    static Color ToneColor(StatTone t)
    {
        return t == StatTone.Accent ? Theme.Accent : t == StatTone.Muted ? Theme.Muted : t == StatTone.Warn ? Theme.Warn : Theme.Text;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { captionFont.Dispose(); valueFont.Dispose(); }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Card);
        using (Pen p = new Pen(Theme.Border)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);

        const TextFormatFlags one = Measure | TextFormatFlags.EndEllipsis | TextFormatFlags.Left;
        bool roomy = Height >= 72;
        int top = roomy ? 8 : 6, bottom = Height - (roomy ? 10 : 8);
        TextRenderer.DrawText(g, caption, captionFont, new Rectangle(Pad, top, Width - 2 * Pad, 16), Theme.Muted, one | TextFormatFlags.Top);

        Rectangle line = new Rectangle(Pad, top + 16, Width - 2 * Pad, bottom - top - 16);
        int vw = Math.Min(WidthOf(value, valueFont), line.Width);
        TextRenderer.DrawText(g, value, valueFont, new Rectangle(line.X, line.Y, vw, line.Height), ToneColor(tone), one | TextFormatFlags.Bottom);
        int x = line.X + vw + SideGap;
        DrawSide(g, lead, leadTone, x, line, one);
        // Alt yazinin yeri "butun yazi eksi alt yazi": tek parcanin olculen eni kenar payi tasir, ona eklemek bosluk acar
        DrawSide(g, sub, subTone, x + WidthOf(lead + sub, Font) - WidthOf(sub, Font), line, one);
    }

    void DrawSide(Graphics g, string text, StatTone t, int x, Rectangle line, TextFormatFlags flags)
    {
        int room = line.Right - x;
        if (text.Length == 0 || room <= 12) return;
        TextRenderer.DrawText(g, text, Font, new Rectangle(x, line.Y, room, line.Height - 2), ToneColor(t), flags | TextFormatFlags.Bottom);
    }
}

class SummaryStrip : Panel
{
    public readonly ThemedCombo Profile = new ThemedCombo();
    public readonly StatBox FpsBox = new StatBox("FPS"), CpuBox = new StatBox(Lang.T("İşlemci", "CPU")),
                            GpuBox = new StatBox(Lang.T("Ekran kartı", "GPU")), MemBox = new StatBox(Lang.T("Bellek", "Memory"));
    public readonly Label ProfileLimit = new Label();   // genis duzende secili profilin sinirlari, kutunun altinda
    public readonly Label ProfileLead = new Label();    // ayni satirin basinda dikkat renginde "degisti" (varsa)
    readonly Panel profileBox = new Panel();
    LayoutMode layout = LayoutMode.Wide;

    public SummaryStrip()
    {
        BackColor = Theme.Back;

        profileBox.BackColor = Theme.Card;
        profileBox.Paint += delegate(object s, PaintEventArgs e)
        {
            using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, profileBox.Width - 1, profileBox.Height - 1);
        };
        ProfileLimit.AutoSize = false;
        ProfileLimit.AutoEllipsis = true;
        ProfileLimit.UseMnemonic = false;
        ProfileLimit.ForeColor = Theme.Muted;
        ProfileLimit.BackColor = Theme.Card;
        ProfileLimit.Font = new Font("Segoe UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
        ProfileLead.AutoSize = false;
        ProfileLead.UseMnemonic = false;
        ProfileLead.ForeColor = Theme.Warn;
        ProfileLead.BackColor = Theme.Card;
        ProfileLead.Font = ProfileLimit.Font;
        Profile.Placeholder = Lang.T("Profil yok", "No profile");
        Profile.DropDownStyle = ComboBoxStyle.DropDownList;
        profileBox.Controls.Add(Profile);
        profileBox.Controls.Add(ProfileLimit);
        profileBox.Controls.Add(ProfileLead);
        Controls.Add(profileBox);
        Controls.Add(FpsBox);
        Controls.Add(CpuBox);
        Controls.Add(GpuBox);
        Controls.Add(MemBox);
        SetFps(null, 0, 0);
        SetGpu(false, 0, 0, 0);
    }

    // Secili profil ya da ozeti degisince: alttaki satiri ve kutudaki alt yaziyi yeniler
    public void ShowLimit()
    {
        object sel = Profile.SelectedItem;
        string lead = sel == null || Profile.SubLead == null ? "" : Profile.SubLead(sel) ?? "";
        string sub = sel == null || Profile.SubText == null ? "" : Profile.SubText(sel);
        ProfileLead.Text = lead;
        ProfileLimit.Text = lead.Length > 0 ? "· " + sub : sub;
        PlaceLimit();
        Profile.Invalidate();
    }

    // "degisti" kisa bir parca: sinirlarin yazisi hemen yaninda baslar
    void PlaceLimit()
    {
        int w = profileBox.Width - 24;
        if (w <= 0) return;
        int lw = ProfileLead.Text.Length == 0 ? 0 : Math.Min(w, TextRenderer.MeasureText(ProfileLead.Text, ProfileLead.Font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 4);
        ProfileLead.SetBounds(12, 42, lw, 16);
        ProfileLead.Visible = lw > 0 && layout == LayoutMode.Wide;
        ProfileLimit.SetBounds(12 + lw, 42, w - lw, 16);
    }

    // game == null: oyun yok (soluk deger)
    public void SetFps(string game, double fps, double low1)
    {
        string[] t = SummaryText.Fps(game, fps, low1);
        FpsBox.Set(t[0], t[1], game == null ? StatTone.Muted : StatTone.Accent, StatTone.Muted);
    }

    public void SetCpu(double tempC, double mhz, double usePct)
    {
        SetLoad(CpuBox, SummaryText.Cpu(tempC, mhz, usePct), tempC);
    }

    public void SetGpu(bool present, double tempC, double mhz, double usePct)
    {
        if (!present) { GpuBox.Set(SummaryText.Gpu(false, 0, 0, 0)[0], "", StatTone.Muted, StatTone.Muted); return; }
        SetLoad(GpuBox, SummaryText.Gpu(true, tempC, mhz, usePct), tempC);
    }

    // Buyuk yazi her zaman duz yazi rengi (oyunda %100 normaldir); yalniz sicaklik parcasi 80 derecede sararir
    static void SetLoad(StatBox box, string[] t, double tempC)
    {
        box.Set(t[0], t[2], StatTone.Text, StatTone.Muted, t[1], Theme.ForTemp(tempC) == Theme.Warn ? StatTone.Warn : StatTone.Muted);
    }

    public void SetMem(double pct, double usedGb, double totalGb)
    {
        StatTone t = pct >= 90 ? StatTone.Warn : StatTone.Text;
        CultureInfo tr = Lang.Culture;
        MemBox.Set(Lang.Pct(pct.ToString("F0", CultureInfo.InvariantCulture)),
            usedGb.ToString("F1", tr) + " / " + totalGb.ToString("F1", tr) + " GB", t, StatTone.Muted);
    }

    // Wide: bes kutu yan yana (profil %22). Tall: profil tam genislik 44 px, altinda 2x2 kutu (64 px), aralik 8.
    public void Arrange(LayoutMode m)
    {
        layout = m;
        DoArrange();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        DoArrange();
    }

    void DoArrange()
    {
        const int gap = 8;
        int w = Width, h = Height;
        if (w <= 0 || h <= 0) return;
        if (layout == LayoutMode.Wide)
        {
            int pw = (int)Math.Round((w - 4 * gap) * 0.22);
            int bw = (w - 4 * gap - pw) / 4;
            profileBox.SetBounds(0, 0, pw, h);
            StatBox[] boxes = new StatBox[] { FpsBox, CpuBox, GpuBox, MemBox };
            for (int i = 0; i < 4; i++)
                boxes[i].SetBounds(pw + gap + i * (bw + gap), 0, i == 3 ? w - (pw + gap + 3 * (bw + gap)) : bw, h);
            Profile.SetBounds(12, 8, pw - 24, Profile.Height);
        }
        else
        {
            const int top = 44;
            int bw = (w - gap) / 2, bh = (h - top - 2 * gap) / 2;
            profileBox.SetBounds(0, 0, w, top);
            FpsBox.SetBounds(0, top + gap, bw, bh);
            CpuBox.SetBounds(bw + gap, top + gap, w - bw - gap, bh);
            GpuBox.SetBounds(0, top + gap + bh + gap, bw, bh);
            MemBox.SetBounds(bw + gap, top + gap + bh + gap, w - bw - gap, bh);
            Profile.SetBounds(12, (top - Profile.Height) / 2, w - 24, Profile.Height);
        }
        ProfileLimit.Visible = layout == LayoutMode.Wide;
        PlaceLimit();
        Profile.InlineSub = layout != LayoutMode.Wide;
        Profile.Invalidate();
    }
}
