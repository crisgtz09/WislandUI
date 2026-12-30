param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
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
foreach ($action in @('Quitar Wi-Fi', 'Añadir Wi-Fi')) {
    $process = Start-Process -FilePath $exe -ArgumentList '--control-center' -PassThru
    try {
        Invoke-PanelAction $process.Id 'Editar'
        Invoke-PanelAction $process.Id $action
        Invoke-PanelAction $process.Id 'Listo'
    } finally {
        if (-not $process.HasExited) {
            Stop-Process -Id $process.Id -Force
            $process.WaitForExit()
        }
    }
}
