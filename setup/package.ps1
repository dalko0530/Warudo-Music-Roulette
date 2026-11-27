param([Parameter(Mandatory)][string]$Runtime)
$ErrorActionPreference='Stop'
$dist=Join-Path $PSScriptRoot '../dist'
if(!(Test-Path -LiteralPath "$Runtime/python.exe")){throw 'Setup runtime must include python.exe and websockets'}
New-Item -ItemType Directory -Path "$dist/Setup/Runtime" -Force | Out-Null
Copy-Item -Path "$Runtime/*" -Destination "$dist/Setup/Runtime" -Recurse -Force
Copy-Item -LiteralPath "$PSScriptRoot/connect_warudo.py" -Destination "$dist/Setup"
'@echo off','"%~dp0Setup\Runtime\python.exe" -E -s -B -X utf8 "%~dp0Setup\connect_warudo.py"','pause' | Set-Content "$dist/Connect-Warudo.cmd" -Encoding ASCII
