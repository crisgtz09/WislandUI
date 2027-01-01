param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class WorkAreaProbe {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, out Rect area, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, uint attribute, out Rect area, int size);
    public static Rect Work() { Rect rect; if (!SystemParametersInfo(48, 0, out rect, 0)) throw new Exception("Work area unavailable"); return rect; }
    public static Rect Frame(IntPtr window) { Rect rect; if (DwmGetWindowAttribute(window, 9, out rect, Marshal.SizeOf(typeof(Rect))) != 0) throw new Exception("Window frame unavailable"); return rect; }
    public static bool Same(Rect a, Rect b) { return a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom; }
}
'@
$before = [WorkAreaProbe]::Work()
$form = [System.Windows.Forms.Form]::new()
$form.Text = 'External maximized window check'
$form.Show()
$form.WindowState = 'Maximized'
[System.Windows.Forms.Application]::DoEvents()
$process = Start-Process -FilePath (Join-Path (Resolve-Path $Directory) 'WislandUI.exe') -ArgumentList '--appbar-check' -PassThru
try {
    $deadline = [datetime]::UtcNow.AddSeconds(45)
    do {
        [System.Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 200
        $work = [WorkAreaProbe]::Work()
        if ($process.HasExited) { throw 'WislandUI exited before registration.' }
        if ($work.Top -ge $before.Top + 38 -and $work.Bottom -le $before.Bottom - 65) { break }
    } while ([datetime]::UtcNow -lt $deadline)
    if ($work.Top -lt $before.Top + 38 -or $work.Bottom -gt $before.Bottom - 65) { throw "Appbars failed to reserve work area: $($work.Top)..$($work.Bottom)" }
    $deadline = [datetime]::UtcNow.AddSeconds(10)
    do {
        [System.Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 200
        $frame = [WorkAreaProbe]::Frame($form.Handle)
        if ($frame.Top -ge $work.Top - 2 -and $frame.Bottom -le $work.Bottom + 2) { break }
    } while ([datetime]::UtcNow -lt $deadline)
    if ($frame.Top -lt $work.Top - 2 -or $frame.Bottom -gt $work.Bottom + 2) { throw "Previously maximized window overlaps appbars: $($frame.Top)..$($frame.Bottom)" }
    Write-Host 'Existing maximized window respects the work area.'
    Stop-Process -Id $process.Id -Force
    $process.WaitForExit()
    $deadline = [datetime]::UtcNow.AddSeconds(15)
    do {
        [System.Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 250
        $work = [WorkAreaProbe]::Work()
        if ([WorkAreaProbe]::Same($before, $work)) { break }
    } while ([datetime]::UtcNow -lt $deadline)
    if (-not [WorkAreaProbe]::Same($before, $work)) { throw 'Appbar work area did not recover after process termination.' }
    Write-Host 'Appbar work area restored after termination.'
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $form.Dispose()
}
