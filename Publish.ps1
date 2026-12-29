# Run on Windows with the .NET 10 SDK (or newer) and Inno Setup 6.7+.
[CmdletBinding()]
param(
    [ValidatePattern('^[\p{L}\p{N}][\p{L}\p{N} ._-]{0,63}$')]
    [string]$ProductName = 'SignalWatch',
    [ValidatePattern('^[\p{L}\p{N}][\p{L}\p{N} .,&()_''-]{0,95}$')]
    [string]$Publisher,
    [string]$IsccPath,
    [ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$SigningThumbprint,
    [string]$AzureMetadata,
    [string]$AzureDlib,
    [string]$SignToolPath
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).Path
$project = Join-Path $root 'SignalWatch.csproj'
$props = ([xml](Get-Content -Raw -Encoding UTF8 -LiteralPath $project)).Project.PropertyGroup
$version = $props.Version
if (!$Publisher) { $Publisher = $props.Authors }
if (!$Publisher) { $Publisher = 'SignalWatch Project' }
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected version major.minor.patch in SignalWatch.csproj.' }
if (!$IsccPath) {
    $IsccPath = @(
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
}
if (!$IsccPath -or !(Test-Path -LiteralPath $IsccPath -PathType Leaf)) {
    throw 'Install Inno Setup 6.7+ or use -IsccPath to specify ISCC.exe.'
}
$documents = 'LICENSE', 'README.md', 'PRIVACY.md', 'THIRD-PARTY-NOTICES.md', 'STORE-LICENSE.md'
if ($AzureMetadata -and $SigningThumbprint) { throw 'Select a single signing identity.' }
if ($SigningThumbprint -or $AzureMetadata) {
    if (!$SignToolPath) {
        $sdk = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
        $SignToolPath = Get-ChildItem -Path "$sdk\*\x64\signtool.exe" -File |
            Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
    if (!$SignToolPath -or !(Test-Path -LiteralPath $SignToolPath -PathType Leaf)) { throw 'Install the Windows SDK signing tools.' }
    if ($AzureMetadata -and (!$AzureDlib -or !(Test-Path -LiteralPath $AzureDlib -PathType Leaf))) { throw 'Specify Azure.CodeSigning.Dlib.dll.' }
}
function Set-ReleaseSignature([string]$Path) {
    if (!$SigningThumbprint -and !$AzureMetadata) { return }
    $options=@('sign','/fd','SHA256','/td','SHA256')
    if ($AzureMetadata) {
        $options+=@('/tr','http://timestamp.acs.microsoft.com','/dlib',$AzureDlib,'/dmdf',$AzureMetadata)
    } else {
        $options+=@('/tr','http://timestamp.digicert.com','/sha1',$SigningThumbprint)
    }
    & $SignToolPath @options $Path
    if ($LASTEXITCODE) { throw "Signing failed for $Path" }
    $sig=Get-AuthenticodeSignature -LiteralPath $Path
    if (!$sig.TimeStamperCertificate -or !$sig.SignerCertificate -or
        ($SigningThumbprint -and $sig.SignerCertificate.Thumbprint -ne $SigningThumbprint)) {
        throw "Missing timestamp or unexpected signer for $Path"
    }
    if ($sig.Status -ne 'Valid') {
        if ($AzureMetadata -or $sig.SignerCertificate.Subject -ne 'CN=SignalWatch Local Signing' -or
            $sig.SignerCertificate.Issuer -ne $sig.SignerCertificate.Subject -or $sig.Status -eq 'HashMismatch') {
            throw "Unexpected signature status for $Path ($($sig.StatusMessage))"
        }
        Write-Warning "Locally signed. This identity is not publicly trusted."
    }
}
foreach ($name in $documents) {
    if (!(Test-Path -LiteralPath (Join-Path $root $name) -PathType Leaf)) { throw "Missing release document $name." }
}

$artifacts = Join-Path $root 'artifacts'
$publish = Join-Path $artifacts 'publish'
$installer = Join-Path $artifacts 'installer'
foreach ($path in $artifacts, $publish, $installer) {
    if ((Test-Path -LiteralPath $path) -and
        ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Refusing a redirected release path ($path)."
    }
}
# Never package stale files from the last publish or anything from the project tree.
if (Test-Path -LiteralPath $publish) {
    $target = (Resolve-Path -LiteralPath $publish).Path
    if ($target -ne "$root\artifacts\publish" -or
        (Get-ChildItem -LiteralPath $target -Force -Recurse -Attributes ReparsePoint)) {
        throw 'Unexpected publish folder or junction.'
    }
    Remove-Item -LiteralPath $target -Recurse -Force
}
New-Item -ItemType Directory -Path $publish, $installer -Force | Out-Null
dotnet publish $project -r win-x64 -c Release --self-contained true -o $publish -p:RestoreLockedMode=true -p:DebugType=None -p:DebugSymbols=false -p:SatelliteResourceLanguages=en -p:PublishDocumentationFiles=false -p:PublishReferencesDocumentationFiles=false
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
foreach ($name in 'SignalWatch.exe', 'SignalWatch.dll', 'WebView2Loader.dll', 'sqlite3mc.dll', 'coreclr.dll') {
    if (!(Test-Path -LiteralPath (Join-Path $publish $name) -PathType Leaf)) { throw "Missing $name." }
}
foreach ($name in $documents) { Copy-Item -LiteralPath (Join-Path $root $name) -Destination $publish }
Set-ReleaseSignature (Join-Path $publish 'SignalWatch.exe')
Set-ReleaseSignature (Join-Path $publish 'SignalWatch.dll')
if (Test-Path -LiteralPath "$root\Licenses" -PathType Container) {
    Copy-Item -LiteralPath "$root\Licenses" -Destination $publish -Recurse
}

# Match legal notices to the exact runtime packs and SDK included by dotnet publish.
$deps = Get-Content -Raw -LiteralPath "$publish\SignalWatch.deps.json" | ConvertFrom-Json
$assets = Get-Content -Raw -LiteralPath "$root\obj\project.assets.json" | ConvertFrom-Json
$noticeDir = Join-Path $publish 'Licenses'
New-Item -ItemType Directory -Path $noticeDir -Force | Out-Null
Copy-Item -LiteralPath "$root\packaging\store\SQLite3MC" -Destination $noticeDir -Recurse
function Copy-PackageNotice([string]$Id, [string]$Name, [string]$Target) {
    $library = $deps.libraries.PSObject.Properties.Name | Where-Object { $_ -like "$Id/*" }
    if (!$library) { throw "No published version for $Id." }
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
Copy-PackageNotice 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64' 'LICENSE.TXT' 'DotNet-LICENSE.txt'
Copy-PackageNotice 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64' 'THIRD-PARTY-NOTICES.TXT' 'DotNet-THIRD-PARTY-NOTICES.txt'
Copy-PackageNotice 'runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64' 'LICENSE' 'WindowsDesktop-LICENSE.txt'
Copy-PackageNotice 'Microsoft.Web.WebView2' 'LICENSE.txt' 'WebView2-LICENSE.txt'
Copy-PackageNotice 'Microsoft.Web.WebView2' 'NOTICE.txt' 'WebView2-NOTICE.txt'

& "$root\packaging\WizardArt.ps1" -Root $root
$baseName = ($ProductName -replace ' +', '-') + "-$version-win-x64-Setup"
& $IsccPath /Q "/O$installer" "/F$baseName" "/DProductName=$ProductName" "/DPublisher=$Publisher" "/DProductVersion=$version" "$root\packaging\Windows.iss"
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
$file = Join-Path $installer "$baseName.exe"
Set-ReleaseSignature $file
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant()
Set-Content -Encoding ASCII -LiteralPath "$file.sha256" -Value "$hash  $baseName.exe"
Write-Output "Installer $file"
Write-Output "SHA-256   $hash"
