# Windows PowerShell 5.1 or PowerShell 7, Windows x64 SDK and .NET 10 SDK.
# Produces an unsigned MSIX for Partner Center. No signing, installation or submission.
[CmdletBinding(DefaultParameterSetName='Reserved')]
param(
    [Parameter(Mandatory, ParameterSetName='Preflight')][switch]$Preflight,
    [Parameter(Mandatory, ParameterSetName='Reserved')]
    [ValidatePattern('^[A-Za-z0-9.-]{3,50}$')][string]$PackageName,
    [Parameter(Mandatory, ParameterSetName='Reserved')]
    [ValidatePattern('^CN=.+$')][string]$Publisher,
    [Parameter(Mandatory, ParameterSetName='Reserved')]
    [ValidateLength(1,256)][string]$PublisherDisplayName,
    [Parameter(ParameterSetName='Reserved')]
    [ValidateLength(1,256)][string]$DisplayName = 'SignalWatch Plus',
    [string]$MakeAppxPath
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$project = Join-Path $root 'SignalWatch.csproj'
$version = ([xml](Get-Content -Raw -LiteralPath $project)).SelectSingleNode('/Project/PropertyGroup/Version').InnerText
if ($version -notmatch '^[1-9]\d*\.\d+\.\d+$') { throw 'Expected major.minor.patch in SignalWatch.csproj.' }
$homepage = Get-Content -Raw -LiteralPath (Join-Path $root 'Web\index.html')
foreach ($ref in [regex]::Matches($homepage, '(?:src|href)="([^"]+)"')) {
    $asset = $ref.Groups[1].Value
    if ($asset -notmatch '^[A-Za-z0-9._-]+$' -or !(Test-Path -LiteralPath (Join-Path $root "Web\$asset") -PathType Leaf)) {
        throw "Missing or non-local dashboard asset $asset."
    }
}
if ($PSCmdlet.ParameterSetName -eq 'Preflight' -and !$Preflight) { throw 'Select preflight or supply the reserved identity.' }
if (!$Preflight -and ("$PackageName $Publisher $PublisherDisplayName $DisplayName" -match 'Preflight' -or
        [string]::IsNullOrWhiteSpace($PublisherDisplayName) -or [string]::IsNullOrWhiteSpace($DisplayName))) {
    throw 'Use the exact reserved product identity from Partner Center.'
}
if (!$MakeAppxPath) {
    $tools = Get-ChildItem -Path "$([Environment]::GetFolderPath('ProgramFilesX86'))\Windows Kits\10\bin\*\x64\makeappx.exe" -File -ErrorAction SilentlyContinue
    $MakeAppxPath = $tools | Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (!$MakeAppxPath -or !(Test-Path -LiteralPath $MakeAppxPath -PathType Leaf)) {
    throw 'Install the Windows SDK with x64 MSIX tools or pass -MakeAppxPath.'
}
$artifacts = Join-Path $root 'artifacts'
$storeDir = Join-Path $artifacts 'store'
foreach ($location in $artifacts, $storeDir) {
    if (!(Test-Path -LiteralPath $location)) { New-Item -Path $location -ItemType Directory | Out-Null }
    if ((Get-Item -LiteralPath $location -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Refusing redirected output directory $location."
    }
}
# Unique build roots keep other editions and previously validated packages out of the payload.
$mode = if ($Preflight) { 'PREFLIGHT' } else { 'STORE' }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$output = Join-Path $storeDir "$mode-$stamp"
New-Item -Path $output -ItemType Directory | Out-Null
$payload = Join-Path $output 'payload'
$listing = Join-Path $output 'listing'
$inspection = Join-Path $output 'inspection'
$msix = Join-Path $output "SignalWatchPlus-$mode-$version-x64.msix"
$publishArgs = @('publish', $project, '-p:StoreEdition=true', '-p:RestoreLockedMode=true',
    '-c', 'Release', '--self-contained', 'true', '-r', 'win-x64', '-o', $payload,
    '-p:DebugType=None', '-p:DebugSymbols=false', '-p:SatelliteResourceLanguages=en',
    '-p:PublishDocumentationFiles=false', '-p:PublishReferencesDocumentationFiles=false')
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw 'Store edition publish failed.' }
foreach ($name in 'SignalWatch.exe','SignalWatch.dll','Microsoft.Windows.SDK.NET.dll','WinRT.Runtime.dll','WebView2Loader.dll','sqlite3mc.dll','coreclr.dll') {
    if (!(Test-Path -LiteralPath (Join-Path $payload $name) -PathType Leaf)) { throw "MSIX payload is missing $name." }
}
foreach ($name in 'LICENSE','README.md','THIRD-PARTY-NOTICES.md') {
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $payload
}
foreach ($name in 'PRIVACY.md','STORE-LICENSE.md','TERMS.md') {
    $doc = Join-Path $root $name
    if (Test-Path -LiteralPath $doc -PathType Leaf) { Copy-Item -LiteralPath $doc -Destination $payload }
}
Copy-Item -LiteralPath (Join-Path $root 'Licenses') -Destination $payload -Recurse
$noticeDir = Join-Path $payload 'Licenses'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'WinRT-MIT.txt') -Destination $noticeDir
if (!(Test-Path -LiteralPath (Join-Path $noticeDir 'SQLite3MC\THIRD_PARTY_NOTICES.md'))) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'SQLite3MC') -Destination $noticeDir -Recurse
}
# Match licenses to the exact versions in the self-contained payload.
$deps = Get-Content -Raw -LiteralPath (Join-Path $payload 'SignalWatch.deps.json') | ConvertFrom-Json
$assets = Get-Content -Raw -LiteralPath (Join-Path $root 'obj\project.assets.json') | ConvertFrom-Json
function Copy-StoreNotice([string]$Id, [string]$Name, [string]$Target) {
    $library = $deps.libraries.PSObject.Properties.Name | Where-Object { $_ -like "$Id/*" }
    if (!$library) { throw "Missing dependency $Id." }
    $package = ($library -replace '^runtimepack\.', '').ToLowerInvariant()
    foreach ($dir in $assets.packageFolders.PSObject.Properties.Name) {
        $source = Join-Path $dir "$package/$Name"
        if (Test-Path -LiteralPath $source -PathType Leaf) {
            Copy-Item -LiteralPath $source -Destination (Join-Path $noticeDir $Target)
            return
        }
    }
    throw "Missing $Name for $package."
}
Copy-StoreNotice 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64' 'LICENSE.TXT' 'DotNet-LICENSE.txt'
Copy-StoreNotice 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64' 'THIRD-PARTY-NOTICES.TXT' 'DotNet-THIRD-PARTY-NOTICES.txt'
Copy-StoreNotice 'runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64' 'LICENSE' 'WindowsDesktop-LICENSE.txt'
Copy-StoreNotice 'Microsoft.Web.WebView2' 'LICENSE.txt' 'WebView2-LICENSE.txt'
Copy-StoreNotice 'Microsoft.Web.WebView2' 'NOTICE.txt' 'WebView2-NOTICE.txt'
& "$PSScriptRoot\StoreAssets.ps1" -Root $root -Payload $payload -Listing $listing

# Insert literal XML values so ampersands in a publisher or app name stay well-formed.
$manifest = [xml](Get-Content -Raw -Encoding UTF8 -LiteralPath "$PSScriptRoot\AppxManifest.xml")
$packageNode = $manifest.DocumentElement
$identity = $packageNode.Identity
$identity.SetAttribute('Version', "$version.0")
if (!$Preflight) {
    foreach ($comment in $manifest.SelectNodes('//comment()')) { [void]$comment.ParentNode.RemoveChild($comment) }
    $identity.SetAttribute('Name', $PackageName)
    $identity.SetAttribute('Publisher', $Publisher)
    $packageNode.Properties.DisplayName = $DisplayName
    $packageNode.Properties.PublisherDisplayName = $PublisherDisplayName
    foreach ($element in $manifest.SelectNodes('//*[@DisplayName]')) { $element.SetAttribute('DisplayName', $DisplayName) }
}
$manifest.Save((Join-Path $payload 'AppxManifest.xml'))
$unexpected = Get-ChildItem -LiteralPath $payload -File -Recurse -Force | Where-Object {
    $_.Extension -in '.pfx','.p12','.key','.sqlite','.db','.swb','.swr','.dat','.pdb','.log','.ps1','.php'
}
if ($unexpected) { throw "Unexpected package contents: $($unexpected.Name -join ', ')" }
& $MakeAppxPath pack /d $payload /p $msix /h SHA256 /o > (Join-Path $output 'makeappx-pack.log') 2>&1
if ($LASTEXITCODE -ne 0) { throw "MSIX validation failed. See $output\makeappx-pack.log." }
& $MakeAppxPath unpack /p $msix /d $inspection /o > (Join-Path $output 'makeappx-unpack.log') 2>&1
if ($LASTEXITCODE -ne 0) { throw "MSIX unpack failed. See $output\makeappx-unpack.log." }
$packed = [xml](Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $inspection 'AppxManifest.xml'))
$task = $packed.SelectSingleNode('//*[@TaskId="SignalWatchStartup"]')
if ($packed.Package.Identity.Name -cne $identity.Name -or $packed.Package.Identity.Version -ne "$version.0" -or
    $packed.Package.Properties.DisplayName -cne $packageNode.Properties.DisplayName -or
    $packed.Package.Properties.PublisherDisplayName -cne $packageNode.Properties.PublisherDisplayName -or
    $packed.Package.Identity.Publisher -cne $identity.Publisher -or $packed.Package.Identity.ProcessorArchitecture -ne 'x64' -or
    !$task -or $task.Enabled -ne 'false' -or $task.ParentNode.GetAttribute('uap10:Parameters') -ne '--tray') {
    throw 'The unpacked identity, version, architecture or startup declaration differs from the requested package.'
}
$files = Get-ChildItem -LiteralPath $payload -Recurse -File
foreach ($file in $files) {
    $relative = $file.FullName.Substring($payload.Length + 1)
    $target = Join-Path $inspection $relative
    if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
        throw "Payload mismatch for $relative."
    }
}
$hash = (Get-FileHash -LiteralPath $msix -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$msix.sha256" -Encoding ASCII -Value "$hash  $([IO.Path]::GetFileName($msix))"
if ($Preflight) { Write-Warning 'Synthetic preflight identity. Do not submit, sign or distribute this file.' }
Write-Output "MSIX $msix"
Write-Output "Listing assets $listing"
Write-Output "Verified $($files.Count) files against the unpacked payload."
Write-Output "SHA-256 $hash"
