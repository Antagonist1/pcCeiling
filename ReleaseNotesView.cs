using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

// Sürüm notları penceresi: solda sürüm listesi, sağda seçili sürümün ana özeti ve gruplu madde kartları.
// Ölçüler ve renk rolleri docs\plan\2026-12-04-surum-notlari.md "Görev 2" tablosundan. Renkler Theme'den
// çizim anında okunur; ayrı etiket yok, her şey tek parça çizilir (taşma ölçümle önlenir).

// "yeni" ve "bu sürüm" hapı: pencerede ve Ayarlar › Hakkında'da tek çizim.
static class NotePill
{
    public const int Height = 18;
    static readonly Font font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.Left;

    public static int Width(string text)
    {
        return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, Height), Flags).Width + 14;
    }

    // filled: "yeni" (marka renginde dolu); değilse "bu sürüm" (zemin ve çizgi çerçeve, soluk yazı)
    public static void Draw(Graphics g, int x, int y, string text, bool filled)
    {
        Rectangle r = new Rectangle(x, y, Width(text), Height);
        SmoothingMode old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath path = NativePaint.Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), Height / 2f))
        {
            using (SolidBrush b = new SolidBrush(filled ? Theme.Accent : Theme.Tile)) g.FillPath(b, path);
            if (!filled) using (Pen p = new Pen(Theme.Border)) g.DrawPath(p, path);
        }
        g.SmoothingMode = old;
        Color ink = filled ? (Theme.Dark ? Theme.Back : Color.White) : Theme.Muted;
        TextRenderer.DrawText(g, text, font, new Rectangle(r.X, r.Y, r.Width, r.Height - 1), ink,
            Flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// Ayarlar › Hakkında'daki "yeni" hapı: NotePill'in tek çizimini küçük bir denetimde gösterir.
class NotePillView : Control
{
    readonly string label;

    public NotePillView(string text)
    {
        label = text;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        TabStop = false;
        Name = "notesPill";
        Size = new Size(NotePill.Width(text), NotePill.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        NotePill.Draw(e.Graphics, 0, 0, label, true);
    }
}

// Sol sütun: sürüm satırları. Seçimi, üstüne gelmeyi, odağı, oklarla gezmeyi ve kaydırmayı kendisi yönetir.
class VersionList : Control
{
    public const int Width0 = 180, RowHeight = 46, RowGap = 2, PadX = 10, PadY = 12;
    static readonly Font numFont = new Font("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly Font numBold = new Font("Segoe UI Semibold", 14f, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly Font dateFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    static CultureInfo tr { get { return Lang.Culture; } }   // tarih ve buyuk harf bicimi (dile gore)
    const TextFormatFlags One = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.Left | TextFormatFlags.EndEllipsis;

    readonly List<NoteVersion> items;
    readonly string running;
    readonly bool newPill;
    int selected, hot = -1, scroll;

    public event EventHandler SelectedChanged;

    public VersionList(List<NoteVersion> items, string running, bool newPill)
    {
        this.items = items;
        this.running = running;
        this.newPill = newPill;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Name = "notesList";
    }

    public int Count { get { return items.Count; } }

    public int SelectedIndex
    {
        get { return selected; }
        set
        {
            if (items.Count == 0) return;
            int v = Math.Max(0, Math.Min(items.Count - 1, value));
            if (v == selected) return;
            selected = v;
            EnsureVisible();
            Invalidate();
            if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
        }
    }

    // Seçimi olay vermeden koyar (açılışta)
    public void Preselect(int index)
    {
        if (items.Count == 0) return;
        selected = Math.Max(0, Math.Min(items.Count - 1, index));
        EnsureVisible();
    }

    public Rectangle RowRect(int i)
    {
        return new Rectangle(PadX, PadY + i * (RowHeight + RowGap) - scroll, Width - 2 * PadX, RowHeight);
    }

    int ContentHeight { get { return items.Count == 0 ? 0 : 2 * PadY + items.Count * RowHeight + (items.Count - 1) * RowGap; } }
    int MaxScroll { get { return Math.Max(0, ContentHeight - Height); } }

    void EnsureVisible()
    {
        if (items.Count == 0) return;
        Rectangle r = RowRect(selected);
        if (r.Top < PadY) scroll = Math.Max(0, scroll + r.Top - PadY);
        else if (r.Bottom > Height - PadY) scroll = Math.Min(MaxScroll, scroll + r.Bottom - (Height - PadY));
    }

    public void ScrollBy(int delta)
    {
        int next = Math.Max(0, Math.Min(MaxScroll, scroll + delta));
        if (next == scroll) return;
        scroll = next;
        Invalidate();
    }

    int RowAt(Point p)
    {
        for (int i = 0; i < items.Count; i++) if (RowRect(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = RowAt(e.Location);
        if (h != hot) { hot = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hot != -1) { hot = -1; Invalidate(); }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        int i = RowAt(e.Location);
        if (i >= 0) SelectedIndex = i;
    }

    protected override bool IsInputKey(Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Up: case Keys.Down: case Keys.Home: case Keys.End: case Keys.PageUp: case Keys.PageDown: return true;
        }
        return base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int page = Math.Max(1, Height / (RowHeight + RowGap) - 1);
        switch (e.KeyCode)
        {
            case Keys.Up: SelectedIndex = selected - 1; e.Handled = true; break;
            case Keys.Down: SelectedIndex = selected + 1; e.Handled = true; break;
            case Keys.Home: SelectedIndex = 0; e.Handled = true; break;
            case Keys.End: SelectedIndex = items.Count - 1; e.Handled = true; break;
            case Keys.PageUp: SelectedIndex = selected - page; e.Handled = true; break;
            case Keys.PageDown: SelectedIndex = selected + page; e.Handled = true; break;
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        scroll = Math.Min(scroll, MaxScroll);
    }

    // "bu sürüm" ya da "yeni" hapı: yalnız çalışan sürümde
    string PillOf(NoteVersion v, out bool filled)
    {
        filled = newPill;
        if (v.Version != running) return null;
        return newPill ? Lang.T("yeni", "new") : Lang.T("bu sürüm", "this version");
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Card);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < items.Count; i++)
        {
            Rectangle r = RowRect(i);
            if (r.Bottom < 0 || r.Top > Height) continue;
            NoteVersion v = items[i];
            bool sel = i == selected;
            if (sel || i == hot)
                using (GraphicsPath p = NativePaint.Round(r, 10))
                using (SolidBrush b = new SolidBrush(sel ? Theme.Track : Theme.Grid)) g.FillPath(b, p);
            if (sel && Focused)
                using (GraphicsPath p = NativePaint.Round(new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), 9))
                using (Pen pen = new Pen(Theme.Accent, 2)) g.DrawPath(pen, p);

            Font nf = sel ? numBold : numFont;
            int lineH = TextRenderer.MeasureText(v.Version, nf, new Size(int.MaxValue, int.MaxValue), One).Height;
            int dateH = v.Date.HasValue ? TextRenderer.MeasureText("0", dateFont, new Size(int.MaxValue, int.MaxValue), One).Height : 0;
            int top = r.Y + (RowHeight - lineH - dateH) / 2;
            int x = r.X + 12;
            bool filled;
            string pill = PillOf(v, out filled);
            int pillW = pill == null ? 0 : NotePill.Width(pill) + 8;
            int verW = Math.Min(TextRenderer.MeasureText(v.Version, nf, new Size(int.MaxValue, int.MaxValue), One).Width, r.Width - 24 - pillW);
            TextRenderer.DrawText(g, v.Version, nf, new Rectangle(x, top, verW + 2, lineH), Theme.Text, One);
            if (pill != null) NotePill.Draw(g, x + verW + 8, top + (lineH - NotePill.Height) / 2, pill, filled);
            if (v.Date.HasValue)
                TextRenderer.DrawText(g, v.Date.Value.ToString("d MMMM yyyy", tr), dateFont,
                    new Rectangle(x, top + lineH, r.Width - 24, dateH), Theme.Muted, One);
        }
        if (MaxScroll > 0)
        {
            int th = Math.Max(24, (int)((long)Height * Height / ContentHeight));
            int ty = (int)((long)(Height - th) * scroll / MaxScroll);
            using (GraphicsPath p = NativePaint.Round(new RectangleF(Width - 7, ty + 2, 3, th - 4), 1.5f))
            using (SolidBrush b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
        }
        using (Pen line = new Pen(Theme.Border)) g.DrawLine(line, Width - 1, 0, Width - 1, Height);
    }
}

// Sağ sütun: seçili sürümün başlığı, ana özeti ve gruplu kartları. Yerleşim bir kez hesaplanır, çizim yalnız okur.
class NotesPage : Control
{
    enum Role { Text, Muted, Accent, Caution, Good }
    enum OpKind { Text, Dot, Card, Line }

    class Op
    {
        public OpKind Kind;
        public Rectangle Rect;
        public string Text;
        public Font Font;
        public Role Role;
        public TextFormatFlags Flags;
    }

    const int PadL = 18, PadR = 18, PadT = 18, PadB = 4, CardPadX = 14, CardPadY = 9;
    static readonly Font headFont = new Font("Segoe UI Semibold", 16f, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly Font dateFont = new Font("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly Font sumFont = new Font("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly Font groupFont = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
    static readonly Font titleBold = new Font("Segoe UI Semibold", 13.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly Font titlePlain = new Font("Segoe UI", 13.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly Font detailFont = new Font("Segoe UI", 12.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    static CultureInfo tr { get { return Lang.Culture; } }   // tarih ve buyuk harf bicimi (dile gore)
    static string NotFound { get { return Lang.T("Sürüm notları bulunamadı.", "Release notes not found."); } }
    const TextFormatFlags Wrap = TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top;
    const TextFormatFlags Line1 = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.Left | TextFormatFlags.Top;

    readonly List<Op> ops = new List<Op>();
    NoteVersion version;
    int contentHeight;

    public string HeadingText = "";

    public NotesPage()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Name = "notesPage";
    }

    public int ContentHeight { get { return contentHeight; } }

    // Her metnin ve kartın sınırları (deneme: hiçbiri sayfa genişliğini aşmamalı)
    public List<Rectangle> Rects()
    {
        List<Rectangle> l = new List<Rectangle>();
        foreach (Op o in ops) l.Add(o.Rect);
        return l;
    }

    static Size Measure(string text, Font f, int width, TextFormatFlags flags)
    {
        return TextRenderer.MeasureText(text, f, new Size(width, int.MaxValue), flags);
    }

    // Sürümü ve genişliği verir; yüksekliği hesaplayıp döndürür
    public int ShowVersion(NoteVersion v, int width)
    {
        version = v;
        Width = width;
        Relayout();
        return contentHeight;
    }

    public void Relayout()
    {
        ops.Clear();
        int w = Width, x0 = PadL, inner = w - PadL - PadR, y = PadT;
        if (version == null)
        {
            HeadingText = "";
            AddText(NotFound, titlePlain, Role.Muted, x0, y, inner, Wrap);
            contentHeight = y + Measure(NotFound, titlePlain, inner, Wrap).Height + PadB;
            Height = contentHeight;
            Invalidate();
            return;
        }

        // Başlık: 0.12.1 · 5 Aralık 2026
        string dateText = version.Date.HasValue ? " · " + version.Date.Value.ToString("d MMMM yyyy", tr) : "";
        HeadingText = version.Version + dateText;
        Size hs = Measure(version.Version, headFont, inner, Line1);
        AddText(version.Version, headFont, Role.Text, x0, y, hs.Width + 2, Line1);
        int headH = hs.Height;
        if (dateText.Length > 0)
        {
            Size ds = Measure(dateText, dateFont, inner, Line1);
            int dx = x0 + hs.Width;
            AddText(dateText, dateFont, Role.Muted, dx, y + headH - ds.Height - 1, Math.Min(ds.Width + 2, x0 + inner - dx), Line1);
        }
        y += headH;

        // Ana özet
        if (version.Summary.Length > 0)
        {
            y += 6;
            Size ss = Measure(version.Summary, sumFont, inner, Wrap);
            AddText(version.Summary, sumFont, Role.Text, x0, y, inner, Wrap, ss.Height);
            y += ss.Height + 16;
        }
        else y += 12;

        // Gruplar
        foreach (NoteGroup g in version.Groups)
        {
            Role role = g.Kind == NoteKind.New ? Role.Accent : g.Kind == NoteKind.Changed ? Role.Caution
                      : g.Kind == NoteKind.Fixed ? Role.Good : Role.Muted;
            string label = g.Name.ToUpper(tr) + " · " + g.Items.Count;
            Size ls = Measure(label, groupFont, inner, Line1);
            Op dot = new Op();
            dot.Kind = OpKind.Dot; dot.Role = role;
            dot.Rect = new Rectangle(x0, y + (ls.Height - 7) / 2, 7, 7);
            ops.Add(dot);
            AddText(label, groupFont, role, x0 + 14, y, Math.Min(ls.Width + 2, inner - 14), Line1);
            y += ls.Height + 6;

            // Kart: önce metinler ölçülür, sonra kart ve çizgiler arkaya eklenir
            int cardTop = y, textW = inner - 2 * CardPadX;
            List<Op> body = new List<Op>();
            List<int> lines = new List<int>();
            int iy = cardTop;
            for (int i = 0; i < g.Items.Count; i++)
            {
                NoteItem it = g.Items[i];
                bool split = it.Detail.Length > 0;
                Font tf = split ? titleBold : titlePlain;
                int ty = iy + CardPadY;
                Size ts = Measure(it.Title, tf, textW, Wrap);
                body.Add(NewText(it.Title, tf, Role.Text, x0 + CardPadX, ty, textW, Wrap, ts.Height));
                int bottom = ty + ts.Height;
                if (split)
                {
                    int dy = bottom + 2;
                    Size dsz = Measure(it.Detail, detailFont, textW, Wrap);
                    body.Add(NewText(it.Detail, detailFont, Role.Muted, x0 + CardPadX, dy, textW, Wrap, dsz.Height));
                    bottom = dy + dsz.Height;
                }
                iy = bottom + CardPadY;
                if (i < g.Items.Count - 1) lines.Add(iy);
            }
            Op card = new Op();
            card.Kind = OpKind.Card;
            card.Rect = new Rectangle(x0, cardTop, inner, iy - cardTop);
            ops.Add(card);
            foreach (int ly in lines)
            {
                Op line = new Op();
                line.Kind = OpKind.Line;
                line.Rect = new Rectangle(x0 + CardPadX, ly, inner - 2 * CardPadX, 1);
                ops.Add(line);
            }
            ops.AddRange(body);
            y = iy + 14;
        }
        contentHeight = y + PadB;
        Height = contentHeight;
        Invalidate();
    }

    static Op NewText(string text, Font f, Role role, int x, int y, int w, TextFormatFlags flags, int h)
    {
        Op o = new Op();
        o.Kind = OpKind.Text; o.Text = text; o.Font = f; o.Role = role; o.Flags = flags;
        o.Rect = new Rectangle(x, y, w, h);
        return o;
    }

    void AddText(string text, Font f, Role role, int x, int y, int w, TextFormatFlags flags)
    {
        AddText(text, f, role, x, y, w, flags, Measure(text, f, w, flags).Height);
    }

    void AddText(string text, Font f, Role role, int x, int y, int w, TextFormatFlags flags, int h)
    {
        ops.Add(NewText(text, f, role, x, y, w, flags, h));
    }

    static Color ColorOf(Role r)
    {
        switch (r)
        {
            case Role.Muted: return Theme.Muted;
            case Role.Accent: return Theme.Accent;
            case Role.Caution: return Theme.Caution;
            case Role.Good: return Theme.Good;
            default: return Theme.Text;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (Op o in ops)
        {
            switch (o.Kind)
            {
                case OpKind.Card:
                    using (GraphicsPath p = NativePaint.Round(o.Rect, 8))
                    {
                        using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                        using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
                    }
                    break;
                case OpKind.Line:
                    using (Pen pen = new Pen(Theme.Back)) g.DrawLine(pen, o.Rect.Left, o.Rect.Top, o.Rect.Right, o.Rect.Top);
                    break;
                case OpKind.Dot:
                    using (SolidBrush b = new SolidBrush(ColorOf(o.Role))) g.FillEllipse(b, o.Rect);
                    break;
                default:
                    TextRenderer.DrawText(g, o.Text, o.Font, o.Rect, ColorOf(o.Role), o.Flags);
                    break;
            }
        }
    }
}

// Pencerenin kendisi: 700 piksel genişlik, Windows'un kendi başlık çubuğu, Esc kapatır.
class ReleaseNotesForm : Form, IMessageFilter
{
    public readonly VersionList VerList;
    public readonly NotesPage Page;
    public readonly Panel RightPane;
    readonly List<NoteVersion> versions;

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    const int WM_MOUSEWHEEL = 0x020A;

    // running: çalışan sürüm (pencere onunla açılır), newPill: çalışan sürüm satırında "yeni" mi yazsın
    public ReleaseNotesForm(List<NoteVersion> versions, string running, bool newPill, Font font, Control owner)
    {
        this.versions = versions;
        Text = Lang.T("Sürüm notları", "Release notes");
        Font = font;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        BackColor = Theme.Back;
        Rectangle wa = (owner == null ? Screen.PrimaryScreen : Screen.FromControl(owner)).WorkingArea;
        ClientSize = new Size(700, Math.Min(560, wa.Height - 48));

        VerList = new VersionList(versions, running, newPill);
        VerList.SetBounds(0, 0, VersionList.Width0, ClientSize.Height);
        Controls.Add(VerList);

        RightPane = new Panel();
        RightPane.Name = "notesScroll";
        RightPane.AutoScroll = true;
        RightPane.BackColor = Theme.Back;
        RightPane.SetBounds(VersionList.Width0, 0, ClientSize.Width - VersionList.Width0, ClientSize.Height);
        Controls.Add(RightPane);

        Page = new NotesPage();
        RightPane.Controls.Add(Page);

        VerList.SelectedChanged += delegate { ShowSelected(); };
        VerList.Preselect(IndexOf(ReleaseNotes.Heading(versions, running)));
        ShowSelected();
        ActiveControl = VerList;

        KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        HandleCreated += delegate { ThemeApplier.TitleBar(this); };
        Application.AddMessageFilter(this);
        FormClosed += delegate { Application.RemoveMessageFilter(this); };
    }

    int IndexOf(string version)
    {
        for (int i = 0; i < versions.Count; i++) if (versions[i].Version == version) return i;
        return 0;
    }

    void ShowSelected()
    {
        int w = RightPane.ClientSize.Width;
        if (RightPane.Width - SystemInformation.VerticalScrollBarWidth < w) w = RightPane.Width - SystemInformation.VerticalScrollBarWidth;
        RightPane.AutoScrollPosition = new Point(0, 0);
        Page.Location = new Point(0, 0);
        Page.ShowVersion(versions.Count == 0 ? null : versions[VerList.SelectedIndex], w);
        RightPane.AutoScrollMinSize = new Size(0, Page.ContentHeight);
        RightPane.AutoScrollPosition = new Point(0, 0);
    }

    // Tekerlek, odakta ne olursa olsun imlecin üstündeki sütunu kaydırır
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WM_MOUSEWHEEL || !IsHandleCreated) return false;
        Control under = Control.FromHandle(WindowFromPoint(Cursor.Position));
        if (under == null || (under != this && !Contains(under))) return false;
        int delta = (short)(((long)m.WParam >> 16) & 0xFFFF);
        int step = -delta * 60 / 120;
        if (under == VerList) VerList.ScrollBy(step);
        else RightPane.AutoScrollPosition = new Point(0, -RightPane.AutoScrollPosition.Y + step);
        return true;
    }
}
