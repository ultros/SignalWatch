using System.Text.Json;
namespace SignalWatch;

internal sealed partial class Dashboard
{
    private bool _historyBusy;
    private async Task MutePreviewAsync(string term)
    {
        if (_historyBusy) return;
        _historyBusy = true;
        try
        {
            var since = DateTimeOffset.UtcNow.AddDays(-30);
            var report = _report;
            var notices = _store.Notices().Where(n=>n.Time>=since).ToList();
            var matches = await Task.Run(()=>report.Items.Where(i=>i.Story.Published>=since &&
                Monitoring.IsMuted(i,[term])).Select(i=>i.Story.Url).ToHashSet());
            var affected = notices.Where(n=>matches.Contains(n.Url) || string.Equals(n.Topic,term,StringComparison.OrdinalIgnoreCase)).ToList();
            Send(new {type="mutePreview",term,count=matches.Count,alerts=affected.Count,
                examples=affected.Take(4).Select(n=>n.Title),sample=report.Items.Where(i=>matches.Contains(i.Story.Url)).Take(3).Select(i=>i.Story.Title)});
        }
        finally { _historyBusy=false; }
    }

    private async Task HistoryCommandAsync(JsonElement data,string op)
    {
        if (op=="clearRatings")
        {
            var urls=data.GetProperty("urls");
            if(urls.GetArrayLength() is <1 or >50000) return;
            var rated=_report.Items.Where(i=>i.Story.Vote!=0).Select(i=>i.Story.Url).ToHashSet();
            var selected=urls.EnumerateArray().Select(v=>v.GetString()??"").Where(rated.Contains).Distinct().ToList();
            if (selected.Count==0) return;
            _store.ClearRatings(selected);
            Toast($"Cleared {selected.Count} ratings.");
            await RefreshAsync();
            return;
        }
        var url=data.GetProperty("url").GetString();
        var current=_report.Items.FirstOrDefault(i=>i.Story.Url==url)?.Story;
        if(current==null) return;
        if(op=="revisions")
            Send(new {type="history", url, versions=_store.History(current.Url)});
        else if(current.ChangedAt is {} changed && data.GetProperty("through").GetDateTimeOffset()==changed)
        {
            _store.ReviewChange(current.Url,changed);
            await RefreshAsync();
        }
    }
}
