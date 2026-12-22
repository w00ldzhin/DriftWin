param([ValidateSet("check","gate","both","range")][string]$Mode="check")
$ErrorActionPreference='Stop'
Set-Location (Split-Path (Split-Path $PSScriptRoot))
$tag='trial-'+[guid]::NewGuid().ToString('N').Substring(0,8)
$dir=New-Item -ItemType Directory "target/native14/$tag"
$exe=(Resolve-Path target/native14/Native14.exe).Path
$p=Start-Process $exe -WindowStyle Hidden -ArgumentList "$Mode $tag" -PassThru
if(!$p.WaitForExit(97000)){throw 'Watchdog timeout'}
Start-Sleep -Milliseconds 550
"$Mode $tag exit=$($p.ExitCode)"
foreach($name in 'host','receiver'){
    "=== $name"
    $lines=Get-Content "$dir/$name.log"
    $lines
    if($lines -match '^error=' -or !($lines -match '^pad ')){throw 'Incomplete trace'}
    if($name -eq 'host' -and !($lines -match 'verifiedTicks=[1-9]')){throw 'Wrong recipient'}
}
if($p.ExitCode){throw 'Host failed'}
