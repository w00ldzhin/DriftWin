# Only synthetic output. This fixture never evaluates input.
1..140 | ForEach-Object { Write-Output "Drift sample line $_ for selection" }
Start-Sleep -Seconds 40
