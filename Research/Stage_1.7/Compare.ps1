param([ValidateSet("base","paired")][string]$Group="base")
$ErrorActionPreference='Stop'
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage17/stage15'
if(!(Test-Path "$base/build/release/Capture152.dll")){throw 'Build Stage 1.5.2 capture module first'}
$prefix=$Group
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
 $methods=if($Group -eq 'base'){'ABCD'}else{'CDE'}
 foreach($i in 1..4){
  foreach($j in 0..($methods.Length-1)){
   if(Test-Path "$base/STOP"){throw 'STOP'}
   $mode=[string]$methods[($j+$i-1)%$methods.Length]+$i
   $before=[DateTime]::UtcNow
   & "$base/build/release/guard17.exe" $mode
   if($LASTEXITCODE){throw "guard $mode"}
   $dir=@(Get-ChildItem "$base/Drift*" -Directory|Where-Object CreationTimeUtc -ge $before)
   if($dir.Count -ne 1){throw 'ambiguous'}
   Add-Content "$samples.index" $dir[0].Name
  }
 }
}finally{
 Set-Content "$samples.stop" 1
 Wait-Job $job -Timeout 5|Out-Null
 if($job.State -eq 'Running'){Stop-Job $job}
 Receive-Job $job
 Remove-Job $job
}
