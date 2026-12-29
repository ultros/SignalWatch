<?php
declare(strict_types=1);

namespace SignalRegistry;

if (PHP_SAPI !== 'cli') {
    http_response_code(404);
    exit;
}
require_once dirname(__DIR__) . '/offline/Recovery.php';
umask(0077);
$passed = 0;
function check(bool $ok, string $label): void
{
    global $passed;
    if (!$ok) {
        throw new \RuntimeException('Failed check: ' . $label);
    }
    $passed++;
}
function rejects(callable $fn, string $label): void
{
    try {
        $fn();
    } catch (\Throwable) {
        check(true, $label);
        return;
    }
    check(false, $label);
}
function request(string $token, string $product = 'signalwatch', string $action = 'register',
    string $edition = 'free', string $version = '1.5.0'): string
{
    return json_encode(compact('product','token','action','edition','version'), JSON_THROW_ON_ERROR);
}
function setupProduct(string $root, string $product): void
{
    $dir = "$root/$product";
    mkdir($dir, 0700);
    $pair = sodium_crypto_box_keypair();
    file_put_contents("$dir/config.json", json_encode(['product' => $product, 'index' => base64_encode(random_bytes(32)),
        'public' => base64_encode(sodium_crypto_box_publickey($pair))], JSON_THROW_ON_ERROR));
    file_put_contents("$dir/recovery.key", json_encode(['product' => $product, 'pair' => base64_encode($pair)], JSON_THROW_ON_ERROR));
    checkIdentity(connection("$dir/registry.sqlite", true), configuration($dir, $product), true);
}
function countRows(string $dir): int
{
    return (int)connection("$dir/registry.sqlite")->query('SELECT count(*) FROM registrations')->fetchColumn();
}
function row(string $dir): array
{
    return connection("$dir/registry.sqlite")->query('SELECT * FROM registrations LIMIT 1')->fetch();
}
function removeFixture(string $fixture): void
{
    $temp = realpath(sys_get_temp_dir());
    $resolved = realpath($fixture);
    if (!$temp || !$resolved || dirname($resolved) !== $temp ||
        preg_match('/\Asw-registry-[a-f0-9]{24}\z/', basename($resolved)) !== 1 || is_link($fixture)) {
        throw new \RuntimeException('Unexpected test directory.');
    }
    $tree = new \RecursiveIteratorIterator(new \RecursiveDirectoryIterator($resolved, \FilesystemIterator::SKIP_DOTS),
        \RecursiveIteratorIterator::CHILD_FIRST);
    foreach ($tree as $entry) {
        requireState(!$entry->isLink() && str_starts_with($entry->getRealPath(), $resolved . DIRECTORY_SEPARATOR));
        $entry->isDir() ? rmdir($entry->getPathname()) : unlink($entry->getPathname());
    }
    unset($tree);
    rmdir($resolved);
}

$now = 1769947200;
if (($argv[1] ?? '') === '--writer') {
    // Each worker writes one distinct ID and upserts the same shared ID.
    foreach ([$argv[3], 'shared'] as $id) {
        requireState(process($argv[2], request(hash('sha256', 'fixture-' . $id), 'concurrent'), '192.0.2.44', $now) === 200);
    }
    exit(0);
}
$tmp = realpath(sys_get_temp_dir()) . DIRECTORY_SEPARATOR . 'sw-registry-' . bin2hex(random_bytes(12));
requireState(mkdir($tmp, 0700));
try {
    $token = bin2hex(random_bytes(32));
    $raw = request($token);
    $peer = '192.0.2.25';
    $headers = ['REQUEST_METHOD'=>'POST','HTTPS'=>'on','REMOTE_ADDR'=>$peer,
        'CONTENT_LENGTH'=>(string)strlen($raw),'CONTENT_TYPE'=>'application/json; charset=utf-8'];
    check(validateHeaders($headers) === 200,'client format accepted');
    check(validateHeaders(['CONTENT_LENGTH'=>'']+$headers)===200, 'streaming client format');
    foreach (['REQUEST_METHOD'=>'GET','HTTPS'=>'off','REMOTE_ADDR'=>'','CONTENT_LENGTH'=>'513','CONTENT_TYPE'=>'text/plain',
        'HTTP_ORIGIN'=>'https://example.test','HTTP_CONTENT_ENCODING'=>'gzip','QUERY_STRING'=>'test=1'] as $key => $bad) {
        check(validateHeaders([$key => $bad] + $headers) !== 200, 'transport rejects ' . $key);
    }
    foreach (['null','{}','[]',str_repeat(' ',513),request('short'),request('A'.substr($token,1)),
        request($token, 'unexpected'), request($token, 'bad/name'), request($token, action:'update'),
        request($token, edition:'trial'),request($token,version:'v1.5'),substr($raw,0,-1).',"token":"'.$token.'"}',
        substr($raw,0,-1).',"email":"unused"}',str_replace('"edition":"free"', '"edition":true', $raw)] as $bad) {
        check(process($tmp,$bad,$peer,$now) === 400,'strict input validation');
    }
    check(!file_exists("$tmp/unexpected"),'no dynamic provisioning');
    setupProduct($tmp, 'signalwatch');
    setupProduct($tmp, 'other-product');
    $main = "$tmp/signalwatch";
    $other = "$tmp/other-product";
    rejects(fn()=>checkIdentity(connection("$main/registry.sqlite"),configuration($other,'other-product')), 'mismatched product database');
    check(process($tmp, $raw, $peer, $now) === 200, 'registration');
    check(process($tmp, $raw, $peer, $now) === 200 && countRows($main) === 1, 'repeat registration is idempotent');
    check(process($tmp, request($token,'other-product'), '2001:db8::25', $now) === 200, 'second product');
    $id = row($main)['id'];
    check(row($other)['id'] !== $id && $token !== $id, 'independent product IDs');
    check(process($tmp, request($token,edition:'store',version:'1.5.1'),$peer,$now) === 200, 'same client can update data');
    check(countRows($main) === 1 && row($main)['id'] === $id, 'updated record identity');
    $bytes = file_get_contents("$main/registry.sqlite");
    foreach ([$token,$peer,'store','1.5.1','signalwatch'] as $unwanted) {
        check(!str_contains($bytes,$unwanted),'no plaintext identifying metadata in database');
    }
    $backup = maintain($tmp,'signalwatch',$now);
    $backupBytes = file_get_contents($backup);
    check(!str_contains($backupBytes,$id) && !str_contains($backupBytes,$token), 'encrypted archive');
    check(maintain($tmp,'signalwatch',$now+600) === $backup && file_get_contents($backup) === $backupBytes, 'one snapshot per day');
    check(recover($main,$backup,"$tmp/recovered",$now,true) === 1,'restore active registration');
    check(row("$tmp/recovered") === row($main),'restore original ciphertext and lookup key');
    $export = json_decode(file_get_contents("$tmp/recovered/records.jsonl"),true,4,JSON_THROW_ON_ERROR);
    check($export['version']==='1.5.1' && $export['edition']==='store' && $export['id']===$id,'offline decode');
    check(!isset($export['token']) && !isset($export['ip']),'no token or peer in export');
    rejects(fn()=>recover($other,$backup,"$tmp/wrong",$now),'wrong key rejected');
    rejects(fn()=>recover($main,$backup,"$tmp/recovered",$now),'nonempty output rejected');
    $changed = $backupBytes;
    $changed[200] = chr(ord($changed[200]) ^ 1);
    foreach ([substr($backupBytes,0,-4),$backupBytes . 'x',$changed] as $i=>$invalid) {
        file_put_contents("$tmp/bad.swr",$invalid);
        rejects(fn()=>recover($main,"$tmp/bad.swr","$tmp/invalid$i",$now),'invalid archive rejected');
        check(!file_exists("$tmp/invalid$i/registry.sqlite"),'invalid archive not published');
    }
    $delete = request($token,action:'delete');
    check(process($tmp,$delete,$peer,$now) === 200 && countRows($main) === 0,'delete own registration');
    check(process($tmp,$delete,$peer,$now) === 200 && countRows($other) === 1,'repeat delete and product isolation');
    for ($n=0;$n<PER_PEER;$n++) {
        check(process($tmp,$raw,'192.0.2.45',$now)===200,'within limit');
    }
    check(process($tmp,$raw,'192.0.2.45',$now)===429,'peer throttle');
    check(process($tmp,$raw,'192.0.2.45',$now+600)===200,'window reset');
    $later=$now+91*86400;
    maintain($tmp,'signalwatch',$later);
    check(countRows($main)===0 && !file_exists($backup),'retention and backup rotation');
    check((int)connection("$main/registry.sqlite")->query('SELECT count(*) FROM limits')->fetchColumn()===0,'counter expiry');
    file_put_contents("$tmp/old.swr",$backupBytes);
    check(recover($main,"$tmp/old.swr","$tmp/expired",$later)===0,'old archive excludes expired rows');
    // Launch separate local PHP processes to verify atomic upserts and limits.
    setupProduct($tmp,'concurrent');
    $workers=[];
    for ($i=0;$i<4;$i++) {
        $workers[]=proc_open([PHP_BINARY,'-d','extension=sodium','-d','extension=pdo_sqlite',__FILE__,'--writer',$tmp,(string)$i],
            [], $pipes, null, null, ['bypass_shell'=>true,'create_new_console'=>false]);
    }
    foreach ($workers as $worker) {
        check(is_resource($worker) && proc_close($worker)===0,'concurrent process');
    }
    check(countRows("$tmp/concurrent")===5,'four independent IDs and one shared ID');
    // End-to-end run of all four CLI entry points inside this disposable test directory.
    $module = dirname(__DIR__);
    mkdir("$tmp/private/data/demo", 0700, true);
    foreach (['Backup.php','Registry.php','install.php','cron.php'] as $script) {
        copy("$module/private/$script", "$tmp/private/$script");
    }
    $cli = static function (string ...$args): void {
        $worker = proc_open([PHP_BINARY, '-d', 'extension=sodium', '-d', 'extension=pdo_sqlite', ...$args],
            [], $pipes, null, null, ['bypass_shell'=>true,'create_new_console'=>false]);
        check(is_resource($worker) && proc_close($worker)===0, 'CLI workflow');
    };
    $cli("$module/offline/new-product.php", 'demo', "$tmp/testkeys");
    copy("$tmp/testkeys/config.json", "$tmp/private/data/demo/config.json");
    $cli("$tmp/private/install.php", 'demo');
    check(process("$tmp/private/data", request($token, 'demo'), $peer, time()) === 200, 'CLI provisioned product');
    $cli("$tmp/private/cron.php", 'demo');
    $snapshot = glob("$tmp/private/data/demo/snapshots/*.swr")[0];
    $cli("$module/offline/restore.php", "$tmp/testkeys", $snapshot, "$tmp/drill");
    check(countRows("$tmp/drill")===1 && !file_exists("$tmp/drill/records.jsonl"),'CLI recovery without plaintext export');
    // Exercise the public front controller over local CGI pipes where available.
    // No web server, TCP connection or HTTP request to a real endpoint is needed.
    $cgi = dirname(PHP_BINARY) . '/php-cgi' . (PHP_OS_FAMILY === 'Windows' ? '.exe' : '');
    if (is_file($cgi)) {
        mkdir("$tmp/public/v1",0700,true);
        $endpoint = "$tmp/public/v1/register.php";
        copy("$module/public/v1/register.php", $endpoint);
        $post = static function (string $raw, string $https='on') use ($cgi,$tmp,$endpoint): string {
            $env = ['SCRIPT_FILENAME'=>$endpoint,'SCRIPT_NAME'=>'/v1/register.php',
                'REDIRECT_STATUS'=>'200','REQUEST_METHOD'=>'POST','HTTPS'=>$https,'SERVER_PROTOCOL'=>'HTTP/1.1',
                'CONTENT_TYPE'=>'application/json; charset=utf-8','CONTENT_LENGTH'=>(string)strlen($raw),
                'REMOTE_ADDR'=>'192.0.2.12','DOCUMENT_ROOT'=>"$tmp/public",'GATEWAY_INTERFACE'=>'CGI/1.1'];
            if (PHP_OS_FAMILY === 'Windows') {
                $env['SystemRoot'] = getenv('SystemRoot');
            }
            $handle=proc_open([$cgi,'-d','extension=sodium','-d','extension=pdo_sqlite'],
                [0=>['pipe','r'],1=>['pipe','w']],$pipes,null,$env,['bypass_shell'=>true,'create_new_console'=>false]);
            requireState(is_resource($handle));
            fwrite($pipes[0],$raw);
            fclose($pipes[0]);
            $response=stream_get_contents($pipes[1]);
            fclose($pipes[1]);
            requireState(proc_close($handle)===0);
            return $response;
        };
        $request=request($token,'demo','delete');
        $failed=$post($request,'off');
        check(str_contains($failed,'403') && str_ends_with($failed,'{"ok":false}') && countRows("$tmp/private/data/demo")===1,
            'public endpoint rejects unencrypted transport');
        $success=$post($request);
        check(str_contains($success,'application/json') && str_ends_with($success,'{"ok":true}') &&
            countRows("$tmp/private/data/demo")===0,'public endpoint accepts native JSON request');
    }
    echo "$passed registration checks passed.\n";
} finally {
    removeFixture($tmp);
}
