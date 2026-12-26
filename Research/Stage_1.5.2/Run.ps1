param([ValidateSet('Edit','Layers','Burst','Direct','Peers','Close','Physical','Smoke')][string]$Test='Smoke',[ValidateRange(1,3)][int]$Repeat=1)
$ErrorActionPreference='Stop'
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage152/stage15'
if(Test-Path "$base/STOP"){throw 'STOP requested'}
if($Test -eq 'Physical' -and $Repeat -ne 1){throw 'Run the manual test once at a time'}
foreach($i in 1..$Repeat){
    $before=[datetime]::UtcNow
    if($Test -eq "Close"){$mode="close"}else{$mode="bench$Test"}
    if($Test -in 'Edit','Layers','Burst','Direct','Peers'){$mode+=$i}
    & "$base/build/release/guard152.exe" $mode
    $result=$LASTEXITCODE
    $dirs=@(Get-ChildItem $base -Directory -Filter 'Drift15-*' | Where-Object CreationTimeUtc -GE $before)
    if($dirs.Count -ne 1){throw "Ambiguous run directory"}
    $dir=$dirs[0].FullName
    Write-Output $dir
    if($result -or ($mode -ne "close" -and !(Test-Path "$dir/released"))){throw "Failed $Test"}
    if(Test-Path "$dir/blocked"){Write-Warning 'No verified test surface. No samples taken.';break}
    if($Test -in 'Smoke','Physical'){
        node "$PSScriptRoot/analyze.cjs" $dir
        if($LASTEXITCODE){throw 'Trace incomplete'}
    }
    if(Test-Path "$base/STOP"){break}
}
