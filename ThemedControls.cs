using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Ortak acilir kutu ve kaydirici gorunumu (docs\tasarim\2026-12-02-dropdown-slider-taslak.html).
// Ikisi de Windows'un yerel denetiminin alt sinifi: klavye, fare ve erisilebilirlik oldugu gibi
// kalir; yalniz boyama degisir. Renkler her cizimde Theme'den okunur.
static class NativePaint
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public int fErase;
        public RECT rcPaint;
        public int fRestore;
        public int fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] rgbReserved;
    }

    [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT ps);
    [DllImport("user32.dll")] public static extern bool InvalidateRect(IntPtr hWnd, IntPtr rect, bool erase);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, out RECT lParam);

    public const int WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014, WM_LBUTTONDOWN = 0x0201;

    // Tek bir bitmap'e cizip ekrana basar (titreme yok)
    public static Rectangle Paint(Control c, Action<Graphics> draw)
    {
        PAINTSTRUCT ps;
        IntPtr hdc = BeginPaint(c.Handle, out ps);
        try
        {
            int w = c.ClientSize.Width, h = c.ClientSize.Height;
            if (w > 0 && h > 0)
            {
                using (Bitmap bmp = new Bitmap(w, h))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        draw(g);
                    }
                    using (Graphics screen = Graphics.FromHdc(hdc)) screen.DrawImageUnscaled(bmp, 0, 0);
                }
            }
        }
        finally
        {
            EndPaint(c.Handle, ref ps);
        }
        return Rectangle.FromLTRB(ps.rcPaint.Left, ps.rcPaint.Top, ps.rcPaint.Right, ps.rcPaint.Bottom);
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = radius * 2;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Alpha(Color c, int a)
    {
        return Color.FromArgb(a, c.R, c.G, c.B);
    }
}

// Iki satirli liste ogesi: ustte ad, altinda kucuk soluk satir. Hiz sinirindaki profil listesi ve acilir kutu ortak kullanir.
static class TwoLineRow
{
    public const int Height = 40;
    public const TextFormatFlags OneLine = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                           TextFormatFlags.VerticalCenter | TextFormatFlags.Left;

    public static Font SubFont()
    {
        return new Font("Segoe UI", 8f);
    }

    const TextFormatFlags Measure = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

    public static int Width(string text, Font font)
    {
        return text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, Size.Empty, Measure).Width;
    }

    // Alt satir: [lead dikkat renginde] [" · " + sub soluk] [struck ustu cizili soluk, yer kalirsa].
    // r: satirin yazi alani (sol bosluk ve sag rozet payi dusulmus)
    public static void Draw(Graphics g, Rectangle r, string name, string sub, Font font, Color nameColor, bool bold, bool italic,
                            string lead = "", string struck = "")
    {
        FontStyle style = (bold ? FontStyle.Bold : FontStyle.Regular) | (italic ? FontStyle.Italic : FontStyle.Regular);
        using (Font f = new Font(font, style))
            TextRenderer.DrawText(g, name, f, new Rectangle(r.X, r.Y + 4, r.Width, 18), nameColor, OneLine);
        using (Font small = SubFont())
        {
            DrawSub(g, small, r.X, r.Y + 22, r.Right, sub, lead, struck);
        }
    }

    // Alt satiri x'ten right'a kadar cizer; yazinin bittigi x'i doner (kapali kutu satir ici yazisi da bunu kullanir)
    public static int DrawSub(Graphics g, Font small, int x, int y, int right, string sub, string lead, string struck)
    {
        if (lead.Length > 0)
        {
            int w = Math.Min(Width(lead, small), right - x);
            TextRenderer.DrawText(g, lead, small, new Rectangle(x, y, w, 14), Theme.Warn, OneLine);
            x += w;
            sub = " · " + sub;
        }
        int sw = Math.Min(Width(sub, small), Math.Max(0, right - x));
        TextRenderer.DrawText(g, sub, small, new Rectangle(x, y, sw, 14), Theme.Muted, OneLine);
        x += sw;
        int room = right - x - 8;
        if (struck.Length > 0 && room >= 30)
            using (Font strike = new Font(small, FontStyle.Strikeout))
                TextRenderer.DrawText(g, struck, strike, new Rectangle(x + 8, y, room, 14), Theme.Muted, OneLine);
        return x;
    }
}

class ThemedCombo : ComboBox
{
    bool hot;
    int openIndex = -1;   // liste acilirken secili olan satir; acikken fare gezince SelectedIndex satirlarla birlikte kayar
    Func<object, string> subText;
    public bool InlineSub;   // kapali kutuda alt satir adin saginda soluk yazilir
    // Varsa alt satirin basinda dikkat renginde yazilir ("degisti"); null ya da "" = yok
    public Func<object, string> SubLead;
    public string Placeholder = "";   // secim yokken kutuda soluk yazilir ("Profil yok")

    string LeadOf(object item)
    {
        return SubLead == null || item == null ? "" : SubLead(item) ?? "";
    }

    // Verilirse liste ogeleri iki satirli olur (null: tek satir). Variable cizim: ItemHeight kapali kutunun boyunda kalir.
    public Func<object, string> SubText
    {
        get { return subText; }
        set
        {
            subText = value;
            DrawMode = value == null ? DrawMode.OwnerDrawFixed : DrawMode.OwnerDrawVariable;
            IntegralHeight = value == null;   // bastan: acilirken degisirse kutu yeniden kurulur, liste kapanir
        }
    }

    public ThemedCombo()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 26;
        MouseEnter += delegate { hot = true; Invalidate(); };
        MouseLeave += delegate { hot = false; Invalidate(); };
        GotFocus += delegate { Invalidate(); };
        LostFocus += delegate { Invalidate(); };
        DropDown += delegate { Invalidate(); };
        DropDownClosed += delegate { Invalidate(); };
        EnabledChanged += delegate { Invalidate(); };
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativePaint.WM_ERASEBKGND)
        {
            m.Result = (IntPtr)1;
            return;
        }
        if (m.Msg == NativePaint.WM_PAINT)
        {
            NativePaint.Paint(this, DrawClosed);
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    void DrawClosed(Graphics g)
    {
        Color corner = Parent != null ? Parent.BackColor : Theme.Card;
        g.Clear(corner);
        RectangleF box = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        bool active = Enabled && (DroppedDown || Focused || hot);
        using (GraphicsPath path = NativePaint.Round(box, 8))
        {
            using (SolidBrush fill = new SolidBrush(Theme.Input)) g.FillPath(fill, path);
            using (Pen line = new Pen(active ? (DroppedDown || Focused ? Theme.Accent : Theme.Muted) : Theme.Border, 1f)) g.DrawPath(line, path);
        }
        Color ink = Enabled ? Theme.Text : Theme.Muted;
        Rectangle textRect = new Rectangle(10, 0, Width - 10 - 30, Height);
        string text = SelectedIndex < 0 ? Placeholder : GetItemText(SelectedItem);
        if (SelectedIndex < 0) ink = Theme.Muted;
        Rectangle nameRect = textRect;
        if (InlineSub && subText != null && SelectedIndex >= 0)
        {
            // ad en cok %60; kalan yere soluk alt satir
            nameRect.Width = Math.Min(TextRenderer.MeasureText(text, Font, textRect.Size, TwoLineRow.OneLine).Width, textRect.Width * 60 / 100);
            int x = nameRect.Right + 10;
            string lead = LeadOf(SelectedItem), sub = subText(SelectedItem);
            using (Font small = TwoLineRow.SubFont())
            {
                if (lead.Length > 0)
                {
                    int lw = Math.Min(TwoLineRow.Width(lead, small), textRect.Right - x);
                    TextRenderer.DrawText(g, lead, small, new Rectangle(x, 0, lw, Height), Theme.Warn, Theme.Input, TwoLineRow.OneLine);
                    x += lw;
                    sub = " · " + sub;
                }
                TextRenderer.DrawText(g, sub, small, new Rectangle(x, 0, Math.Max(0, textRect.Right - x), Height), Theme.Muted, Theme.Input,
                    TwoLineRow.OneLine);
            }
        }
        TextRenderer.DrawText(g, text, Font, nameRect, ink, Theme.Input, TwoLineRow.OneLine);

        // ok isareti: acikken yukari doner
        float cx = Width - 17, cy = Height / 2f;
        float dy = DroppedDown ? -2.5f : 2.5f;
        using (Pen p = new Pen(Theme.Muted, 1.6f))
        {
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            g.DrawLines(p, new PointF[] { new PointF(cx - 4, cy - dy), new PointF(cx, cy + dy), new PointF(cx + 4, cy - dy) });
        }
    }

    protected override void OnMeasureItem(MeasureItemEventArgs e)
    {
        base.OnMeasureItem(e);
        if (subText != null) e.ItemHeight = TwoLineRow.Height;
    }

    // Iki satirli liste en uzun satir sigacak kadar kutudan genis, satirlarin hepsi gorunecek kadar yuksek acilir
    protected override void OnDropDown(EventArgs e)
    {
        openIndex = SelectedIndex;
        if (subText != null)
        {
            // olcumde EndEllipsis yok: sinirsiz boyda yalniz "..." eni doner
            const TextFormatFlags measure = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            int widest = 0;
            using (Font bold = new Font(Font, FontStyle.Bold))   // secili satir kalin yazilir
            using (Font small = TwoLineRow.SubFont())
                foreach (object item in Items)
                {
                    widest = Math.Max(widest, TextRenderer.MeasureText(GetItemText(item), bold, Size.Empty, measure).Width);
                    string lead = LeadOf(item), sub = subText(item);
                    if (lead.Length > 0) sub = lead + " · " + sub;
                    widest = Math.Max(widest, TextRenderer.MeasureText(sub, small, Size.Empty, measure).Width);
                }
            if (Items.Count > MaxDropDownItems) widest += SystemInformation.VerticalScrollBarWidth;
            int room = Screen.FromControl(this).WorkingArea.Right - PointToScreen(Point.Empty).X;
            DropDownWidth = ProfileText.ListWidth(widest, Width, room);
            DropDownHeight = Math.Max(1, Math.Min(Items.Count, MaxDropDownItems)) * TwoLineRow.Height + 2;
        }
        base.OnDropDown(e);
    }

    // Kalin ve mavi "secili" satir: liste acikken fare gezdikce SelectedIndex kayar, o yuzden acilis anindaki secim sayilir
    internal static int ChosenRow(bool dropped, int openIndex, int selectedIndex)
    {
        return dropped ? openIndex : selectedIndex;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool chosen = e.Index == ChosenRow(DroppedDown, openIndex, SelectedIndex);
        bool over = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (SolidBrush back = new SolidBrush(Theme.Card)) e.Graphics.FillRectangle(back, e.Bounds);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        RectangleF cell = new RectangleF(e.Bounds.X + 3, e.Bounds.Y + 1, e.Bounds.Width - 6, e.Bounds.Height - 2);
        if (over || chosen)
        {
            using (GraphicsPath path = NativePaint.Round(cell, 7))
            using (SolidBrush b = new SolidBrush(over && !chosen ? Theme.Tile : NativePaint.Alpha(Theme.Accent, 46)))
                e.Graphics.FillPath(b, path);
            if (over && chosen)
                using (GraphicsPath path = NativePaint.Round(cell, 7))
                using (SolidBrush b = new SolidBrush(NativePaint.Alpha(Theme.Accent, 70)))
                    e.Graphics.FillPath(b, path);
        }
        object item = Items[e.Index];
        if (subText != null)
        {
            string lead = LeadOf(item);
            TwoLineRow.Draw(e.Graphics, new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height),
                GetItemText(item), subText(item), Font, lead.Length > 0 ? Theme.Muted : Theme.Text, chosen, false, lead);
            return;
        }
        using (Font f = new Font(Font, chosen ? FontStyle.Bold : FontStyle.Regular))
            TextRenderer.DrawText(e.Graphics, GetItemText(item), f,
                new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height), Theme.Text, Color.Empty,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

class ThemedSlider : TrackBar
{
    bool hot, drag;
    internal Rectangle Painted;   // son boyamada ekrana basilan alan

    public ThemedSlider()
    {
        TickStyle = TickStyle.None;
        AutoSize = false;
        SetStyle(ControlStyles.Selectable, true);
        MouseEnter += delegate { hot = true; Invalidate(); };
        MouseLeave += delegate { hot = false; Invalidate(); };
        GotFocus += delegate { Invalidate(); };
        LostFocus += delegate { Invalidate(); };
        EnabledChanged += delegate { Invalidate(); };
    }

    NativePaint.RECT ThumbRect()
    {
        NativePaint.RECT r;
        NativePaint.SendMessage(Handle, 0x0419, IntPtr.Zero, out r);   // TBM_GETTHUMBRECT
        return r;
    }

    NativePaint.RECT ChannelRect()
    {
        NativePaint.RECT r;
        NativePaint.SendMessage(Handle, 0x041A, IntPtr.Zero, out r);   // TBM_GETCHANNELRECT
        return r;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativePaint.WM_ERASEBKGND)
        {
            m.Result = (IntPtr)1;
            return;
        }
        if (m.Msg == NativePaint.WM_PAINT)
        {
            // Windows yalniz kendi kucuk topuz alanini yeniler; bizim topuz + hale daha buyuk, eski
            // yerde yarim halka kalirdi. Sebep ne olursa olsun her boyamada tumunu ciz.
            NativePaint.InvalidateRect(Handle, IntPtr.Zero, false);
            Painted = NativePaint.Paint(this, DrawAll);
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == NativePaint.WM_LBUTTONDOWN && Enabled)
        {
            // cubuga tiklaninca deger oraya atlar ve surukleme basliyor
            int x = (short)((long)m.LParam & 0xFFFF), y = (short)(((long)m.LParam >> 16) & 0xFFFF);
            NativePaint.RECT t = ThumbRect();
            Rectangle hit = Rectangle.FromLTRB(t.Left - 5, t.Top - 5, t.Right + 5, t.Bottom + 5);
            if (!hit.Contains(x, y))
            {
                NativePaint.RECT ch = ChannelRect();
                int tw = Math.Max(1, t.Right - t.Left);
                double span = Math.Max(1, ch.Right - ch.Left - tw);
                double frac = Math.Max(0, Math.Min(1, (x - (ch.Left + tw / 2.0)) / span));
                Value = Minimum + (int)Math.Round(frac * (Maximum - Minimum));
                t = ThumbRect();
                int cx = (t.Left + t.Right) / 2, cy = (t.Top + t.Bottom) / 2;
                m.LParam = (IntPtr)((cy << 16) | (cx & 0xFFFF));
            }
            drag = true;
            Focus();
            Invalidate();
        }
        base.WndProc(ref m);
        if (m.Msg == 0x0202 || m.Msg == 0x0215)   // WM_LBUTTONUP, WM_CAPTURECHANGED
        {
            drag = false;
            Invalidate();
        }
    }

    void DrawAll(Graphics g)
    {
        g.Clear(BackColor);
        NativePaint.RECT ch = ChannelRect(), t = ThumbRect();
        float cy = Height / 2f;
        float cx = (t.Left + t.Right) / 2f;
        float left = ch.Left, right = ch.Right;
        if (right - left < 4) { left = 8; right = Width - 8; }

        Color fillColor = Enabled ? Theme.Accent : Theme.Muted;
        using (GraphicsPath track = NativePaint.Round(new RectangleF(left, cy - 2, right - left, 4), 2))
        {
            using (SolidBrush b = new SolidBrush(Theme.Track)) g.FillPath(b, track);
            using (Pen p = new Pen(Theme.Border, 1f)) g.DrawPath(p, track);
        }
        if (cx > left)
            using (GraphicsPath fill = NativePaint.Round(new RectangleF(left, cy - 2, Math.Max(4, cx - left), 4), 2))
            using (SolidBrush b = new SolidBrush(fillColor)) g.FillPath(b, fill);

        if (Enabled && (hot || drag || Focused))
            using (SolidBrush halo = new SolidBrush(NativePaint.Alpha(Theme.Accent, 46)))
                g.FillEllipse(halo, cx - 14, cy - 14, 28, 28);
        using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillEllipse(b, cx - 9, cy - 9, 18, 18);
        using (Pen p = new Pen(fillColor, 2f)) g.DrawEllipse(p, cx - 9, cy - 9, 18, 18);
    }
}

// Ortak sayi kutusu (docs\tasarim\2026-12-02-sayi-kutusu-taslak.html): acilir kutuyla ayni boy (32 px),
// 8 px kose, sagda ust uste ince oklar. Yerel NumericUpDown'in yazi alani ve ok dugmeleri boyutu
// ve konumu disaridan degistirilemedigi icin (UpDownBase kilitliyor) kutu sifirdan yazildi;
// kullanim ayni: Minimum, Maximum, Value, ValueChanged. Klavye (yazma, ust/alt ok, Enter) ve tekerlek calisir.
class ThemedNumber : Control
{
    public const int BoxHeight = 32, SpinWidth = 22;
    readonly TextBox edit = new TextBox();
    decimal min = 0, max = 100, val, inc = 1;
    int decimals;
    bool hot, pressedUp, pressedDown, setting;
    public event EventHandler ValueChanged;

    public ThemedNumber()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.Opaque, true);
        TabStop = false;
        edit.BorderStyle = BorderStyle.None;
        edit.MaxLength = 3;
        edit.TabStop = true;
        Controls.Add(edit);
        edit.GotFocus += delegate { edit.SelectAll(); Invalidate(); };
        edit.LostFocus += delegate { Commit(); Invalidate(); };
        edit.MouseEnter += delegate { SetHot(true); };
        edit.MouseLeave += delegate { SetHot(false); };
        edit.MouseWheel += delegate(object o, MouseEventArgs e) { if (edit.Focused && e.Delta != 0) Step(e.Delta > 0 ? 1 : -1); };
        edit.KeyPress += delegate(object o, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter) { Commit(); edit.SelectAll(); e.Handled = true; return; }
            bool sep = decimals > 0 && (e.KeyChar == ',' || e.KeyChar == '.');
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && !sep) e.Handled = true;
        };
        edit.KeyDown += delegate(object o, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) { Step(1); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Down) { Step(-1); e.Handled = true; e.SuppressKeyPress = true; }
        };
        MouseEnter += delegate { SetHot(true); };
        MouseLeave += delegate { SetHot(false); };
        EnabledChanged += delegate { edit.Enabled = Enabled; Invalidate(); };
        UpdateText();
    }

    public decimal Minimum
    {
        get { return min; }
        set { min = value; if (max < min) max = min; Value = val; }
    }

    public decimal Maximum
    {
        get { return max; }
        set { max = value; if (min > max) min = max; Value = val; }
    }

    // Ondalik basamak sayisi (0: tamsayi). Yazi dile gore virgullu ya da noktali gorunur; yazarken ikisi de olur.
    public int Decimals
    {
        get { return decimals; }
        set { decimals = Math.Max(0, Math.Min(3, value)); edit.MaxLength = decimals > 0 ? 4 : 3; Value = val; UpdateText(); }
    }

    public decimal Increment { get { return inc; } set { inc = value; } }   // ok ve tekerlek adimi

    public string EditText { get { return edit.Text; } }

    // Aralik disi deger sinira kirpilir (yerel kutu burada hata verirdi); ondalik sayiya yuvarlanir
    public decimal Value
    {
        get { return val; }
        set
        {
            decimal v = Math.Round(Math.Max(min, Math.Min(max, value)), decimals);
            bool changed = v != val;
            val = v;
            UpdateText();
            if (changed && ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }

    void UpdateText()
    {
        setting = true;
        edit.Text = decimals == 0 ? ((int)val).ToString() : val.ToString("F" + decimals, Lang.Culture);
        setting = false;
        Invalidate();
    }

    public void Step(int d)
    {
        Commit();
        Value = val + d * inc;
        edit.SelectAll();
    }

    // Yazilan sayiyi dogrular; gecersizse eski degeri geri yazar
    void Commit()
    {
        if (setting) return;
        decimal n;
        if (decimal.TryParse(edit.Text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out n)) Value = n;
        UpdateText();
    }

    void SetHot(bool value)
    {
        if (!value) value = ClientRectangle.Contains(PointToClient(Cursor.Position));
        if (hot == value) return;
        hot = value;
        Invalidate();
    }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        base.SetBoundsCore(x, y, width, BoxHeight, specified);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int h = Math.Min(edit.PreferredHeight, Height - 6);
        edit.SetBounds(10, (Height - h) / 2, Math.Max(10, Width - 10 - SpinWidth), h);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        edit.Focus();
    }

    int HitSpin(int x, int y)
    {
        if (x < Width - SpinWidth || x >= Width || y < 0 || y >= Height) return 0;
        return y < Height / 2 ? 1 : -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        int d = e.Button == MouseButtons.Left && Enabled ? HitSpin(e.X, e.Y) : 0;
        if (d != 0)
        {
            pressedUp = d > 0;
            pressedDown = d < 0;
            edit.Focus();
            Step(d);
            Invalidate();
            return;
        }
        edit.Focus();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (pressedUp || pressedDown) { pressedUp = pressedDown = false; Invalidate(); }
        base.OnMouseUp(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        SetHot(true);
        base.OnMouseMove(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Enabled && e.Delta != 0 && edit.Focused) Step(e.Delta > 0 ? 1 : -1);
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        RectangleF box = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        bool focused = edit.Focused;
        using (GraphicsPath path = NativePaint.Round(box, 8))
        {
            using (SolidBrush fill = new SolidBrush(Theme.Input)) g.FillPath(fill, path);
            using (Pen line = new Pen(Enabled ? (focused ? Theme.Accent : hot ? Theme.Muted : Theme.Border) : Theme.Border, 1f)) g.DrawPath(line, path);
        }
        edit.BackColor = Theme.Input;
        edit.ForeColor = Enabled ? Theme.Text : Theme.Muted;
        DrawArrow(g, 1, pressedUp);
        DrawArrow(g, -1, pressedDown);
    }

    void DrawArrow(Graphics g, int dir, bool down)
    {
        float half = Height / 2f;
        RectangleF cell = new RectangleF(Width - SpinWidth + 2, dir > 0 ? 3 : half, SpinWidth - 5, half - 3);
        if (Enabled && down)
            using (GraphicsPath path = NativePaint.Round(cell, 5))
            using (SolidBrush b = new SolidBrush(NativePaint.Alpha(Theme.Accent, 46))) g.FillPath(b, path);
        float cx = cell.X + cell.Width / 2, cy = cell.Y + cell.Height / 2;
        float dy = dir > 0 ? -1.5f : 1.5f;
        using (Pen p = new Pen(Enabled ? Theme.Muted : Theme.Border, 1.6f))
        {
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            g.DrawLines(p, new PointF[] { new PointF(cx - 3.5f, cy - dy), new PointF(cx, cy + dy), new PointF(cx + 3.5f, cy - dy) });
        }
    }
}
