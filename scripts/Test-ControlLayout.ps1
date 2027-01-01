param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class ChromeVisibilityProbe {
    private delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int length);
    public static bool BothVisible(int process) {
        bool bar=false, dock=false;
        EnumWindows((h,l) => { GetWindowThreadProcessId(h, out uint pid); if (pid != (uint)process || !IsWindowVisible(h)) return true;
            var text = new StringBuilder(256); GetWindowText(h, text, text.Capacity);
            if (text.ToString() == "WislandUI - Barra superior") bar=true;
            if (text.ToString() == "WislandUI - Dock") dock=true;
            return true; }, IntPtr.Zero);
        return bar && dock;
    }
}
'@
$exe = Join-Path (Resolve-Path $Directory) 'WislandUI.exe'
function Invoke-PanelAction([int]$ProcessId, [string]$Name) {
    $byName = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    $byProcess = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $ProcessId)
    $deadline = [datetime]::UtcNow.AddSeconds(30)
    do {
        $windows = [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $byProcess)
        foreach ($window in $windows) {
            $item = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $byName)
            if ($item) {
                $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
                return
            }
        }
        Start-Sleep -Milliseconds 200
    } while ([datetime]::UtcNow -lt $deadline)
    throw "Control not found: $Name"
}
$capture = Join-Path $env:LOCALAPPDATA 'WislandUI\chrome-visual-check\control-center.png'
foreach ($action in @('Quitar Wi-Fi', 'Añadir Wi-Fi')) {
    if (Test-Path $capture) { Remove-Item -LiteralPath $capture }
    $process = Start-Process -FilePath $exe -ArgumentList '--control-center','--control-visual-check' -PassThru
    try {
        $deadline = [datetime]::UtcNow.AddSeconds(30)
        while (-not (Test-Path $capture) -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 250 }
        if (-not (Test-Path $capture)) { throw 'Control center visual render missing' }
        $deadline = [datetime]::UtcNow.AddSeconds(10)
        while (-not [ChromeVisibilityProbe]::BothVisible($process.Id) -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 250 }
        if (-not [ChromeVisibilityProbe]::BothVisible($process.Id)) { throw 'The bar and Dock were not visible with the control center open' }
        if ($action -eq 'Quitar Wi-Fi') { Copy-Item -LiteralPath $capture -Destination (Join-Path (Get-Location) 'chrome-preview/control-center.png') }
        Invoke-PanelAction $process.Id 'Editar'
        $editCapture = Join-Path (Split-Path $capture) 'control-center-edit.png'
        $deadline = [datetime]::UtcNow.AddSeconds(15)
        while (-not (Test-Path $editCapture) -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 200 }
        if (-not (Test-Path $editCapture)) { throw 'Control center editor visual render missing' }
        if ($action -eq 'Quitar Wi-Fi') { Copy-Item -LiteralPath $editCapture -Destination (Join-Path (Get-Location) 'chrome-preview/control-center-edit.png') }
        Remove-Item -LiteralPath $editCapture
        Invoke-PanelAction $process.Id $action
        Invoke-PanelAction $process.Id 'Listo'
    } finally {
        if (-not $process.HasExited) {
            Stop-Process -Id $process.Id -Force
            $process.WaitForExit()
        }
    }
}


