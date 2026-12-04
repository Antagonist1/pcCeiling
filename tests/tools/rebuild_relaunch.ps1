param($sp)
$D = Split-Path (Split-Path $PSScriptRoot)   # proje kokunu betigin yerinden bul (tests, tools, kok)
$sw=[Diagnostics.Stopwatch]::StartNew(); while((Get-Process pcCeiling -ErrorAction SilentlyContinue) -and $sw.Elapsed.TotalMinutes -lt 9.5){ Start-Sleep -Milliseconds 700 }
if(Get-Process pcCeiling -ErrorAction SilentlyContinue){ "hala acik"; return }
"" | & cmd.exe /c "`"$D\build.bat`"" | Select-String "Derleme|error|BASARISIZ"
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @"
using System; using System.Drawing; using System.Runtime.InteropServices;
public static class WR { [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 struct RECT { public int L,T,R,B; }
 public static void Shot(IntPtr h, string path){ RECT r; GetWindowRect(h, out r); using(var b=new Bitmap(r.R-r.L, r.B-r.T)) { using(var g=Graphics.FromImage(b)){ g.CopyFromScreen(r.L, r.T, 0, 0, b.Size); } b.Save(path);} } }
"@
Start-Process "$D\pcCeiling.exe"
$p=$null; for($i=0;$i -lt 40;$i++){ Start-Sleep -Milliseconds 300; $p = Get-Process pcCeiling -ErrorAction SilentlyContinue | ? { $_.MainWindowHandle -ne 0 } | Select -First 1; if($p){break} }
Start-Sleep 5; [WR]::SetForegroundWindow($p.MainWindowHandle) | Out-Null; Start-Sleep -Milliseconds 700
"baslik: $($p.MainWindowTitle)"
[WR]::Shot($p.MainWindowHandle, (Join-Path $sp "main_tabs.png"))
