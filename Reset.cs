using System;
using System.Collections.Generic;
using System.Diagnostics;

// Programin --reset secenegi: programin koydugu her seyi geri alir ve cikar (kaldirici bunu cagirir).
// Pencere acmaz. Ayar dosyasina dokunmaz (profiller kullanicinin).
// Her adim ayri denenir; biri basarisiz olsa da digerleri yapilir. Donus: basarisiz adimlarin adlari (bos = tamam).
static class UndoLimits
{
    // gpuUnlock: ekran karti frekans kilidini kaldirir, NVML hata kodu (0 tamam). removeRun / removeTask: Windows ile baslat kaydi ve yonetici gorevi.
    public static List<string> Run(Func<int> gpuUnlock, Action removeRun, Action removeTask)
    {
        List<string> failed = new List<string>();

        // Islemci: tavan kalkar, en yuksek durum %100, turbo kapaliysa acilir. En dusuk durum (programin 5'e cektigi) ve guc modu elle degistirilmez.
        try
        {
            string error = CpuRules.Write(Side(true), Side(false), PowerLimit.Writer);
            if (error != null) failed.Add(Lang.T("islemci: ", "CPU: ") + error);
        }
        catch (Exception ex) { failed.Add(Lang.T("islemci: ", "CPU: ") + ex.Message); }

        try
        {
            int code = gpuUnlock();
            if (code != 0) failed.Add(Lang.T("ekran karti: NVML ", "GPU: NVML ") + code);
        }
        catch (Exception ex) { failed.Add(Lang.T("ekran karti: ", "GPU: ") + ex.Message); }

        try { removeRun(); }
        catch (Exception ex) { failed.Add(Lang.T("Windows ile baslat: ", "Start with Windows: ") + ex.Message); }

        try { removeTask(); }
        catch (Exception ex) { failed.Add(Lang.T("yonetici gorevi: ", "admin task: ") + ex.Message); }

        return failed;
    }

    // Bir kaynagin sinirsiz hali. Turbo okunamiyorsa ya da zaten aciksa dokunulmaz (-1).
    static CpuSide Side(bool ac)
    {
        uint a, d;
        int boost = -1;
        if (PowerLimit.Reader(PowerLimit.BoostMode, out a, out d) && (ac ? a : d) == 0) boost = 1;
        return new CpuSide(0, boost, 100);
    }

    // Programin baska calisan ornegini kapatir (yonetici olarak calisabilir; kaldirici de yonetici). Kapatilamayan sayisi doner.
    public static int CloseOthers(string processName)
    {
        int stuck = 0;
        int self = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcessesByName(processName))
        {
            using (p)
            {
                if (p.Id == self) continue;
                try
                {
                    p.Kill();
                    p.WaitForExit(5000);
                }
                catch (Exception) { stuck++; }
            }
        }
        return stuck;
    }
}
