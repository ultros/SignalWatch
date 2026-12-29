using System.Text.Json;

namespace SignalWatch;

internal sealed partial class Dashboard
{
    private sealed record PreviewRequest(int Token, string Kind, DateTimeOffset At, string? Publisher, string? Topic);

    // UI-thread queue. Dragging the replay slider may replace a waiting request,
    // but never starts an unbounded set of analyses or changes real rankings.
    private PreviewRequest? _pendingPreview;
    private int _previewing;

    private async Task PreviewAsync(JsonElement data)
    {
        if (_quitting || _restoring) return;
        var token = data.GetProperty("token").GetInt32();
        var kind = data.GetProperty("kind").GetString();
        var now = DateTimeOffset.UtcNow;
        var at = now;
        string? publisher = null, topic = null;
        if (kind == "replay")
        {
            var requested = DateTimeOffset.FromUnixTimeMilliseconds(data.GetProperty("cutoff").GetInt64());
            if (requested < DateTimeOffset.UnixEpoch || requested > now.AddDays(1))
                throw new ArgumentException("Choose a date from your history.");
            if (requested < at) at = requested;
            if (data.TryGetProperty("topic", out var t) && t.GetString() is { Length: > 0 } selected)
            {
                if (selected.Length > 120 || selected.Any(char.IsControl))
                    throw new ArgumentException("Choose a listed topic.");
                topic = selected;
            }
        }
        else if (kind == "exclude")
        {
            publisher = data.GetProperty("publisher").GetString();
            if (publisher is not { Length: > 0 and <= 80 } || publisher.Any(char.IsControl))
                throw new ArgumentException("Choose a listed publisher.");
        }
        else throw new ArgumentException("Unknown preview.");

        _pendingPreview = new(token, kind, at, publisher, topic);
        if (_previewing > 0) return;
        _previewing++;
        try
        {
            while (_pendingPreview is { } request && !_quitting && !_restoring)
            {
                _pendingPreview = null;
                var terms = _config.WatchTerms;
                try
                {
                    var json = await Task.Run(() => PreviewResult(request, terms), _shutdown.Token);
                    if (_pendingPreview == null && !_quitting) Post(json);
                }
                catch (OperationCanceledException) when (_quitting) { }
                catch (Exception)
                {
                    if (!_quitting && _pendingPreview == null)
                        Send(new { type = "preview", request.Token, error = "Could not read the local history. Try refreshing the preview." });
                }
            }
        }
        finally { _previewing--; }
    }

    private string PreviewResult(PreviewRequest request, string[] watchTerms)
    {
        static object Entry(Ranked item) => new
        {
            item.Score, item.Story.Url, item.Story.Title, item.Story.Publisher,
            item.Story.Published, item.Story.Collected, item.Story.Summary,
            terms = item.Terms.Take(6)
        };
        var at = request.At;
        if (request.Kind == "replay")
        {
            // No current watch list, votes, new revisions, favourites, or future stories.
            // Run phrase discovery on the complete available period before selecting a topic.
            var records = _store.StoriesAt(at)
                .Where(s => s.Published <= at && s.Collected <= at)
                .Select(s => s with { Vote = 0, Saved = false, Seen = false, Profiles = [] })
                .ToArray();
            var result = Intelligence.Analyze(records, [], at);
            var matches = result.Items.Where(i => request.Topic == null ||
                i.Terms.Contains(request.Topic, StringComparer.OrdinalIgnoreCase)).ToArray();
            var first = matches.OrderBy(i => i.Story.Collected).ThenBy(i => i.Story.Published)
                .DistinctBy(i => i.Story.Publisher, StringComparer.OrdinalIgnoreCase).Take(6).Select(Entry);
            return JsonSerializer.Serialize(new
            {
                type = "preview", request.Token, request.Kind, at, request.Topic, total = records.Length,
                count = matches.Length, publishers = matches.Select(i => i.Story.Publisher).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                rows = matches.Take(30).Select(Entry), first,
                trends = result.Trends.Where(t => request.Topic == null || t.Name.Equals(request.Topic, StringComparison.OrdinalIgnoreCase)).Take(10)
            }, Json);
        }

        var all = _store.Stories();
        var kept = all.Where(s => !s.Publisher.Equals(request.Publisher, StringComparison.OrdinalIgnoreCase)).ToArray();
        var baseline = Intelligence.Analyze(all, watchTerms, at);
        var trial = Intelligence.Analyze(kept, watchTerms, at);
        var before = baseline.Items.Select((i, j) => (i.Story.Url, position: j + 1, i.Score))
            .ToDictionary(p => p.Url, StringComparer.Ordinal);
        var changes = trial.Trends.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var impact = baseline.Trends.Select(t =>
        {
            var next = changes.GetValueOrDefault(t.Name);
            return new
            {
                t.Name, t.Recent, after = next?.Recent ?? 0, t.Score, afterScore = next?.Score ?? 0,
                t.Emerging, rising = next?.Emerging == true
            };
        }).Where(t => t.Recent != t.after || t.Score != t.afterScore || t.Emerging != t.rising)
          .OrderByDescending(t => t.Emerging && !t.rising).ThenByDescending(t => t.Recent - t.after).ToArray();
        return JsonSerializer.Serialize(new
        {
            type = "preview", request.Token, request.Kind, at, request.Publisher, total = all.Count,
            removed = all.Count - kept.Length, changed = impact.Length, lost = impact.Count(t => t.Emerging && !t.rising),
            impact = impact.Take(50),
            rows = trial.Items.Take(30).Select((i, j) => new
            {
                i.Story.Url, i.Story.Title, i.Story.Publisher, i.Story.Published, i.Score,
                rank = j + 1, previous = before[i.Story.Url].position, previousScore = before[i.Story.Url].Score
            })
        }, Json);
    }
}
