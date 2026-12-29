<?php
declare(strict_types=1);

namespace SignalRegistry;

use PDO;
use RuntimeException;
use Throwable;

const RETENTION_DAYS = 90;
const REQUEST_BYTES = 512;
const PER_PEER = 20;     // per ten-minute window per product
const PER_PRODUCT = 2000;
const VERSION_RULE = '/\A(?:0|[1-9][0-9]{0,3})(?:\.(?:0|[1-9][0-9]{0,3})){2}\z/D';

function productName(string $value): bool
{
    return preg_match('/\A[a-z][a-z0-9-]{1,47}\z/D', $value) === 1;
}

function requireState(bool $valid): void
{
    if (!$valid) {
        throw new RuntimeException('Registration service unavailable.');
    }
}

function decodeKey(string $encoded, int $bytes): string
{
    $key = base64_decode($encoded, true);
    requireState(is_string($key) && strlen($key) === $bytes && base64_encode($key) === $encoded);
    return $key;
}

// Explicit provisioning creates the allowlist. A web request cannot create a database or product.
function directory(string $base, string $product): string
{
    requireState(productName($product));
    $root = realpath($base);
    requireState($root !== false && !is_link($base));
    $path = $root . DIRECTORY_SEPARATOR . $product;
    requireState(!is_link($path) && is_dir($path) && dirname(realpath($path)) === $root);
    return $path;
}

function configuration(string $path, string $product): array
{
    $file = $path . '/config.json';
    requireState(is_file($file) && !is_link($file) && filesize($file) <= 2048);
    $config = json_decode(file_get_contents($file), true, 4, JSON_THROW_ON_ERROR);
    requireState(is_array($config) && count($config) === 3 && ($config['product'] ?? null) === $product);
    return [
        'product' => $product,
        'public' => decodeKey($config['public'], SODIUM_CRYPTO_BOX_PUBLICKEYBYTES),
        'index' => decodeKey($config['index'], 32),
    ];
}

function connection(string $file, bool $initialize = false): PDO
{
    requireState(!is_link($file));
    if ($initialize) {
        $f = fopen($file, 'xb');
        requireState($f !== false);
        fclose($f);
    }
    requireState(is_file($file));
    $db = new PDO('sqlite:' . $file, null, null, [
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_TIMEOUT => 5,
    ]);
    $db->exec('PRAGMA trusted_schema=OFF; PRAGMA busy_timeout=5000; PRAGMA secure_delete=ON; PRAGMA synchronous=FULL');
    if ($initialize) {
        $db->exec('CREATE TABLE identity(id INTEGER PRIMARY KEY CHECK(id=1), fingerprint TEXT NOT NULL);
        CREATE TABLE registrations(
            id TEXT PRIMARY KEY CHECK(length(id)=64),
            last_day INTEGER NOT NULL,
            sealed BLOB NOT NULL CHECK(length(sealed)=304)
        ) WITHOUT ROWID;
        CREATE INDEX by_day ON registrations(last_day);
        CREATE TABLE limits(
            window INTEGER NOT NULL, peer TEXT NOT NULL, hits INTEGER NOT NULL,
            PRIMARY KEY(window,peer)
        ) WITHOUT ROWID;
        PRAGMA user_version=1;');
    }
    requireState((int)$db->query('PRAGMA user_version')->fetchColumn() === 1);
    return $db;
}

// A mismatched product configuration must not mix keys or silently split a registry.
function fingerprint(array $cfg): string
{
    return hash_hmac('sha256', "identity\0{$cfg['product']}\0" . $cfg['public'], $cfg['index']);
}

function checkIdentity(PDO $db, array $cfg, bool $initialize = false): void
{
    $expected = fingerprint($cfg);
    if ($initialize) {
        $db->prepare('INSERT INTO identity(id,fingerprint) VALUES(1,?)')->execute([$expected]);
    }
    $actual = $db->query('SELECT fingerprint FROM identity WHERE id=1')->fetchColumn();
    requireState(is_string($actual) && hash_equals($expected, $actual));
}

// This wire format uses short, unescaped ASCII strings and exactly five names.
// json_decode alone would silently accept a repeated key.
function parseBody(string $raw): ?array
{
    if (strlen($raw) > REQUEST_BYTES || str_contains($raw, '\\') || preg_match_all('/"[a-z]+"\s*:/', $raw) !== 5) {
        return null;
    }
    $body = json_decode($raw, true, 3);
    if (!is_array($body) || count($body) !== 5) {
        return null;
    }
    foreach (['token', 'action', 'version', 'product', 'edition'] as $key) {
        if (!is_string($body[$key] ?? null)) {
            return null;
        }
    }
    return productName($body['product']) && preg_match('/\A[0-9a-f]{64}\z/D', $body['token']) &&
        preg_match(VERSION_RULE, $body['version']) && in_array($body['edition'], ['free', 'store'], true) &&
        in_array($body['action'], ['register', 'delete'], true) ? $body : null;
}

function validateHeaders(array $server): int
{
    if (!in_array(strtolower((string)($server['HTTPS'] ?? '')), ['on', '1'], true)) {
        return 403;
    }
    if (($server['REQUEST_METHOD'] ?? '') !== 'POST') {
        return 405;
    }
    if (($server['QUERY_STRING'] ?? '') !== '' || isset($server['HTTP_ORIGIN']) ||
        isset($server['HTTP_CONTENT_ENCODING']) || !filter_var($server['REMOTE_ADDR'] ?? '', FILTER_VALIDATE_IP)) {
        return 400;
    }
    if (!preg_match('~\Aapplication/json(?:\s*;\s*charset=(?:utf-8|"utf-8"))?\z~iD', $server['CONTENT_TYPE'] ?? '')) {
        return 415;
    }
    $length = (string)($server['CONTENT_LENGTH'] ?? '');
    // HttpClient JSON content may arrive as a chunked body. The endpoint also
    // bounds the actual stream regardless of whether a length was supplied.
    if ($length === '') {
        return 200;
    }
    return preg_match('/\A[1-9][0-9]{0,2}\z/D', $length) && (int)$length <= REQUEST_BYTES ? 200 : 413;
}

function prune(PDO $db, int $now): void
{
    $db->prepare('DELETE FROM registrations WHERE last_day < ?')->execute([intdiv($now, 86400) - RETENTION_DAYS]);
    $db->prepare('DELETE FROM limits WHERE window <> ?')->execute([intdiv($now, 600)]);
}

function allowRequest(PDO $db, array $cfg, string $peer, int $now): bool
{
    $window = intdiv($now, 600);
    $address = inet_pton($peer);
    requireState($address !== false);
    $key = hash_hmac('sha256', "limit\0{$cfg['product']}\0$window\0" . $address, $cfg['index']);
    $add = $db->prepare('INSERT INTO limits(window,peer,hits) VALUES(?,?,1)
        ON CONFLICT(window,peer) DO UPDATE SET hits=hits+1');
    $count = $db->prepare('SELECT hits FROM limits WHERE window=? AND peer=?');
    foreach (['all' => PER_PRODUCT, $key => PER_PEER] as $id => $maximum) {
        $count->execute([$window, $id]);
        $hits = $count->fetchColumn();
        $count->closeCursor();
        if ((int)$hits >= $maximum) {
            return false;
        }
        $add->execute([$window, $id]);
    }
    return true;
}

function persist(PDO $db, string $id, int $day, string $cipher): void
{
    $q = $db->prepare('INSERT INTO registrations(id,last_day,sealed) VALUES(?,?,?)
        ON CONFLICT(id) DO UPDATE SET last_day=excluded.last_day, sealed=excluded.sealed');
    $q->bindValue(1, $id, PDO::PARAM_STR);
    $q->bindValue(2, $day, PDO::PARAM_INT);
    $q->bindValue(3, $cipher, PDO::PARAM_LOB);
    $q->execute();
}

// Called only after strict transport and body checks. BEGIN IMMEDIATE serializes
// the read/check/write sequence even with multiple PHP-FPM workers.
function process(string $base, string $raw, string $peer, int $now): int
{
    $body = parseBody($raw);
    if (!$body) {
        return 400;
    }
    $product = $body['product'];
    if (!is_file($base . '/' . $product . '/config.json')) {
        return 400;
    }
    $path = directory($base, $product);
    $cfg = configuration($path, $product);
    $db = connection($path . '/registry.sqlite');
    checkIdentity($db, $cfg);
    $day = intdiv($now, 86400);
    $db->exec('BEGIN IMMEDIATE');
    try {
        prune($db, $now);
        if (!allowRequest($db, $cfg, $peer, $now)) {
            $db->exec('COMMIT');
            return 429;
        }
        $id = hash_hmac('sha256', "install\0$product\0" . hex2bin($body['token']), $cfg['index']);
        if ($body['action'] === 'delete') {
            $db->prepare('DELETE FROM registrations WHERE id=?')->execute([$id]);
        } else {
            // Fixed-size encrypted records. The token and address never enter the payload.
            $plain = json_encode(['product' => $product, 'version' => $body['version'],
                'edition' => $body['edition'], 'id' => $id, 'day' => $day], JSON_THROW_ON_ERROR);
            $cipher = sodium_crypto_box_seal(sodium_pad($plain, 256), $cfg['public']);
            persist($db, $id, $day, $cipher);
        }
        $db->exec('COMMIT');
        return 200;
    } catch (Throwable $e) {
        $db->exec('ROLLBACK');
        throw $e;
    }
}
