<?php
declare(strict_types=1);

namespace SignalRegistry;

if (PHP_SAPI !== 'cli') {
    http_response_code(404);
    exit;
}
umask(0077);
require_once __DIR__ . '/Registry.php';

try {
    requireState($argc === 2);
    $path = directory(__DIR__ . '/data', $argv[1]);
    $cfg = configuration($path, $argv[1]);
    // Check public key operability before initializing. Never overwrite existing data.
    requireState(strlen(sodium_crypto_box_seal('test', $cfg['public'])) === 4 + SODIUM_CRYPTO_BOX_SEALBYTES);
    checkIdentity(connection($path . '/registry.sqlite', true), $cfg, true);
    echo "Empty product database initialized.\n";
} catch (\Throwable) {
    fwrite(STDERR, "Setup failed. Check the product, dependency support, permissions and existing files.\n");
    exit(1);
}
