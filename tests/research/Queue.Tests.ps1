$ErrorActionPreference='Stop'
. "$PSScriptRoot/Queue.ps1"
foreach($k in 16,32,64,160){
    $r=Measure-Burst $k 80 0 @(1000,2000)
    if($r.Accepted -ne $k/2 -or $r.Rejected -ne (80-$k/2) -or $r.MaxTotalUs -ne $k*1500){throw 'Pair admission or latency'}
}
if((Measure-Burst 2 3 3000 @(1000,2000)).Accepted -ne 3){throw 'Completion tie'}
if((Measure-Burst 2 3 1000 @(1000,2000)).Accepted -ne 2){throw 'In-service exclusion'}
if((Measure-Burst 32 40 55000 $traceUs).Rejected -ne 0){throw 'Paced arrivals'}
foreach($capacity in 16,32,64,160){
    Measure-Burst $capacity 80 0 $traceUs
}
Measure-Burst 32 40 55000 $traceUs
