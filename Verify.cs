#if DEBUG
using Microsoft.Web.WebView2.Core;

namespace SignalWatch;

internal sealed partial class Dashboard
{
    private async Task VerifyAsync()
    {
        var browser = _view.CoreWebView2;
        var log = Path.Combine(_folder, "check.log");
        File.WriteAllText(log, "Starting dashboard verification\n");
        void Log(string value) => File.AppendAllText(log, value + "\n");
        VerifyInputBoundaries(Log);
        await CheckRegistrationContractAsync();
        Log("PASS registration endpoint, minimal payload and deletion");
        async Task<string> Js(string script) => await browser.ExecuteScriptAsync(script);
        async Task Check(string description, string assertion)
        {
            for (int attempt=0;attempt<30;attempt++)
            {
                if (await Js(assertion)=="true") { Log("PASS "+description); return; }
                await Task.Delay(100);
            }
            throw new InvalidOperationException("Verification failed. " + description);
        }
        async Task Shot(string id)
        {
            await Task.Delay(420);
            Log(id + " " + await Js("[document.title,innerWidth,innerHeight,document.querySelector('main').scrollWidth,document.querySelector('main').innerText.substring(0,160)]"));
            using var preview = new MemoryStream();
            await browser.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, preview);
            preview.Position = 0;
            using var body = Image.FromStream(preview);
            using var window = new Bitmap(ClientSize.Width, ClientSize.Height);
            if (_bar.Visible) _bar.DrawToBitmap(window, _bar.Bounds);
            using (var graphics = Graphics.FromImage(window))
                graphics.DrawImageUnscaled(body, _view.Left, _view.Top);
            window.Save(Path.Combine(_folder, id + ".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
        await Js("window.issues=[];window.addEventListener('error',e=>issues.push([e.message,e.filename,e.lineno]));");
        _store.AddMissingSources(Feeds.Defaults);
        if (!_report.Items.Any() || Environment.GetCommandLineArgs().Contains("--live"))
            await ScanAsync();
        var archive = Path.Combine(_folder, "verify.sqlite.gz");
        _store.Backup(archive);
        var restored = new Store(Path.Combine(_folder, "restore-check.sqlite"), []);
        var safety = restored.RestoreBackup(archive);
        if (!File.Exists(safety) || !restored.Sources().SequenceEqual(_store.Sources()) ||
            !restored.Stories().Select(s => (s.Url, s.Summary)).SequenceEqual(_store.Stories().Select(s => (s.Url, s.Summary))))
            throw new Exception("Restored contents did not match verification database.");
        File.Delete(safety);
        Log("PASS dashboard database backup and restore to isolated copy");
        Log($"Stories {_report.Items.Count}, trends {_report.Trends.Count}, profiles {_report.Items.SelectMany(i=>i.Story.Profiles).Distinct().Count()}");
        foreach (var s in _store.Sources()) Log($"{s.Name} {s.Count} {s.Error}");
        await Task.Delay(200);
        await Js("document.querySelector('#toast').classList.remove('visible')");
        await Check("offline terrain loaded","document.querySelector('.world')?.dataset.ready==='true'");
        await Check("full screen on launch", "mode===2 && document.querySelector('.main-menu')!==null && !document.querySelector('header').innerText.includes('null')");
        if (_bar.Visible || _view.Bounds != ClientRectangle) throw new Exception("Full screen did not fill the window.");
        await Shot("overview");
        if (_topMenus.Count != 6 || _view.Top != (_bar.Visible ? _bar.Bottom : 0)) throw new Exception("Menu layout mismatch.");
        if (Environment.GetCommandLineArgs().Contains("--workspace"))
        {
            await VerifyWorkspaceAsync(Js,Check,Shot);
            await Check("workspace without dashboard errors", "issues.length===0");
            Log("Done");
            Quit();
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--layout"))
        {
            foreach (var (id,width,height) in new[] { ("laptop",1366,768), ("compact",960,580), ("wide",1920,1080), ("qhd",2560,1440), ("ultra",3440,1440) })
            {
                Size = new Size(width,height);
                await Shot(id);
                var overflow = await Js("""
                  [...document.querySelectorAll('header,footer,.panel,.panel-head,.board,.launch-list,.news-window,.nav-label,.screen-controls')]
                  .filter(n=>n.scrollWidth>n.clientWidth+1 || !n.matches('.news-window')&&n.scrollHeight>n.clientHeight+1)
                  .map(n=>[n.className,n.scrollWidth-n.clientWidth,n.scrollHeight-n.clientHeight])
                  """);
                Log("Layout "+id+" "+overflow);
                if (overflow != "[]") throw new Exception("Clipped controls at " + id);
                await Js("navigate('trend')");
                await Check("page header fits at " + id,"document.querySelector('header').scrollWidth<=innerWidth");
                if (width is 960 or 1366)
                {
                    var clipped = await Js("""
                        Object.keys(names).filter(k=>k!=='overview').flatMap(k=>{
                          navigate(k);
                          return [...document.querySelectorAll('header,footer,main,.panel,.panel-head,.report-layout,.controls,.setting')]
                            .filter(n=>n.scrollWidth>n.clientWidth+2).map(n=>[k,n.className||n.tagName,n.scrollWidth-n.clientWidth]);
                        })
                        """);
                    Log("Layout pages "+id+" "+clipped);
                    if (clipped != "[]") throw new Exception("Clipped page at " + id);
                }
                await Js("navigate('overview')");
            }
            Size = new Size(960,580);
            _view.ZoomFactor = 1.25;
            await Shot("scaled");
            await Check("scaled window controls fit","document.querySelector('header').scrollWidth<=innerWidth && document.querySelector('.board').scrollWidth<=innerWidth");
            _view.ZoomFactor = 1;
            Size = new Size(1600,960);
            await Js("document.querySelector('.expand-map').click()");
            await Shot("expanded");
            await Js("document.querySelector('.expand-map').click()");
            SetMode(1);
            await Shot("maximized");
            Log("Errors: "+await Js("issues"));
            await Check("layout without dashboard errors", "issues.length===0");
            Quit();
            return;
        }
        await Check("header menu and monitor commands", """
          (()=>{
            const original=send,calls=[];
            try{
              send=(op,options)=>calls.push(op+(options?.direction||''));
              document.querySelector('.main-menu').click();
              if(screens>1){
                document.querySelector('.screen-controls [aria-label^="Next monitor"]').click();
                window.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowLeft',ctrlKey:true,shiftKey:true}));
                window.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight',ctrlKey:true,shiftKey:true}));
              }
              return calls.join(' ')===(screens>1?'toggleMenu monitor1 monitor-1 monitor1':'toggleMenu');
            }finally{send=original}
          })()
          """);
        await Js("document.querySelector('.full-button').click()");
        await Check("restore to desktop maximized","mode===1 && !document.querySelector('.main-menu') && !document.querySelector('header').innerText.includes('null')");
        if (!_bar.Visible || _view.Top!=_bar.Bottom) throw new Exception("Maximized desktop menu missing.");
        await Js("window.dispatchEvent(new KeyboardEvent('keydown',{key:'F11'}))");
        await Check("F11 back to full screen","mode===2 && document.querySelector('.world')?.dataset.ready==='true'");
        await Js("document.querySelector('.expand-map').click()");
        await Check("map expands","document.querySelector('.map-focus .world')?.clientWidth>innerWidth*.9 && document.querySelector('.world')?.dataset.ready==='true'");
        await Js("document.querySelector('.map-zoom button').click()");
        await Check("map zoom","document.querySelector('.world').dataset.zoom==='1.50'");
        await Js("document.querySelector('.map-zoom button:last-child').click()");
        await Check("map reset","document.querySelector('.world').dataset.zoom==='1.00'");
        await Js("window.wasMoving=playMap;document.querySelector('.playback').click()");
        await Check("map motion toggled","playMap!==window.wasMoving");
        await Js("document.querySelector('.playback').click();window.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))");
        await Check("Esc exits map only","!state.mapOnly && mode===2 && document.querySelectorAll('.launch').length===13");
        await Js("document.querySelector('.map .tabs button').click()");
        await Check("coverage period","state.mapRange===1 && document.querySelector('.map .selected').textContent==='24H'");
        await Js("document.querySelectorAll('.map .tabs button')[1].click();document.querySelector('.places').click()");
        await Check("place list","popup.open && popup.innerText.includes('Locations mentioned')");
        await Js("closeDialog();document.querySelector('.launch').click()");
        await Check("workspace navigation","state.page==='feed' && !!document.querySelector('#sidebar .nav')");
        await Js("document.querySelector('.wordmark').click()");
        await Check("brand returns to overview","state.page==='overview' && !!document.querySelector('.gauge')");
        _topMenus["a"].PerformClick();
        await Check("About shows the installed version", $"popup.open && popup.innerText.includes('v{ReleaseCheck.Installed}')");
        await Shot("about");
        await Js("closeDialog()");
        _topMenus["h"].DropDownItems["Quick start"]!.PerformClick();
        await Check("Help guide", "popup.open && popup.innerText.includes('Quick start')");
        await Js("closeDialog()");
        _topMenus["f"].DropDownItems["Add feed…"]!.PerformClick();
        await Check("File menu opens add feed", "popup.open && popup.querySelectorAll('input').length===3");
        await Js("closeDialog()");
        _topMenus["e"].DropDownItems["Find stories"]!.PerformClick();
        await Check("Edit menu focuses search", "document.activeElement.id==='search'");
        await Js("editText('paste','SignalWatch')");
        await Check("text insertion", "document.querySelector('#search').value==='SignalWatch'");
        _topMenus["e"].DropDownItems["Undo"]!.PerformClick();
        await Check("undo", "document.querySelector('#search').value===''");
        _topMenus["e"].DropDownItems["Redo"]!.PerformClick();
        await Check("redo", "document.querySelector('#search').value==='SignalWatch'");
        _topMenus["e"].DropDownItems["Select all"]!.PerformClick();
        await Check("select all", "selectedText()==='SignalWatch'");
        await Js("editText('cut','SignalWatch')");
        await Check("cut selection", "document.querySelector('#search').value===''");
        _topMenus["v"].DropDownItems["Hardware"]!.PerformClick();
        await Check("View menu navigates", "state.page==='hardware'");
        _topMenus["t"].DropDownItems["Settings"]!.PerformClick();
        await Check("Tools menu opens settings", "state.page==='settings' && !!document.querySelector('.update-info')");
        await Js("settings({updateChecks:false})");
        await Check("automatic checks disabled","!data.config.updateChecks");
        if (_store.Settings().UpdateChecks) throw new Exception("Automatic update setting was not saved.");
        if (Environment.GetCommandLineArgs().Contains("--check-update"))
        {
            var start = DateTimeOffset.UtcNow;
            _topMenus["h"].DropDownItems["Check for updates…"]!.PerformClick();
            await Check("Help opens manual checker","popup.open && !!popup.querySelector('.update-info')");
            while (_checking) await Task.Delay(100);
            await Check("manual check completed while auto disabled", "!releaseInfo.checking && releaseInfo.latest!==null && !releaseInfo.error");
            var result = _store.Settings().Updates;
            if (result.Success is not {} success || success < start || result.Latest == null)
                throw new Exception("Missing update result.");
            Log("Checked live stable v"+result.Latest);
            await Shot("updates");
        }
        var saved = _config;
        _config = saved with { Updates = new UpdateHistory(Latest:new Version(999,0,1)) };
        SendUpdateState(show:true);
        await Check("newer release action", "popup.innerText.includes('Review release') && releaseInfo.available");
        _config = saved with { Updates = new UpdateHistory(Error:"Offline") };
        SendUpdateState(show:true);
        await Check("offline retry state", "popup.innerText.includes('Offline') && !releaseInfo.available");
        _config = saved;
        SendUpdateState();
        await Js("closeDialog();settings({updateChecks:true})");
        await Check("automatic checks re-enabled","data.config.updateChecks");
        if (Environment.GetCommandLineArgs().Contains("--check-update"))
        {
            var previous = _config;
            var last = previous.Updates.Attempt!.Value;
            _config = previous with { Automatic = false };
            try
            {
                await CheckUpdatesIfDueAsync(last.AddHours(23));
                if (_config.Updates != previous.Updates) throw new Exception("Checked before 24 hours elapsed.");
                await CheckUpdatesIfDueAsync(last.AddHours(24));
                var fresh = _store.Settings().Updates;
                if (fresh.Success is null || fresh.Success <= last || fresh.Error != null)
                    throw new Exception("Automatic check failed with news scans paused. " + fresh.Error);
                await Check("background check completed without opening a dialog", "!popup.open && !releaseInfo.checking && !releaseInfo.error");
                Log("PASS automatic check at 24 hours with news scans paused");
            }
            finally
            {
                _config = _config with { Automatic = previous.Automatic };
                _store.SaveSettings(_config);
            }
        }
        foreach (var id in new[]{"feed","trend","tree","hardware","seo","reports","saved","alerts","sources","settings","review","notebook","discovery"})
        {
            Log(await Js($"(()=>{{try{{navigate('{id}');return true}}catch(e){{issues.push(e.stack);return false}}}})()"));
            await Shot(id);
        }
        await Js("openDiscovery('bridges')");
        await Shot("bridges");
        await Js("openDiscovery('events')");
        await Shot("events");
        await Js("openDiscovery('questions')");
        await Check("answer gap page", "!!$('.discovery-page')");
        await Js("openDiscovery('replay')");
        await Check("native historical ranking", "!!$('.disc-preview[data-done] .disc-stats')");
        await Shot("replay");
        await Js("openDiscovery('exclude')");
        await Check("native publisher impact", "!!$('.disc-preview[data-done] .disc-stats')");
        await Shot("impact");
        await Js("data.plus=false;render()");
        await Check("free edition explains Plus", "main.innerText.includes('SignalWatch Plus') && !$('.disc-preview')");
        await Js("data.plus=true;openNotebook('predictions');$('.nb-add').click()");
        await Check("prediction editor", "!!$('#nb-probability')");
        await Js("closeDialog();navigate('settings')");
        await Check("protection and registration controls", "!!$('.recovery-panel') && !!$('.registration-panel')");
        await Js("settings({reduceMotion:true});navigate('overview')");
        await Check("motion control","document.body.classList.contains('still') && $('.playback').disabled");
        await Js("window.dispatchEvent(new KeyboardEvent('keydown',{key:'F6'}))");
        await Check("keyboard jump to main", "document.activeElement===main");
        var accessible = await browser.CallDevToolsProtocolMethodAsync("Accessibility.getFullAXTree", "{}");
        if(!accessible.Contains("List locations and story counts") || !accessible.Contains("News feed"))
            throw new InvalidOperationException("Missing accessible control names.");
        Log("PASS map and news controls in browser accessibility tree");
        await Js("settings({reduceMotion:false});navigate('settings')");
        await Check("motion restored","!document.body.classList.contains('still')");
        await Js("send('share')");
        await Check("screen sharing hides personal data", "sharing && !$('.path') && !!$('.rev-curtain') && !document.body.innerText.includes(data.dbPath)");
        await Js("send('share')");
        await Check("workspace revealed", "!sharing && !!$('.path')");
        await Js("navigate('sources');feedDirectory()");
        await Check("complete built-in directory", $"popup.open && popup.querySelectorAll('.directory-line').length==={Feeds.Defaults.Count} && $('.directory-action button').disabled");
        await Shot("directory");
        await Js("let pickField=$('.directory-filters select');pickField.value='Hardware';pickField.onchange()");
        await Check("directory field filter","popup.querySelectorAll('.directory-line').length===directoryCache.filter(s=>s.group==='Hardware').length");
        await Js("closeDialog();let pubSearch=$('.source-filters input');pubSearch.value='CyberScoop';pubSearch.oninput()");
        await Check("sources search", "$('.source-table tbody')?.children.length===1");
        await Js("$('.fr-open').click()");
        await Check("feed review page and navigation", "state.page==='feedReview' && !!$('.fr-run') && !!$('.nav[data-page=feedReview]')");
        await Js("$('.fr-page').click()");
        await Check("custom publisher page dialog","popup.open && !!$('#fr-url')");
        await Js("$('#fr-url').value='javascript:alert(1)'; $('.fr-submit').click()");
        await Check("unsafe publisher page refused","popup.open && !!$('#fr-url')");
        await Js("closeDialog()");
        if (Environment.GetCommandLineArgs().Contains("--live") || Environment.GetCommandLineArgs().Contains("--discover-feeds"))
        {
            var originals=_store.Sources().Select(s=>s.Url).ToArray();
            await RunDiscoveryAsync();
            var reviewed=_store.Candidates();
            if (!_store.Sources().Select(s=>s.Url).SequenceEqual(originals))
                throw new Exception("Discovery changed subscriptions.");
            Log($"PASS discovery leaves subscriptions unchanged. {reviewed.Count(c=>c.Status=="ready")} ready of {reviewed.Length} candidates.");
            if (reviewed.Any(c=>c.Status=="ready"))
            {
                await Check("feed review inbox", "!!$('.fr-card .fr-preview') && !$('.fr-run').disabled");
                await Shot("feed-review");
                await Js("$('.fr-card .fr-preview').click()");
                await Check("text-only feed preview","popup.open && !!popup.querySelector('.fr-headlines') && !popup.querySelector('a,iframe,img,script')");
                await Js("popup.querySelector('.fr-approve').click()");
                await Check("approval asks before changing subscriptions","popup.open && !!$('.fr-confirm')");
                await Js("closeDialog()");
                // Exercise a failing source in the isolated test profile without contacting it.
                var sample=new Source("Example offline publisher","https://example.org/missing.xml",
                    reviewed.First(c=>c.Status=="ready").Group);
                _store.SaveSource(sample);
                try
                {
                    foreach(var hours in new[]{-48,-24,0})
                        _store.Ingest(new FetchResult(sample with {Checked=DateTimeOffset.UtcNow.AddHours(hours), Error="Publisher returned HTTP 410."},[]));
                    await RefreshAsync();
                    await Js("document.querySelector('[data-fr-tab=failures]').click()");
                    await Check("three failed checks flag a dead publisher", "main.innerText.includes('Likely dead') && !!$('.fr-replace')");
                    await Js("$('.fr-replace').click()");
                    await Check("replacement requires confirmation", "!!$('.fr-confirm') && !!$('.fr-previous') && !!$('.fr-new')");
                    await Js("closeDialog()");
                    if (!_store.Sources().Any(s=>s.Url==sample.Url && s.Enabled))
                        throw new Exception("Cancelled replacement affected the source.");
                }
                finally
                {
                    _store.RemoveSource(sample.Url);
                    await RefreshAsync();
                }
            }
        }
        await Js("document.querySelector('[data-fr-tab=failures]').click()");
        await Check("failure review tab", "document.querySelector('[data-fr-tab=failures]').getAttribute('aria-pressed')==='true'");
        await Js("document.querySelector('[data-fr-tab=inbox]').click();navigate('sources')");
        if (Environment.GetCommandLineArgs().Contains("--live"))
        {
            var lastScan = _config.LastRun;
            foreach (var selected in Feeds.Defaults.Take(2)) _store.RemoveSource(selected.Url);
            await RefreshAsync();
            await Js("feedDirectory()");
            await Check("missing feeds selected", "popup.open && $('.directory-action button')?.innerText.includes('Add all 2')");
            await Js("$('.directory-action button').click()");
            await Check("bulk import closes directory", "!popup.open");
            for (var i=0;i<350 && (_scanning || _refreshCount!=0);i++) await Task.Delay(100);
            var after = _store.Sources();
            if (_scanning || _config.LastRun!=lastScan || Feeds.Defaults.Take(2).Any(s=>!after.Any(t=>t.Url==s.Url && t.Checked!=null)))
                throw new Exception("New-source checks or scan schedule were incorrect.");
            Log("PASS directory checks newly added feeds without moving global schedule");
        }
        await Js("closeDialog();navigate('alerts');changeMute('data',false)");
        await Check("mute preview", "popup.innerText.includes('matching past alerts')");
        await Js("closeDialog();state.seo='social';navigate('seo')");
        await Shot("social");
        await Js("state.seo='answers';navigate('seo')");
        await Shot("answers");
        if (_report.Trends.Any())
        {
            await Js("state.seo='keywords';navigate('seo');$('.evidence-button').click()");
            await Check("keyword evidence includes linked stories", "popup.open && !!$('.evidence-story')");
            await Shot("evidence");
            await Js("closeDialog();state.seoTopic=data.result.trends[0].name;render()");
            await Check("topic pair totals use only matching stories", """
              (() => {
                const {list,profiles}=topicEvidence(state.seoTopic);
                return list.length>0 && list.every(t=>t.items.every(i=>has(i.terms,state.seoTopic)&&has(i.terms,t.name))
                  && t.items.length===data.week.filter(i=>has(i.terms,state.seoTopic)&&has(i.terms,t.name)).length)
                  && [...profiles.values()].every(p=>p.items.every(i=>i.story.profiles.includes(p.url)&&has(i.terms,state.seoTopic)));
              })()
              """);
            await Js("state.seoTopic='';state.seo='social';render()");
            if (await Js("!!$('.evidence-button')") == "true")
            {
                await Js("$('.evidence-button').click()");
                await Check("profile evidence", "popup.open && !!$('.evidence-story') && popup.innerText.includes('https://')");
                await Js("closeDialog()");
            }
        }
        await Js("reportOptions.kind='hardware';navigate('reports')");
        await Shot("hardware-report");
        await Js("""
            reportOptions.kind='custom';navigate('reports');editReportRow(0);
            ['Privacy wearables','Sample source · Review complete','Up to €12M','Illustrative ceiling'].forEach((v,i)=>popup.querySelectorAll('input')[i].value=v);
            popup.querySelector('.primary').click();
            """);
        await Check("custom report review and PNG", """
            reportDraft.rows.length===1 && reportDraft.rows[0].reviewed &&
            reportDraft.rows[0].metric==='Up to €12M' && !$('.report-layout .primary').disabled &&
            $('.poster').toDataURL('image/png').startsWith('data:image/png;base64,iVBOR')
            """);
        var preview = await Js("$('.poster').toDataURL('image/png').split(',')[1]");
        var pngBytes = Convert.FromBase64String(System.Text.Json.JsonSerializer.Deserialize<string>(preview)!);
        var exportPath = Path.Combine(_folder, "custom-ranking.png");
        Program.WriteExport(exportPath, output => output.Write(pngBytes));
        using (var exported = Image.FromFile(exportPath))
            if (exported.Width != 1700 || exported.Height != 976) throw new Exception("Unexpected report size.");
        Log("PASS exported custom PNG decodes at 1700 x 976");
        await Js("reportDraft.rows=[];reportOptions.kind='topics';navigate('reports')");
        if (_report.Items.Any())
        {
            await Js("reportOptions.kind='news';reportOptions.range='0';navigate('reports')");
            await Check("PNG encoding", "document.querySelector('.poster')?.toDataURL('image/png').startsWith('data:image/png;base64,iVBOR')");
            await Js("navigate('overview'); document.querySelector('.headline')?.click()");
            await Check("Article opens", "popup.open");
        }
        await Shot("article");
        await Js("closeDialog();navigate('overview')");
        Size = new Size(1200,760);
        await Shot("small");
        Size = new Size(1920,1080);
        await Shot("wide");
        await Js("navigate('tree');document.querySelector('.branch').click()");
        await Check("topic tree has branches", "document.querySelectorAll('.leaf').length>0");
        await Js("send('watch',{term:'Example test phrase',add:true})");
        await Check("watch term persisted", "data.config.watchTerms.includes('Example test phrase')");
        await Js("send('watch',{term:'Example test phrase',add:false})");
        await Check("watch term removed", "!data.config.watchTerms.includes('Example test phrase')");
        await Js("navigate('alerts');send('mute',{term:'Example mute',add:true})");
        await Check("mute persisted", "data.config.muted.includes('Example mute')");
        await Js("send('mute',{term:'Example mute',add:false})");
        await Check("mute cleared", "!data.config.muted.includes('Example mute')");
        await Js("send('snooze',{hours:1})");
        await Check("snooze while collecting", "Date.parse(data.config.snoozeUntil)>Date.now() && $('#snooze-state')?.dataset.paused==='true'");
        await Js("send('snooze',{hours:0})");
        await Check("resume notifications", "data.config.snoozeUntil===null && $('#snooze-state')?.dataset.paused==='false'");
        await Js("navigate('settings');settings({intervalHours:168})");
        await Check("weekly setting", "data.config.intervalHours===168");
        await Js("settings({intervalHours:1})");
        await Check("hourly setting", "data.config.intervalHours===1");
        await Js("settings({intervalHours:12});settings({updateChecks:false})");
        await Check("rapid preferences merge","data.config.intervalHours===12 && data.config.updateChecks===false");
        await Js("settings({intervalHours:24});settings({updateChecks:true})");
        await Check("daily interval","data.config.intervalHours===24 && data.config.updateChecks===true");
        await Js("settings({intervalHours:1})");
        await Check("hourly restored","data.config.intervalHours===1");
        if (_report.Items.Any())
        {
            await Js("navigate('feed');window.testUrl=data.result.items[0].story.url;send('save',{url:testUrl,value:1})");
            await Check("bookmark", "data.byUrl.get(testUrl).story.saved");
            await Js("send('seen',{url:testUrl,value:0})");
            await Check("mark as unread", "!data.byUrl.get(testUrl).story.seen");
            await Js("window.testLine=$('.story');showStory(testUrl)");
            await Check("read keeps current view", "data.byUrl.get(testUrl).story.seen && testLine=== $('.story') && testLine.classList.contains('seen')");
            await Js("closeDialog();navigate('feed',{view:'unread'})");
            await Check("unread filter excludes read story", "![...document.querySelectorAll('.story')].some(n=>n.storyUrl===testUrl)");
            await Js("send('vote',{url:testUrl,value:1})");
            await Check("vote", "data.byUrl.get(testUrl).story.vote===1");
            await Js("reviewTab='ratings';navigate('review')");
            await Check("learning audit and undo","main.innerText.includes('Clear matching') && main.innerText.includes('Undo')");
            await Js("navigate('feed')");
            await Js("send('save',{url:testUrl,value:0});send('vote',{url:testUrl,value:0})");
            await Check("feedback restored", "!data.byUrl.get(testUrl).story.saved && data.byUrl.get(testUrl).story.vote===0");
        }
        await Check("untrusted headline remains text", """
           (()=>{
             const fake={...data.result.items[0],story:{title:'<img src="about:blank">',publisher:'<script>',published:new Date().toISOString()},topics:[],score:3,reasons:[]};
             const list=storyTable([fake],1);
             return !list.querySelector('img,script') && list.textContent.includes('<img');
           })()
           """);
        var blocked = await Js("""
           (()=>{try{document.createElement('div').innerHTML='test';return false}catch{return true}})()
           """);
        Log("Trusted Types blocked HTML injection: "+blocked);
        await Js("""
           window.testFetch='pending';
           fetch('https://invalid.example/test').then(()=>window.testFetch='unexpected').catch(()=>window.testFetch='blocked');
           """);
        var original = browser.Source;
        browser.Navigate("https://invalid.example/test");
        await Task.Delay(350);
        Log("External request: " + await Js("window.testFetch"));
        Log("Navigation blocked: "+(browser.Source==original));
        Log("Errors: "+await Js("issues"));
        await Check("no dashboard errors", "issues.length===0");
        await Check("remote fetch blocked", "window.testFetch==='blocked'");
        if (browser.Source!=original || blocked!="true") throw new InvalidOperationException("Isolation check failed");
        Log("Done");
        Quit();
    }

    private void VerifyInputBoundaries(Action<string> log)
    {
        static void Reject(Action action)
        {
            try { action(); }
            catch (ArgumentException) { return; }
            throw new Exception("Unexpected input was accepted.");
        }
        Reject(() => ApplyPreferences(_config, System.Text.Json.JsonSerializer.SerializeToElement(new { lastRun = "2099" })));
        Reject(() => ApplyPreferences(_config, System.Text.Json.JsonSerializer.SerializeToElement(new { intervalHours = 0 })));
        Reject(() => ExportRows(System.Text.Json.JsonSerializer.SerializeToElement(new[] { new[] { "name" }, new[] { "a","b" } })));
        Reject(() => ExportRows(System.Text.Json.JsonSerializer.SerializeToElement(new[] { new string?[] { null } })));
        log("PASS protected preferences and invalid CSV rows refused");
        var csv = Path.Combine(_folder, "export-check.csv");
        Program.SaveCsv(csv, [["\ufeff=1", " \t+2", "＠sample", "a,\"b\"\ntext"]]);
        var lines = File.ReadAllLines(csv);
        if (lines.Length != 1 || lines[0] != "\"'\ufeff=1\",\"'  +2\",\"'＠sample\",\"a,\"\"b\"\" text\"")
            throw new Exception("Unexpected spreadsheet export.");
        try { Program.WriteExport(csv, _ => throw new IOException("Interrupted write")); }
        catch (IOException) { }
        if (!lines.SequenceEqual(File.ReadAllLines(csv))) throw new Exception("Incomplete export replaced a good file.");
        log("PASS spreadsheet escaping and interrupted export recovery");
    }
}
#endif
