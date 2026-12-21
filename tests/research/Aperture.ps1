$ErrorActionPreference='Stop'
. "$PSScriptRoot/Geometry.ps1"
Add-Type -Path "$PSScriptRoot/Aperture.cs" -ReferencedAssemblies System.Drawing,System.Windows.Forms
$old=[Aperture]::SetThreadDpiAwarenessContext(-4)
if(!$old.ToInt64()){throw 'DPI context'}
$target=$overlay=$null
try {
    $target=[Aperture]::new(240,320)
    $overlay=[Aperture]::new(100,640)
    [void]$overlay.Check(320)
    foreach($z in 0.25,0.5,1.0,1.5){
        $target.Align(240)
        $overlay.Cut(320)
        if($target.Check(320) -ne 80){throw 'Initial hit'}
        [void]$overlay.Check(344)
        $overlay.Cut(344)
        $fixed=$target.Check(344)
        if($fixed -ne 104){throw 'Static coordinate'}
        $desired=Get-ProbeSample $z 24 0
        $target.Align($desired.Left)
        $follow=$target.Check(344)
        $pan=Get-ProbeSample $z 24 12
        $target.Align($pan.Left)
        $after=$target.Check(344)
        if($follow -ne $desired.Local -or $after -ne $pan.Local){throw 'Follow error'}
        "scale=$z fixed=$fixed expected=$($desired.Local) error=$($fixed-$desired.Local) follow=$follow pan=$after"
    }
} finally {
    if($overlay){$overlay.Dispose()}
    if($target){$target.Dispose()}
    [void][Aperture]::SetThreadDpiAwarenessContext($old)
}
