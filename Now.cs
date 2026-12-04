using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

// Hiz siniri sayfasinin "Su an" karti: satir verisi (saf, birim testiyle sinanir) ve onu cizen denetim.

// Bir satir: baslik, altinda soluk yan bilgi, sagda deger. Kind null ise Value duz yazi, degilse rozet metni.
class NowRow
{
    public string Title = "", Sub = "", Value = "";
    public BadgeKind? Kind;
}

// Satirlari ureten anlik durum. capAc/capDc MHz (0 = sinir yok); gpuNowW NaN = okunamadi.
class NowState
{
    public int capAc, capDc;
    public bool capUnknown;
    public bool gpuPresent, gpuNeedsAdmin, gpuError;
    public int gpuMode, gpuTargetW, gpuCapMhz;
    public double gpuNowW = double.NaN;
    public bool gameLimited;
    public string fanText, fanNote;   // fanText null = okunamadi; fanNote nedeni anlatir
    public FanRead fanRead;           // Sistem izleyici kartlari icin: durum ve ham sayilar
    public int[] fanRpm;
}

static class NowText
{
    const int OnTargetTolerance = 5;   // W: hedefe bu kadar yakin "hedefte" sayilir
    static CultureInfo tr { get { return Lang.Culture; } }   // gorunen sayi bicimi (dile gore)

    // "Prizde" = sarjda (sozluk: Plugged in)
    static string PluggedIn { get { return Lang.T("Prizde", "Plugged in"); } }

    static string Ghz(int mhz)
    {
        return (mhz / 1000.0).ToString("F2", tr) + " GHz";
    }

    static NowRow Plain(string title, string sub, string value)
    {
        return new NowRow { Title = title, Sub = sub, Value = value };
    }

    static NowRow Badged(string title, string sub, BadgeKind kind, string text)
    {
        return new NowRow { Title = title, Sub = sub, Value = text, Kind = kind };
    }

    public static List<NowRow> Rows(NowState s)
    {
        List<NowRow> rows = new List<NowRow>();

        // 1. Islemci tavani (prizde), altinda pil
        if (s.capUnknown)
            rows.Add(Badged(PluggedIn, "", BadgeKind.Neutral, BadgeText.Unreadable));
        else
        {
            string sub = s.capAc == s.capDc ? Lang.T("Pilde aynı", "Same on battery")
                       : Lang.T("Pilde ", "On battery ") + (s.capDc > 0 ? Ghz(s.capDc) : BadgeText.NoLimit);
            rows.Add(s.capAc > 0 ? Plain(PluggedIn, sub, Ghz(s.capAc))
                                 : Badged(PluggedIn, sub, BadgeKind.Neutral, BadgeText.NoLimit));
        }

        // 2. Ekran karti (yalniz NVIDIA varsa)
        if (s.gpuPresent) rows.Add(GpuRow(s));

        // 3. Oyunlarda
        rows.Add(Badged(Lang.T("Oyunlarda", "In games"), s.gameLimited ? Lang.T("Oyun Modu kapalı", "Game Mode off") : Lang.T("Oyun Modu açık", "Game Mode on"),
            s.gameLimited ? BadgeKind.Ok : BadgeKind.Warn,
            s.gameLimited ? BadgeText.GameLimited : BadgeText.GameIgnored));

        // 4. Fan
        string note = s.fanNote ?? "";
        rows.Add(s.fanText == null ? Badged("Fan", note, BadgeKind.Neutral, BadgeText.Unreadable)
                                   : Plain("Fan", note, s.fanText));
        return rows;
    }

    static NowRow GpuRow(NowState s)
    {
        NowRow row = GpuBadge(s);
        row.Title = Lang.T("Ekran kartı", "GPU");
        row.Sub = Lang.T("şu an ", "now ") + (double.IsNaN(s.gpuNowW) ? BadgeText.Unreadable : Math.Round(s.gpuNowW).ToString("F0", tr) + " W");
        return row;
    }

    // Ekran kartinin durum sozu ve rengi: Su an karti ile Sistem izleyicinin rozeti ayni yerden alir.
    // Frekans tavaninda Kind null (duz yazi).
    public static NowRow GpuBadge(NowState s)
    {
        if (s.gpuNeedsAdmin) return Badged("", "", BadgeKind.Neutral, BadgeText.NeedsAdmin);
        if (s.gpuError) return Badged("", "", BadgeKind.Danger, BadgeText.NotApplied);
        if (s.gpuMode == GpuLimiter.ModeClock && s.gpuCapMhz > 0)
            return Plain("", "", s.gpuCapMhz + Lang.T(" MHz tavan", " MHz ceiling"));
        if (s.gpuMode == GpuLimiter.ModePower && s.gpuTargetW > 0)
        {
            if (double.IsNaN(s.gpuNowW)) return Badged("", "", BadgeKind.Neutral, s.gpuTargetW + Lang.T(" W hedef", " W target"));
            double diff = s.gpuNowW - s.gpuTargetW;
            if (Math.Abs(diff) <= OnTargetTolerance)
                return Badged("", "", BadgeKind.Ok, s.gpuTargetW + " W " + BadgeText.OnTarget);
            return diff > 0 ? Badged("", "", BadgeKind.Warn, BadgeText.OverTarget)
                            : Badged("", "", BadgeKind.Ok, BadgeText.UnderTarget);
        }
        return Badged("", "", BadgeKind.Neutral, BadgeText.NoLimit);
    }
}

// Satirlari alt alta cizer: solda baslik ve soluk yan bilgi, sagda deger ya da rozet; arada ince cizgi.
class NowList : Control
{
    public const int RowHeight = 60;
    List<NowRow> rows = new List<NowRow>();
    string key = "";

    public NowList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
    }

    public int RowCount { get { return rows.Count; } }
    public List<NowRow> Rows { get { return rows; } }

    public void SetRows(List<NowRow> value)
    {
        List<string> parts = new List<string>();
        foreach (NowRow r in value) parts.Add(r.Title + "|" + r.Sub + "|" + r.Value + "|" + r.Kind);
        string k = string.Join("\n", parts.ToArray());
        if (k == key) return;   // saniyede bir cagrilir; degismediyse yeniden cizme
        key = k;
        rows = value;
        Invalidate();
    }

    static readonly Font pill = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    const TextFormatFlags One = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                TextFormatFlags.VerticalCenter | TextFormatFlags.Left;

    class Cells { public Rectangle Title, Sub, Value; }

    Cells Place(NowRow r, int top, Font valueFont)
    {
        int valueW = r.Kind != null ? Badge.Measure(r.Value, pill).Width
            : TextRenderer.MeasureText(r.Value, valueFont, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        int valueH = r.Kind != null ? Badge.BadgeHeight : valueFont.Height;
        Cells c = new Cells();
        c.Value = new Rectangle(Width - valueW, top + (RowHeight - valueH) / 2, valueW, valueH);
        int w = Math.Max(0, c.Value.Left - 12);
        bool hasSub = r.Sub.Length > 0;
        c.Title = new Rectangle(0, top + (hasSub ? 11 : 20), w, 20);
        c.Sub = new Rectangle(0, top + 32, w, 16);
        return c;
    }

    // Yazi sigmayan satirlari soyler (bos = hepsi sigiyor). Deneme (UiDrive) bunu sorar.
    public string Overflow()
    {
        string bad = "";
        using (Font bold = new Font(Font.FontFamily, 11f, FontStyle.Bold))
        using (Font small = new Font("Segoe UI", 8f))
        {
            for (int i = 0; i < rows.Count; i++)
            {
                Cells c = Place(rows[i], i * RowHeight, bold);
                Size t = TextRenderer.MeasureText(rows[i].Title, Font, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                if (t.Width > c.Title.Width) bad += " '" + rows[i].Title + "' basligi";
                Size s = TextRenderer.MeasureText(rows[i].Sub, small, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                if (s.Width > c.Sub.Width) bad += " '" + rows[i].Sub + "' yan bilgisi";
                if (c.Value.Left < 0) bad += " '" + rows[i].Value + "' degeri";
            }
        }
        return bad;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using (Font bold = new Font(Font.FontFamily, 11f, FontStyle.Bold))
        using (Font small = new Font("Segoe UI", 8f))
        using (Pen line = new Pen(Theme.Border))
        {
            for (int i = 0; i < rows.Count; i++)
            {
                NowRow r = rows[i];
                int top = i * RowHeight;
                if (i > 0) g.DrawLine(line, 0, top, Width, top);
                Cells c = Place(r, top, bold);
                TextRenderer.DrawText(g, r.Title, Font, c.Title, Theme.Text, One);
                if (r.Sub.Length > 0) TextRenderer.DrawText(g, r.Sub, small, c.Sub, Theme.Muted, One);
                if (r.Kind != null) Badge.Draw(g, c.Value, r.Kind.Value, r.Value, pill);
                else TextRenderer.DrawText(g, r.Value, bold, c.Value, Theme.Accent, One | TextFormatFlags.Right);
            }
        }
    }
}
