param([Parameter(Mandatory)][string]$Directory)

$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class DesktopPreviewProbe
{
    private delegate bool EnumProc(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr window, EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int count);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    public static bool IsToolWindow(IntPtr window)
    {
        int style = GetWindowLong(window, -20);
        return (style & 0x08000080) == 0x08000080 && (style & 0x00040000) == 0;
    }
    public static string ForegroundClass() { return ClassName(GetForegroundWindow()); }
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    public static string ClassName(IntPtr window)
    {
        var text = new StringBuilder(256);
        GetClassName(window, text, text.Capacity);
        return text.ToString();
    }
    public static IntPtr Find(int processId) => FindAll(processId)[0];
    public static IntPtr[] FindAll(int processId)
    {
        var found = new System.Collections.Generic.List<IntPtr>();
        EnumWindows((root, _) => {
            if (ClassName(root) != "Progman" && ClassName(root) != "WorkerW") return true;
            EnumChildWindows(root, (child, __) => {
                GetWindowThreadProcessId(child, out uint owner);
                if (owner != (uint)processId || !IsWindowVisible(child)) return true;
                var parentClass = ClassName(GetParent(child));
                int style = GetWindowLong(child, -16);
                int extended = GetWindowLong(child, -20);
                const int expected = 0x00080000 | 0x08000000 | 0x00000080 | 0x00000020;
                if ((parentClass == "Progman" || parentClass == "WorkerW") &&
                    (style & 0x40000000) != 0 && (extended & expected) == expected &&
                    (extended & 0x00040000) == 0)
                {
                    found.Add(child);
                }
                return true;
            }, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
        return found.Count == 0 ? new[] { IntPtr.Zero } : found.ToArray();
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    public static IntPtr Calendar(int processId)
    {
        foreach (var widget in FindAll(processId))
        {
            if (widget == IntPtr.Zero) continue;
            var calendar = FindWindowEx(GetParent(widget), IntPtr.Zero, null, "WislandUI Calendar");
            if (widget == calendar) return calendar;
        }
        return IntPtr.Zero;
    }

    public static bool CloseCalendar(int processId, IntPtr expected)
    {
        return expected != IntPtr.Zero && Calendar(processId) == expected &&
            PostMessage(expected, 0x0010, IntPtr.Zero, IntPtr.Zero);
    }

    public static Rect Bounds(IntPtr window)
    {
        if (!GetWindowRect(window, out Rect rect)) throw new InvalidOperationException("Unable to read widget bounds");
        return rect;
    }
}
'@

$folder = (Resolve-Path $Directory).Path
$preview = Join-Path $env:LOCALAPPDATA 'WislandUI\chrome-visual-check'
foreach ($name in @('top-bar.png', 'dock.png', 'system-status.png')) {
    $old = Join-Path $preview $name
    if (Test-Path $old) { Remove-Item -LiteralPath $old }
}
$process = Start-Process -FilePath (Join-Path $folder WislandUI.exe) -WorkingDirectory $folder -ArgumentList '--chrome-visual-check' -PassThru
try {
    $deadline = (Get-Date).AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 500
        $process.Refresh()
        if ($process.HasExited) { throw "Preview exited before attaching to Explorer ($($process.ExitCode))" }
        $window = [DesktopPreviewProbe]::Find($process.Id)
    } while ($window -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline)
    if ($window -eq [IntPtr]::Zero) { throw 'No visible nonactivating layered desktop child was found' }
    Start-Sleep -Seconds 5
    $process.Refresh()
    if ($process.HasExited -or [DesktopPreviewProbe]::Find($process.Id) -eq [IntPtr]::Zero) {
        throw 'Desktop widget did not remain attached'
    }
    $widgets = [DesktopPreviewProbe]::FindAll($process.Id)
    if ($widgets.Count -lt 2) { throw 'The clock and system status must remain independently attached' }
    $calendar = [DesktopPreviewProbe]::Calendar($process.Id)
    if (-not [DesktopPreviewProbe]::CloseCalendar($process.Id, $calendar)) {
        throw 'Could not exercise recovery of the published calendar surface.'
    }
    $deadline = (Get-Date).AddSeconds(20)
    do {
        Start-Sleep -Milliseconds 250
        $replacement = [DesktopPreviewProbe]::Calendar($process.Id)
    } while (($replacement -eq [IntPtr]::Zero -or $replacement -eq $calendar) -and (Get-Date) -lt $deadline)
    if ($replacement -eq [IntPtr]::Zero -or $replacement -eq $calendar) { throw 'Calendar was not reattached.' }
    $restored = [DesktopPreviewProbe]::FindAll($process.Id)
    foreach ($sibling in $widgets) {
        if ($sibling -ne $calendar -and $restored -notcontains $sibling) { throw 'Recovery replaced a healthy desktop surface.' }
    }
    $window = $replacement
    if ($process.MainWindowHandle -ne [IntPtr]::Zero -and -not [DesktopPreviewProbe]::IsToolWindow($process.MainWindowHandle)) { throw 'Preview exposes a taskbar application window' }
    $output = New-Item -ItemType Directory -Force 'chrome-preview'
    foreach ($name in @('top-bar.png', 'dock.png', 'system-status.png')) {
        $file = Join-Path $preview $name
        if (-not (Test-Path $file)) { throw "Desktop chrome render missing: $name" }
        Copy-Item -LiteralPath $file -Destination $output.FullName
    }
    $rect = [DesktopPreviewProbe]::Bounds($window)
    Write-Host "Desktop widget attached: $($rect.Right - $rect.Left)x$($rect.Bottom - $rect.Top), no taskbar application window"
    $desktopShell = $null
    try {
        $desktopShell = New-Object -ComObject Shell.Application
        $desktopShell.MinimizeAll()
        Start-Sleep -Seconds 2
        if ([DesktopPreviewProbe]::Find($process.Id) -eq [IntPtr]::Zero) { throw 'Widget disappeared when the desktop was shown' }
        $foreground = [DesktopPreviewProbe]::ForegroundClass()
        if ($foreground -notin @('', 'Progman', 'WorkerW', 'Shell_TrayWnd', 'SHELLDLL_DefView')) {
            throw "Desktop was not the foreground surface ($foreground)"
        }
        Add-Type -AssemblyName System.Drawing
        $bitmap = [System.Drawing.Bitmap]::new($rect.Right - $rect.Left, $rect.Bottom - $rect.Top)
        try {
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try { $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bitmap.Size) }
            finally { $graphics.Dispose() }
            $bitmap.Save((Join-Path (Get-Location) 'desktop-preview.png'), [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $bitmap.Dispose() }
    } catch {
        Write-Warning "Screenshot unavailable: $_"
    } finally {
        if ($null -ne $desktopShell) { $desktopShell.UndoMinimizeALL() }
    }
} catch {
    $log = Join-Path $env:LOCALAPPDATA 'WislandUI\startup.log'
    if (Test-Path $log) { Get-Content $log -Tail 30 }
    throw
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}
