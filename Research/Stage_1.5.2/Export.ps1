# Only numeric/category data from non-interactive tests. Never export a physical trace.
$ErrorActionPreference='Stop'
$base=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'target/stage152/stage15'
foreach($kind in 'layers','edit','crash','burst','direct','peers'){
    $files=@(Get-ChildItem "$base/Drift*/$kind.csv" | Sort-Object LastWriteTime | Select-Object -Last 3)
    if($files.Count -ne 3){throw 'Need three runs'}
    $names=@($kind)
    if($kind -eq 'layers'){$names+='gpu','cost'}
    foreach($name in $names){
        $i=0
        $rows=foreach($file in $files){
            $i++
            $guard=Get-Content "$($file.DirectoryName)/result.csv"
            if(!$guard.EndsWith(',true,true') -or ($kind -ne 'crash' -and !$guard.StartsWith("bench$kind$i,",[StringComparison]::OrdinalIgnoreCase))){throw "Guard or order mismatch $kind $i"}
            $samples=Import-Csv "$($file.DirectoryName)/$name.csv"
            if($name -eq 'cost'){$samples=$samples | Select-Object * -ExcludeProperty begin,end}
            $samples | Select-Object @{n='run';e={$i}},*
        }
        $out=if($name -eq 'cost'){'metrics'}else{$name}
        $rows | ConvertTo-Csv -UseQuotes Never | Set-Content "$PSScriptRoot/data/$out.csv" -Encoding ascii
    }
}
