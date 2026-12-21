function Measure-LabLatency {
    param([string[]]$Lines)
    $waits = @(); $svcs = @(); $errs = 0; $maxTotal = 0
    foreach ($line in $Lines) {
        if ($line -cmatch '^completed wait_us=([0-9]{1,18}) service_us=([0-9]{1,18}) ok=([01])$') {
            $w = [long]$Matches[1]; $s = [long]$Matches[2]
            $waits += $w; $svcs += $s
            if ($Matches[3] -eq '0') { $errs++ }
            $t = $w + $s; if ($t -gt $maxTotal) { $maxTotal = $t }
        }
    }
    $n = $waits.Count
    $w50 = $null; $w95 = $null; $s95 = $null
    if ($n -gt 0) {
        $wS = @($waits | Sort-Object); $sS = @($svcs | Sort-Object)
        $r50 = [int][Math]::Floor((50 * $n + 99) / 100)
        $r95 = [int][Math]::Floor((95 * $n + 99) / 100)
        $w50 = $wS[$r50 - 1]; $w95 = $wS[$r95 - 1]; $s95 = $sS[$r95 - 1]
    }
    [pscustomobject]@{
        Count = $n
        Errors = $errs
        WaitP50 = $w50
        WaitP95 = $w95
        ServiceP95 = $s95
        MaxTotal = $maxTotal
    }
}
