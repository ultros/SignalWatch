# SignalWatch 1.4.0 release review

The review covers the Windows x64 desktop app, its offline tests and a live run using the isolated verification database. A scan of the 24 built-in feeds completed without a reported feed error on the test machine. The working index contained 530 stories, 78 trends and 130 distinct public profile URLs. These are snapshot counts. The public profile total includes the whole index, while the SEO screen uses seven days.

## Requirements and checks

| Area | Behavior reviewed | Verification |
| --- | --- | --- |
| Desktop and display | C# Windows Forms, embedded WebView2, full screen on launch, maximized and resizable modes, move between monitors, always on top, minimize to tray and Windows startup | Tested full screen, menu switching, F11, map zoom, pan controls, reset and expanded map. Checked for clipping from 960 × 580 through 3440 × 1440. Checked 125% zoom and all page widths at 960 and 1366. Physical monitor swaps and Windows sign-in still need device testing. |
| News and emerging topics | 136 topics in 11 fields, additional phrase discovery, a separate hardware view, topic tree, geographic mentions, activity charts and publisher health | Ran the live dashboard, country tests and 107 analysis and scheduling checks including 5,000 stories. The ranking considers age, personal watches, explicit feedback, publisher diversity and coverage growth. A short history can inflate apparent growth. |
| Workspace | Story and keyword favorites, user categories, automatic phrase links, manual inclusion, exclusions, context menus and keyboard alternatives | Tested actual right-click, Shift+F10, selected text, rename, linking, exclusion, restoration, report creation, deletion and persistence in a separate profile. Opening an article now updates its read state without reranking everything. |
| Monitoring | Hourly default, 12-hour, daily and weekly intervals, pause, single-feed refresh and recovery after all feeds fail | Tested timing boundaries with a simulated clock. A total failure preserves the last successful scan and schedules retries after 5, 15, 30 and then 60 minutes while running. Manual scans remain available. A one-feed check leaves the global schedule alone. |
| Alerts | Urgency, threshold, topic cooldown, duplicate suppression, negative ratings, mutes and timed snooze | Tested selection rules and snooze/resume in the dashboard. Snooze keeps eligible alerts in history. Windows controls notification delivery and focus settings. Actual balloon delivery and a week-long unattended run were outside the automated tests. |
| SEO and AEO | Related keywords, research prompts, public profiles, supporting headlines, local briefs and evidence exports | Verified paired topic counts against the matching articles and opened keyword and profile evidence. A publisher may link the same account from every article. The app does not measure search demand, engagement or citations in generated answers. |
| Infographics | Top 5 posters for topics, news, hardware, contracts, favorites, user categories and manually reviewed rankings | Tested 15 headline price cases and 29 ambiguous or unsupported cases, sorting, custom editing, review, reordering, removal and export. A one-row PNG saved from the real dashboard reopened at 1700 × 976. Estimates and contract ceilings require source review. Custom drafts last for one session. |
| Storage | SQLite WAL, Brotli summaries, gzip backups, restore and retention | 65 storage checks covered migration, concurrent writes, rollback, corrupt archives, saved items and tampered schema. A second database restored from the 530-story verification profile matched its sources, URLs and summaries. |
| Menus and releases | File, Edit, View, Tools, Help and About, automatic daily checks plus manual GitHub release checks | 38 update checks plus manual and automatic requests from WebView2's C# host. Automatic news collection and app update checks have separate switches. No installer runs automatically. |
| Distribution | Public source, proprietary free-use license, Windows x64 installer and separate SHA-256 checksum | The .NET dependency graph is pinned in the lock file. Setup checks for WebView2 and includes .NET. The installer is unsigned. Confirm the file hash before installing. See [license terms](../LICENSE). |

## Security boundaries

- **Untrusted feeds.** The collector restricts requests to public HTTPS, checks resolved addresses and redirects, bounds response and XML complexity, prohibits DTDs and limits profile discovery. Offline cases cover redirects, cache validators, XML, nested markup and URL validation. Opening an article externally requires confirmation. The external browser has its own network and script permissions.
- **Dashboard.** Only embedded local assets are served. The host checks both message and document origins, limits command size and depth, refuses duplicate JSON properties and restricts editable settings. Dashboard tests checked that supplied HTML stayed text, Trusted Types blocked HTML insertion, remote fetch failed and navigation stayed local. The app needs its own embedded JavaScript for charts and interaction. See [Microsoft's WebView2 security guidance](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security).
- **Exports.** CSV rows must be rectangular, with bounded text fields. Tests cover formula prefixes, invisible leading characters, quoted text, line breaks and an interrupted write. Spreadsheet import behavior varies. Treat publisher text as untrusted, including after re-saving a CSV. See [OWASP's CSV injection guidance](https://owasp.org/www-community/attacks/CSV_Injection).
- **Dependencies.** Locked Release and Debug builds completed with zero warnings or errors. NuGet reported no known vulnerable direct or transitive packages from the configured sources. The result describes this check only. It does not cover every native runtime or unknown issue. See [NuGet package auditing](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages).

## Restore limits

Restore only your own trusted files. Archive validation cannot establish who made a backup. Imported feeds can change which publishers your computer contacts. The database, backup, safety copy and exports are unencrypted. Protect those files with your Windows account and storage controls.

SignalWatch accepts supported schema versions 1 and 2 in gzip archives up to 512 MiB both compressed and expanded. Per-table limits are 2,000 feeds, 500,000 stories, 20,000 notices, 2,000 categories, 20,000 term links and 100,000 story links. A further limit applies to 50,000 retained stories. Very large libraries can exceed these limits even if an archive was saved successfully.

The importer opens a staged database read-only, validates the schema and integrity, copies validated values in one transaction and writes a pre-restore safety backup. It preserves the Windows startup preference. Allow disk space for both the expanded archive and a copy of the current database. See [SQLite's guidance on untrusted database files](https://www.sqlite.org/security.html).

## Reproduction

Run `.\verification\Review.ps1 -Live` from PowerShell with the .NET 10 Windows Desktop SDK, WebView2 and Node installed. This contacts public feeds, NuGet and GitHub, and uses the separate `%LOCALAPPDATA%\SignalWatch.Verification` profile. Omit the switch for the non-desktop suites. Use [the build instructions](../README.md#build-and-verify-an-unchanged-copy) for installer packaging.

This functional and defensive review covered SignalWatch's own code. Independent penetration testing and verification of publisher claims remain outside its scope.
