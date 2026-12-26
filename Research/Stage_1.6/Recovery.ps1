$ErrorActionPreference='Stop'
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage16/stage15'
$results=foreach($i in 1..3){
 foreach($mode in 'benchRpc','benchLoss','hang','kill','captureKill','close'){
    if(Test-Path "$base/STOP"){throw 'STOP'}
    $begin=[datetime]::UtcNow
    & "$base/build/release/guard152.exe" $mode | Out-Host
    if($LASTEXITCODE){throw $mode}
    $d=@(Get-ChildItem "$base/Drift*" -Directory|Where-Object CreationTimeUtc -ge $begin)
    if($d.Count -ne 1){throw 'directory'}
    $dir=$d[0].FullName
    $state=if($mode -ne 'close'){Get-Content "$dir/state"}else{'-1,-1,-1,0'}
    if($mode -ne 'close' -and !$state.StartsWith('1,1,1,')){throw 'state'}
    $rpc=if($mode -eq 'benchRpc'){Get-Content "$dir/rpc"}else{0}
    "$i,$(Get-Content "$dir/result.csv"),$state,$rpc"
 }
}
@('run,mode,ms,status,forced,moved,restored,gone,restoreMs,clean,ok,visible,focusRestored,captureFree,captureCount,timeoutUs';$results)|Set-Content "$PSScriptRoot/data/recovery.csv" -Encoding ascii
