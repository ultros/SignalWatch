# Optional registration service

This folder contains a self-hosted PHP service for `https://registration.derdynerdy.com/v1/register.php`. Deploy it separately from the Windows app. Nothing in this repository provisions a domain, installs production keys or enables a live endpoint.

Each installation that opts in supplies an independent random token. A registration is a voluntary, self-reported installation check-in. The service cannot establish a purchase, an entitlement, a unique user or a reliable sales count. Keep paid features and store authorization independent.

## What is protected

Each product has its own allowlisted directory, SQLite database, secret lookup key, encryption public key and offline recovery identity. A second product can reuse the same PHP endpoint. A database accidentally paired with a different product configuration fails closed.

- The installation generates 32 random bytes with an operating-system random number generator, encodes them in lowercase hexadecimal and protects them locally. Never derive this secret from a hardware ID, email or username. It authorizes updates and deletion for one installation. Never put it in a URL.
- The server indexes registrations with a product-specific HMAC. It stores an opaque ID, a coarse UTC last-seen day for expiry and a padded [sodium sealed box](https://www.php.net/manual/en/function.sodium-crypto-box-seal.php) containing product, version, edition, ID and day. Neither the raw token nor an IP address is stored in the record. The database still exposes row counts, linkable pseudonyms, timing and SQLite metadata. This is record-level encryption.
- The web account receives a public encryption key and a secret HMAC index key. The decryption key stays offline. There is no online export, admin or decryption endpoint. Backups encrypt the entire logical snapshot with a fresh [sodium authenticated stream](https://www.php.net/manual/en/function.sodium-crypto-secretstream-xchacha20poly1305-push.php) key sealed for that product. The service never creates a plaintext backup.
- No cookies, analytics, passwords or emails are used. Request limits use a product-scoped, ten-minute pseudonym of the direct peer address. Application counters are purged on the next valid request or maintenance run after the window ends. Review provider, proxy, access and error logs separately. Disable body logging, query capture and debug traces, restrict log access and minimize retention. Network infrastructure can still observe client addresses.
- A web-account compromise can delete or alter online records and local snapshots, change future code, capture incoming tokens or replace public keys. Sealed boxes protect historical confidentiality when recovery keys remain offline. Anyone with the public key can produce ciphertext. A successful decryption alone cannot authenticate who supplied it. Multiple products on a single hosting account share that account's compromise risk.

**The priority for loss prevention is an independently controlled, immutable off-host backup with tested recovery.** Local rotation alone cannot survive loss of the hosting account.

## Wire contract

Only HTTPS POST, `application/json` (optionally `charset=utf-8`), and a body at most 512 bytes are accepted. Use UTF-8 with five distinct string keys, no extra fields and no escaped characters. A declared Content-Length must match the body. Streaming requests use the same byte limit. Keep the exact path free of query parameters. The native client should validate normal TLS certificates, avoid redirects, send no credentials or cookies, and stop check-ins when consent is withdrawn.

| Field | Accepted value |
| --- | --- |
| product | Provisioned slug, such as `signalwatch`. Starts with a lowercase letter and contains 2–48 lowercase ASCII letters, digits or hyphens. |
| token | Exactly 64 lowercase hexadecimal characters, unique to this installation and product. |
| action | `register` upserts the registration. `delete` removes it even if absent. Both are idempotent in effect. |
| edition | `free` or `store` |
| version | Three numeric components such as `1.5.0`, each up to four digits with no leading zeroes. |

HTTP 200 and `{"ok":true}` indicate success. Other responses indicate failure. Format and transport errors use 4xx, throttling uses 429 with a 600-second retry hint, and unavailable storage or configuration returns 503. Use bounded backoff on transient failures. Never silently enroll an installation. Retain the local token until deletion succeeds so the user can retry.

Allow up to 20 requests per peer and 2,000 per product per ten-minute window. These application limits cover correctly formed requests for configured products. Add request-size, connection and traffic limits at the host before PHP. The service uses the web server's direct peer and HTTPS state. Forwarded headers are ignored.

## Provisioning on cPanel

Confirm with the provider that the hosting plan supports a dedicated document root outside the primary site's public directory, a private sibling directory, PHP 8.2 or newer with sodium and PDO SQLite in both the web and CLI environments, working SQLite locks on local storage, and private command-line access or scheduled CLI jobs. Check disk quota and the minimum cron interval. These capabilities were tested locally and have not been verified on the target account.

1. Use [cPanel Domains](https://docs.cpanel.net/cpanel/domains/domains/) to configure `registration.derdynerdy.com` with its own document root at `~/signal-registration/public`. Point the subdomain to the hosting account and verify a trusted TLS certificate before enabling the client. If private files cannot be kept outside every web root, use a separate host.
2. On Windows, run `./registration-server/Package.ps1` from the repository root to build and check `artifacts/SignalWatch-registration-host.zip`. Extract it outside the web root so that the two directories are siblings. Upload only `public/` and `private/`, including their hidden access-control files, as siblings inside `~/signal-registration/`. Never upload the repository, tests, offline tools or recovery directory. The only public PHP route should be `public/v1/register.php`. Verify the host honors the directory-listing restriction and that scripts execute as PHP. Turn off public error displays and request-body diagnostics. Use a separate hosting account where possible.
3. On an **offline, encrypted workstation**, use the following command from this module to create a fresh product identity in a new directory on protected storage. Replace the example output path before running it.

```sh
php offline/new-product.php signalwatch /protected/keys/signalwatch
```

4. Store two independently protected offline copies of **both** files. Keep `recovery.key` off all servers. Create `~/signal-registration/private/data/signalwatch/` with owner-only access. Upload a copy of **only** `config.json` into that directory over an authenticated channel. It contains the HMAC secret and public key. Restrict the product directory to mode 0700 and the config file to 0600. The PHP worker must have write access only where needed. Do not make the directory world-writable.
5. In a private terminal on the host, use the provider's PHP CLI executable. The installer refuses to overwrite an existing database. Run initial maintenance to verify that a snapshot can be created.

```sh
cd "$HOME/signal-registration"
php private/install.php signalwatch
php private/cron.php signalwatch
```

6. In [cPanel Cron Jobs](https://docs.cpanel.net/cpanel/advanced/cron-jobs/), schedule the following command every ten minutes if permitted. Replace the example paths with the absolute CLI and account paths supplied by the host. Keep failure notifications enabled without including credentials.

```sh
/path/to/php /home/ACCOUNT/signal-registration/private/cron.php signalwatch
```

7. For another product, repeat steps 3 through 6 with its own slug and freshly generated keys. Never reuse the same client token or key material across products. Never overwrite a live product's configuration with newly generated keys. Key loss makes old snapshots unreadable.

## Rotation and off-host protection

Maintenance removes registrations last seen more than 90 UTC calendar days ago and clears expired rate counters. The first successful run each UTC day produces an encrypted `private/data/PRODUCT/snapshots/YYYY-MM-DD.swr` file after a SQLite quick check. A lock prevents overlapping maintenance. The latest 90 UTC days of local snapshots are retained. Deleted records can remain in earlier encrypted snapshots for the remaining retention window.

- Use a **separate backup account** to pull completed `.swr` files daily via read-only SFTP or a provider-managed export restricted to the snapshot directory. Keep backup storage and deletion credentials outside the web account. Never expose snapshots as web downloads. If the hosting plan cannot support separation, move the registry to a service that can.
- Write each copy as a new version to independently controlled storage with immutable retention, for example [S3 Object Lock](https://docs.aws.amazon.com/AmazonS3/latest/userguide/object-lock.html). Test the configuration in an isolated bucket before applying retention. Record acquisition time, source, product, byte count and SHA-256 hash on that separate system. Protect the manifest and alert on missing days, unexpected size changes or failed checks.
- Keep distinct access controls and multifactor authentication for hosting, backup storage and recovery keys. Set off-host expiry to match the disclosed retention schedule. A once-daily copy can lose up to one day of changes, longer if a job fails. Local snapshots cannot recover operations that were never copied.
- Perform a monthly restore drill on a clean offline workstation. Keep the recovery key available only for that operation. Verify record counts, sample records, creation dates and documentation for recent deletions before relying on a backup.

## Recovery and incident response

Take the affected service offline, preserve evidence, rotate hosting credentials and restore trusted code on a clean account. Choose a verified snapshot from before the incident. Compare it against the independently stored manifest. Run the following on the offline workstation with a **new** output directory.

```sh
php offline/restore.php /protected/keys/signalwatch /protected/backup/DATE.swr /protected/recovered/run1
```

The utility checks the encrypted stream, final marker, matching product configuration, record shapes and SQLite integrity. It excludes expired rows and rebuilds a fresh encrypted-record database. Add `--export` only on isolated encrypted storage when an explicit plaintext `records.jsonl` export is necessary. Keep that output offline. Discard failed recovery directories.

Reconcile deletions made after the snapshot before returning the database to service. If the deletion history is uncertain, leave the recovered records offline and request fresh opt-ins. Restore only a verified `registry.sqlite` and the matching `config.json` to a clean private product directory while writes are stopped. Keep the original database isolated. Run maintenance, perform a controlled registration and deletion with a test installation, and verify off-host backups before reopening access. If the HMAC secret, incoming tokens or recovery key may have leaked, provision a fresh identity and seek fresh consent instead of silently continuing to use compromised credentials.

## Local tests

Run from this module with PHP CLI. If sodium and PDO SQLite are already enabled, omit the corresponding `-d extension=...` switches.

```sh
php -d extension=sodium -d extension=pdo_sqlite tests/check.php
```

The suite uses disposable local keys, synthetic records and separate PHP worker processes. It checks strict input shape, HTTPS and method requirements, idempotency, product isolation, concurrency, rate limits, expiry, rotation, recovery, wrong keys, incomplete archives and all four CLI tools. It does not contact an external endpoint or test the provider's network, DNS, TLS or logging settings.
