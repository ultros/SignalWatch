namespace SignalWatch;

public record Source(string Name, string Url, string Group, bool Enabled = true,
    string? ETag = null, DateTimeOffset? Modified = null, DateTimeOffset? Checked = null,
    string? Error = null, int Count = 0, DateTimeOffset? LatestStory = null,
    DateTimeOffset? LastArrival = null, int QuietDays = 7);
public record Story(string Url, string Title, string Summary, string Publisher, string SourceUrl,
    DateTimeOffset Published, DateTimeOffset Collected, string[] Profiles,
    int Vote = 0, bool Saved = false, bool Seen = false,
    DateTimeOffset? RatedAt = null, string? Revision = null, DateTimeOffset? ChangedAt = null);
public record FetchResult(Source Source, IReadOnlyList<Story> Stories);
public record FeedCandidate(string Url, string Origin, string Name, string Group, int Quality, int Entries,
    DateTimeOffset? Latest, string Status, string Reason, string[] Headlines, DateTimeOffset Checked, string[] Fingerprints);
public record FeedFailure(string Url, int Failures, DateTimeOffset Since, DateTimeOffset Last, string Error);
public record Topic(string Name, string Group, string[] Keywords);
public record Ranked(Story Story, int Score, string[] Topics, string[] Terms, string[] Reasons, bool Urgent);
public record Trend(string Name, int Recent, int Previous, int Publishers, int Score, bool Emerging);
public record Report(IReadOnlyList<Ranked> Items, IReadOnlyList<Trend> Trends);
public record Notice(string Url, string Title, string Topic, DateTimeOffset Time, int Score);
public record UserCategory(int Id, string Name, int Color, string[] Keywords, string[] Included, string[] Excluded);
public record WorkspaceData(UserCategory[] Categories, string[] StarredTerms);

public record UpdateHistory(DateTimeOffset? Attempt = null, DateTimeOffset? Success = null,
    Version? Latest = null, string? Error = null, Version? Announced = null);

public record Preferences
{
    public int IntervalHours { get; init; } = 1;
    public bool Automatic { get; init; } = true;
    public bool DiscoverFeeds { get; init; } = true;
    public DateTimeOffset? LastDiscovery { get; init; }
    public int DiscoveryCursor { get; init; }
    public bool UpdateChecks { get; init; } = true;
    public UpdateHistory Updates { get; init; } = new();
    public bool Notifications { get; init; } = true;
    public DateTimeOffset? SnoozeUntil { get; init; }
    public int AlertThreshold { get; init; } = 70;
    public int CooldownHours { get; init; } = 12;
    public bool Topmost { get; init; }
    public bool CloseToTray { get; init; } = true;
    public bool StartMinimized { get; init; }
    public bool FullScreen { get; init; } = true;
    public bool HasDisplayPreference { get; init; }
    public bool AutoStart { get; init; }
    public string[] Muted { get; init; } = [];
    public Dictionary<string, DateTimeOffset> MuteExpiry { get; init; } = new();
    public NotebookEntry[] Notebook { get; init; } = [];
    public bool ReduceMotion { get; init; }
    public int ScalePercent { get; init; } = 100;
    public string[] WatchTerms { get; init; } = [];
    public DateTimeOffset? LastRun { get; init; }
    public DateTimeOffset? AlertsRead { get; init; }
}
