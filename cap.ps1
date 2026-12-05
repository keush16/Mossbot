Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class WCap {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
}
"@
$p = Get-Process Unity | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
$r = New-Object WCap+RECT
[void][WCap]::GetWindowRect($p.MainWindowHandle, [ref]$r)
$w = $r.R - $r.L; $h = $r.B - $r.T
"HWND=$($p.MainWindowHandle) ${w}x${h} title=$($p.MainWindowTitle)"
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
$ok = [WCap]::PrintWindow($p.MainWindowHandle, $hdc, 2)
$g.ReleaseHdc($hdc)
$out = 'C:\Users\seung\mossbot\unity_now.png'
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
"PRINT=$ok saved=$out"
Get-Item $out | Format-List Length,LastWriteTime | Out-String
"PLAYLOG=" + (Get-Item 'C:\Users\seung\mossbot\play.log').LastWriteTime + " len=" + (Get-Item 'C:\Users\seung\mossbot\play.log').Length
"PLAY TAIL:"
Get-Content 'C:\Users\seung\mossbot\play.log' -Tail 15
