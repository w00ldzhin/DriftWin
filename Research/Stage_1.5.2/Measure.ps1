param([ValidateRange(1,3)][int]$Repeat=3)
$ErrorActionPreference='Stop'
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage152/stage15'
$batch=Join-Path $base ("batch-"+[guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $batch | Out-Null
$job=Start-Job -ArgumentList $batch -ScriptBlock {
    param($batch)
    $ErrorActionPreference='Stop'
    $end=[datetime]::UtcNow.AddSeconds(170)
    while([datetime]::UtcNow -lt $end -and !(Test-Path "$batch/done")){
        $from=[datetime]::UtcNow.Ticks
        $gpu=(& nvidia-smi.exe --query-gpu=utilization.gpu,memory.used --format=csv,noheader,nounits -i 0) -split ','
        if($LASTEXITCODE){throw 'GPU counters'}
        [pscustomobject]@{from=$from;until=[datetime]::UtcNow.Ticks;gpu=[int]$gpu[0];vramMiB=[int]$gpu[1]} | Export-Csv "$batch/load.csv" -Append
        Start-Sleep -Milliseconds 300
    }
}
try {
    $start=[datetime]::UtcNow
    & "$PSScriptRoot/Run.ps1" -Test Layers -Repeat $Repeat
} finally {
    Set-Content "$batch/done" '1'
    Wait-Job $job -Timeout 5 | Out-Null
    if($job.State -eq 'Running'){Stop-Job $job}
    Receive-Job $job
    Remove-Job $job
}
$load=Import-Csv "$batch/load.csv"
foreach($file in Get-ChildItem "$base/Drift*/cost.csv" | Where-Object CreationTimeUtc -GE $start){
    $cost=Import-Csv $file.FullName
    $rows=foreach($c in $cost){
        foreach($s in $load){
            if([long]$s.from -ge [long]$c.begin -and [long]$s.until -le [long]$c.end){
                [pscustomobject]@{group=$c.group;bridge=$c.bridge;n=$c.n;gpu=$s.gpu;vramMiB=$s.vramMiB}
            }
        }
    }
    $rows | Export-Csv "$($file.DirectoryName)/gpu.csv"
}
