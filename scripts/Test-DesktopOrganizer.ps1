param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
$capture = Join-Path $env:LOCALAPPDATA 'WislandUI\chrome-visual-check\desktop-organizer.png'
if (Test-Path $capture) { Remove-Item -LiteralPath $capture }
$process = Start-Process -FilePath (Join-Path (Resolve-Path $Directory) 'WislandUI.exe') -ArgumentList '--organizer','--panel-visual-check' -PassThru
try {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $byProcess = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id)
    $byName = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, 'Buscar en escritorio')
    $deadline = [datetime]::UtcNow.AddSeconds(45)
    do {
        if ($process.HasExited) { throw 'Organizer process exited.' }
        $search = $null
        foreach ($window in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $byProcess)) {
            $search = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $byName)
            if ($search) { break }
        }
        if ($search) { break }
        Start-Sleep -Milliseconds 250
    } while ([datetime]::UtcNow -lt $deadline)
    if (-not $search) { throw 'Organizer search is unavailable.' }
    $deadline = [datetime]::UtcNow.AddSeconds(15)
    while (-not (Test-Path $capture) -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 200 }
    if (-not (Test-Path $capture)) { throw 'Organizer visual render missing.' }
    New-Item -ItemType Directory -Force -Path 'chrome-preview' | Out-Null
    Copy-Item -LiteralPath $capture -Destination (Join-Path (Get-Location) 'chrome-preview/desktop-organizer.png')
    $byClose = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, 'Cerrar escritorio')
    $close = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $byClose)
    if (-not $close) { throw 'Organizer close action is unavailable.' }
    $close.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
}
