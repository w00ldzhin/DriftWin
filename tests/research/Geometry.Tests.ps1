$ErrorActionPreference='Stop'
. "$PSScriptRoot/Geometry.ps1"
foreach($z in 0.25,0.5,1.0,1.5){
    $fixedError=@{ '25'=-72; '50'=-24; '100'=0; '150'=8 }
    $i=[string][int]($z*100)
    $v=Get-ProbeSample $z 24 0
    if(104-$v.Local -ne $fixedError[$i]){throw 'Static window error'}
    $p=Get-ProbeSample $z 24 12
    if($p.Local-$v.Local -ne 12 -or $p.Left+$p.Local -ne 344){throw 'Camera offset'}
    $u=Get-ProbeSample $z 0 0
    if($u.Left -ne 240 -or $u.Local -ne 80){throw 'Initial anchor'}
}
'Four scales, first point, motion and camera offset passed'
