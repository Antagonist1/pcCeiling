using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

// Gercek WinMemory yoklamasi: yalniz kendi baslattigi bir cocuk sureci bosaltir (baska surece dokunmaz).
// Derleme ve calistirma: tests\tools\ram-gercek.ps1
class RamReal
{
    static int failed;
    static void Check(string name, bool ok, string detail)
    {
        if (!ok) failed++;
        if (!ok) Console.WriteLine("HATA  " + name + "  -> " + detail);
    }

    static int Main()
    {
        IMemory mem = new WinMemory();
        double avail = mem.AvailMb();
        Check("bos RAM okunur", avail > 100 && avail < 1024 * 1024, avail.ToString());

        // 300 MB ayirip dokunan, 60 sn bekleyen cocuk
        ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
            "-NoProfile -Command \"$a = New-Object byte[] 300MB; for($i=0;$i -lt $a.Length;$i+=4096){$a[$i]=1}; Start-Sleep 60\"");
        psi.CreateNoWindow = true;
        psi.UseShellExecute = false;
        Process child = Process.Start(psi);
        try
        {
            ProcInfo me = null;
            for (int i = 0; i < 60 && (me == null || me.WorkingSet < 250L * 1024 * 1024); i++)
            {
                Thread.Sleep(500);
                foreach (ProcInfo p in mem.Processes()) if (p.Pid == child.Id) me = p;
            }
            Check("cocuk surec listede ve 250 MB+ tutuyor", me != null && me.WorkingSet >= 250L * 1024 * 1024, me == null ? "yok" : (me.WorkingSet >> 20) + " MB");
            Check("surec adi .exe ile", me != null && me.Name == "powershell.exe", me == null ? "yok" : me.Name);
            Check("kendi sureci listede degil", !mem.Processes().Exists(delegate(ProcInfo p) { return p.Pid == Process.GetCurrentProcess().Id; }), "var");

            double availBefore = mem.AvailMb();
            bool ok = mem.Trim(child.Id);
            double availNow = mem.AvailMb();
            Thread.Sleep(3000);
            double availLater = mem.AvailMb();
            Console.WriteLine("bos RAM: onceki " + Math.Round(availBefore) + " MB, hemen sonra " + Math.Round(availNow) + " MB, 3 sn sonra " + Math.Round(availLater) + " MB");
            child.Refresh();
            double after = child.WorkingSet64 / (1024.0 * 1024);
            Check("Trim basarili", ok, "false");
            Check("calisma kumesi kuculdu", me != null && after < me.WorkingSet / (1024.0 * 1024) / 2, "sonra " + after + " MB");
            Console.WriteLine("calisma kumesi: " + (me == null ? 0 : me.WorkingSet >> 20) + " MB -> " + Math.Round(after) + " MB");

            Check("var olmayan surece Trim false", !mem.Trim(999999), "true");
            Check("on pencere kimligi okunur (gorunmeyebilir: -1 olabilir)", mem.ForegroundPid() >= -1, "");
        }
        finally
        {
            try { child.Kill(); } catch { }
        }
        Console.WriteLine(failed == 0 ? "RAM GERCEK: tamam" : "RAM GERCEK: " + failed + " hata");
        return failed == 0 ? 0 : 1;
    }
}
