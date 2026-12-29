[CmdletBinding()]
param([switch]$Short)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$test=Join-Path $env:LOCALAPPDATA 'SignalWatch.Soak'
if(Test-Path -LiteralPath "$test\stop.txt"){throw 'Remove the stop.txt request before starting another run.'}
$out=Join-Path $root ('artifacts\soak-'+[guid]::NewGuid().ToString('N'))
dotnet publish "$root\SignalWatch.csproj" -c Debug --no-self-contained -r win-x64 -o $out -p:RestoreLockedMode=true
if ($LASTEXITCODE){throw 'Soak build failed'}
$mode=if($Short){'--short'}else{''}
$p=Start-Process -FilePath dotnet -ArgumentList "`"$out\SignalWatch.dll`" --verify --soak $mode" -WindowStyle Hidden -PassThru
if($Short){
 if(!$p.WaitForExit(30000) -or $p.ExitCode -ne 0){throw "Check $test\error.log"}
 Get-Content -LiteralPath "$test\smoke.tsv"
}else{
 if($p.WaitForExit(4500)){throw "Test exited early. Check $test"}
 Write-Output "Soak PID $($p.Id). Results in $test\soak.tsv. Create $test\stop.txt to stop at next interval."
}
