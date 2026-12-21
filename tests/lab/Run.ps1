param([ValidateSet('Wpf','Chrome','Code','Notepad','Explorer','Terminal')][string[]]$Apps=@('Wpf'),[switch]$Inspect,[switch]$Accessibility,[switch]$Bridge,[switch]$Manual,[switch]$ScreenReader,[switch]$Transient,[switch]$Pair,[switch]$Stress)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Latency.ps1"
Set-Location -LiteralPath (Split-Path (Split-Path $PSScriptRoot))
Add-Type -AssemblyName WindowsBase,UIAutomationClient,UIAutomationTypes
Add-Type -Path "$PSScriptRoot/Geometry.cs"
Add-Type -Path "$PSScriptRoot/Native.cs"
[void][LabNative]::SetThreadDpiAwarenessContext(-4)
$base=(Resolve-Path 'target').Path
$dir=New-Item -ItemType Directory -Path (Join-Path $base ('lab-'+[guid]::NewGuid().ToString('N').Substring(0,8)))
$token=$dir.Name
$file=Join-Path $dir.FullName "$token.txt"
1..140 | ForEach-Object {"Drift sample line $_ for selection"} | Set-Content -Encoding Ascii -LiteralPath $file
$uia=[System.Windows.Automation.AutomationElement]
function Start-Fixture {
    $enable=if($Accessibility){'--force-renderer-accessibility'}else{''}
    switch ($app) {
        'Wpf' {Start-Process powershell.exe -WindowStyle Hidden -ArgumentList "-NoProfile -STA -File tests/lab/Wpf.ps1" -RedirectStandardError "$base/wpf.err" -PassThru}
        'Chrome' {
            $url=([uri](Resolve-Path tests/lab/page.html).Path).AbsoluteUri
            Start-Process "$env:ProgramFiles/Google/Chrome/Application/chrome.exe" -ArgumentList "--user-data-dir=`"$dir/chrome`" $enable --no-first-run --no-default-browser-check --disable-background-networking --window-size=760,600 --app=`"$url`"" -PassThru
        }
        'Code' {
            $profile=New-Item -ItemType Directory -Path "$dir/code/User" -Force
            $support=if($ScreenReader){'on'}else{'auto'}
            @{'workbench.startupEditor'='none';'telemetry.telemetryLevel'='off';'update.mode'='none';'editor.accessibilitySupport'=$support} | ConvertTo-Json | Set-Content -LiteralPath "$profile/settings.json" -Encoding Ascii
            Copy-Item -Recurse -LiteralPath "$PSScriptRoot/monaco" -Destination "$dir/monaco"
            Start-Process "$env:LOCALAPPDATA/Programs/Microsoft VS Code/Code.exe" -ArgumentList "--disable-extensions $enable --new-window --extensionDevelopmentPath=`"$dir/monaco`" --user-data-dir `"$dir/code`" `"$file`"" -PassThru
        }
        'Explorer' {
            $folder=New-Item -ItemType Directory -Path "$dir/$token"
            'item' | Set-Content -LiteralPath "$folder/DriftAlpha.txt"
            'item' | Set-Content -LiteralPath "$folder/DriftBeta.txt"
            Start-Process explorer.exe -ArgumentList "/n,`"$folder`"" -PassThru
        }
        'Notepad' {Start-Process notepad.exe -ArgumentList "`"$file`"" -PassThru}
        'Terminal' {
            $wt=Get-ChildItem target/wt-lab -Recurse -Filter WindowsTerminal.exe | Select-Object -First 1
            if (!$wt -or !(Test-Path -LiteralPath "$($wt.DirectoryName)/.portable")) {throw 'Expected portable Terminal'}
            Start-Process $wt.FullName -ArgumentList "-w new new-tab --title $token --suppressApplicationTitle powershell.exe -NoProfile -File `"$PSScriptRoot/Terminal.ps1`"" -PassThru
        }
    }
}
function Find-Fixture {
    $expected=@{Wpf='powershell';Chrome='chrome';Code='Code';Explorer='explorer';Notepad='Notepad';Terminal='WindowsTerminal'}[$app]
    for($i=0;$i -lt 100;$i++){
        foreach($h in [LabNative]::Visible()){
            if($old -contains $h -and $app -ne 'Notepad'){continue}
            $name=(Get-Process -Id ([LabNative]::Pid($h)) -ErrorAction SilentlyContinue).ProcessName
            if($name -ne $expected){continue}
            $title=[LabNative]::Title($h)
            if ($app -eq 'Wpf' -and [LabNative]::Pid($h) -eq $proc.Id -and $title -like 'DriftWpf *') {return $h}
            if ($app -eq 'Chrome' -and $title -like '*DriftLab *') {return $h}
            if ($title -like "*$token*"){return $h}
        }
        Start-Sleep -Milliseconds 150
    }
    throw "No dedicated $app window"
}
function Get-Elements {
    $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
}
function Show-Controls {
    $list=@(Get-Elements)
    "count=$($list.Count)"
    foreach ($e in $list) {
        $c=$e.Current
        $kind=$c.ControlType.ProgrammaticName.Split('.')[1]
        $r=$c.BoundingRectangle
        if($r.IsEmpty -or $c.IsOffscreen){continue}
        if ($app -eq 'Wpf' -or $kind -in 'Document','Edit','Text','ListItem','DataItem','TreeItem','Custom','Pane','TabItem' -or $c.Name -eq 'Pulse'){
            if($app -eq 'Notepad' -and $kind -notin 'Document','Edit'){continue}
            $patterns=$e.GetSupportedPatterns().ProgrammaticName -join ' '
            $patterns=$patterns -replace 'PatternIdentifiers.Pattern',''
            $tag=if($c.Name -match '^(Pulse|Sample|DriftAlpha|DriftBeta|Grab|Drop here)'){$Matches[1]}else{''}
            "$kind $tag $($c.ClassName) $([int]$r.X),$([int]$r.Y),$([int]$r.Width),$([int]$r.Height) $patterns"
        }
    }
}
function Send-Event($m,$x,$y,$key=0) {
    if (![LabNative]::Mouse($canvas,$m,$x,$y,$key)){throw 'Canvas event failed'}
}
function Click-Canvas($x,$y){
    Send-Event 513 $x $y 1
    Send-Event 514 $x $y
    Start-Sleep -Milliseconds 120
}
function Set-Scale([int]$scale){
    $idx=[array]::IndexOf(@(25,50,100,150),$scale)
    if($idx -lt 0){throw 'bad scale'}
    Click-Canvas (30+72*$idx) 25
    $script:map=[LabMap]::new($frame.l,$frame.t,($frame.r-$frame.l),($frame.b-$frame.t),$scale,$texW,$texH)
}
function Run-Case {
    $old=[LabNative]::Visible()
    $proc=Start-Fixture
    $h=[IntPtr]::Zero
    $hostProc=$null
    try {
        $h=Find-Fixture
        $pidFound=[LabNative]::Pid($h)
        Start-Sleep -Milliseconds 1000
        $bounds=[LabNative]::Bounds($h)
        $root=$uia::FromHandle($h)
        if($app -in 'Code','Chrome'){
            [void](Get-Elements)
            Start-Sleep -Milliseconds 1200
        }
        $exe=if($Bridge){"$base/interaction-lab/target/release/DriftWinLab.exe"}else{"$PWD/dist/DriftWin.exe"}
        $arguments="$h --measure"
        if ($Pair -and $app -eq 'Wpf') {
            $proc=Start-Fixture
            $second=Find-Fixture
            $arguments="$h $second --measure"
        }
        $hostProc=Start-Process -FilePath $exe -ArgumentList $arguments -RedirectStandardOutput "$dir/$app.log" -PassThru
        Start-Sleep -Milliseconds 520
        $hostProc.Refresh()
        $canvas=$hostProc.MainWindowHandle
        if([LabNative]::Class($canvas) -ne 'DriftWinCanvas'){throw 'Canvas unavailable'}
        $texW=$bounds.r-$bounds.l
        $texH=$bounds.b-$bounds.t
        if ($Bridge -and (Get-Content "$dir/$app.log" -First 1) -match '^texture=(\d+)x(\d+)$') {
            $texW=[int]$Matches[1]
            $texH=[int]$Matches[2]
        }
        $frame=if ($Bridge){[LabNative]::Frame($h,$texW,$texH)}else{$bounds}
        "=== $app frame=$($frame.l),$($frame.t),$($frame.r),$($frame.b) class=$([LabNative]::Class($h))"
        if ($Manual -and $app -eq 'Wpf') {
            [void]$hostProc.WaitForExit(90000)
            "manual $(Read-State)"
            if($Pair){"second $([LabNative]::Title($second))"}
        } elseif ($Pair -and $app -eq 'Wpf'){Test-Pair}
        elseif ($Transient -and $app -eq 'Wpf'){Test-Transient}
        elseif ($Inspect) {Show-Controls | Select-Object -First 22}
        else {Test-Routes}
    } finally {
        if($hostProc -and !$hostProc.HasExited){
            [void]$hostProc.CloseMainWindow()
            [void]$hostProc.WaitForExit(2000)
        }
        if(Test-Path "$dir/$app.log"){
            $logs=Get-Content "$dir/$app.log"
            $logs | Where-Object {$_ -notmatch '^(completed |UIA hit |UIA Invoke)'}
            if(Get-Command Measure-LabLatency -ErrorAction SilentlyContinue){Measure-LabLatency -Lines $logs | ConvertTo-Json -Compress}
        }
        if($h -ne [IntPtr]::Zero -and [LabNative]::Pid($h) -eq $pidFound){
            $end=[LabNative]::Bounds($h)
            "geometry=$($end.l -eq $bounds.l -and $end.r -eq $bounds.r -and $end.t -eq $bounds.t -and $end.b -eq $bounds.b)"
            if($app -eq 'Notepad'){
                $tabs=$root.FindAll(4,[System.Windows.Automation.PropertyCondition]::new($uia::ControlTypeProperty,[System.Windows.Automation.ControlType]::TabItem))
                $tab=@($tabs | Where-Object {$_.Current.Name -like "*$token*" })
                if ($tab.Count -eq 1 -and [LabNative]::Title($h) -like "*$token*" -and [LabNative]::Title($h) -notlike '*[*]*') {
                    $close=$tab[0].FindFirst(4,[System.Windows.Automation.PropertyCondition]::new($uia::AutomationIdProperty,'CloseButton'))
                    $close.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
                    Start-Sleep -Milliseconds 300
                    "fixture_tab_closed=$([LabNative]::Title($h) -notlike "*$token*")"
                }
            } elseif($app -ne 'Explorer' -or [LabNative]::Title($h) -like "*$token*") {
                [void][LabNative]::PostMessage($h,16,0,0)
            }
        }
        if($Pair -and $app -eq 'Wpf' -and !$proc.HasExited){[void]$proc.CloseMainWindow()}
        if($app -eq 'Wpf'){Get-Content "$base/wpf.err"}
    }
}
if (!$Inspect){. "$PSScriptRoot/Routes.ps1"}
foreach($app in $Apps) {try {Run-Case} catch {Write-Warning "$app $($_.Exception.Message) $($_.ScriptStackTrace)"; $fail=$true}}
if($fail){exit 1}
