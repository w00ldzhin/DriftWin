$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.FullName
$env:CARGO_TARGET_DIR=Join-Path $root 'target\stage15\build'
cargo build --manifest-path "$PSScriptRoot/Cargo.toml" --release --offline --locked
if($LASTEXITCODE){throw 'cargo'}
$src=Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /warnaserror /platform:x64 /target:winexe /optimize+ "/out:$env:CARGO_TARGET_DIR\release\Trial.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll "$root\tests\native\Native.cs" $src.FullName
if($LASTEXITCODE){throw 'csc'}
