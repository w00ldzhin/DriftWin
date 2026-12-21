$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/Geometry.cs"
foreach ($s in 25,50,100,150) {
    $r=[LabMap]::new(-200,90,801,600,$s)
    $v=$r.Project(-80,210)
    if ($v[0] -ne (28+120*$s/100) -or $v[1] -ne (76+120*$s/100)) {throw 'Unexpected projection'}
    $p=$r.Source($v[0],$v[1])
    if ([Math]::Abs($p[0]+80) -gt [Math]::Ceiling(100/$s) -or $p[1] -ne 210) {throw 'Round trip drift'}
    if ($r.Source(27,76) -or $r.Source(28,76+6*$s) -or $r.Project(601,200)) {throw 'Outside bounds'}
}
foreach($z in 25,50,100,150){
    $r=[LabMap]::new(360,330,803,630,$z,785,620)
    $v=$r.Project(1100,542)
    if ($z -eq 100 -and $v[0] -ne 751){throw 'DWM projection drift near right edge'}
    $back=$r.Source($v[0],$v[1])
    if([Math]::Abs($back[0]-1100) -gt 3){throw 'Thumb drift'}
}
'Lab geometry: 4 scales, negative origin, DWM size mismatch, rounding and clipping passed'
