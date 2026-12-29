<?php
declare(strict_types=1);

namespace SignalRegistry;

if (PHP_SAPI !== 'cli') {
    http_response_code(404);
    exit;
}
umask(0077);
require_once __DIR__ . '/Backup.php';

try {
    requireState($argc === 2);
    maintain(__DIR__ . '/data', $argv[1], time());
} catch (\Throwable) {
    fwrite(STDERR, "Registration maintenance failed. Check the product, PHP extensions, permissions and disk quota.\n");
    exit(1);
}
