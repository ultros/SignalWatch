# SignalWatch

A Windows news monitor for emerging technology, cybersecurity, biosecurity, hardware and related fields. SignalWatch collects public RSS and Atom feeds, ranks stories locally and shows which topics are gaining coverage across publishers.

**[Download the Windows x64 installer](https://github.com/ultros/SignalWatch/releases/download/v1.6.0/SignalWatch-1.6.0-win-x64-Setup.exe)** · [Releases and SHA-256 checksums](https://github.com/ultros/SignalWatch/releases) · [License](LICENSE) · [Quality and security review](docs/QUALITY.md)

**New in 1.6.0** · [Feed discovery and approval](docs/FEED-REVIEW.md) · [208 built-in feeds](docs/FEEDS.md) · [Top 100 additions](docs/NEXT-100.md) · [Privacy](PRIVACY.md) · [Store edition](packaging/store/README.md) · [Registration server](registration-server/README.md)

**Upgrading an existing library?** Go to **Sources → Feed directory → Add all** to add the missing publishers. Filter by field to add a smaller selection. Disabled feeds stay off. This action can restore previously removed feeds.

**Back up before upgrading.** Use **Settings → Password backup** in 1.5.x or **File → Save compressed backup** in earlier versions, then exit the tray app. The first launch upgrades the library to schema 4. Keep your original backup if you might return to an older version.

![Full-screen SignalWatch dashboard with the peak story score, global coverage, rising topics and ranked news](docs/overview.png)

## Explore, investigate and review

- **Feed review** finds publisher-advertised feeds in rotating daily batches. Preview stories, check overlap and quality, then approve, dismiss or recheck each candidate. Review failing publishers separately and confirm any replacement before the original source is paused. Open **Tools → Feed review** to manage this feature. Discovery contacts [additional public sites](docs/FEED-REVIEW.md#additional-publisher-pages) by default and can be turned off.

- **Discovery** surfaces an unfamiliar topic, new combinations of fields, linked coverage and recurring questions. Story paths estimate relationships by title similarity, timing and sources. Separate websites may share reporting. Review the original articles before treating them as independent.
- **Notebook** records conflicting claims with resolution notes, tracks promises and possible follow-ups, scores predictions after you record the outcome and builds dated hardware milestones. Use the notebook icon on an article or its context menu. These checks use indexed articles, so an absent follow-up does not establish that a promise was broken.
- **Review center** compares previous feed text at the same URL, flags possible corrections and withdrawals, identifies quiet feeds and lets you remove ratings by topic, publisher or date. Check your sources before sharing reports. Previously exported files cannot change automatically.
- **Alert preview** shows matching retained alerts and indexed stories from the past 30 days. Choose 1, 7 or 30 days or leave the rule enabled until you unmute it.
- **Ctrl+Shift+P** hides your workspace behind an aggregate screen and suppresses notifications until you reveal it. F6 focuses the current page. Interface scaling up to 150% and reduced motion are under Settings. Screen-sharing privacy is a visual aid and does not lock your computer.
- **SignalWatch Plus** reserves historical replay and publisher impact for an active paid Microsoft Store license. Replay uses collected stories and available revisions up to the cutoff, without current votes or watches. Publisher impact recalculates coverage with one outlet omitted. Store publishing is pending. The free edition retains all other features. [Store licensing](STORE-LICENSE.md) covers Store purchases.

![Discovery dashboard with a daily pick and connected articles](docs/discovery.png)

## My workspace

Open **My workspace** or press **Ctrl+Shift+L**. Use the star next to a headline to add it to Favorites. You can keep a story in several categories independently of its star.

1. Right-click a story and choose **Add to category → New user category**. Choose a name and color. You can also create an empty category with **Ctrl+Shift+N**.
2. Right-click a topic, keyword or phrase selected in an article and choose **Link keyword to category**. You can also use **Link keyword** in the category itself. Any linked keyword can bring in a story. Matching checks whole words and phrases in headlines, summaries, publisher names, topics, terms and fields. It applies to the current dashboard and updates after scans.
3. Inside a category, see why each story was included. Use **Keep in category** on an automatic match to retain it even if you remove its keyword. **Hide from this category** suppresses a match only here. Choose **Hidden** in the filter to restore it.
4. Use the category's **…** menu to change the name or color, make a Top 5 report, export CSV or delete the category. Deleting a category leaves the stories and favorites intact. Use the download button to export just the filtered results.

Favorite keywords create quick views. The separate watchlist adjusts ranking. Right-clicking objects such as source rows, map locations and report entries shows actions specific to each. Use **Shift+F10** on a focused control or **…** in the workspace or article drawer. Use the arrow keys to move through menus and **Esc** to dismiss them.

![A personal category with linked keywords, a manually filed story and automatic matches](docs/workspace.png)

## Full-screen dashboard

SignalWatch opens in borderless full screen, including on the first launch after upgrading from 1.0 or 1.1. Press **F11** to switch to a maximized desktop window with the menu bar and taskbar visible. To keep that launch mode, turn off **Settings → Window & startup → Full screen at launch**. Use the menu button at upper left or **Alt+F** to open the native menu while in full screen.

The three-column layout takes inspiration from [AllianceWatch](https://github.com/ultros/alliance-watch). The left column tracks the highest-scoring story of the week, rising topics and field coverage. Click the gauge to read that story. The center displays the coverage map above a separately scrolling news feed. The right column shows feed health, hourly news volume and shortcuts to the rest of the app. Click the SignalWatch name to return to the dashboard.

On a multi-monitor desktop, use the monitor button or **Ctrl+Shift+Left / Right** to move between screens. Choose the expand button on the map to fill the workspace. Zoom with the mouse wheel or the plus and minus buttons, drag to pan, and use the crosshair to reset. Press **Esc** to restore the dashboard. The pause button stops map motion. Animation also stops while the window is hidden.

## Getting started

1. Install on Windows 10 or 11 x64 with the [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Setup installs for the current user and includes the .NET runtime. The direct installer is locally signed and timestamped. Its self-signed identity has no automatic Windows trust. Compare the SHA-256 digest with the release checksum, and follow your computer's software policy. No root certificate is installed.
2. Open **SignalWatch** from Start. A new library starts with 208 public feeds and checks publisher navigation for public profile links. Results vary with publisher availability. No account or API key is required. Use **Sources** to search by name, hostname or status and switch off any feeds.
3. Use **Topic tree** to explore 136 topics across 11 fields. Add terms to your watchlist or click a topic to open matching stories. **Hardware** includes privacy wearables, biometrics, sensors, processors and device security.
4. Open a headline for its summary, source, ranking explanation, favorites, categories, feedback and mute controls. **More like this** and **Less like this** influence future rankings through locally stored topic and publisher preferences.
5. Set the scan interval in **Settings**. Scans run every hour by default. Other options are 12 hours, 24 hours and weekly. An overdue scan runs when the app next starts or wakes. A feed can drop older entries between scans. If every source fails, automatic scans retry after 5, 15, 30 and then 60 minutes while running. A partially successful scan keeps the normal interval. Use **Sources → Check this feed now** for one enabled feed without moving the next scheduled scan.
6. **Alerts** controls notifications, minimum score, repeat limits and muted topics. Windows controls whether a balloon appears. Mute a topic, field, publisher or phrase to keep related news out of notifications. Snooze for 1, 4 or 24 hours to keep recording eligible alerts quietly. The tray menu can snooze for one hour or resume at any time.

| Action | Control |
| --- | --- |
| Search headlines, summaries, topics and publishers | Ctrl+K, then Enter |
| Run a scan | F5 or **Scan now** |
| Toggle full screen | F11 or the expand icon |
| Keep monitoring in the background | Minimize, or close with **Close to tray** enabled |
| Reopen | Double-click the tray icon or launch SignalWatch again |
| Stop monitoring completely | Tray menu → **Exit** or Settings → **Exit app** |

Always on top, start minimized and start with Windows are optional. Start with Windows launches in the tray. Automatic scans can be paused from the tray menu. To upgrade or uninstall, first exit SignalWatch from the tray.

## Menus and updates

- **File** adds feeds, starts scans, exports stories, creates reports and backs up or restores the database. Press **Ctrl+Q** to exit completely.
- **Edit** offers undo, redo, cut, copy, paste, select all, search, watch terms and alert muting.
- **View** opens dashboard pages and toggles full screen or always on top. **Tools** manages scans, notifications, sources and settings (**Ctrl+,**).
- **Help** includes the quick start (**F1**), keyboard shortcuts (**Ctrl+/**), update checks and release history. **About** shows the installed version, feed and topic counts, license and credits.

SignalWatch checks GitHub for a stable Windows release at startup if due, then every 24 hours while running, including in the tray. This schedule is independent of news scans. Turn it off under **Settings → App updates**. You can still use **Help → Check for updates**, **About**, **Settings** or the tray menu at any time. The status panel shows the last successful check and lets you retry after a connection error.

Checks send the app version in the request to GitHub. Your feeds, stories and preferences stay local. SignalWatch looks for a matching Windows installer, ignores drafts and prereleases, and shows an update link in the menu bar when a newer version is available. With tray notifications enabled, a background check can also announce a new version once. Downloads and installation are manual.

**Upgrading from 1.0.0** requires a one-time manual download. For later versions, select **Review release** to open the GitHub page. Compare the installer's SHA-256 hash with the published checksum, exit SignalWatch from the tray, then run setup.

## Understanding the dashboard

- **News scores** range from 0 to 100. Publication age, matched topics, user watch terms, headline urgency, coverage growth and explicit ratings contribute. A high score indicates relevance. It cannot establish accuracy, real-world severity or whether a product claim works.
- **Emerging topics** compare a rolling seven-day window to the preceding seven days. A topic needs different headlines from at least two publishers. Both raw story counts and distinct headline counts must rise by at least two and 50%. Repeated product names and headline phrases can appear alongside catalog topics. The history chart indicates when the working index has less than 14 days of collection history. New means zero prior mentions in the available data.
- **Global coverage** estimates mentions in headlines and summaries using a local place-name list. Click a marker, its label or the location count to explore the coverage. Arcs join places named together in a story. Their motion has no directional significance. Marker colors reflect story counts. Locations can be ambiguous and do not establish incident origins. Terrain and borders are packaged locally.
- **Tray alerts** apply to newly inserted, unread urgent stories from the past 24 hours. The default score threshold is 70 with a 12-hour topic cooldown and up to three entries in a single notification per scan. The rules can miss, misclassify or delay events. Verify important information with the original publisher.
- **SEO & AEO** ranks phrases from feed coverage, separates headline questions from suggested research questions, and lists public social accounts found in feeds and publisher navigation. Select a topic to count articles that also mention related terms. Click a story count to inspect publishers, open supporting articles, copy a brief of up to 20 recent stories or export the full evidence list to CSV. Account links can come from a publisher's general navigation. They do not establish authorship, ownership or endorsement. Search traffic, social engagement and AI citations are not measured.

![Coverage evidence with a daily graph, co-occurring topics and supporting articles](docs/evidence.png)

## Top 5 reports

Select a topic, news, hardware, contracts, favorites or user category report. Filter the coverage, edit the title and review the source links before exporting a high-resolution PNG. If fewer than five matching items are available, the report uses the number found. Contract amount sorting uses one identifiable figure near an award or procurement phrase. It preserves qualifiers and skips ambiguous amounts. Unspecified dollar signs have their own group, separate from explicit US dollars. Always check currencies, estimates and ceilings against the original sources.

Choose **Custom ranking** to start from scratch or **Edit as custom ranking** to copy existing rows. Enter the name, source details, figure and label. Confirm each imported row and adjust its rank before exporting. Custom drafts last until the app exits. Export a PNG before closing or restoring a backup.

![The report builder previews a five-row infographic with publisher attribution](docs/reports.png)

## Storage and privacy

The Windows account's local data folder at `%LOCALAPPDATA%\SignalWatch` contains `signals.sqlite` and a dedicated WebView2 profile. SQLite uses write-ahead logging. Story summaries use Brotli. Unmarked articles older than 120 days by both collection and publication date are pruned during maintenance. The dashboard analyzes the 5,000 most recent items plus all favorites, rated stories and manually filed stories. Those three groups are kept beyond the retention period. Automatic keyword matches alone follow normal retention.

**New libraries start encrypted.** A random library key is protected for the current Windows account with DPAPI. Existing installations can use **Settings → Encrypt database** after saving and verifying a password-protected backup. Earlier plaintext copies stay unchanged. Keep a portable **Password backup** (.swb) outside this device and save your password securely. **Daily recovery copies** is optional and keeps seven Windows-account-protected copies (.swr) on this computer after a test restoration. Windows profile loss can prevent access to the library and those local copies. Only unencrypted libraries offer plain gzip exports. **File → Restore backup** accepts trusted SignalWatch backups. Wait for scans, backups and update checks to finish. Restore validates the archive and saves a compressed copy of the current database beside it in the local data folder before committing the replacement. Reopen the app after it exits. Windows startup registration stays unchanged. To undo a restore, use the same menu and select the pre-restore copy. Keep older unencrypted archives in protected storage. See [restore limits](docs/QUALITY.md#restore-limits). Uninstall keeps user data.

Feeds are fetched directly over HTTPS by C# with response and time limits, no cookies, no OS proxy, checks for nonpublic addresses and redirects, and prohibited XML DTDs. Use public URLs without credentials. WebView2 renders an embedded local dashboard. Its own bundled JavaScript handles the interface and charts. Feed strings are rendered as text. The application blocks remote dashboard content, downloads, frames and inline scripts. It asks before opening links in the external browser. Outside sites have their own scripts and privacy practices.

Setup offers to use the installed Microsoft .NET host for shortcuts when available. The original unsigned executable received a Windows network policy denial during an earlier test. The .NET-hosted collector reached all 208 feeds during the release check. If a network policy blocks a launch method, review approved deployment options with your administrator. Source status and per-feed errors are visible in **Sources**.

## Optional registration

By default there is no registration service contact. Settings → Edition & registration lets you consent to weekly check-ins at registration.derdynerdy.com and stop or request deletion later. The service is separate from Plus licensing. Deployment and DNS are pending. Local news works without the service. Read [privacy details](PRIVACY.md) and the [separate PHP deployment guide](registration-server/README.md).

## Build and verify an unchanged copy

From the repository root in PowerShell, use a .NET SDK supporting .NET 10 Windows Desktop. Inno Setup 6.7 or later is needed to build the installer. Node runs the stand-alone report, location and category tests. Use `.\verification\Review.ps1 -Live` for the combined checks, including the live desktop run.

```powershell
dotnet build SignalWatch.csproj -c Release -p:RestoreLockedMode=true
dotnet .\bin\Release\net10.0-windows\SignalWatch.dll
```

```powershell
dotnet run --project verification/analysis -c Release
dotnet run --project verification/store -c Release
dotnet run --project verification/feeds -c Release
dotnet run --project verification/updates -c Release -- --live
node verification/locations/check.cjs
node verification/categories/check.cjs
node verification/reports/check.cjs
dotnet build SignalWatch.csproj -c Debug
dotnet .\bin\Debug\net10.0-windows\SignalWatch.dll --verify --live --check-update
dotnet .\bin\Debug\net10.0-windows\SignalWatch.dll --verify --layout
dotnet .\bin\Debug\net10.0-windows\SignalWatch.dll --verify --workspace
.\Publish.ps1
```

The debug verification run uses a separate `%LOCALAPPDATA%\SignalWatch.Verification` directory. The `--live` flag fetches public feeds and `--check-update` exercises GitHub checks. The `--layout` run checks the dashboard from 960×580 to 3440×1440 and captures example screens. Test screenshots and logs remain there. Installer output and its checksum go to `artifacts\installer`.

The direct release build supports [local and Azure signing](docs/SIGNING.md). The [review log and limitations](docs/QUALITY.md) include long-run verification instructions.

The packaged map files are ready to use. To regenerate them from the pinned Natural Earth archives, run `dotnet run --project verification/geodata -c Release` from the repository root.

## License and credit

Copyright © 2026 Jesse Lee Shelley ([ultros](https://github.com/ultros)). All rights reserved.

SignalWatch is proprietary and source-available. You may run the unchanged software for free, including at work. Modification, redistribution, resale and hosted services require prior paid written permission from the owner. See the [license](LICENSE), [third-party notices](THIRD-PARTY-NOTICES.md) and [GitHub service terms](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service#5-license-grant-to-other-users).
