$ErrorActionPreference='Stop'
$root=(Get-Item $PSScriptRoot).Parent.Parent.FullName
$env:CARGO_TARGET_DIR=Join-Path $root 'target\stage152\stage15\build'
cargo build --locked --offline --release --manifest-path "$PSScriptRoot\Cargo.toml"
if($LASTEXITCODE){throw 'cargo'}
$files=Get-ChildItem $PSScriptRoot -Filter '*.cs'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /warnaserror /optimize+ /target:winexe /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$env:CARGO_TARGET_DIR\release\Trial.exe" "$root\tests\native\Native.cs" "$root\tests\native\Pad.cs" "$PSScriptRoot\..\Stage_1.5.1\Composition.cs" $files.FullName
if($LASTEXITCODE){throw 'csc'}
