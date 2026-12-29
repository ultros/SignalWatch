<?php
declare(strict_types=1);

namespace SignalRegistry;

use PDO;

if (PHP_SAPI !== 'cli') {
    http_response_code(404);
    exit;
}
require_once dirname(__DIR__) . '/private/Backup.php';

function exact($stream, int $size): string
{
    $value = fread($stream, $size);
    requireState(is_string($value) && strlen($value) === $size);
    return $value;
}

function identity(string $folder): array
{
    $keys = json_decode(file_get_contents($folder . '/recovery.key'), true, 4, JSON_THROW_ON_ERROR);
    requireState(productName($keys['product']));
    $cfg = configuration($folder, $keys['product']);
    $pair = decodeKey($keys['pair'], SODIUM_CRYPTO_BOX_KEYPAIRBYTES);
    requireState(hash_equals($cfg['public'], sodium_crypto_box_publickey($pair)));
    return [$cfg, $pair];
}

function readRecord(string $cipher, string $product, string $pair, int $now): array
{
    requireState(strlen($cipher) === 304);
    $plain = sodium_crypto_box_seal_open($cipher, $pair);
    requireState(is_string($plain) && strlen($plain) === 256);
    $row = json_decode(sodium_unpad($plain, 256), true, 4, JSON_THROW_ON_ERROR);
    requireState(is_array($row) && count($row) === 5 && $row['product'] === $product &&
        is_string($row['id']) && preg_match('/\A[0-9a-f]{64}\z/D', $row['id']) === 1 &&
        is_int($row['day']) && $row['day'] > 0 && $row['day'] <= intdiv($now, 86400) &&
        is_string($row['version']) && preg_match(VERSION_RULE, $row['version']) === 1 &&
        in_array($row['edition'], ['free', 'store'], true));
    return $row;
}

function recover(string $keys, string $snapshot, string $out, int $now, bool $export = false): int
{
    [$cfg, $pair] = identity($keys);
    $product = $cfg['product'];
    requireState(is_file($snapshot) && !is_link($snapshot) && !file_exists($out) && !is_link($out));
    $in = fopen($snapshot, 'rb');
    requireState($in !== false);
    requireState(exact($in, strlen(MAGIC)) === MAGIC);
    $key = sodium_crypto_box_seal_open(exact($in,
        SODIUM_CRYPTO_SECRETSTREAM_XCHACHA20POLY1305_KEYBYTES + SODIUM_CRYPTO_BOX_SEALBYTES), $pair);
    requireState(is_string($key));
    $state = sodium_crypto_secretstream_xchacha20poly1305_init_pull(
        exact($in, SODIUM_CRYPTO_SECRETSTREAM_XCHACHA20POLY1305_HEADERBYTES), $key);
    sodium_memzero($key);
    $frame = static function () use ($in, &$state): array {
        $size = unpack('Nsize', exact($in, 4))['size'];
        requireState($size >= SODIUM_CRYPTO_SECRETSTREAM_XCHACHA20POLY1305_ABYTES && $size <= 512);
        $result = sodium_crypto_secretstream_xchacha20poly1305_pull($state, exact($in, $size));
        requireState(is_array($result));
        return $result;
    };
    [$manifest, $tag] = $frame();
    $info = json_decode($manifest, true, 4, JSON_THROW_ON_ERROR);
    requireState($tag === SODIUM_CRYPTO_SECRETSTREAM_XCHACHA20POLY1305_TAG_MESSAGE &&
        hash_equals(fingerprint($cfg), $info['identity']) &&
        $info['product'] === $product && is_int($info['created']) && $info['created'] > 0 && $info['created'] <= $now);
    requireState(mkdir($out, 0700));
    $temp = $out . '/verified.tmp';
    $count = 0;
    try {
        $db = connection($temp, true);
        $db->beginTransaction();
        checkIdentity($db, $cfg, true);
        $insert = $db->prepare('INSERT INTO registrations(id,last_day,sealed) VALUES(?,?,?)');
        while (true) {
            [$cipher, $tag] = $frame();
            if ($tag === SODIUM_CRYPTO_SECRETSTREAM_XCHACHA20POLY1305_TAG_FINAL) {
                requireState($cipher === '' && fread($in, 1) === '' && feof($in));
                break;
            }
            requireState($tag === SODIUM_CRYPTO_SECRETSTREAM_XCHACHA20POLY1305_TAG_MESSAGE);
            $row = readRecord($cipher, $product, $pair, $now);
            if ($row['day'] < intdiv($now, 86400) - RETENTION_DAYS) {
                continue;
            }
            $insert->bindValue(1, $row['id'], PDO::PARAM_STR);
            $insert->bindValue(2, $row['day'], PDO::PARAM_INT);
            $insert->bindValue(3, $cipher, PDO::PARAM_LOB);
            $insert->execute();
            $count++;
        }
        $db->commit();
        requireState($db->query('PRAGMA integrity_check(1)')->fetchColumn() === 'ok');
        if ($export) {
            $f = fopen($out . '/records.jsonl', 'xb');
            requireState($f !== false);
            try {
                foreach ($db->query('SELECT sealed FROM registrations ORDER BY id') as $stored) {
                    $row = readRecord($stored['sealed'], $product, $pair, $now);
                    put($f, json_encode($row, JSON_THROW_ON_ERROR) . "\n");
                }
            } finally {
                fclose($f);
            }
        }
        unset($insert, $db);
        requireState(rename($temp, $out . '/registry.sqlite'));
        return $count;
    } finally {
        fclose($in);
        unset($insert, $db);
        if (is_file($temp)) {
            unlink($temp);
        }
    }
}
