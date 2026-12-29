<?php
declare(strict_types=1);

namespace SignalRegistry;

if (PHP_SAPI !== 'cli') {
    http_response_code(404);
    exit;
}
require_once __DIR__ . '/Recovery.php';
umask(0077);
try {
    requireState($argc === 4 || ($argc === 5 && $argv[4] === '--export'));
    $count = recover($argv[1], $argv[2], $argv[3], time(), $argc === 5);
    echo "Verified snapshot. Recovered $count active registrations into a fresh database.\n";
} catch (\Throwable) {
    fwrite(STDERR, "Recovery failed. Discard the output directory. Check keys, backup integrity and disk space.\n");
    exit(1);
}
