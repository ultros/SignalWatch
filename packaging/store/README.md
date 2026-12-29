# SignalWatch Plus for Microsoft Store

This folder builds the **x64 Store edition** with a one-time purchase and no subscription. A valid, active Microsoft Store license unlocks **Historical replay** and **Publisher impact**. All other feature access remains available in the free desktop edition. The two editions have separate local data folders. Installation registration is optional and separate from the Store license.

## Local validation

Use PowerShell on Windows x64 with the .NET 10 SDK and the Windows SDK. From the repository root run

```powershell
.\packaging\store\Build-Store.ps1 -Preflight
```

The script publishes the Store build with the Store lock file, generates Windows graphics from `SignalWatch.ico`, adds runtime licenses, validates and packs the manifest with MakeAppx, unpacks the result, checks its identity and startup task and compares the SHA-256 digest of every file against the staged payload. Use `-MakeAppxPath` for a nonstandard SDK installation.

Output goes to a new timestamped folder under `artifacts\store`. The `listing` subfolder holds Store assets and a [listing draft](Listing.md). The `payload` and `inspection` directories are kept for comparison. The package, its checksum and MakeAppx logs are in the build folder.

**Preflight builds have a synthetic identity and no signature.** Keep them local. Never publish them to customers, send them to Partner Center or attempt to install them. Successful packaging does not establish certification, a valid entitlement or a working sign-in task on a customer computer.

## Prepare the reserved identity

1. Confirm the publisher account is ready for paid apps in [Partner Center](https://partner.microsoft.com/dashboard). Complete the applicable account verification, tax and payout steps.
2. Reserve the exact public product name. Under **Product management → Product identity**, copy the package name, publisher distinguished name including `CN=`, and publisher display name. The package family name and Store product ID serve different purposes. Do not substitute those for the identity fields.
3. Confirm the release version in `SignalWatch.csproj`. The script uses major, minor and patch plus a fourth zero. Use a higher version than the previous submission. Review [Microsoft's MSIX package requirements](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements).
4. Complete a preflight run from the exact release commit. Review the Store terms, privacy policy, support contact, product artwork and third-party notices. Update screenshots that show older layouts, private data, inactive sources or content that cannot be used in the listing. The script copies the four baseline screenshots from `docs` plus `replay.png` and `impact.png` if available. Include a genuine screenshot of each paid view before public release.
5. Build the reserved package with the public product identity. The script needs no password, signing key or Partner Center credentials.

```powershell
$identity = @{
    PackageName = Read-Host 'Package/Identity/Name'
    Publisher = Read-Host 'Package/Identity/Publisher'
    PublisherDisplayName = Read-Host 'Package/Properties/PublisherDisplayName'
    DisplayName = Read-Host 'Reserved product name'
}
.\packaging\store\Build-Store.ps1 @identity
```

## Submission checklist

- Select a **one-time paid** price and approved markets. No separate purchases unlock the two Plus views. Disable the trial unless the licensing behavior has been reviewed for trial customers.
- Verify the app is a desktop x64 product targeting Windows 10 build 19041 or later. The .NET runtime is bundled. The Microsoft Edge WebView2 Evergreen Runtime is required. Verify the package on a clean, supported Windows installation.
- Review the [listing](Listing.md) and its captions. Use the originals in the generated listing folder. Check the [screenshot and icon guidance](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/screenshots-and-images) before uploading. Only upload captions for the screenshots actually provided.
- Enter the publisher's current public support URL and privacy-policy URL. Disclose public feed collection, external publisher links, Store license checks and optional weekly registration. Verify the registration host and deletion flow. Complete content ratings, intended audience, rights declarations and relevant encryption or export questions.
- Submit only the **STORE** MSIX built with the reserved identity through the publisher's authorized submission workflow. No private key is required by this build process. [Microsoft signs Store packages on submission](https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview). Distribution and update delivery use Microsoft Store.
- Explain why the desktop app uses the restricted `runFullTrust` capability. Provide test notes from [Listing.md](Listing.md). The [startup extension](https://learn.microsoft.com/en-us/uwp/schemas/appxpackage/uapmanifestschema/element-desktop-startuptask) uses task ID `SignalWatchStartup`, is disabled by default and passes `--tray`. Review the [desktop manifest requirements](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-manual-conversion).
- Test a licensed installation using a controlled Store audience before general availability. Check purchase recognition, unavailable-license behavior, replay, publisher exclusion, tray launch, optional sign-in startup, privacy settings, export, backup restore, upgrades and removal. Back up user data before uninstalling a packaged app.

## Licensing materials

The package includes the repository's application license and notices, the exact .NET and WebView2 notice files, third-party notices for SQLite3 Multiple Ciphers and the C#/WinRT runtime license. The [Windows SDK for .NET](https://aka.ms/WinSDKLicenseURL) supplies Microsoft.Windows.SDK.NET.dll and WinRT.Runtime.dll. The included [SQLite3MC notices](SQLite3MC/THIRD_PARTY_NOTICES.md) and license texts are taken from [SQLite3 Multiple Ciphers 2.8.0](https://github.com/utelle/SQLite3MultipleCiphers/tree/v2.8.0).
