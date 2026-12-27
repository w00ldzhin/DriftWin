$ErrorActionPreference='Stop'
$root=(Get-Item $PSScriptRoot).Parent.Parent.FullName
$env:CARGO_TARGET_DIR=Join-Path $root 'target\stage17\stage15\build'
& "$PSScriptRoot\Test.ps1"
cargo build --locked --release --offline --manifest-path "$PSScriptRoot\Cargo.toml"
if($LASTEXITCODE){throw 'guard'}
$files=Get-ChildItem "$PSScriptRoot\..\Stage_1.6",$PSScriptRoot -Filter '*.cs'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /warnaserror /optimize+ /target:winexe /main:Entry17 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$env:CARGO_TARGET_DIR\release\Trial.exe" "$root\tests\native\Native.cs" "$root\tests\native\Pad.cs" "$PSScriptRoot\..\Stage_1.5.1\Composition.cs" "$PSScriptRoot\..\Stage_1.5.2\Edit.cs" "$PSScriptRoot\..\Stage_1.5.2\Telemetry.cs" $files.FullName
if($LASTEXITCODE){throw 'csc'}
if(!(Test-Path "$env:CARGO_TARGET_DIR\release\Scene17.dll") -or $args -contains '-Native'){
    & "$PSScriptRoot\Native.cmd"
    if($LASTEXITCODE){throw 'C++'}
}
