#if DEBUG
using System.Text.Json;
namespace SignalWatch;

internal sealed partial class Dashboard
{
    private async Task VerifyWorkspaceAsync(Func<string,Task<string>> js,Func<string,string,Task> check,Func<string,Task> shot)
    {
        if (_report.Items.Count < 2) throw new InvalidOperationException("Workspace checks need two or more verification stories.");
        await js("document.querySelector('[data-page=library]').click()");
        await check("workspace opens from dashboard", "state.page==='library' && !!$('.library-rail')");
        await shot("collections");
        await js("navigate('overview')");
        async Task RightClick(string selector)
        {
            var target = JsonSerializer.Serialize(selector);
            var point = JsonSerializer.Deserialize<double[]>(await js($"(()=>{{const r=document.querySelector({target}).getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]}})()"))!;
            foreach (var type in new[]{"mousePressed","mouseReleased"})
                await _view.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new {
                    type, x = point[0], y = point[1], button = "right", clickCount = 1, buttons = type=="mousePressed" ? 2 : 0
                }));
        }
        await js("""
          window.pickAction=name=>{
           const node=[...document.querySelectorAll('.context-item')].find(b=>b.innerText===name);
           if(!node)throw new Error('Expected '+name);
           node.click();
          };
          window.keyMenu=n=>n.dispatchEvent(new KeyboardEvent('keydown',{key:'F10',shiftKey:true,bubbles:true,cancelable:true}));
          window.testItem=data.result.items[0];window.testUrl=testItem.story.url;
          window.testName='Research '+Date.now().toString().slice(-7);
          window.keepSaved=testItem.story.saved;
          window.termName=document.querySelector('.trend-item .clip')?.textContent||testItem.story.publisher;
          window.keepTerm=has(library.starredTerms,termName);
          """);
        await RightClick(".headline");
        await check("real right-click opens story actions","contextVisible() && $('.context-menu').innerText.includes('Add to category')");
        await shot("story-menu");
        if(await js("keepSaved")=="false")
        {
            await js("pickAction('Add to favorites')");
            await check("right-click favorites persist", "data.byUrl.get(testUrl).story.saved");
            await RightClick(".headline");
        }
        await js("pickAction('Add to category');pickAction('New user category…')");
        await check("create from story", "popup.open && !!$('#category-name')");
        await js("$('#category-name').value=testName;document.querySelectorAll('.swatch')[2].click();$('.save-category').click()");
        await check("story in category", "library.categories.some(c=>c.name===testName&&c.color===2&&c.included.includes(testUrl))");
        await js("window.cid=library.categories.find(c=>c.name===testName).id;keyMenu($('.headline'))");
        await check("Shift F10 on a story", "contextVisible()");
        await js("window.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))");
        await check("Esc keeps full screen","!contextVisible() && mode===2");
        await js("openSection(cid);$('.category-actions').click();pickAction('Rename or change color…');$('#category-name').value='Technology radar';$('.save-category').click()");
        await check("rename category","currentCategory()?.name==='Technology radar' && !popup.open");
        await js("navigate('overview')");
        if(await js("!!$('.trend-item')")=="true")
        {
            await RightClick(".trend-item");
            await check("topic right-click", "contextVisible() && $('.context-menu').innerText.includes('Link keyword to category')");
            if(await js("keepTerm")=="false")
            {
                await js("pickAction('Add to favorite keywords')");
                await check("favorite keyword persisted","has(library.starredTerms,termName)");
                await RightClick(".trend-item");
            }
            await js("pickAction('Link keyword to category');pickAction('Technology radar')");
        }
        else await js("linkTerm(groupById(cid),termName)");
        await check("keyword brings in existing stories","categoryIndex.get(cid).matches.size>0 && groupById(cid).keywords.includes(termName)");
        await js("openSection(cid);$('.link-keyword').click();$('#rule-input').value='Cybersecurity';$('.save-keyword').click()");
        await check("add custom keyword","currentCategory().keywords.includes('Cybersecurity')");
        await js("$('#toast').classList.remove('visible')");
        await shot("workspace");
        Size = new Size(960,580);
        await shot("small-workspace");
        await check("workspace fits compact screen","main.scrollWidth<=main.clientWidth && $('.library-results').scrollWidth<=$('.library-results').clientWidth");
        Size = new Size(1600,960);
        await js("window.autoItem=workspaceItems().find(i=>i.story.url!==testUrl);window.autoUrl=autoItem?.story.url");
        if(await js("!!autoItem")=="true")
        {
            await js("openSection(cid);const button=[...document.querySelectorAll('.library-headline')].find(b=>b.innerText===autoItem.story.title);keyMenu(button);pickAction('Hide from this category')");
            await check("exclude automatic match","categoryIndex.get(cid).excluded.has(autoUrl) && !workspaceItems().some(i=>i.story.url===autoUrl)");
            await js("libraryState.filter='hidden';render();$('.library-story .slim').click()");
            await check("restore excluded story","!categoryIndex.get(cid).excluded.has(autoUrl)");
        }
        await js("openSection(cid);$('.category-actions').click();pickAction('Create Top 5 report')");
        await check("category report uses only collection stories","state.page==='reports' && reportRows().length>0 && reportRows().every(r=>categoryContains(groupById(cid),r.item.story.url))");
        await js("openSection(cid);$('.library-tools .story-options').click()");
        await check("visible overflow actions", "contextVisible()");
        await shot("workspace-menu");
        await js("hideContext();showStory(testUrl)");
        await Task.Delay(450);
        await js("""
          const article=document.querySelector('.drawer h1');
          const area=document.createRange();
          area.setStart(article.firstChild,0);
          area.setEnd(article.firstChild,Math.min(35,article.firstChild.length));
          getSelection().removeAllRanges();
          getSelection().addRange(area);
          keyMenu(article);
          """);
        await check("selected phrase can be linked", "contextVisible() && $('.context-menu').innerText.includes('Copy selection') && $('.context-menu').innerText.includes('Link “')");
        await js("hideContext();getSelection().removeAllRanges()");
        await js("$('.drawer .story-options').click()");
        await check("menu in article drawer","popup.open && contextVisible() && !!popup.querySelector('.context-menu')");
        await js("hideContext();closeDialog();navigate('tree');$('.branch').click();keyMenu($('.leaf-key'))");
        await check("keyword actions in tree","contextVisible() && $('.context-menu').innerText.includes('Link keyword')");
        await js("hideContext();navigate('sources');keyMenu($('.source-name button'))");
        await check("source actions","contextVisible() && $('.context-menu').innerText.includes('Copy feed address')");
        await js("hideContext();navigate('reports');keyMenu($('.report-links button'))");
        await check("report source actions","contextVisible()");
        await js("hideContext();navigate('seo');keyMenu($('.data-grid tbody tr'))");
        await check("SEO row actions","contextVisible()");
        await js("hideContext();openSection(cid);$('.linked-term button').click()");
        await check("unlink keyword","currentCategory().keywords.length===1");
        await js("""
          editCategory(currentCategory());$('#category-name').value='<img src=x onerror=alert(1)>';$('.save-category').click()
          """);
        await check("category name remains plain text","$('.collection-header h1').innerText.startsWith('<img') && !document.querySelector('img')");
        await js("$('.category-actions').click();pickAction('Delete category…');$('.delete-category').click()");
        await check("delete leaves favorites","!groupById(cid) && data.byUrl.get(testUrl).story.saved");
        await js("if(!keepTerm)starKeyword(termName,false);if(!keepSaved)send('save',{url:testUrl,value:0})");
        await check("favorite cleanup","data.byUrl.get(testUrl).story.saved===keepSaved && has(library.starredTerms,termName)===keepTerm");
    }
}
#endif
