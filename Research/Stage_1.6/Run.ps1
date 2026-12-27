param([ValidateSet('Smoke','Pad','Aim','Board','Text','Check','Dual')][string]$Test='Smoke')
$ErrorActionPreference='Stop'
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage16/stage15'
if(Test-Path "$base/STOP"){throw "STOP"}
$start=[datetime]::UtcNow
& "$base/build/release/guard152.exe" "bench$Test"
$status=$LASTEXITCODE
$d=@(Get-ChildItem "$base/Drift15-*" -Directory|Where-Object CreationTimeUtc -ge $start)
if($d.Count -ne 1){throw 'ambiguous'}
$dir=$d[0].FullName
if($status -or !(Test-Path "$dir/released")){Get-Content "$dir/error" -ErrorAction SilentlyContinue;throw 'guard'}
if($Test -eq 'Dual'){
    node "$PSScriptRoot/dual.cjs" $dir
    if($LASTEXITCODE){throw 'Dual analysis'}
}elseif($Test -eq 'Smoke'){
    node "$PSScriptRoot/../Stage_1.5.2/analyze.cjs" $dir
    if($LASTEXITCODE){throw 'hit'}
}
