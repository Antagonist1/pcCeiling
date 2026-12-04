using System.Collections.Generic;

// Komut satiri bayraklari (Program.Main). Saf kural: testlenir.
class CommandLine
{
    public bool Tray;        // --tray: pencere acmadan tepside basla
    public bool EnableFan;   // --enable-fan: (UAC ile yukseltilmis) yonetici gorevini kur
    public bool FromTask;    // --elevated: zamanlanmis gorevden (yonetici olarak) baslatildi
    public bool Restart;     // --restart: dil degisince program kendini yeniden acti
    public bool Reset;       // --reset: sinirlari geri al ve cik

    // Onceki ornegin mutex'i birakmasi beklenir (kendi kendini yeniden baslatan ya da yukseltilen ornek)
    public bool Handoff { get { return FromTask || EnableFan || Restart; } }

    // Yonetici modu acik ama yetki yoksa gorev uzerinden yukseltilerek yeniden baslanabilir mi? Yeniden acilista ve gorevden gelende hayir.
    public bool MayRunTask { get { return !FromTask && !EnableFan && !Restart; } }

    public static CommandLine Parse(IEnumerable<string> args)
    {
        List<string> a = new List<string>(args);
        return new CommandLine
        {
            Tray = a.Contains("--tray"), EnableFan = a.Contains("--enable-fan"), FromTask = a.Contains("--elevated"),
            Restart = a.Contains("--restart"), Reset = a.Contains("--reset")
        };
    }
}
