# Build an independent binary. No patches to the working tree or shared target.
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path (Split-Path $PSScriptRoot))
$lab=New-Item -ItemType Directory -Force -Path 'target/interaction-lab'
$src=New-Item -ItemType Directory -Force -Path "$lab/src"
Copy-Item -LiteralPath src/main.rs,src/lib.rs,src/paint.rs,src/touchpad.rs,src/source.rs -Destination $src.FullName
Copy-Item -LiteralPath "$PSScriptRoot/input.rs" -Destination $src.FullName
Copy-Item -LiteralPath "$PSScriptRoot/owned.rs" -Destination $src.FullName
Copy-Item -LiteralPath "$PSScriptRoot/wpf.rs" -Destination $src.FullName
Copy-Item -LiteralPath src/input.rs -Destination "$src/legacy.rs"
Copy-Item -LiteralPath "$PSScriptRoot/Cargo.lock" -Destination $lab.FullName
$manifest=Get-Content Cargo.toml -Raw -Encoding UTF8
$manifest=$manifest.Replace('"Win32_System_LibraryLoader"', '"Win32_System_Threading", "Win32_System_LibraryLoader"')
$manifest += @'

windows = { version = "=0.62.2", features = ["Win32_Foundation","Win32_System_Com","Win32_System_Ole","Win32_UI_Accessibility"] }

[[bin]]
name = "DriftWinLab"
path = "src/main.rs"
'@
Set-Content -LiteralPath "$lab/Cargo.toml" -Value $manifest -Encoding Ascii
$main=(Get-Content "$src/main.rs" -Raw -Encoding UTF8).Replace('DriftWin    /','DriftWin LAB 1.2    /')
$main=$main.Replace('mod input;', "mod input;`nmod owned;").Replace('struct App {',"struct App {`n    owned:Vec<HWND>,")
$main=$main.Replace('WM_TIMER => self.tick(h),','WM_TIMER => {self.tick(h); owned::discover(self,h); self.mouse.verify_focus();},')
$main=$main.Replace('WM_PAINT => paint::draw(h, self),','WM_MOUSEACTIVATE if self.mouse.retain_focus(h,&self.sources) => return Some(MA_NOACTIVATE as isize), WM_PAINT => paint::draw(h, self),')
$main=$main.Replace('app.mouse.cancel(h);','app.mouse.summary(); app.mouse.cancel(h);')
$main=$main.Replace('self.sources.push(src);','println!("texture={}x{}",src.size[0],src.size[1]); self.sources.push(src);')
if (!$main.Contains('owned::discover') -or !$main.Contains('self.mouse.retain_focus')) {throw 'Incompatible host source'}
[IO.File]::WriteAllText("$src/main.rs",$main)
$source=Get-Content "$src/source.rs" -Raw -Encoding UTF8
if (!$source.Contains('let map = |v:')) {throw 'Incompatible source projection'}
[IO.File]::WriteAllText("$src/source.rs",$source.Replace('let map = |v:', 'let rect = crate::owned::frame(self.hwnd,rect,self.size); let map = |v:'))
foreach($cmd in 'test','clippy','build'){
    $opts=@($cmd,'--manifest-path',"$lab/Cargo.toml",'--locked','--offline')
    if($cmd -eq 'build') {$opts+='--release'}
    if($cmd -eq 'clippy') {$opts+=@('--all-targets','--','-D','warnings')}
    & cargo @opts
    if($LASTEXITCODE){throw "cargo $cmd failed"}
}
