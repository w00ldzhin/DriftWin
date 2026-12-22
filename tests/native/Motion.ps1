param([ValidateSet("sweep","crash","motion","verify","abort","split","switch")][string]$Mode="sweep")
$ErrorActionPreference='Stop'
Set-Location (Split-Path (Split-Path $PSScriptRoot))
$tag='trial-'+[guid]::NewGuid().ToString('N').Substring(0,8)
$dir=New-Item -ItemType Directory "target/native14/$tag"
$exe=(Resolve-Path target/native14/Native14.exe).Path
$p=Start-Process $exe -WindowStyle Hidden -ArgumentList "$Mode $tag" -PassThru
$ids=@($p.Id)
$gpu=@()
$compositor=@()
$interactive=$Mode -in 'motion','split'
$abrupt=$Mode -in 'crash','abort'
$dwmIds=@(Get-Process dwm -ErrorAction SilentlyContinue | Where-Object SessionId -eq $p.SessionId | ForEach-Object Id)
"mode=$Mode trial=$tag"
$watch=[Diagnostics.Stopwatch]::StartNew()
while(!$p.WaitForExit(1000)){
    if($watch.Elapsed.TotalSeconds -gt 165){throw 'Host timeout'}
    if($ids.Count -eq 1 -and (Test-Path "$dir/host.log")){
        $line=Get-Content "$dir/host.log" | Where-Object {$_ -match '^ready pids='} | Select-Object -First 1
        if($line -match 'pids=(\d+),(\d+)'){$ids+=@([int]$Matches[1],[int]$Matches[2])}
    }
    if($interactive -and $ids.Count -gt 1){
        try {
            $all=Get-CimInstance -ClassName Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine -OperationTimeoutSec 5
            $samples=$all | Where-Object {$_.Name -match '^pid_(\d+)_' -and [int]$Matches[1] -in $ids}
            if($samples){$gpu+=($samples | Measure-Object UtilizationPercentage -Maximum).Maximum}
            $desktop=$all | Where-Object {$_.Name -match '^pid_(\d+)_' -and [int]$Matches[1] -in $dwmIds}
            if($desktop){$compositor+=($desktop | Measure-Object UtilizationPercentage -Maximum).Maximum}
        }catch{Write-Warning 'GPU unavailable'}
    }
}
Start-Sleep -Milliseconds 800
if($interactive){
    "GPU samples=$($gpu.Count) peakEngine=$((($gpu | Measure-Object -Maximum).Maximum))"
    "DWM samples=$($compositor.Count) peakEngine=$((($compositor | Measure-Object -Maximum).Maximum))"
}
"exit=$($p.ExitCode)"
$failed=$p.ExitCode -ne $(if($abrupt){29}else{0})
foreach($name in 'host','source','sink'){
    "=== $name"
    if(!(Test-Path "$dir/$name.log")){$failed=$true;continue}
    $lines=Get-Content "$dir/$name.log"
    $lines | Where-Object {$_ -notmatch '^row=\d move=0 enter=0 down=0' -or $_ -match 'drop=[1-9]'}
    if($lines -match '^error='){$failed=$true}
    if($name -ne 'host' -and @($lines -match 'restored=True resizes=0').Count -ne 4){$failed=$true}
    if($name -eq 'host' -and $Mode -eq 'switch'){
        if(!($lines -match '^switch foreground=True away=True covered=True closed=True') -or !($lines -match '^exitOutside=True')){$failed=$true}
    }elseif($name -eq 'host' -and !$interactive -and (!($lines -match 'moves=[1-9]') -or !($lines -match 'pixels=[1-9]') -or $lines -match '^sample=\d+ mask=(?!255 )|misses=[1-9]|drift=[1-9]|errors=[1-9]')){$failed=$true}
    if($name -eq 'host' -and !$abrupt -and (@($lines -match '^beforeCloseRestored=True').Count -ne 8 -or $lines -match 'drift=[1-9]|errors=[1-9]')){$failed=$true}
    if($name -ne 'host' -and $abrupt -and @($lines -match 'parentGone=True').Count -ne 4){$failed=$true}
}
if($failed){throw "Check trial $tag"}
