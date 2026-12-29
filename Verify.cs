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
        var seeded = _store.Sources().Select(s => s.Url).ToHashSet();
        foreach (var source in Feeds.Defaults.Where(s=>!seeded.Contains(s.Url))) _store.SaveSource(source);
        if (!_report.Items.Any() || Environment.GetCommandLineArgs().Contains("--live"))
            await ScanAsync();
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
        await Check("Esc exits map only","!state.mapOnly && mode===2 && document.querySelectorAll('.launch').length===10");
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
        foreach (var id in new[]{"feed","trend","tree","hardware","seo","reports","saved","alerts","sources","settings"})
        {
            Log(await Js($"(()=>{{try{{navigate('{id}');return true}}catch(e){{issues.push(e.stack);return false}}}})()"));
            await Shot(id);
        }
        await Js("state.seo='social';navigate('seo')");
        await Shot("social");
        await Js("state.seo='answers';navigate('seo')");
        await Shot("answers");
        await Js("reportOptions.kind='hardware';navigate('reports')");
        await Shot("hardware-report");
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
        await Js("navigate('settings');settings({intervalHours:168})");
        await Check("weekly setting", "data.config.intervalHours===168");
        await Js("settings({intervalHours:1})");
        await Check("hourly setting", "data.config.intervalHours===1");
        if (_report.Items.Any())
        {
            await Js("navigate('feed');window.testUrl=data.result.items[0].story.url;send('save',{url:testUrl,value:1})");
            await Check("bookmark", "data.byUrl.get(testUrl).story.saved");
            await Js("send('vote',{url:testUrl,value:1})");
            await Check("vote", "data.byUrl.get(testUrl).story.vote===1");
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
}
#endif
