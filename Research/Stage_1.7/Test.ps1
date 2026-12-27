$ErrorActionPreference='Stop'
$bin=[IO.Path]::GetFullPath("$PSScriptRoot\..\..\target\stage17\stage15\build\release")
New-Item -ItemType Directory -Force $bin|Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /warnaserror /platform:x64 /r:System.Drawing.dll "/out:$bin\Cases.exe" "$PSScriptRoot\Cases.cs" "$PSScriptRoot\Timeline.cs"
if($LASTEXITCODE){throw 'cases'}
& "$bin/Cases.exe"
if($LASTEXITCODE){throw 'snapshot failure'}
