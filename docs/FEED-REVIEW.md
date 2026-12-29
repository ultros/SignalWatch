# Feed review

Open **Monitor → Feed review** in the sidebar, choose **Tools → Feed review**, or use the review icon on the dashboard’s Source health panel. This feature is included in the free edition and Plus.

![Feed review inbox with candidate addresses, score evidence and approval actions](feed-review.png)

## Find new feeds

Daily discovery is enabled by default. It runs while the app is open, including in the tray, after a completed news scan and while automatic scans are enabled. Turn off **Automatic discovery** to stop background discovery without pausing subscribed news. There is no external recommendation or reputation service.

- **Discover now** starts the next rotating batch. A normal run checks up to 24 landing pages from enabled publishers and the public sites listed below, prioritizing up to four failing publishers. The run checks up to 36 candidate feeds, with a maximum of four per page and three concurrent requests. It automatically skips known addresses, dismissals and recent checks. Changing sources can change the rotation order.
- **Check a page** accepts a public HTTPS landing page. It checks just that page for feed links. Leave out session IDs, credentials and tracking parameters. Enter known RSS or Atom addresses under **Sources → Add source** instead.
- Right-click a monitored source and choose **Find related feeds**. For a broken feed use **Failing feeds → Find alternatives**. The targeted search can check the original publisher and up to five related publisher pages, even if the original site is unavailable.

## Decide what to monitor

The **Inbox** shows the destination, origin, quality evidence and recent headlines. Use **Preview** to inspect the sample locally. Choose **Approve** and confirm to request a fresh check. If a check fails, the name changes or the feed is no longer eligible, review the result again. No discovery run subscribes you. A new feed begins normal collection only after approval.

**Filtered** explains weak, blocked and duplicate results. A blocked result can mean a temporary timeout, invalid XML or a safety check failure. **Dismiss** hides a recommendation. **Undo dismissal** puts it in Filtered and requires a new check. The library retains up to 400 findings and 1,000 dismissals. Ordinary source deletion and dismissal are separate decisions.

## What gets checked

Discovery reads publisher-declared RSS and Atom links and clearly labeled feed links without executing page code. Requests use public HTTPS destinations on port 443. Discovery accepts the same hostname and its www alias, checks each redirect before following it and excludes account-like paths, arbitrary query strings and encoded addresses. This intentionally misses some legitimate third-party feed services. HTML pages have a six-second, 2 MiB budget. Candidate feeds have an eight-second, 4 MiB budget. Both allow at most two redirects. The parser rejects DTDs. Previews display text and do not load remote media. Normal scans of approved feeds use the standard feed collector and may look for publisher profile links.

The review examines up to 20 items. It assigns up to 35 points for recency, 20 for distinct descriptive titles, 15 for dated entries, 15 for publisher-hosted links and 15 for summaries. A score of 65 or more, three or more items and a publication in the past 45 days are required. At least half the sample must have usable dates, at least half must link to the publisher and at least half must have distinct descriptive titles. A useful slow-moving or syndicated source may need manual review.

Normalized article addresses and substantial headline matches are checked against the 5,000 newest indexed articles and pending candidates. Two or more overlapping stories covering at least 60% of the sample flag a duplicate. Exact known feed addresses are skipped before probing. These rules cannot establish the truth of a report, guarantee website safety or detect every syndicated rewrite. Review the actual hostname and evidence before deciding.

## Handle a failing publisher

The panel tracks consecutive retrieval or parsing failures. A successful check resets the counter. Three or more failed checks spanning at least 24 hours can trigger **Likely dead**. If three or more feeds are active and at least three quarters fail, the app suppresses this label except for HTTP 404 and 410 responses. A Windows network-policy denial also suppresses it. A publisher with older stories and successful responses appears under quiet feeds instead.

Suggestions prioritize the same publisher and then the same field. Existing healthy sources are labeled separately. Eligible replacements are recently checked candidates. Only confirming **Replace feed** after a new check can pause the original. If the old feed recovered or another action changed the candidate, the replacement can be cancelled without losing the previous source. Saved stories and history remain available. You can re-enable the original under Sources.

## Additional publisher pages

These are starting points for discovery, separate from the [subscription directory](FEEDS.md). They may change or stop offering a public feed. Each site can observe ordinary HTTPS connection metadata. See the [privacy notice](../PRIVACY.md).

| Publisher page | Field |
| --- | --- |
| [.NET Blog](https://devblogs.microsoft.com/dotnet/) | Software & cloud |
| [WebKit](https://webkit.org/blog/) | Software & cloud |
| [MIT News](https://news.mit.edu/) | Emerging tech |
| [Google Research](https://research.google/blog/) | AI & autonomy |
| [Windows Blog](https://blogs.windows.com/) | Hardware |
| [Mozilla Hacks](https://hacks.mozilla.org/) | Software & cloud |
| [Internet Society](https://www.internetsociety.org/blog/) | Policy & trust |
| [Microsoft Research](https://www.microsoft.com/en-us/research/blog/) | Emerging tech |
| [Google Security Blog](https://security.googleblog.com/) | Cybersecurity |
| [Stanford HAI](https://hai.stanford.edu/news) | AI & autonomy |
| [Wikimedia Foundation](https://wikimediafoundation.org/news/) | Policy & trust |
| [Electronic Frontier Foundation](https://www.eff.org/deeplinks) | Identity & privacy |
| [Kotlin Blog](https://blog.jetbrains.com/kotlin/) | Software & cloud |
| [Engineering at Meta](https://engineering.fb.com/) | Critical infrastructure |
| [Apache Software Foundation](https://news.apache.org/) | Software & cloud |
| [Google Cloud Blog](https://cloud.google.com/blog/) | Software & cloud |
| [UK Health Security Agency Blog](https://ukhsa.blog.gov.uk/) | Biosecurity |
| [Health and Care](https://healthmedia.blog.gov.uk/) | Public health |
| [Federal Trade Commission](https://www.ftc.gov/news-events/news/press-releases) | Economic security |
| [UK Competition and Markets Authority](https://competitionandmarkets.blog.gov.uk/) | Economic security |
| [Mozilla Security Blog](https://blog.mozilla.org/security/) | Cybersecurity |
| [RISC-V International](https://riscv.org/blog/) | Hardware |
| [Cloud Native Computing Foundation](https://www.cncf.io/blog/) | Critical infrastructure |
| [ICO Blog](https://ico.org.uk/about-the-ico/media-centre/) | Identity & privacy |

## Reproduce the checks

Run `dotnet run --project verification/curation -c Release` for the offline logic checks. Add `-- --live` for a network check of the first rotating batch. That standalone test uses an empty article history. An existing library can identify additional duplicates. Run `verification/Review.ps1 -Live` on Windows for the desktop workflow and storage, parser and UI suites.
