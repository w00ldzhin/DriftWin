# Candidate selection uses only the source subtree. Global FromPoint would hit DriftWin.
$invoke=[Windows.Automation.InvokePattern]::Pattern
$textPat=[Windows.Automation.TextPattern]::Pattern
$selectPat=[Windows.Automation.SelectionItemPattern]::Pattern
$scrollPat=[Windows.Automation.ScrollPattern]::Pattern
function Check-Source {
    if([LabNative]::Pid($h) -ne $pidFound){throw 'Source changed'}
    if($app -in 'Notepad','Explorer','Code' -and [LabNative]::Title($h) -notlike "*$token*"){throw 'Fixture no longer active'}
}
function Read-State {
    Start-Sleep -Milliseconds 420
    $title=[LabNative]::Title($h)
    if($title -match 'Drift(Wpf|Lab) [0-9 ]+'){return $Matches[0].Trim()}
    return 'no counters'
}
function Get-Point($element,[int]$dx,[int]$dy) {
    $rect=$element.Current.BoundingRectangle
    $point=$map.Project([int]$rect.X+$dx,[int]$rect.Y+$dy)
    if(!$point){throw 'Missing projected point'}
    $area=[LabNative]::Bounds($canvas)
    if($point[0] -ge $area.r-$area.l-18 -or $point[1] -ge $area.b-$area.t-45){throw 'Point clipped'}
    return $point
}
function Resolve-Point($xy){
    $s=$map.Source($xy[0],$xy[1])
    if(!$s){throw 'No source at point'}
    return [Windows.Point]::new($s[0],$s[1])
}
function Find-Pattern($pt,$pattern){
    Check-Source
    $area=[double]::PositiveInfinity
    $result=$null
    foreach($e in $nodes){
        try {
            $r=$e.Current.BoundingRectangle
            if($null -eq $r -or !$r.Contains($pt) -or $r.Height*$r.Width -ge $area -or $e.Current.IsOffscreen){continue}
            $p=$null
            if($e.TryGetCurrentPattern($pattern,[ref]$p)){
                $area=$r.Height*$r.Width
                $result=$e
            }
        } catch [Windows.Automation.ElementNotAvailableException]{continue}
    }
    return $result
}
function Confirm-Target($xy,$pattern,$expected){
    $target=Find-Pattern (Resolve-Point $xy) $pattern
    if(!$target -or ![Windows.Automation.Automation]::Compare($target,$expected)){throw 'Hit test mismatch'}
    return $target
}
function Send-Drag($a,$b){
    Check-Source
    Send-Event 512 $a[0] $a[1]
    Send-Event 513 $a[0] $a[1] 1
    try {
        Start-Sleep -Milliseconds 55
        $targetCapture=[LabNative]::Thread($h).capture
        $canvasCapture=[LabNative]::Thread($canvas).capture
        for($i=1;$i -le 8;$i++){
            $x=[int]($a[0]+($b[0]-$a[0])*$i/8)
            $y=[int]($a[1]+($b[1]-$a[1])*$i/8)
            Send-Event 512 $x $y 1
            Start-Sleep -Milliseconds 15
        }
    } finally {Send-Event 514 $b[0] $b[1]}
    Start-Sleep -Milliseconds 150
    "capture canvas=$($canvasCapture -ne [IntPtr]::Zero) source=$($targetCapture -ne [IntPtr]::Zero) released=$([LabNative]::Thread($canvas).capture -eq [IntPtr]::Zero -and [LabNative]::Thread($h).capture -eq [IntPtr]::Zero)"
}
function Read-Selection($text){
    try{
        $sel=$text.GetSelection()
        if(!$sel.Count){return 0}
        # Only count characters from known test content, never print the text.
        return $sel[0].GetText(512).Length
    } catch {return 'unavailable'}
}
function Test-Text($edit) {
    $text=$edit.GetCurrentPattern($textPat)
    $dx=if($app -eq 'Terminal'){38}else{16}
    $dy=if($app -eq 'Terminal'){45}else{14}
    Set-Scale 50
    $a=Get-Point $edit $dx $dy
    $b=Get-Point $edit ($dx+102) $dy
    "selection before=$(Read-Selection $text)"
    Send-Drag $a $b
    "message selection=$(Read-Selection $text) focused=$($edit.Current.HasKeyboardFocus) fg=$([LabNative]::GetForegroundWindow() -eq $h)"
    if($app -in 'Wpf','Chrome'){"after drag $(Read-State)"}
    try {$oldLine=$text.GetVisibleRanges()[0].Clone()}catch{$oldLine=$null}
    Send-Event 522 $a[0] $a[1] (-120 -shl 16)
    Start-Sleep -Milliseconds 200
    if($app -in 'Wpf','Chrome'){"after wheel $(Read-State)"}
    if($oldLine){
        try {"wheel first range changed=$($oldLine.CompareEndpoints(0,$text.GetVisibleRanges()[0],0) -ne 0)"}catch{'wheel range unavailable'}
    }
    Send-Event 522 $a[0] $a[1] (120 -shl 16)
    Start-Sleep -Milliseconds 150
    foreach($scale in 25,50,100,150){
        Set-Scale $scale
        try{
            $a=Get-Point $edit $dx $dy
            $b=Get-Point $edit ($dx+102) $dy
            $target=Confirm-Target $a $textPat $edit
            $focus='ok'
            try{$target.SetFocus()}catch{$focus='denied'}
            Start-Sleep -Milliseconds 100
            $first=$text.RangeFromPoint((Resolve-Point $a))
            $last=$text.RangeFromPoint((Resolve-Point $b))
            $first.MoveEndpointByRange(1,$first,0)
            $first.Select()
            Start-Sleep -Milliseconds 70
            $empty=Read-Selection $text
            $first.MoveEndpointByRange(1,$last,0)
            $length=$first.GetText(512).Length
            $first.Select()
            Start-Sleep -Milliseconds 120
            $n=Read-Selection $text
            $match=$text.GetSelection()[0].Compare($first)
            "$scale UIA focusRequest=$focus focused=$($target.Current.HasKeyboardFocus) fg=$([LabNative]::GetForegroundWindow() -eq $h) caret=$empty expected=$length actual=$n match=$match"
            if($app -in 'Wpf','Chrome'){"verified $(Read-State)"}
            if($length -eq 0 -or $n -eq 'unavailable'){break}
        }catch{"$scale UIA failure: $($_.Exception.Message) line=$($_.InvocationInfo.ScriptLineNumber)";break}
    }
    $sp=$null
    if($edit.TryGetCurrentPattern($scrollPat,[ref]$sp) -and $sp.Current.VerticallyScrollable){
        $prior=$sp.Current.VerticalScrollPercent
        $sp.Scroll(2,4)
        Start-Sleep -Milliseconds 150
        "UIA scroll $prior -> $($sp.Current.VerticalScrollPercent)"
        if($app -in 'Wpf','Chrome'){"scroll $(Read-State)"}
    }
}
function Test-Buttons($btn,$edit){
    Set-Scale 50
    $p=Get-Point $btn 60 22
    "before $(Read-State)"
    Click-Canvas $p[0] $p[1]
    "message $(Read-State)"
    Send-Event 516 $p[0] $p[1] 2
    Send-Event 517 $p[0] $p[1]
    "context $(Read-State)"
    if($app -eq 'Chrome'){
        $src=Get-Point $btn 40 256
        $dst=Get-Point $btn 210 256
        Send-Drag $src $dst
        "drop $(Read-State)"
    }
    foreach($s in 25,50,100,150){
        Set-Scale $s
        $p=Get-Point $btn 60 22
        $el=Confirm-Target $p $invoke $btn
        $el.GetCurrentPattern($invoke).Invoke()
        "$s invoke $(Read-State)"
    }
    Test-Text $edit
    if($app -eq 'Wpf'){
        Set-Scale 50
        $p=Get-Point $btn 60 22
        [void][LabNative]::PostMessage($h,32769,0,0)
        try{
            Start-Sleep -Milliseconds 55
            "cooperative capture=$([LabNative]::Thread($h).capture -eq $h)"
            Click-Canvas $p[0] $p[1]
            "cooperative $(Read-State)"
        } finally {[void][LabNative]::PostMessage($h,32770,0,0)}
        $pop=@([LabNative]::Visible())
        [void][LabNative]::PostMessage($h,256,93,0)
        [void][LabNative]::PostMessage($h,257,93,0)
        "keyboard context $(Read-State)"
        $menus=@([LabNative]::Visible() | Where-Object {$_ -notin $pop -and [LabNative]::Pid($_) -eq $pidFound})
        "additional popup HWND=$($menus.Count)"
        [void][LabNative]::PostMessage($h,256,27,0)
    }
}
function Test-Routes {
    $nodes=@(Get-Elements)
    if ($app -eq 'Chrome'){
        for($i=0;$i -lt 6;$i++){
            if($nodes | Where-Object {$_.Current.Name -eq 'Sample' -and !$_.Current.BoundingRectangle.IsEmpty}){break}
            Start-Sleep -Milliseconds 400
            $nodes=@(Get-Elements)
        }
        "chrome subtree size=$($nodes.Count)"
    }
    if ($Bridge) { Test-Bridge; return }
    if($app -in 'Chrome','Wpf'){
        $button=$nodes | Where-Object {$_.Current.ControlType -eq [Windows.Automation.ControlType]::Button -and $_.Current.Name -eq 'Pulse'} | Select-Object -First 1
        $edit=$nodes | Where-Object {$_.Current.ControlType -eq [Windows.Automation.ControlType]::Edit -and !$_.Current.BoundingRectangle.IsEmpty -and ($app -eq 'Wpf' -or $_.Current.Name -eq 'Sample')} | Select-Object -First 1
        if(!$button -or !$edit){throw 'Missing UIA web subtree'}
        Test-Buttons $button $edit
    }elseif($app -eq 'Explorer'){
        $a=$nodes | Where-Object {$_.Current.Name -like 'DriftAlpha*' -and $_.Current.ClassName -eq 'UIItem'} | Select-Object -First 1
        $b=$nodes | Where-Object {$_.Current.Name -like 'DriftBeta*' -and $_.Current.ClassName -eq 'UIItem'} | Select-Object -First 1
        if(!$a -or !$b){throw 'No fixture items'}
        foreach($s in 25,50,100,150){
            Set-Scale $s
            Check-Source
            $p=Get-Point $a 65 12
            Click-Canvas $p[0] $p[1]
            $m=$a.GetCurrentPattern($selectPat).Current.IsSelected
            $p=Get-Point $b 65 12
            $target=Confirm-Target $p $selectPat $b
            $target.GetCurrentPattern($selectPat).Select()
            Start-Sleep -Milliseconds 120
            "$s messageAlpha=$m UIABeta=$($target.GetCurrentPattern($selectPat).Current.IsSelected) clearedAlpha=$(!$a.GetCurrentPattern($selectPat).Current.IsSelected)"
        }
    }else{
        $edit=$nodes | Where-Object {$_.Current.ClassName -in 'RichEditD2DPT','TermControl' -or ($app -eq 'Code' -and $_.Current.ControlType -eq [Windows.Automation.ControlType]::Edit -and $_.Current.ClassName -match 'inputarea|native-edit-context')} | Select-Object -First 1
        if(!$edit){
            $nodes | Where-Object {$_.Current.ControlType -eq [Windows.Automation.ControlType]::Edit -or $_.Current.ClassName -match 'monaco-editor |lines-content|view-lines|inputarea'} | ForEach-Object {"editor candidate: $($_.Current.ClassName) $($_.Current.BoundingRectangle)"}
            throw 'No editor provider'
        }
        Test-Text $edit
    }
}

# Only mouse messages to the lab canvas. UIA here is a read-only observer.
function Test-Bridge {
    $btn=$nodes | Where-Object {$_.Current.ControlType -eq [Windows.Automation.ControlType]::Button -and $_.Current.Name -eq 'Pulse'} | Select-Object -First 1
    if($app -eq 'Explorer'){
        $items=@($nodes | Where-Object {$_.Current.ClassName -eq 'UIItem' -and $_.Current.Name -match '^Drift(Alpha|Beta)'})
        if($items.Count -ne 2){throw 'Wrong test folder'}
    } else {
        $edit=$nodes | Where-Object {
            $_.Current.ClassName -in 'RichEditD2DPT','TermControl' -or
            ($_.Current.ControlType -eq [Windows.Automation.ControlType]::Edit -and !$_.Current.BoundingRectangle.IsEmpty -and
            ($app -eq 'Wpf' -or $_.Current.Name -eq 'Sample' -or $_.Current.ClassName -match 'inputarea|native-edit-context'))
        } | Select-Object -First 1
        if(!$edit){throw 'Editor unavailable'}
        $t=$edit.GetCurrentPattern($textPat)
    }
    $dy=if($app -eq 'Terminal'){45}else{12}
    foreach($s in 25,50,100,150){
        Set-Scale $s
        Check-Source
        if($app -eq 'Explorer'){
            $item=$items[[int]($s -in 50,150)]
            $q=Get-Point $item 70 12
            $pattern=$item.GetCurrentPattern($selectPat)
            $prior=$pattern.Current.IsSelected
            Click-Canvas $q[0] $q[1]
            Start-Sleep -Milliseconds 400
            "$s item prior=$prior after=$($pattern.Current.IsSelected)"
            continue
        }
        if($btn){
            $q=Get-Point $btn 60 22
            Click-Canvas $q[0] $q[1]
            "$s click $(Read-State)"
        }
        $a=Get-Point $edit 18 $dy
        $b=Get-Point $edit 115 $dy
        Click-Canvas $a[0] $a[1]
        Start-Sleep -Milliseconds 200
        $caret=Read-Selection $t
        if($s -in 50,150){Send-Drag $b $a}else{Send-Drag $a $b}
        Start-Sleep -Milliseconds 220
        $len=Read-Selection $t
        "$s collapsed=$caret selected=$len focused=$($edit.Current.HasKeyboardFocus) fg=$([LabNative]::GetForegroundWindow() -eq $h)"
        if($btn){"drag $(Read-State)"}
        if($app -eq 'Code' -and $len -eq 0){break}
    }
    if ($btn) {
        Send-Event 522 $a[0] $a[1] (-120 -shl 16)
        "wheel $(Read-State)"
    }
    if ($app -eq 'Wpf') {
        Set-Scale 100
        $thumb=$nodes | Where-Object {$_.Current.ClassName -eq 'Thumb'} | Select-Object -First 1
        $p=Get-Point $thumb 8 10
        "thumb target=$p"
        Send-Drag $p @($p[0],($p[1]+48))
        "thumb $(Read-State)"
        $p=Get-Point $btn 60 22
        Send-Drag $p @(($p[0]+5),$p[1])
        "button with motion $(Read-State)"
        $before=[int]((Read-State).Split(' ')[3])
        $timer=[Diagnostics.Stopwatch]::StartNew()
        foreach ($i in 1..40) {
            Send-Event 513 $p[0] $p[1] 1
            Send-Event 514 $p[0] $p[1]
            [Threading.Thread]::Sleep(55)
        }
        Start-Sleep -Milliseconds 600
        $after=[int]([LabNative]::Title($h).Split(' ')[3])
        "burst requested=40 observed=$($after-$before) elapsed_ms=$($timer.ElapsedMilliseconds)"
    }
}
