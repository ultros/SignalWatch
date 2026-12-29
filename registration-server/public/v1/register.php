<?php
declare(strict_types=1);

namespace SignalRegistry;

use Throwable;

ini_set('display_errors', '0');
ini_set('zend.exception_ignore_args', '1');
umask(0077);
header_remove('X-Powered-By');
header('Content-Type: application/json; charset=utf-8');
header('Cache-Control: no-store');
header('Content-Security-Policy: default-src \'none\'; frame-ancestors \'none\'');
header('X-Content-Type-Options: nosniff');
header('Referrer-Policy: no-referrer');

$status = 503;
try {
    $private = dirname(__DIR__, 2) . '/private';
    require_once $private . '/Registry.php';
    $status = validateHeaders($_SERVER);
    if ($status === 200) {
        $raw = file_get_contents('php://input', false, null, 0, REQUEST_BYTES + 1);
        $length = (string)($_SERVER['CONTENT_LENGTH'] ?? '');
        $status = is_string($raw) && strlen($raw) <= REQUEST_BYTES && ($length === '' || strlen($raw) === (int)$length)
            ? process($private . '/data', $raw, $_SERVER['REMOTE_ADDR'], time()) : 400;
    }
} catch (Throwable) {
    // No public diagnostics and no logging of request payloads, addresses or tokens.
    $status = 503;
}
if ($status === 429) {
    header('Retry-After: 600');
}
if ($status === 405) {
    header('Allow: POST');
}
http_response_code($status);
echo $status === 200 ? '{"ok":true}' : '{"ok":false}';
