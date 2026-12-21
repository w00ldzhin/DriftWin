param([switch]$Manual,[switch]$Native,[switch]$Measure)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class Probe {
    [StructLayout(LayoutKind.Sequential)] public struct Point {public int x,y;}
    [StructLayout(LayoutKind.Sequential)] public struct Rect {public int l,t,r,b;}
    [StructLayout(LayoutKind.Sequential)] public struct Gui {
        public int size, flags;
        public IntPtr active, focus, capture, menu, move, caret;
        public Rect rect;
    }
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,int flags);
    [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr h,int id);
    [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(int thread,ref Gui info);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] public static extern uint GetPixel(IntPtr dc,int x,int y);
    public static string Geometry(IntPtr h) {
        Rect r; GetWindowRect(h,out r);
        return String.Format("{0},{1},{2},{3}",r.l,r.t,r.r-r.l,r.b-r.t);
    }
    public static Point Offset(IntPtr h) {
        Rect r; GetWindowRect(h,out r); Point p=new Point(); ClientToScreen(h,ref p);
        p.x-=r.l; p.y-=r.t; return p;
    }
    public static bool TypeInFixture(IntPtr h) {
        Gui gui=new Gui(); gui.size=Marshal.SizeOf(gui);
        return GetForegroundWindow()==h && GetGUIThreadInfo(0,ref gui) &&
            gui.focus!=IntPtr.Zero && GetAncestor(gui.focus,2)==h &&
            PostMessage(gui.focus,0x102,(IntPtr)65,IntPtr.Zero);
    }
    public static bool ColorMatch(IntPtr h,int x,int y,uint expected) {
        Point p=new Point(); p.x=x;p.y=y; ClientToScreen(h,ref p);
        IntPtr dc=GetDC(IntPtr.Zero);
        uint pixel=GetPixel(dc,p.x,p.y); ReleaseDC(IntPtr.Zero,dc);
        for (int i=0;i<24;i+=8)
            if (Math.Abs((int)((pixel>>i)&255)-(int)((expected>>i)&255))>5) return false;
        return true;
    }
}
'@
[void][Probe]::SetThreadDpiAwarenessContext(-4)
function Wait-TestWindow($proc) {
    for ($i=0;$i -lt 100;$i++) {
        $proc.Refresh()
        if ($proc.HasExited) { throw "process exited: $($proc.ExitCode)" }
        if ($proc.MainWindowHandle -ne 0 -and ($Native -or $proc.MainWindowTitle -match '^(Forms |Wpf |DriftWin )')) {return $proc.MainWindowHandle}
        Start-Sleep -Milliseconds 80
    }
    throw "Test window unavailable: $($proc.Id)"
}
function Send-CanvasEvent([int]$msg,[int]$x,[int]$y,[long]$keys=0) {
    if ($msg -eq 522) {
        $pt=[Probe+Point]::new()
        $pt.x=$x
        $pt.y=$y
        [void][Probe]::ClientToScreen($canvas,[ref]$pt)
        $x=$pt.x
        $y=$pt.y
    }
    if (![Probe]::PostMessage($canvas,$msg,$keys,(($y -shl 16) -bor ($x -band 65535)))) {throw 'PostMessage to canvas failed'}
}
function Invoke-Click([int]$x,[int]$y) {
    # Emulate WM_MOUSEACTIVATE before sending synthetic client events.
    [void][Probe]::SetForegroundWindow($canvas)
    Send-CanvasEvent 513 $x $y 1
    Send-CanvasEvent 514 $x $y
    Start-Sleep -Milliseconds 110
}
function Read-Fixture($proc) {
    $proc.Refresh()
    return $proc.MainWindowTitle.Split(' ')
}
$fixtures=@()
$run=$null
try {
    if ($Native) {
        foreach ($app in 'winver','charmap') {
            $fixtures+=Start-Process "$env:windir/System32/$app.exe" -PassThru
        }
    } else {
        foreach ($kind in 'Forms','Wpf') {
            $fixtures+=Start-Process powershell.exe -WindowStyle Hidden -ArgumentList "-NoProfile -STA -File tests/TestWindow.ps1 $kind" -PassThru -RedirectStandardError "target/$kind.err"
        }
    }
    $handles=@(foreach($proc in $fixtures){Wait-TestWindow $proc})
    $initial=@(foreach($h in $handles){[Probe]::Geometry($h)})
    $arguments=$handles -join ' '
    if ($Measure) { $arguments="--measure $arguments" }
    $exe=(Resolve-Path 'target/release/driftwin.exe').Path
    $run=Start-Process $exe -ArgumentList $arguments -PassThru -RedirectStandardOutput target/desktop.txt
    $canvas=Wait-TestWindow $run
    Start-Sleep -Milliseconds 500
    "canvas=$([Probe]::Geometry($canvas)) fixtures=$initial"
    if ($Native) {
        $ok=[Probe]::GetDlgItem($handles[0],1)
        if (!$ok) {throw 'No IDOK on winver'}
        $r=[Probe+Rect]::new()
        $button=[Probe+Rect]::new()
        if (![Probe]::GetWindowRect($handles[0],[ref]$r) -or ![Probe]::GetWindowRect($ok,[ref]$button)) { throw 'No bounds' }
        $x=28+($button.l+$button.r-2*$r.l)/4
        $y=76+($button.t+$button.b-2*$r.t)/4
        Invoke-Click $x $y
        "winver_closed_at_50pct=$($fixtures[0].WaitForExit(1500))"
        [void]$run.CloseMainWindow()
        [void]$run.WaitForExit(2000)
        "charmap_unchanged=$($initial[1] -eq [Probe]::Geometry($handles[1]))"
        Get-Content target/desktop.txt
        return
    }
    if ($Manual -or $Measure) {
        $timeout=if ($Measure) {35000} else {150000}
        if (!$run.WaitForExit($timeout)) {[void]$run.CloseMainWindow(); [void]$run.WaitForExit(2000)}
        Get-Content target/desktop.txt
        return
    }
    $left=28
    $width=[int]($initial[0].Split(',')[2])
    $scales=0.25,0.5,1.0,1.5
    for ($i=0;$i -lt 4;$i++) {
        $z=$scales[$i]
        Invoke-Click (32+72*$i) 24
        foreach ($j in 0,1) {
            $proc=$fixtures[$j]
            $h=$handles[$j]
            $off=[Probe]::Offset($h)
            $x=[int]($left+($j*($width+48)+$off.x+32)*$z)
            $y=[int](76+($off.y+20)*$z)
            $before=Read-Fixture $proc
            $color=if($j){0xDB7093}else{0x64AA14}
            $afterColor=if($j){0x507FFF}else{0xD25A2D}
            $liveBefore=[Probe]::ColorMatch($canvas,$x,$y,$(if([int]$before[1] % 2 -or ($j -and [int]$before[1])){$afterColor}else{$color}))
            Invoke-Click $x $y
            $after=Read-Fixture $proc
            $liveAfter=[Probe]::ColorMatch($canvas,$x,$y,$(if([int]$after[1] % 2 -or ($j -and [int]$after[1])){$afterColor}else{$color}))
            $y+=[int](70*$z)
            Invoke-Click $x $y
            $focused=[Probe]::GetForegroundWindow() -eq $h
            $typed=[Probe]::TypeInFixture($h)
            Start-Sleep -Milliseconds 90
            $a=Read-Fixture $proc
            Send-CanvasEvent 522 $x $y (-120 -shl 16)
            Start-Sleep -Milliseconds 130
            $c=Read-Fixture $proc
            Send-CanvasEvent 522 $x $y (120 -shl 16)
            Start-Sleep -Milliseconds 100
            [void][Probe]::SetForegroundWindow($canvas)
            Send-CanvasEvent 513 $x $y 1
            foreach($dx in 25,50,80,120,165) {
                Send-CanvasEvent 512 ($x+$dx*$z) $y 1
                Start-Sleep -Milliseconds 18
            }
            Send-CanvasEvent 514 ($x+165*$z) $y
            Start-Sleep -Milliseconds 100
            $b=Read-Fixture $proc
            "$z $($before[0]) color=$liveBefore/$liveAfter click=$([int]$after[1] -gt [int]$before[1]) fg=$focused char=$($typed -and [int]$a[4] -gt [int]$after[4]) selection=$($b[2]) scroll=$($a[3])->$($c[3])"
        }
    }
    # Bound synthetic down-to-observed-color time, including DWM and polling overhead.
    Invoke-Click 104 24
    $offset=[Probe]::Offset($handles[0])
    $x=[int](28+($offset.x+32)*0.5)
    $y=[int](76+($offset.y+20)*0.5)
    $clicks=[int](Read-Fixture $fixtures[0])[1]
    $samples=@()
    for ($i=0;$i -lt 20;$i++) {
        $next=if($clicks % 2){0x64AA14}else{0xD25A2D}
        $watch=[Diagnostics.Stopwatch]::StartNew()
        Send-CanvasEvent 513 $x $y 1
        Send-CanvasEvent 514 $x $y
        while (![Probe]::ColorMatch($canvas,$x,$y,$next) -and $watch.ElapsedMilliseconds -lt 300) {
            [Threading.Thread]::Sleep(1)
        }
        if ($watch.ElapsedMilliseconds -ge 300) {break}
        $samples+=[Math]::Round($watch.Elapsed.TotalMilliseconds,2)
        $clicks++
    }
    "click_to_color_ms=$($samples -join ' ')"
    Send-CanvasEvent 519 100 200 16
    Send-CanvasEvent 512 300 340 16
    Send-CanvasEvent 520 300 340
    Start-Sleep -Milliseconds 150
    $expected=if($clicks % 2){0xD25A2D}else{0x64AA14}
    "pan_pixel_match=$([Probe]::ColorMatch($canvas,($x+200),($y+140),$expected))"
    $run.Refresh()
    $cpu=$run.TotalProcessorTime
    Start-Sleep -Seconds 2
    $run.Refresh()
    "idle_cpu_ms_2s=$([int]($run.TotalProcessorTime-$cpu).TotalMilliseconds) working_set=$($run.WorkingSet64)"
    [void]$run.CloseMainWindow()
    if (!$run.WaitForExit(3000)) {throw 'Close failed'}
    Get-Content target/desktop.txt
    # End only the fresh test instance and confirm hotkey reuse in the next run.
    $run=Start-Process $exe -ArgumentList $arguments -PassThru -RedirectStandardOutput target/abrupt.txt
    [void](Wait-TestWindow $run)
    $run.Kill()
    $run.WaitForExit()
    $run=Start-Process $exe -ArgumentList "--bench $arguments" -PassThru -RedirectStandardOutput target/bench.txt
    if (!$run.WaitForExit(15000)) {throw 'Benchmark timeout'}
    Get-Content target/bench.txt
    $final=@(foreach($h in $handles){[Probe]::Geometry($h)})
    "geometry_unchanged=$(($initial -join ';') -eq ($final -join ';'))"
} finally {
    foreach($proc in @($run)+$fixtures){
        if($proc -and !$proc.HasExited) {
            [void]$proc.CloseMainWindow()
            if (!$proc.WaitForExit(1500)) {$proc.Kill()}
        }
    }
}
