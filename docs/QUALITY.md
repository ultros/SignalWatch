# SignalWatch 1.6.0 release review

This review extends the [1.4 results](https://github.com/ultros/SignalWatch/blob/v1.4.0/docs/QUALITY.md). Some checks use simulated events and an isolated local profile. The desktop verifier exercises the free edition and separately exposes Plus screens in the test profile only.

## Feed review in 1.6.0

The [feed review workflow](FEED-REVIEW.md) adds daily publisher discovery, text-only previews, scoring, overlap detection and opt-in replacement. Tests cover 35 discovery and decision checks, guarded publisher redirects, timeouts, parsing, dismissals, isolated migration, concurrent approval and atomic replacement. The desktop verifier checks that discovery leaves monitored subscriptions unchanged. The dead-feed time threshold uses simulated failure dates. Source quality is an estimate, independent of publisher reputation.

## Expanded coverage in 1.5.1

A strict live check of all 208 feeds returned 4,597 entries with 4,594 distinct URLs. The desktop checks cover directory filtering, identifying missing feeds, adding a selection and preserving the scan timer. Database tests cover upgrades, removed feeds, renamed sources, disabled feeds, custom publishers and rejection of an invalid batch. Source health aggregates all active feeds, including those beyond the first 100. Each publication cadence uses the twelve most recent dates. See [full procedure and results](FEEDS.md).

## Twenty additions and how to check them

| Feature | Check |
| --- | --- |
| Historical replay · Plus | Compare a cutoff with later articles and available revisions excluded. History begins when the app first indexes a story. |
| Convergence | Inspect which publishers cover a newly shared pair of fields. |
| Conflicting claims | Link two articles and record a resolution in Notebook. |
| Promises | Set a due date and check possible follow-up coverage. |
| Daily discovery | Verify the local date's choice and review why it appears. |
| Story paths | Follow paths across time and review possible shared terms. These links cannot establish causation. |
| Publisher impact · Plus | Omit one publisher and compare coverage with the complete set. |
| Predictions | Enter an estimate, record the outcome and check the score. |
| Answer gaps | Open the source material behind a suggested research question. |
| Hardware milestones | Record, edit and review a dated hardware timeline. |
| Signing | Check the [local signature, timestamp and release hash](SIGNING.md). |
| Database protection | Verify new library encryption and test migration of a legacy library. |
| Quiet sources | Compare silence with recent publication cadence. A slow publisher may be healthy. |
| Revisions | Revisit the same URL with changed text and check previous versions. Publisher labels are hints. |
| Mute previews | Inspect affected stories and alerts, choose a duration and unmute. |
| Feedback review | Remove training ratings by topic, publisher or date. |
| Screen sharing | Hide workspace details and suppress notifications with Ctrl+Shift+P. This is a visual aid. |
| Recovery | Exercise portable and daily backups, wrong credentials, interruption and rollback. |
| Accessibility | Inspect the accessibility tree, keyboard focus, scaling, reduced motion and chart descriptions. |
| Extended monitoring | Run the short and full synthetic tests described below. |

Other checks cover the [208 included feeds](FEEDS.md), the [registration service](../registration-server/README.md) and independent Store licensing. The server suite passed 91 checks. These include separate product stores, HTTP input handling, recovery with offline keys, expiry and concurrent writes.

## Requirements and checks

| Area | Behavior reviewed | Verification |
| --- | --- | --- |
| Desktop and display | C# Windows Forms, embedded WebView2, full screen on launch, maximized and resizable modes, move between monitors, always on top, minimize to tray and Windows startup | Tested full screen, menu switching, F11, map zoom, pan controls, reset and expanded map. Checked for clipping from 960 × 580 through 3440 × 1440. Checked 125% zoom and all page widths at 960 and 1366. Physical monitor swaps and Windows sign-in still need device testing. |
| News and emerging topics | 136 topics in 11 fields, additional phrase discovery, a separate hardware view, topic tree, geographic mentions, activity charts and publisher health | Ran the live dashboard, country tests and 109 analysis and scheduling checks including 5,000 stories. The ranking considers age, personal watches, explicit feedback, publisher diversity and coverage growth. A short history can inflate apparent growth. |
| Workspace | Story and keyword favorites, user categories, automatic phrase links, manual inclusion, exclusions, context menus and keyboard alternatives | Tested actual right-click, Shift+F10, selected text, rename, linking, exclusion, restoration, report creation, deletion and persistence in a separate profile. Opening an article now updates its read state without reranking everything. |
| Monitoring | Hourly default, 12-hour, daily and weekly intervals, pause, single-feed refresh and recovery after all feeds fail | Tested timing boundaries with a simulated clock. A total failure preserves the last successful scan and schedules retries after 5, 15, 30 and then 60 minutes while running. Manual scans remain available. A one-feed check leaves the global schedule alone. |
| Alerts | Urgency, threshold, topic cooldown, duplicate suppression, negative ratings, mutes and timed snooze | Tested selection rules and snooze/resume in the dashboard. Snooze keeps eligible alerts in history. Windows controls notification delivery and focus settings. Actual balloon delivery and a week-long unattended run were outside the automated tests. |
| SEO and AEO | Related keywords, research prompts, public profiles, supporting headlines, local briefs and evidence exports | Verified paired topic counts against the matching articles and opened keyword and profile evidence. A publisher may link the same account from every article. The app does not measure search demand, engagement or citations in generated answers. |
| Infographics | Top 5 posters for topics, news, hardware, contracts, favorites, user categories and manually reviewed rankings | Tested 15 headline price cases and 29 ambiguous or unsupported cases, sorting, custom editing, review, reordering, removal and export. A one-row PNG saved from the real dashboard reopened at 1700 × 976. Estimates and contract ceilings require source review. Custom drafts last for one session. |
| Storage | SQLite with SQLite3 Multiple Ciphers, Brotli summaries, encrypted archives, migration and retention | Storage checks covered migration, concurrent writes, rollback, corrupt archives, saved items and tampered schema. Additional tests exercise Windows-bound and portable encrypted backups, interruptions, incorrect passwords and WAL protection. |
| Menus and releases | File, Edit, View, Tools, Help and About, automatic daily checks plus manual GitHub release checks | 38 update checks plus manual and automatic requests from WebView2's C# host. Automatic news collection and app update checks have separate switches. No installer runs automatically. |
| Distribution | Public source, proprietary free-use license, Windows x64 installer and separate SHA-256 checksum | The .NET dependency graph is pinned in the lock file. Setup checks for WebView2 and includes .NET. The installer has a local signature. Windows does not automatically trust that publisher. Check the release checksum before installing. See [license terms](../LICENSE). |

## Security boundaries

- **Untrusted feeds.** The collector restricts requests to public HTTPS, checks resolved addresses and redirects, bounds response and XML complexity, prohibits DTDs and limits profile discovery. Offline cases cover redirects, cache validators, XML, nested markup and URL validation. Opening an article externally requires confirmation. The external browser has its own network and script permissions.
- **Dashboard.** Only embedded local assets are served. The host checks both message and document origins, limits command size and depth, refuses duplicate JSON properties and restricts editable settings. Dashboard tests checked that supplied HTML stayed text, Trusted Types blocked HTML insertion, remote fetch failed and navigation stayed local. The app needs its own embedded JavaScript for charts and interaction. See [Microsoft's WebView2 security guidance](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security).
- **Exports.** CSV rows must be rectangular, with bounded text fields. Tests cover formula prefixes, invisible leading characters, quoted text, line breaks and an interrupted write. Spreadsheet import behavior varies. Treat publisher text as untrusted, including after re-saving a CSV. See [OWASP's CSV injection guidance](https://owasp.org/www-community/attacks/CSV_Injection).
- **Dependencies.** Locked Release and Debug builds completed with zero warnings or errors. NuGet reported no known vulnerable direct or transitive packages from the configured sources. The result describes this check only. It does not cover every native runtime or unknown issue. See [NuGet package auditing](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages).

## Restore limits

Use backups you trust. Restoring another person's library can change which feeds your computer requests. Password backups use AES-GCM with PBKDF2-HMAC-SHA256 and a random salt, with 600,000 iterations. Files with Windows-account protection require access to the original account's keys. Protect exports, previous plaintext archives, screenshots and any other copies separately. Keep an offline password backup and test it on another Windows installation.

The importer handles database schemas 1 through 4. The newest format adds up to 400 active findings, 1,000 dismissals and 2,000 failure records. Compressed and expanded snapshot data must each fit in 512 MiB. Limits include 2,000 feeds, 500,000 stories, 50,000 retained stories, 20,000 notices, 2,000 categories, 20,000 linked terms, 100,000 story links, 500,000 revisions and 50,000 rating timestamps. Very large libraries can exceed these limits. Verify a recovery copy before changing or retiring a system.

Restore validates the schema and integrity, checks disk space, saves a safety copy and copies checked data in a transaction. It preserves the Windows startup preference. See [SQLite's guidance on untrusted database files](https://www.sqlite.org/security.html).

## Reproduction

From the repository root on Windows x64, install the .NET 10 Windows Desktop SDK, WebView2, Node and PHP 8.2+ with sodium and PDO SQLite. Omit the PHP extension switches when already enabled.

```powershell
.\verification\Review.ps1 -Live
php -d extension=sodium -d extension=pdo_sqlite registration-server/tests/check.php
.\verification\Soak.ps1 -Short
.\packaging\store\Build-Store.ps1 -Preflight
```

The live run uses a separate `%LOCALAPPDATA%\SignalWatch.Verification` profile and contacts publishers, NuGet and GitHub. Omit `-Live` for the non-desktop suites. The PHP suite uses synthetic records and temporary keys. The [Store checklist](../packaging/store/README.md) explains the limits of synthetic identity testing.

To start a 48-hour local observation, run `.\verification\Soak.ps1` once. The hidden test runs a five-minute scan loop with synthetic sources, periodically returning a simulated outage and a recovery. Inspect `%LOCALAPPDATA%\SignalWatch.Soak\soak.tsv` for completion, late scans, duplicates, memory, handles, display count and network state. A stop request also writes a finish line. Check elapsed time and the error log before interpreting that line. To stop early, create `stop.txt` in the same folder. Remove that file before a new run. Keep the computer awake for an uninterrupted baseline and save previous logs before repeating.

## Remaining release work

The accelerated eight-cycle test passed. The 48-hour observation began on December 29 UTC with a development build. Its final result is pending. Physical monitor removal, actual network or sleep transitions, Windows startup and notification delivery, a manual Narrator pass, live registration infrastructure, independent backup recovery and real Store purchases require separate testing. Local tests cannot guarantee freedom from bugs, security defects or incorrect news reports. No independent penetration test or legal clearance has been obtained.
