using System;
using System.Drawing;
using System.Windows.Forms;

// Iki duzen: Wide (16:9, ayar icin, 3 sutun) ve Tall (dik ekran, izleme icin, 2 sutun).
// Her sayfanin kart dikdortgenleri duzen basina bir tabloda (Slots); saf veri, birim testiyle sinanir.
enum LayoutMode { Wide, Tall }
enum PageKind { Limit, Monitor, Settings }

static class PageGrid
{
    public const int Width = 362, Gap = 8, Margin = 12;

    // Sutun col, span sutun genisliginde, top'tan baslayan height boyunda kart yuvasi
    public static Rectangle R(int col, int span, int top, int height)
    {
        return new Rectangle(Margin + col * (Width + Margin), top, span * Width + (span - 1) * Margin, height);
    }

    public static Size SizeFor(LayoutMode m)
    {
        return m == LayoutMode.Wide ? new Size(1134, 700) : new Size(760, 1340);
    }

    // Wide, ancak pencere (cerceve dahil) calisma alanina hem enine hem boyuna sigarsa
    public static LayoutMode ModeFor(Rectangle workArea, Size frame)
    {
        Size w = SizeFor(LayoutMode.Wide);
        return w.Width + frame.Width <= workArea.Width && w.Height + frame.Height <= workArea.Height
            ? LayoutMode.Wide : LayoutMode.Tall;
    }

    // Kart sirasi: Limit [cpu, gpu, profiles, now]; Monitor [strip, cpu, gpu, fps, disk, net, top];
    // Settings [start, view, behavior, heat, profiles, about] (boy = 40 + satir x 64 + 8; view 3 satir: Tema, Dil, Yenileme).
    // Rectangle.Empty = o duzende kart yok.
    public static Rectangle[] Slots(PageKind page, LayoutMode m)
    {
        bool wide = m == LayoutMode.Wide;
        switch (page)
        {
            case PageKind.Limit:
                return wide
                    ? new Rectangle[] { R(0, 1, 12, 676), R(1, 1, 12, 676), R(2, 1, 12, 380), R(2, 1, 400, 288) }
                    : new Rectangle[] { R(0, 1, 12, 900), R(1, 1, 12, 900), R(0, 1, 920, 408), R(1, 1, 920, 408) };
            case PageKind.Monitor:
                // Ayni tipteki kartlar ayni boyda: islemci/ekran karti (tip 1), fps/depolama/ag (tip 2), liste (tip 3)
                return wide
                    ? new Rectangle[] { R(0, 3, 12, 72), R(0, 1, 92, 452), R(1, 1, 92, 452), R(2, 1, 494, 194),
                                        R(2, 1, 92, 193), R(2, 1, 293, 193), R(0, 2, 552, 136) }
                    : new Rectangle[] { R(0, 2, 12, 188), R(0, 1, 208, 514), R(1, 1, 208, 514), R(0, 2, 730, 223),
                                        R(0, 1, 961, 223), R(1, 1, 961, 223), R(0, 2, 1192, 136) };
            default:
                return wide
                    ? new Rectangle[] { R(0, 1, 12, 240), R(0, 1, 260, 240), R(1, 1, 12, 304), R(1, 1, 324, 304),
                                        R(2, 1, 12, 304), R(2, 1, 324, 240) }
                    : new Rectangle[] { R(0, 1, 12, 240), R(0, 1, 572, 240), R(0, 1, 260, 304), R(1, 1, 12, 304),
                                        R(1, 1, 324, 304), R(1, 1, 636, 240) };
        }
    }

    // Kartlari yuvalariyla yerlestirir (null atlanir). Bos yuvada kart gizlenir, dolu yuvada gosterilir.
    // Kaydirilmis sayfada konum kaydirma ofsetine gore verilir.
    public static void Arrange(Panel page, Control[] cards, Rectangle[] slots)
    {
        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] == null) continue;
            Rectangle r = i < slots.Length ? slots[i] : Rectangle.Empty;
            if (r.IsEmpty) { cards[i].Visible = false; continue; }
            r.Offset(page.AutoScrollPosition);
            cards[i].Bounds = r;
            cards[i].Visible = true;
        }
    }
}
