# Build an independent binary. No patches to the working tree or shared target.
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path (Split-Path $PSScriptRoot))
$lab=New-Item -ItemType Directory -Force -Path 'target/interaction-lab'
$src=New-Item -ItemType Directory -Force -Path "$lab/src"
Copy-Item -LiteralPath src/main.rs,src/lib.rs,src/paint.rs,src/touchpad.rs,src/source.rs -Destination $src.FullName
Copy-Item -LiteralPath "$PSScriptRoot/input.rs" -Destination $src.FullName
Copy-Item -LiteralPath "$PSScriptRoot/Cargo.lock" -Destination $lab.FullName
$manifest=Get-Content Cargo.toml -Raw -Encoding UTF8
$manifest += @'

windows = { version = "=0.62.2", features = ["Win32_Foundation","Win32_System_Com","Win32_UI_Accessibility"] }

[[bin]]
name = "DriftWinLab"
path = "src/main.rs"
'@
Set-Content -LiteralPath "$lab/Cargo.toml" -Value $manifest -Encoding Ascii
$main=(Get-Content "$src/main.rs" -Raw -Encoding UTF8).Replace('DriftWin    /','DriftWin LAB (UIA)    /')
[IO.File]::WriteAllText("$src/main.rs",$main)
foreach($cmd in 'test','clippy','build'){
    $opts=@($cmd,'--manifest-path',"$lab/Cargo.toml",'--locked','--offline')
    if($cmd -eq 'build') {$opts+='--release'}
    if($cmd -eq 'clippy') {$opts+=@('--all-targets','--','-D','warnings')}
    & cargo @opts
    if($LASTEXITCODE){throw "cargo $cmd failed"}
}
