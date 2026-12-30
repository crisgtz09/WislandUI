param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class GalleryDockProbe
{
    private delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Rect rect);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    public static Rect? DockBounds(int process)
    {
        Rect? result = null;
        EnumWindows((h,l) => {
            GetWindowThreadProcessId(h, out uint pid);
            if (pid != (uint)process || !IsWindowVisible(h)) return true;
            var title = new StringBuilder(256); GetWindowText(h, title, title.Capacity);
            if (title.ToString() == "WislandUI - Dock" && GetWindowRect(h, out Rect rect))
            { result = rect; return false; }
            return true;
        }, IntPtr.Zero);
        return result;
    }
}
'@
$process = Start-Process -FilePath (Join-Path (Resolve-Path $Directory) 'WislandUI.exe') -ArgumentList '--gallery' -PassThru
try {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $processCondition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id)
    $doneCondition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::NameProperty, 'Listo')
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        if ($process.HasExited) { throw 'Gallery process exited during startup.' }
        $windows = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $processCondition)
        $done = $null
        foreach ($window in $windows) {
            $done = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $doneCondition)
            if ($done) { break }
        }
        if ($done) { break }
        Start-Sleep -Milliseconds 250
    } while ([DateTime]::UtcNow -lt $deadline)
    if (-not $done) { throw 'Gallery action was unavailable.' }
    $galleryBounds = $window.Current.BoundingRectangle
    foreach ($name in @('Batería','Memoria','Calendario','Reproducción')) {
        $add = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, "$name — Añadir")
        $remove = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, "$name — Quitar")
        if (-not $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $add) -and
            -not $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $remove)) { throw "Widget catalog item missing: $name" }
    }
    $dock = $null
    $deadline = [datetime]::UtcNow.AddSeconds(10)
    do {
        $dock = [GalleryDockProbe]::DockBounds($process.Id)
        if ($null -ne $dock) { break }
        Start-Sleep -Milliseconds 250
    } while ([datetime]::UtcNow -lt $deadline)
    if ($null -eq $dock) { throw 'Dock was not visible while editing widgets' }
    if ($galleryBounds.Left -lt $dock.Right -and $galleryBounds.Right -gt $dock.Left -and
        $galleryBounds.Top -lt $dock.Bottom -and $galleryBounds.Bottom -gt $dock.Top) {
        throw 'Widget gallery overlaps the Dock'
    }
    try {
        Add-Type -AssemblyName System.Drawing
        $bitmap = [System.Drawing.Bitmap]::new([int]$galleryBounds.Width, [int]$galleryBounds.Height)
        try {
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try { $graphics.CopyFromScreen([int]$galleryBounds.X, [int]$galleryBounds.Y, 0, 0, $bitmap.Size) }
            finally { $graphics.Dispose() }
            $bitmap.Save((Join-Path (Get-Location) 'chrome-preview/widget-gallery.png'), [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $bitmap.Dispose() }
    } catch { Write-Warning "Live gallery screenshot unavailable: $_" }
    $done.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        Start-Sleep -Milliseconds 250
        $open = $false
        foreach ($window in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $processCondition)) {
            if ($window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $doneCondition)) {
                $open = $true
                break
            }
        }
        $process.Refresh()
        if ($process.HasExited) { throw "WislandUI exited after saving ($($process.ExitCode))." }
    } while ($open -and [DateTime]::UtcNow -lt $deadline)
    if ($open) { throw 'Gallery remained open after saving.' }
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}
