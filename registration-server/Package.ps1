# Build an upload archive containing only reviewed runtime files.
[CmdletBinding()]
param([string]$OutputDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$files = @('public/.htaccess', 'public/v1/register.php', 'private/.htaccess',
           'private/Backup.php', 'private/cron.php', 'private/install.php', 'private/Registry.php')
$folder = [IO.Directory]::CreateDirectory($OutputDirectory)
$path = Join-Path $folder.FullName 'SignalWatch-registration-host.zip'
if (Test-Path -LiteralPath $path) { throw 'Archive already exists. Choose a new -OutputDirectory.' }
$zip = [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $files) {
        $source = Get-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Force
        if ($source.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link at $file" }
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $source.FullName, $file)
    }
} finally { $zip.Dispose() }

$zip = [IO.Compression.ZipFile]::OpenRead($path)
try {
    if (Compare-Object -ReferenceObject $files -DifferenceObject $zip.Entries.FullName -CaseSensitive) {
        throw 'Unexpected archive contents.'
    }
    foreach ($entry in $zip.Entries) {
        $stream = $entry.Open()
        try {
            $expected = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $entry.FullName)).Hash
            if ((Get-FileHash -InputStream $stream).Hash -ne $expected) { throw 'Upload hash mismatch.' }
        } finally { $stream.Dispose() }
    }
    Write-Output "Verified $($files.Count) deployment files in $path"
} finally { $zip.Dispose() }
