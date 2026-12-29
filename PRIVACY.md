# SignalWatch privacy notice

Effective December 29, 2026 · Applies to SignalWatch and SignalWatch Plus 1.6.0

SignalWatch is published by Jesse Lee Shelley ([ultros](https://github.com/ultros)). The application monitors public news feeds and analyzes them on your computer.

## On your computer

SignalWatch stores feed addresses, stories, reading status, watch and mute rules, ratings, favorites, categories, notebook entries, settings and alert history under the current Windows account. New libraries use Windows-account encryption. Existing libraries can be upgraded under Settings. A WebView2 profile and Windows settings may also exist outside the library. Anyone with access to the running Windows session may be able to read its contents.

Unmarked stories normally expire after 120 days. Saved, manually filed and rated items can persist longer. Notebook excerpts and personal settings remain until removed. Local recovery copies and password backups can contain prior versions of deleted entries. Exports, screenshots and older plain backups are separate files. Avoid sensitive personal information in notes, feed addresses or exports.

## Network requests

- Daily feed discovery is on by default while automatic scans are enabled. It contacts enabled publishers and [selected public sites](docs/FEED-REVIEW.md#additional-publisher-pages) and may request candidate feed samples before you decide to subscribe. Discovery probes do not download article pages, images or social profiles. Candidate addresses, publisher names, headline samples, comparison hashes, decisions and failure records are kept in the local library and its backups. Turn off **Automatic discovery** in **Feed review** to stop background checks. Manual checks and approval still contact the selected publishers.

- Enabled public feeds and selected publisher pages receive normal HTTPS requests including the requesting IP address and application headers. New libraries enable [208 public sources](docs/FEEDS.md) by default. Existing libraries keep their selections until you add or restore sources. A bulk addition can contact many publishers during the same scan. Publisher pages are used to discover public profile links. A link can represent a publisher rather than an article's author. No account login or private social profile access is required.
- Pause scans in Settings, disable individual sources or exit from the tray to stop collection. Opening a confirmed external link uses your browser and the site's own privacy practices.
- The direct edition checks GitHub for a stable release using its installed version. Automatic checks can be disabled separately. Microsoft manages Store licensing and Store updates. Windows and WebView2 components may have their own service communications.
- The app does not send your library, watch terms, favorites, notebook or reading data to the registration service. It does not include an advertising or analytics SDK.

## Optional registration

Registration is off by default. Opting in under Settings sends a randomly generated installation token, product identifier, edition, version and registration action to **registration.derdynerdy.com** over HTTPS. Check-ins are weekly with retries after failures. They support product-level installation counts and version tracking. Neither an email nor a hardware fingerprint is needed. The token is protected for the current Windows account and kept out of library backups.

The service stores an encrypted record, a keyed pseudonymous lookup and a last-active day. Short-lived rate-limit counters help prevent abuse. The hosting provider can see connection metadata including the requester's IP address, and may maintain independent operational or security logs. The server cannot decrypt sealed registration records with its configured public key alone. An active server compromise may still capture incoming requests or delete data.

Choose **Stop and delete registration** to stop periodic contact and request removal. Retry a pending deletion if the service was unavailable. Remove registration before uninstalling. Inactive online records are scheduled for removal after 90 days. Earlier copies may remain until protected backup retention expires. Publisher registration does not enable paid features. Installation data is not sold.

## Control and contact

Export or back up your records from the app. To remove the direct edition's local data, exit the tray app, preserve any needed backups, then remove its separate SignalWatch folder under Windows Local App Data. The Plus edition uses a separate SignalWatch.Plus folder. Remove backup and export files separately. Uninstalling the direct edition leaves the local database intact.

For questions, use the [publisher's project contact](https://github.com/ultros/SignalWatch/issues). Issues are public. Do not post installation tokens, passwords, private keys, logs containing personal information or database files. Ask for a private contact channel for individual requests.
