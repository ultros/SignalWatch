# Run from PowerShell on Windows. Live checks contact publishers and GitHub.
[CmdletBinding()]
param([switch]$Desktop, [switch]$Live)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
function Invoke-ReviewCheck([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Failed check ($LASTEXITCODE) $Program $Arguments" }
}
Push-Location -LiteralPath $root
try {
    Invoke-ReviewCheck dotnet @('build','SignalWatch.csproj','-c','Release','-p:RestoreLockedMode=true','-p:NuGetAuditMode=all','-warnaserror:NU1900,NU1901,NU1902,NU1903,NU1904,NU1905')
    Invoke-ReviewCheck dotnet @('list','SignalWatch.csproj','package','--vulnerable','--include-transitive')
    foreach ($suite in 'analysis','feeds','store','updates','notebook','curation') {
        Invoke-ReviewCheck dotnet @('run','--project',"verification/$suite",'-c','Release')
    }
    foreach ($suite in 'reports','categories','locations','discovery','notebook','feed-review') {
        Invoke-ReviewCheck node @("verification/$suite/check.cjs")
    }
    if ($Desktop -or $Live) {
        Invoke-ReviewCheck dotnet @('build','SignalWatch.csproj','-c','Debug','-p:RestoreLockedMode=true')
        $folder = Join-Path $env:LOCALAPPDATA 'SignalWatch.Verification'
        $log = Join-Path $folder 'check.log'
        $primary = if ($Live) { '--live --check-update' } else { '' }
        foreach ($mode in @($primary, '--workspace', '--layout')) {
            $started = [DateTime]::UtcNow
            $p = Start-Process -FilePath dotnet -WindowStyle Hidden -PassThru -Wait -ArgumentList "bin\Debug\net10.0-windows\SignalWatch.dll --verify $mode"
            if ($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath $log) -or (Get-Item -LiteralPath $log).LastWriteTimeUtc -lt $started) {
                throw "Desktop verification failed ($mode). Check $folder and close any other verification window."
            }
            $lines = Get-Content -LiteralPath $log
            if ($lines -notcontains 'PASS offline terrain loaded' -or !($lines -match '^PASS .*without dashboard errors|^PASS no dashboard errors')) {
                throw "Incomplete desktop verification ($mode). Check $log."
            }
            Copy-Item -LiteralPath $log -Destination (Join-Path $folder ("review" + $mode.Replace(' ', '-') + '.log'))
            $lines | Where-Object { $_ -match '^(Stories |Checked live|Layout |PASS |Errors)' }
        }
    }
} finally { Pop-Location }
