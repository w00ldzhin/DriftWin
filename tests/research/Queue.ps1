# Service times in microseconds, last 16 complete pairs of the WPF 1.2 stress run.
$traceUs=@(23396,1913,14810,1993,15072,1892,13016,2304,13873,1999,15235,1996,13541,1919,12769,2583,
           14409,2255,17364,2121,14400,1839,13533,2141,15343,1970,14080,2300,16185,1955,13686,3782)

# Deterministic FIFO. An idle worker starts immediately. Paired events arrive together.
function Measure-Burst([int]$Capacity,[int]$Clicks,[long]$PeriodUs,[long[]]$ServiceUs){
    if($Capacity -lt 2 -or $Clicks -lt 1 -or $PeriodUs -lt 0 -or !$ServiceUs.Count -or $ServiceUs.Count%2){throw 'Invalid workload'}
    $starts=[Collections.Generic.Queue[long]]::new()
    $tail=0L
    $worst=0L
    $index=0
    $accepted=0
    for($i=0;$i -lt $Clicks;$i++){
        $now=$i*$PeriodUs
        while($starts.Count -and $starts.Peek() -le $now){[void]$starts.Dequeue()}
        if($starts.Count -ge ($Capacity-1)){continue}
        foreach($edge in 0,1){
            $begin=[Math]::Max($now,$tail)
            if($begin -gt $now){$starts.Enqueue($begin)}
            if($starts.Count -gt $Capacity){throw 'Missing release slot'}
            $duration=$ServiceUs[$index%$ServiceUs.Count]
            if($duration -le 0){throw 'Expected positive service'}
            $tail=$begin+$duration
            $index++
        }
        $accepted++
        $worst=[Math]::Max($worst,($tail-$now))
    }
    [pscustomobject]@{Capacity=$Capacity;PeriodUs=$PeriodUs;Accepted=$accepted;Rejected=$Clicks-$accepted;MaxTotalUs=$worst}
}
