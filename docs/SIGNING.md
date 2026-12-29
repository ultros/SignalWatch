# Signing SignalWatch for Windows

## Direct installer

The 1.6.0 installer, SignalWatch.exe and SignalWatch.dll use the dedicated **SignalWatch Local Signing** identity with SHA-256 and an RFC 3161 timestamp. This self-signed identity is intended for local testing. Windows can report an unknown publisher, an untrusted certificate chain or a policy block. Setup does not add certificates to Windows trust stores. Keep signing keys outside the repository, the installer and all hosting accounts.

Download the setup file and the adjacent checksum from [Releases](https://github.com/ultros/SignalWatch/releases). In PowerShell, from their folder, check the files before installing.

```powershell
$file = '.\SignalWatch-1.6.0-win-x64-Setup.exe'
$expected = (Get-Content -LiteralPath "$file.sha256").Split(' ')[0]
if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected) { throw 'Checksum mismatch' }
Get-AuthenticodeSignature -LiteralPath $file | Format-List Status, StatusMessage, SignerCertificate, TimeStamperCertificate
```

A matching hash detects a damaged or mismatched download. Anyone able to replace both release files can also publish a new hash. Respect Windows policy. Do not disable security features or install a root certificate to run the program.

## Release owner

Install the Windows SDK signing tools in addition to the desktop build prerequisites. For a local test release, keep a dedicated non-exportable code-signing key in the current user's personal store. Use the thumbprint of that identity.

```powershell
.\Publish.ps1 -SigningThumbprint $thumbprint
```

For trusted direct distribution, use a publicly trusted code-signing provider. To use Microsoft Artifact Signing, follow the [enrollment guide](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart) and check region and applicant eligibility before subscribing.

1. Set up an Azure subscription and register the provider. Create a signing account and complete Public Trust identity verification.
2. Create a Public Trust certificate profile for the verified publisher. Assign the Artifact Signing Certificate Profile Signer role to the release identity at the narrowest appropriate scope.
3. Follow the [SignTool integration instructions](https://learn.microsoft.com/en-us/azure/artifact-signing/how-to-signing-integrations). Install the x64 client tools, authenticate and supply a protected metadata file with the correct endpoint, signing account and certificate profile. Keep account details outside the source tree.
4. Run the release script with absolute paths. Verify the publisher, timestamp and chain on a separate Windows device before distribution. A trusted signature does not guarantee SmartScreen reputation.

```powershell
.\Publish.ps1 -AzureMetadata $metadataPath -AzureDlib $x64DlibPath
signtool verify /pa /v .\artifacts\installer\SignalWatch-1.6.0-win-x64-Setup.exe
```

## Store distribution

Follow the [separate MSIX checklist](../packaging/store/README.md) with your reserved identity. Microsoft [re-signs accepted MSIX packages](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements) during publishing. This applies only to Store distribution. Keep the synthetic preflight package local.
