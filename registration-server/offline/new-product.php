<?php
declare(strict_types=1);

namespace SignalRegistry;

if (PHP_SAPI !== 'cli') {
    http_response_code(404);
    exit;
}
require_once dirname(__DIR__) . '/private/Registry.php';
umask(0077);
try {
    requireState($argc === 3 && productName($argv[1]));
    // A new directory is required to avoid accidentally replacing a live recovery identity.
    $out = $argv[2];
    requireState(!file_exists($out) && !is_link($out) && mkdir($out, 0700));
    $pair = sodium_crypto_box_keypair();
    $pub = sodium_crypto_box_publickey($pair);
    $config = json_encode(['product' => $argv[1], 'index' => base64_encode(random_bytes(32)),
        'public' => base64_encode($pub)], JSON_THROW_ON_ERROR);
    $secret = json_encode(['product' => $argv[1], 'pair' => base64_encode($pair)], JSON_THROW_ON_ERROR);
    requireState(file_put_contents($out . '/recovery.key', $secret) === strlen($secret));
    requireState(file_put_contents($out . '/config.json', $config) === strlen($config));
    echo "Keys created. Keep both files offline. Upload only a copy of config.json to the private product directory.\n";
} catch (\Throwable) {
    fwrite(STDERR, "Use new-product.php PRODUCT NEW_DIRECTORY on an offline machine with sodium.\n");
    exit(1);
}
