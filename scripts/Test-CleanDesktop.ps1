param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class CleanDesktopProbe
{
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int command);
    public static IntPtr Find()
    {
        var shell = GetShellWindow();
        if (shell == IntPtr.Zero) return IntPtr.Zero;
        GetWindowThreadProcessId(shell, out uint owner);
        IntPtr root = IntPtr.Zero;
        while ((root = FindWindowEx(IntPtr.Zero, root, null, null)) != IntPtr.Zero)
        {
            GetWindowThreadProcessId(root, out uint pid);
            if (pid != owner) continue;
            var view = FindWindowEx(root, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view == IntPtr.Zero) continue;
            var list = FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
            if (list == IntPtr.Zero) continue;
            GetWindowThreadProcessId(list, out uint listOwner);
            if (listOwner == owner) return list;
        }
        return IntPtr.Zero;
    }
}
'@
$icons = [CleanDesktopProbe]::Find()
if ($icons -eq [IntPtr]::Zero -or -not [CleanDesktopProbe]::IsWindowVisible($icons)) {
    Write-Warning 'No visible Explorer icon view is available; clean mode requires interactive validation.'
    return
}
$exe = Join-Path (Resolve-Path $Directory) 'WislandUI.exe'
$process = Start-Process -FilePath $exe -ArgumentList '--clean-mode-check' -PassThru
try {
    $deadline = [datetime]::UtcNow.AddSeconds(35)
    while ([CleanDesktopProbe]::IsWindowVisible($icons) -and [datetime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 200
        if ($process.HasExited) { throw 'WislandUI exited before enabling clean mode' }
    }
    if ([CleanDesktopProbe]::IsWindowVisible($icons)) { throw 'Clean mode did not hide the Explorer icon view' }
    Stop-Process -Id $process.Id -Force
    $process.WaitForExit()
    $deadline = [datetime]::UtcNow.AddSeconds(15)
    while (-not [CleanDesktopProbe]::IsWindowVisible($icons) -and [datetime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 200
    }
    if ([CleanDesktopProbe]::Find() -eq $icons -and -not [CleanDesktopProbe]::IsWindowVisible($icons)) { throw 'Crash recovery did not restore the icon view' }
    Write-Host 'Clean desktop restored after the main process was terminated.'
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    if ([CleanDesktopProbe]::Find() -eq $icons -and -not [CleanDesktopProbe]::IsWindowVisible($icons)) {
        [void][CleanDesktopProbe]::ShowWindowAsync($icons, 8)
    }
}
