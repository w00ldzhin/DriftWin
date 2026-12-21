$ErrorActionPreference='Stop'
. "$PSScriptRoot/Latency.ps1"
$empty=Measure-LabLatency @('completed broken','completed wait_us=999999999999999999999 service_us=1 ok=1')
if($empty.Count -or $null -ne $empty.WaitP95){throw 'bad empty result'}
$lines=20..1 | ForEach-Object {"completed wait_us=$_ service_us=$(21-$_) ok=$([int]($_ -ne 3))"}
$stats=Measure-LabLatency ($lines+'noise')
if($stats.Count -ne 20 -or $stats.Errors -ne 1 -or $stats.MaxTotal -ne 21 -or $stats.WaitP50 -ne 10 -or $stats.WaitP95 -ne 19 -or $stats.ServiceP95 -ne 19){throw 'bad quantiles'}
'Latency: nearest rank, empty, malformed and error count passed'
