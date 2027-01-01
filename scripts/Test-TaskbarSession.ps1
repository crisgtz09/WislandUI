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
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; public Point(int x,int y) { X=x; Y=y; } }
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint process);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent,IntPtr previous,string cls,string title);
    public static IntPtr PrimaryDock(int process)
    {
        IntPtr window = IntPtr.Zero;
        while ((window=FindWindowEx(IntPtr.Zero,window,null,"WislandUI - Dock")) != IntPtr.Zero) {
            if (GetWindowThreadProcessId(window,out uint pid)!=0 && pid==(uint)process && GetWindowRect(window,out Rect rect)
                && rect.Left>=0 && rect.Top>=0 && rect.Left<GetSystemMetrics(0) && rect.Top<GetSystemMetrics(1)) return window;
        }
        return IntPtr.Zero;
    }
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
    $cursor = [TaskbarStateProbe+Point]::new()
    if ([TaskbarStateProbe]::GetCursorPos([ref]$cursor)) {
        try {
            $x = [int]([TaskbarStateProbe]::GetSystemMetrics(0) / 4)
            $height = [TaskbarStateProbe]::GetSystemMetrics(1)
            $taskbar = [TaskbarStateProbe]::FindWindow('Shell_TrayWnd', $null)
            $probe = [TaskbarStateProbe+Point]::new($x, $height - 16)
            $deadline = [datetime]::UtcNow.AddSeconds(15)
            do {
                $dock = [TaskbarStateProbe]::PrimaryDock($process.Id)
                if ($dock -ne [IntPtr]::Zero) { break }
                Start-Sleep -Milliseconds 200
            } while ([datetime]::UtcNow -lt $deadline)
            if ($dock -eq [IntPtr]::Zero) { throw 'The primary Dock was not created.' }
            [void][TaskbarStateProbe]::SetCursorPos($x, $height - 1)
            $deadline = [datetime]::UtcNow.AddSeconds(8)
            do {
                Start-Sleep -Milliseconds 200
                $revealed = [TaskbarStateProbe]::GetAncestor([TaskbarStateProbe]::WindowFromPoint($probe), 2) -eq $taskbar
            } while (-not $revealed -and [datetime]::UtcNow -lt $deadline)
            if ($revealed) {
                Start-Sleep -Milliseconds 500
                if ([TaskbarStateProbe]::IsWindowVisible($dock)) { throw 'Dock remained visible with the native taskbar expanded.' }
                Write-Host 'Dock yielded to the expanded native taskbar.'
            } else { Write-Warning 'The runner did not expose the native taskbar at the pointer. Edge reveal needs an interactive check.' }
        } finally { [void][TaskbarStateProbe]::SetCursorPos($cursor.X, $cursor.Y) }
    }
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
