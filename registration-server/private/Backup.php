<?php
declare(strict_types=1);

namespace SignalRegistry;

use PDO;

require_once __DIR__ . '/Registry.php';

const MAGIC = "SWR1\n";

// Write a restorable encrypted record stream. No plaintext dump or web-accessible file exists.
function put($handle, string $bytes): void
{
    requireState(fwrite($handle, $bytes) === strlen($bytes));
}

function snapshot(PDO $db, array $cfg, string $target, int $now): void
{
    requireState(!is_file($target) && !is_link($target));
    $temp = $target . '.' . bin2hex(random_bytes(10)) . '.tmp';
    $f = fopen($temp, 'xb');
    requireState($f !== false);
    try {
        $ephemeral = sodium_crypto_secretstream_xchacha20poly1305_keygen();
        [$state, $header] = sodium_crypto_secretstream_xchacha20poly1305_init_push($ephemeral);
        put($f, MAGIC . sodium_crypto_box_seal($ephemeral, $cfg['public']) . $header);
        sodium_memzero($ephemeral);
        $frame = static function (string $value, bool $last = false) use (&$state, $f): void {
            $cipher = sodium_crypto_secretstream_xchacha20poly1305_push($state, $value, '',
                $last ? SODIUM_CRYPTO_SECRETSTREAM_XCHACHA20POLY1305_TAG_FINAL :
                    SODIUM_CRYPTO_SECRETSTREAM_XCHACHA20POLY1305_TAG_MESSAGE);
            put($f, pack('N', strlen($cipher)) . $cipher);
        };
        $frame(json_encode(['product' => $cfg['product'], 'created' => $now, 'identity' => fingerprint($cfg)], JSON_THROW_ON_ERROR));
        // One SELECT holds a consistent SQLite read snapshot. Counters never leave this machine.
        $rows = $db->query('SELECT sealed FROM registrations ORDER BY id');
        while ($row = $rows->fetch()) {
            requireState(strlen($row['sealed']) === 304);
            $frame($row['sealed']);
        }
        $rows->closeCursor();
        $frame('', true);
        requireState(fflush($f) && fsync($f) && fclose($f));
        requireState(rename($temp, $target));
    } finally {
        if (is_resource($f)) {
            fclose($f);
        }
        if (is_file($temp)) {
            unlink($temp);
        }
    }
}

function maintain(string $base, string $product, int $now): string
{
    $path = directory($base, $product);
    $cfg = configuration($path, $product);
    $backupDir = $path . '/snapshots';
    requireState(!is_link($backupDir) && (is_dir($backupDir) || mkdir($backupDir, 0700)));
    $lock = fopen($backupDir . '/cron.lock', 'c');
    requireState($lock !== false);
    try {
        requireState(flock($lock, LOCK_EX));
        $db = connection($path . '/registry.sqlite');
        checkIdentity($db, $cfg);
        prune($db, $now);
        $target = $backupDir . '/' . gmdate('Y-m-d', $now) . '.swr';
        if (!is_file($target)) {
            requireState($db->query('PRAGMA quick_check')->fetchColumn() === 'ok');
            snapshot($db, $cfg, $target, $now);
        }
        requireState(!is_link($target) && filesize($target) > 0);
        $cutoff = gmdate('Y-m-d', $now - (RETENTION_DAYS - 1) * 86400);
        foreach (scandir($backupDir) as $name) {
            if (preg_match('/\A([0-9]{4}-[0-9]{2}-[0-9]{2})\.swr\z/D', $name, $m) && $m[1] < $cutoff) {
                $old = $backupDir . '/' . $name;
                requireState(!is_link($old) && is_file($old) && unlink($old));
            }
        }
        return $target;
    } finally {
        fclose($lock);
    }
}
