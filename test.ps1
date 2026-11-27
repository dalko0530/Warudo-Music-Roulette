param([string]$Dotnet = 'dotnet')
$ErrorActionPreference='Stop'
$out="$PSScriptRoot/src/bin/verify"
& $Dotnet build "$PSScriptRoot/src/DonationRoulette.csproj" -p:UseAppHost=false -o $out
if($LASTEXITCODE -ne 0){throw 'Build failed'}
foreach($check in @('--self-test','--runtime-test','--http-test','--crash-test','--backlog-test','--ui-smoke')){
 & $Dotnet "$out/DonationRoulette.dll" $check
 if($LASTEXITCODE -ne 0){throw "Failed: $check"}
}
Get-Content "$out/*test-result.txt"
