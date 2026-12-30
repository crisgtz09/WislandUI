param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class TaskbarStateProbe {
    [StructLayout(LayoutKind.Sequential)] private struct Data {
        public uint Size; public IntPtr Window; public uint Callback,Edge;
        public int Left,Top,Right,Bottom; public IntPtr Param;
    }
    [DllImport("shell32.dll")] private static extern UIntPtr SHAppBarMessage(uint m, ref Data data);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string title);
    public static uint Read() { var d=new Data { Size=(uint)Marshal.SizeOf(typeof(Data)) }; return (uint)SHAppBarMessage(4,ref d).ToUInt64(); }
    public static void Set(uint state) { var d=new Data { Size=(uint)Marshal.SizeOf(typeof(Data)), Window=FindWindow("Shell_TrayWnd",null), Param=new IntPtr(state) }; SHAppBarMessage(10,ref d); }
}
'@
if ([TaskbarStateProbe]::FindWindow('Shell_TrayWnd',$null) -eq [IntPtr]::Zero) {
    Write-Warning 'No Explorer taskbar; interactive validation required.'
    return
}
$before = [TaskbarStateProbe]::Read()
if ($before -band 1) {
    Write-Warning 'Taskbar already auto-hides; restoration of a changed setting requires interactive validation.'
    return
}
$exe = Join-Path (Resolve-Path $Directory) 'WislandUI.exe'
$process = Start-Process -FilePath $exe -ArgumentList '--taskbar-check' -PassThru
try {
    $deadline = [datetime]::UtcNow.AddSeconds(30)
    while (-not ([TaskbarStateProbe]::Read() -band 1) -and [datetime]::UtcNow -lt $deadline) {
        if ($process.HasExited) { throw 'WislandUI exited before taskbar activation' }
        Start-Sleep -Milliseconds 250
    }
    if (-not ([TaskbarStateProbe]::Read() -band 1)) { throw 'Taskbar auto-hide was not enabled' }
    Stop-Process -Id $process.Id -Force
    $process.WaitForExit()
    $deadline = [datetime]::UtcNow.AddSeconds(15)
    while ([TaskbarStateProbe]::Read() -ne $before -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 250 }
    if ([TaskbarStateProbe]::Read() -ne $before) { throw 'Taskbar state was not restored' }
    Write-Host 'Taskbar state restored after process termination.'
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    if ([TaskbarStateProbe]::Read() -ne $before) { [TaskbarStateProbe]::Set($before) }
}
