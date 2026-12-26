param([ValidateSet('recovery','extra','matrix','focus','queue','windows','motion','optics')][string]$Suite='matrix')
$ErrorActionPreference='Stop'
$path=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage15'
$guard=Join-Path $path 'build/release/guard.exe'
if(Test-Path "$path/STOP"){throw 'STOP requested'}
$batch=Join-Path $path ("batch-"+[guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $batch | Out-Null
Write-Output $batch
$modes=switch($Suite){
    recovery { @('normal','panic','hang','kill','exception','composition','stale','close')*3 }
    extra { @('captureKill','unhandled')*3 }
    matrix {'benchA','benchB','benchC','benchB','benchC','benchA','benchC','benchA','benchB'}
    focus {'benchB','benchD','benchD','benchB','benchB','benchD'}
    default {@($Suite)*3}
}
Set-Content "$batch/plan" -Value $modes
$job=$null
if($Suite -in 'matrix','focus'){
    $job=Start-Job -ArgumentList $batch -ScriptBlock {
        param($batch)
        $ErrorActionPreference='Stop'
        $cpu=[System.Diagnostics.PerformanceCounter]::new('Processor','% Processor Time','_Total')
        $null=$cpu.NextValue()
        $deadline=[datetime]::UtcNow.AddMinutes(9)
        while(!(Test-Path "$batch/done") -and [datetime]::UtcNow -lt $deadline){
            $from=[datetime]::UtcNow.Ticks
            $gpu=(& nvidia-smi.exe --query-gpu=utilization.gpu,memory.used --format=csv,noheader,nounits -i 0) -split ','
            if($LASTEXITCODE){throw 'GPU counters'}
            [pscustomobject]@{from=$from;until=[datetime]::UtcNow.Ticks;cpu=[math]::Round($cpu.NextValue(),1);gpu=[int]$gpu[0];vramMiB=[int]$gpu[1]} | Export-Csv "$batch/load.csv" -Append
            Start-Sleep -Milliseconds 650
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
