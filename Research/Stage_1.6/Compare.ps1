param([ValidateSet('Compare','Graph','Workspace','Pairs','Prime')][string]$Test='Compare')
$ErrorActionPreference='Stop'
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage16/stage15'
if(!(Test-Path "$base/build/release/Capture152.dll")){throw 'Build Stage 1.5.2 capture module first'}
$prefix=if($Test -eq 'Compare'){'gpu'}else{$Test}
$samples=Join-Path $base ($prefix+"-"+[guid]::NewGuid().ToString('N')+'.csv')
$job=Start-Job -ArgumentList $samples -ScriptBlock {
 param($samples)
 $until=[datetime]::UtcNow.AddSeconds(160)
 while([datetime]::UtcNow -lt $until -and !(Test-Path "$samples.stop")){
  $t=[Diagnostics.Stopwatch]::GetTimestamp()
  $v=(& nvidia-smi.exe --query-gpu=utilization.gpu,memory.used --format=csv,noheader,nounits -i 0) -split ','
  if($LASTEXITCODE){throw 'gpu'}
  Add-Content $samples "$t,$([Diagnostics.Stopwatch]::GetTimestamp()),$([int]$v[0]),$([int]$v[1])"
  Start-Sleep -Milliseconds 350
 }
}
try{
 foreach($i in 1..3){
  if(Test-Path "$base/STOP"){throw 'STOP'}
  & "$base/build/release/guard152.exe" "bench$Test$i"
  if($LASTEXITCODE){throw 'guard'}
 }
}finally{
 Set-Content "$samples.stop" 1
 Wait-Job $job -Timeout 5|Out-Null
 if($job.State -eq 'Running'){Stop-Job $job}
 Receive-Job $job
 Remove-Job $job
}
