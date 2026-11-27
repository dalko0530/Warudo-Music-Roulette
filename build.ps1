param([string]$Dotnet = 'dotnet')
$ErrorActionPreference='Stop'
& $Dotnet publish "$PSScriptRoot/src/DonationRoulette.csproj" -c Release -r win-x64 --self-contained true -o "$PSScriptRoot/dist/Program"
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
Copy-Item "$PSScriptRoot/README.md","$PSScriptRoot/LICENSE","$PSScriptRoot/THIRD-PARTY.md" "$PSScriptRoot/dist" -Force
Copy-Item "$PSScriptRoot/docs" "$PSScriptRoot/dist" -Recurse -Force
Copy-Item "$PSScriptRoot/docs/INSTALL.md" "$PSScriptRoot/dist/설치 및 연결 안내.txt" -Force
'@echo off','cd /d "%~dp0Program"','start "" "%~dp0Program\DonationRoulette.exe"' | Set-Content "$PSScriptRoot/dist/Start.cmd" -Encoding ASCII
