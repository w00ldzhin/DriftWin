param([ValidateSet('recovery','matrix','queue','windows','motion')][string]$Suite='matrix')
$ErrorActionPreference='Stop'
$path=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage15'
$guard=Join-Path $path 'build/release/guard.exe'
if(Test-Path "$path/STOP"){throw 'STOP requested'}
$batch=Join-Path $path ("batch-"+[guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $batch | Out-Null
Write-Output $batch
$modes=switch($Suite){
    recovery { @('normal','panic','hang','kill','exception','composition','stale','close')*3 }
    matrix {'benchA','benchB','benchC','benchB','benchC','benchA','benchC','benchA','benchB'}
    default {@($Suite)*3}
}
Set-Content "$batch/plan" -Value $modes
$job=$null
if($Suite -eq 'matrix'){
    $job=Start-Job -ArgumentList $batch -ScriptBlock {
        param($batch)
        $ErrorActionPreference='Stop'
        $prefix='Win32_PerfFormattedData_GPUPerformanceCounters_'
        $deadline=[datetime]::UtcNow.AddMinutes(9)
        while(!(Test-Path "$batch/done") -and [datetime]::UtcNow -lt $deadline){
            $from=[datetime]::UtcNow.Ticks
            $cpu=(Get-CimInstance Win32_PerfFormattedData_PerfOS_Processor -Filter "Name='_Total'" -OperationTimeoutSec 4).PercentProcessorTime
            $ids=@(Get-Process -Name Trial,dwm -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Id)
            $engine=Get-CimInstance ($prefix+'GPUEngine') -OperationTimeoutSec 4
            $mem=Get-CimInstance ($prefix+'GPUProcessMemory') -OperationTimeoutSec 4
            $own='^pid_('+($ids -join '|')+')_'
            $peak=($engine | Where-Object Name -Match $own | Measure-Object UtilizationPercentage -Maximum).Maximum
            $vram=($mem | Where-Object Name -Match $own | Measure-Object DedicatedUsage -Sum).Sum
            $total=($engine | Measure-Object UtilizationPercentage -Maximum).Maximum
            [pscustomobject]@{from=$from;until=[datetime]::UtcNow.Ticks;cpu=$cpu;maxEngine=$total;maxDwmTrial=$peak;dedicatedDwmTrial=$vram} | Export-Csv "$batch/load.csv" -NoTypeInformation -Append
            Start-Sleep -Milliseconds 500
        }
    }
}
try{
    'case,folder,from,until,exit' | Set-Content "$batch/index.csv"
    foreach($mode in $modes){
        if(Test-Path "$path/STOP"){break}
        $start=[datetime]::UtcNow
        & $guard $mode
        $exit=$LASTEXITCODE
        $dir=Get-ChildItem $path -Directory -Filter 'Drift15-*' | Where-Object CreationTimeUtc -GE $start | Sort-Object CreationTimeUtc -Descending | Select-Object -First 1
        "$mode,$($dir.Name),$($start.Ticks),$([datetime]::UtcNow.Ticks),$exit" | Add-Content "$batch/index.csv"
        if($exit -or !$dir){throw "failed $mode"}
    }
}finally{
    Set-Content "$batch/done" -Value 'end'
    if($job){
        Wait-Job $job -Timeout 8 | Out-Null
        Stop-Job $job
        Receive-Job $job -ErrorAction Continue
        Remove-Job $job
    }
}
