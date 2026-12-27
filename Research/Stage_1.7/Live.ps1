param([switch]$Ready)
$ErrorActionPreference='Stop'
if(!$Ready){throw 'Physical test requires a present, consenting user.'}
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage17/stage15'
$start=[datetime]::UtcNow
& "$base/build/release/guard17.exe" live
if($LASTEXITCODE){throw 'guard'}
$d=@(Get-ChildItem "$base/Drift*" -Directory|Where-Object CreationTimeUtc -ge $start)
if($d.Count -ne 1){throw 'ambiguous'}
node "$PSScriptRoot/live.cjs" $d[0].FullName
if($LASTEXITCODE){throw 'analysis'}
