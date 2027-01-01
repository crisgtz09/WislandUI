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
    [DllImport("user32.dll", SetLastError = true)] public static extern uint GetGuiResources(IntPtr process, uint type);
    private delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Rect rect);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    public static Rect? DockBounds(int process) => Bounds(process, "WislandUI - Dock");
    public static Rect? Bounds(int process, string name)
    {
        Rect? result = null;
        EnumWindows((h,l) => {
            GetWindowThreadProcessId(h, out uint pid);
            if (pid != (uint)process || !IsWindowVisible(h)) return true;
            var title = new StringBuilder(256); GetWindowText(h, title, title.Capacity);
            if (title.ToString() == name && GetWindowRect(h, out Rect rect))
            { result = rect; return false; }
            return true;
        }, IntPtr.Zero);
        return result;
    }
}
'@
$capture = Join-Path $env:LOCALAPPDATA 'WislandUI\chrome-visual-check\widget-gallery.png'
if (Test-Path $capture) { Remove-Item -LiteralPath $capture }
$renderLog = Join-Path $env:LOCALAPPDATA 'WislandUI\render.log'
$initialLog = if (Test-Path $renderLog) { (Get-Item $renderLog).Length } else { 0 }
$process = Start-Process -FilePath (Join-Path (Resolve-Path $Directory) 'WislandUI.exe') -ArgumentList '--gallery','--panel-visual-check' -PassThru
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
    $deadline = [datetime]::UtcNow.AddSeconds(15)
    while (-not (Test-Path $capture) -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 200 }
    if (-not (Test-Path $capture)) { throw 'Gallery visual render missing.' }
    Copy-Item -LiteralPath $capture -Destination (Join-Path (Get-Location) 'chrome-preview/widget-gallery.png')
    $gdiSamples = @()
    foreach ($cycle in 1..5) {
        foreach ($name in @('Digital','Grande','Analógico','Pequeño','Vertical','Mediano','Digital')) {
            $byName = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name)
            $byButton = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
            $condition = [System.Windows.Automation.AndCondition]::new($byName, $byButton)
            $action = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
            if (-not $action) { throw "Clock editor action missing: $name" }
            $action.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            Start-Sleep -Milliseconds 600
            if ($process.HasExited) { throw "Preview exited after editing: $name" }
            if ($null -eq [GalleryDockProbe]::Bounds($process.Id, 'WislandUI - Editor de reloj')) { throw "Clock editor not visible after: $name" }
        }
        $count = [GalleryDockProbe]::GetGuiResources($process.Handle, 0)
        if ($count -eq 0) { throw 'Could not measure GDI objects in the preview process.' }
        $gdiSamples += $count
    }
    Write-Host "GDI objects after equivalent edit cycles: $($gdiSamples -join ', ')"
    if ([int]$gdiSamples[-1] - [int]$gdiSamples[0] -gt 24) { throw 'GDI handle growth exceeded the edit-cycle tolerance.' }
    Start-Sleep -Seconds 2
    if ((Test-Path $renderLog) -and (Get-Item $renderLog).Length -gt $initialLog) {
        Get-Content $renderLog -Tail 30
        throw 'Paint failure while editing and resizing widgets.'
    }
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

