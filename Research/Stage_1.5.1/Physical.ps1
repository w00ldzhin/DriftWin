# Interactive only. Never called by an unattended suite.
$ErrorActionPreference='Stop'
& "$PSScriptRoot/Build.ps1"
& "$PSScriptRoot/Run.ps1" -Test Physical
