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
            using var file = File.Create(Path.Combine(_folder, id + ".png"));
            await browser.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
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
        await Shot("overview");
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
