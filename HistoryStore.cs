using Microsoft.Data.Sqlite;
using System.Text.RegularExpressions;

namespace SignalWatch;

public sealed partial class Store
{
    private static void CreateHistory(SqliteCommand cmd)
    {
        cmd.CommandText = """
            CREATE INDEX source_publications ON stories(source_url,published DESC,collected);
            CREATE TABLE revisions(
                story_id INTEGER NOT NULL REFERENCES stories(id) ON DELETE CASCADE, observed INTEGER NOT NULL,
                title TEXT NOT NULL, summary_br BLOB NOT NULL, published INTEGER NOT NULL, profiles TEXT NOT NULL,
                kind TEXT NOT NULL, reviewed INTEGER NOT NULL, PRIMARY KEY(story_id,observed));
            CREATE TABLE rating_times(story_id INTEGER PRIMARY KEY REFERENCES stories(id) ON DELETE CASCADE, rated_at INTEGER NOT NULL);
            PRAGMA user_version=3;
            """;
        cmd.ExecuteNonQuery();
    }

    // Each entry holds the version replaced at that instant. No present-day ratings
    // or reading habits are applied when calculating the historical baseline.
    private const string ReplaySql = """
        SELECT s.url, coalesce(v.title,s.title), coalesce(v.summary_br,s.summary_br), s.publisher,s.source_url,
            coalesce(v.published,s.published) effective, s.collected, '[]',0,0,0,NULL,NULL,NULL
        FROM stories s LEFT JOIN revisions v ON v.story_id=s.id AND v.observed=(
            SELECT min(observed) FROM revisions WHERE story_id=s.id AND observed>$at)
        WHERE s.collected<=$at AND coalesce(v.published,s.published)<=$at
        ORDER BY effective DESC,s.id DESC LIMIT $limit
        """;

    private static bool RecordRevision(SqliteConnection db, SqliteTransaction tx, Story story)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$url", story.Url);
        cmd.Parameters.AddWithValue("$source", story.SourceUrl);
        cmd.Parameters.AddWithValue("$at", story.Collected.UtcTicks);
        cmd.Parameters.AddWithValue("$title", story.Title);
        cmd.Parameters.AddWithValue("$summary", Compress(story.Summary));
        cmd.CommandText = """
            SELECT id FROM stories WHERE url=$url AND source_url=$source AND collected<$at
             AND (title<>$title OR (summary_br<>$summary AND $empty=0))
             AND NOT EXISTS(SELECT 1 FROM revisions WHERE story_id=stories.id AND observed>=$at)
            """;
        cmd.Parameters.AddWithValue("$empty", string.IsNullOrWhiteSpace(story.Summary));
        if (cmd.ExecuteScalar() is not long id) return false;
        var kind = Regex.Match(story.Title+" "+story.Summary, @"(?:^|[.:\s(])(?:\[)?(retraction|retracted|withdrawn|withdrawal|correction|corrected)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking).Groups[1].Value;
        cmd.Parameters.AddWithValue("$kind", kind == "" ? "Updated" :
            kind.StartsWith("correct", StringComparison.OrdinalIgnoreCase) ? "Correction" : "Withdrawal");
        cmd.Parameters.AddWithValue("$id", id);
        cmd.CommandText = """
            INSERT INTO revisions SELECT id,$at,title,summary_br,published,profiles,$kind,0 FROM stories WHERE id=$id;
            UPDATE stories SET title=$title,summary_br=CASE WHEN $empty THEN summary_br ELSE $summary END WHERE id=$id;
            """;
        cmd.ExecuteNonQuery();
        return true;
    }

    public record PriorStory(string Title, string Summary, DateTimeOffset ReplacedAt, string Kind);

    public IReadOnlyList<PriorStory> History(string url)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT title,summary_br,observed,kind FROM revisions WHERE story_id=(SELECT id FROM stories WHERE url=$url)
            ORDER BY observed DESC LIMIT 30
            """;
        cmd.Parameters.AddWithValue("$url",url);
        using var r = cmd.ExecuteReader();
        List<PriorStory> list=[];
        while(r.Read()) list.Add(new(r.GetString(0), Expand((byte[])r[1]), Utc(r.GetInt64(2)),r.GetString(3)));
        return list;
    }

    public void ReviewChange(string url, DateTimeOffset through)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE revisions SET reviewed=1 WHERE story_id=(SELECT id FROM stories WHERE url=$url) AND observed<=$at";
        cmd.Parameters.AddWithValue("$url", url);
        cmd.Parameters.AddWithValue("$at", through.UtcTicks);
        cmd.ExecuteNonQuery();
    }

    public void ClearRatings(IEnumerable<string> urls)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            DELETE FROM rating_times WHERE story_id=(SELECT id FROM stories WHERE url=$url);
            UPDATE stories SET vote=0 WHERE url=$url;
            """;
        var target=cmd.Parameters.Add("$url", SqliteType.Text);
        foreach (var url in urls.Distinct()) { target.Value=url; cmd.ExecuteNonQuery(); }
        tx.Commit();
    }
}
