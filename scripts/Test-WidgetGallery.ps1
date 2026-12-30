param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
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
    $done.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        Start-Sleep -Milliseconds 250
        $closed = $false
        try { $null = $done.Current.Name }
        catch [System.Windows.Automation.ElementNotAvailableException] { $closed = $true }
    } while (-not $closed -and [DateTime]::UtcNow -lt $deadline)
    if (-not $closed -or $process.HasExited) { throw 'Saving the gallery did not return to desktop mode.' }
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}
