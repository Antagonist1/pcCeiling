using System.Globalization;

// Arayuz dili: Turkce ya da English. Varsayilan Turkce; Main ayardan kurar.
// Yazi biciimi: Lang.T("Turkce", "English").
enum UiLang { Tr, En }

static class Lang
{
    public static UiLang Current = UiLang.Tr;

    // choice: 0 Otomatik (Windows dili), 1 Turkce, 2 English. Bozuk secim Otomatik gibi davranir.
    public static UiLang Resolve(int choice, bool windowsTr)
    {
        if (choice == 1) return UiLang.Tr;
        if (choice == 2) return UiLang.En;
        return windowsTr ? UiLang.Tr : UiLang.En;
    }

    public static bool WindowsIsTurkish()
    {
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
    }

    public static string T(string tr, string en)
    {
        return Current == UiLang.En ? en : tr;
    }

    // Ayarlar > Gorunum > Dil satirinin aciklamasi: secim cozumlenince su an calisan dilden farkliysa Restart
    // (rozet + "Simdi yeniden ac"), degilse Otomatik ya da elle secilmis.
    public enum NoteKind { Restart, Auto, Manual }

    public static NoteKind LangNote(int choice, bool windowsTr, UiLang running)
    {
        if (Resolve(choice, windowsTr) != running) return NoteKind.Restart;
        return choice == 1 || choice == 2 ? NoteKind.Manual : NoteKind.Auto;
    }

    public static string LangNoteText(NoteKind kind, bool windowsTr)
    {
        if (kind == NoteKind.Auto)
            return string.Format(Lang.T("Otomatik: Windows dili ({0}).", "Auto: Windows language ({0})."),
                windowsTr ? Lang.T("Türkçe", "Turkish") : Lang.T("İngilizce", "English"));
        if (kind == NoteKind.Manual) return Lang.T("Windows dilinden bağımsız.", "Ignores the Windows language.");
        return "";
    }

    // Yuzde: "%80" (Turkce) / "80%" (English)
    public static string Pct(string value) { return Current == UiLang.En ? value + "%" : "%" + value; }
    public static string Pct(int value) { return Pct(value.ToString(CultureInfo.InvariantCulture)); }

    // Gorunen sayilarin bicimi (virgul / nokta). Ad karsilastirmasi ve ayar dosyasi bunu kullanmaz.
    public static CultureInfo Culture
    {
        get { return CultureInfo.GetCultureInfo(Current == UiLang.En ? "en-US" : "tr-TR"); }
    }
}
