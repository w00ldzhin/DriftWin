$ErrorActionPreference='Stop'
Set-Location (Split-Path (Split-Path $PSScriptRoot))
$bin=New-Item -Type Directory -Force target/native14
$csc="$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
$files=@(Get-ChildItem "$PSScriptRoot/*.cs" | ForEach-Object {$_.FullName})
& $csc /nologo /codepage:65001 /warnaserror+ /optimize+ /target:winexe /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"$bin/Native14.exe" $files
if($LASTEXITCODE){throw 'Build failed'}
$p=Start-Process "$bin/Native14.exe" -WindowStyle Hidden -ArgumentList test -PassThru -Wait
if($p.ExitCode){throw "Self-test failed: $($p.ExitCode)"}
'Native14 tests passed'
