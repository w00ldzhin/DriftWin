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
    if($title -match 'Drift(Wpf|Lab) [0-9 -]+'){return $Matches[0].Trim()}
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
        $ratio=$btn.Current.BoundingRectangle.Width/160
        $src=Get-Point $btn (40*$ratio) (256*$ratio)
        $dst=Get-Point $btn (210*$ratio) (256*$ratio)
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

# Mouse events go to the canvas. Code also has an independent selection control.
function Test-Bridge {
    if ($app -eq 'Code'){
        for($i=0;$i -lt 30 -and !(Test-Path "$dir/monaco.json");$i++){Start-Sleep -Milliseconds 150}
        "extension before=$(Get-Content "$dir/monaco.json")"
    }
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
        if($app -eq 'Code'){
            "extension after=$(Get-Content "$dir/monaco.json")"
            if ($len -eq 0){break}
        }
    }
    if ($app -eq 'Code'){
        New-Item -ItemType File -Path "$dir/select.flag" | Out-Null
        Start-Sleep -Milliseconds 550
        "extension command=$(Get-Content "$dir/monaco.json") UIA=$(Read-Selection $t)"
    }
    if ($btn) {
        Send-Event 522 $a[0] $a[1] (-120 -shl 16)
        "wheel $(Read-State)"
    }
    if ($app -eq 'Chrome'){
        Set-Scale 50
        $ratio=$btn.Current.BoundingRectangle.Width/160
        $src=Get-Point $btn (40*$ratio) (256*$ratio)
        $dst=Get-Point $btn (210*$ratio) (256*$ratio)
        Send-Drag $src $dst
        "native drop $(Read-State)"
    }
    if ($app -eq 'Wpf') {
        foreach($z in 25,50,100,150){
            Set-Scale $z
            $thumb=Get-Elements | Where-Object {$_.Current.ClassName -eq 'Thumb'} | Select-Object -First 1
            $box=$thumb.Current.BoundingRectangle
            $p=Get-Point $thumb ($box.Width/2) ($box.Height/2)
            $offset=[int]((Read-State).Split(' ')[8])
            Send-Drag $p @($p[0],($p[1]+32*$z/100))
            $newOffset=[int]((Read-State).Split(' ')[8])
            "$z thumb offset=$offset -> $newOffset"
            foreach($dy in 65,185,275){
                $a=Get-Point $edit 35 $dy
                $b=Get-Point $edit 125 $dy
                Send-Drag $a $b
                $state=(Read-State).Split(' ')
                "$z row target=$dy actual=$($state[13])..$($state[14]) selected=$($state[7]) scroll=$($state[8])"
            }
        }
        Set-Scale 100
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
        if ($Stress){
            foreach($i in 1..80){Send-Event 513 $p[0] $p[1] 1;Send-Event 514 $p[0] $p[1]}
            Start-Sleep -Milliseconds 1800
            "overload requested=80 observed=$([int]([LabNative]::Title($h).Split(' ')[3])-$after)"
        }
    }
}

function Test-Transient {
    $edit=Get-Elements | Where-Object {$_.Current.ClassName -eq 'TextBox'} | Select-Object -First 1
    $origin=[LabNative]::Origin($h)
    $factor=[LabNative]::GetDpiForWindow($h)/96.0
    $r=$edit.Current.BoundingRectangle
    $text=$edit.GetCurrentPattern($textPat)
    "relative textbox=$($r.X-$origin[0]),$($r.Y-$origin[1]) factor=$factor"
    $vis=$text.GetVisibleRanges()
    "visible count=$($vis.Count) boxes=$($vis[0].GetBoundingRectangles().Count)"
    foreach($v in $vis | Select-Object -First 2) {
        $rect=@($v.GetBoundingRectangles())[0]
        "first visible line length=$($v.GetText(1000).Length) relative=$($rect.X-$origin[0]),$($rect.Y-$origin[1])"
    }
    foreach($y in 12,65,185,275){
        foreach($f in 1.0,$factor){
            $pos=[Windows.Point]::new(($origin[0]+($r.X+65-$origin[0])/$f),($origin[1]+($r.Y+$y-$origin[1])/$f))
            try{$probe=$text.RangeFromPoint($pos)}catch{"range factor=$f y=$y outside";continue}
            $probe.ExpandToEnclosingUnit(0)
            $box=@($probe.GetBoundingRectangles())[0]
            $prefix=$text.DocumentRange
            $prefix.MoveEndpointByRange(1,$probe,0)
            "range factor=$f y=$y index=$($prefix.GetText(1000).Length) char=($($box.X-$r.X),$($box.Y-$r.Y)) height=$($box.Height)"
        }
    }
    Set-Scale 50
    $p=Get-Point $edit 85 60
    Click-Canvas $p[0] $p[1]
    Start-Sleep -Milliseconds 300
    if([LabNative]::GetForegroundWindow() -eq $h -and $edit.Current.HasKeyboardFocus){
        [void][LabNative]::PostMessage($h,258,65,1)
    }
    "focus probe $(Read-State)"
    $prior=[LabNative]::Visible()
    Send-Event 516 $p[0] $p[1] 2
    Send-Event 517 $p[0] $p[1]
    Start-Sleep -Milliseconds 700
    "menu opened $(Read-State)"
    foreach($hw in [LabNative]::Visible()){
        if($prior -contains $hw -or [LabNative]::Pid($hw) -ne $pidFound){continue}
        $owned=[LabNative]::GetWindow($hw,4) -eq $h
        "menu class=$([LabNative]::Class($hw)) owned=$owned"
        $menu=$uia::FromHandle($hw)
        $item=$menu.FindFirst(4,[Windows.Automation.PropertyCondition]::new($uia::NameProperty,'Fixture command'))
        if($owned -and $item){
            $q=Get-Point $item 25 12
            Click-Canvas $q[0] $q[1]
        }
    }
    "menu click $(Read-State)"
    [void][LabNative]::PostMessage($h,256,27,0)
    Start-Sleep -Milliseconds 600
    [void][LabNative]::PostMessage($h,32772,0,0)
    Start-Sleep -Milliseconds 900
    $popup=[LabNative]::Visible() | Where-Object {[LabNative]::Pid($_) -eq $pidFound -and [LabNative]::Title($_) -eq 'Lab confirmation'} | Select-Object -First 1
    if(!$popup){throw 'No test dialog'}
    $dlg=$uia::FromHandle($popup)
    $ok=$dlg.FindFirst(4,[Windows.Automation.PropertyCondition]::new($uia::NameProperty,'Accept test'))
    $pt=Get-Point $ok 60 40
    "dialog owned=$([LabNative]::GetWindow($popup,4) -eq $h) purple=$([LabNative]::Purple($canvas,$pt[0],$pt[1]))"
    Click-Canvas $pt[0] $pt[1]
    "dialog click $(Read-State) closed=$([LabNative]::Pid($popup) -ne $pidFound)"
    if([LabNative]::Pid($popup) -eq $pidFound){[void][LabNative]::PostMessage($popup,16,0,0)}
}

function Test-Pair {
    foreach($s in 25,50,100,150){
        Set-Scale $s
        foreach($dest in $h,$second,$h){
            $box=[LabNative]::Frame($dest,$texW,$texH)
            $idx=if($dest -eq $h){1}else{2}
            $edit=$uia::FromHandle($dest).FindFirst(4,[Windows.Automation.PropertyCondition]::new($uia::ClassNameProperty,'TextBox'))
            $rect=$edit.Current.BoundingRectangle
            $x=28+($rect.X-$box.l+60+($idx-1)*($texW+48))*$s/100
            $y=76+($rect.Y-$box.t+40)*$s/100
            Click-Canvas $x $y
            Start-Sleep -Milliseconds 200
            $before=[int]([LabNative]::Title($dest).Split(' ')[12])
            $fg=[LabNative]::GetForegroundWindow() -eq $dest
            if ($fg -and $edit.Current.HasKeyboardFocus -and [LabNative]::Title($dest) -like 'DriftWpf *'){
                [void][LabNative]::PostMessage($dest,258,65,1)
            }
            Start-Sleep -Milliseconds 100
            $after=[int]([LabNative]::Title($dest).Split(' ')[12])
            "$s target=$idx fg=$fg focused=$($edit.Current.HasKeyboardFocus) edits=$($after-$before)"
        }
    }
}
