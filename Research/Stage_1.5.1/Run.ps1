param([ValidateSet('Hit','Transfer','Composition','Threshold','Swap','Repair','Smoke','Physical','Bridge','Occluded','Aperture','Capture')][string]$Test='Smoke',[ValidateRange(1,3)][int]$Repeat=1)
$ErrorActionPreference='Stop'
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage151/stage15'
if(Test-Path "$base/STOP"){throw 'STOP requested'}
if($Test -eq 'Capture' -and !(Test-Path "$base/build/release/Capture151.dll")){throw 'BuildCapture.cmd required'}
if($Test -eq 'Physical' -and $Repeat -ne 1){throw 'Run the manual test once at a time'}
foreach($i in 1..$Repeat){
    $before=[datetime]::UtcNow
    $mode="bench$Test"
    if($Test -in 'Transfer','Composition','Threshold','Swap','Repair'){$mode+=$i}
    & "$base/build/release/guard151.exe" $mode
    $result=$LASTEXITCODE
    $dirs=@(Get-ChildItem $base -Directory -Filter 'Drift15-*' | Where-Object CreationTimeUtc -GE $before)
    if($dirs.Count -ne 1){throw "Ambiguous run directory"}
    $dir=$dirs[0].FullName
    Write-Output $dir
    if($result -or !(Test-Path "$dir/released")){throw "Failed $Test"}
    if(Test-Path "$dir/blocked"){Write-Warning 'No verified test surface. No samples taken.';break}
    if($Test -eq 'Capture' -and !(Test-Path "$dir/capture.csv")){Write-Warning 'WGC unavailable';break}
    if($Test -in 'Smoke','Physical'){
        node "$PSScriptRoot/analyze.cjs" $dir
        if($LASTEXITCODE){throw 'Trace incomplete'}
    }
    if(Test-Path "$base/STOP"){break}
}
