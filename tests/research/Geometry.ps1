function Get-ProbeSample([double]$Scale,[int]$Delta,[int]$Camera) {
    if($Scale -le 0){throw 'Expected positive scale'}
    $localX=80+[int][Math]::Round($Delta/$Scale)+$Camera
    [pscustomobject]@{Local=$localX;Left=320+$Delta-$localX}
}
