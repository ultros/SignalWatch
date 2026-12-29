using System.Text;
using Microsoft.Data.Sqlite;

namespace SignalWatch;

public sealed partial class Store
{
    // Runs inside the existing schema transaction, on both new and upgraded archives.
    private static void CreateWorkspace(SqliteCommand cmd)
    {
        cmd.CommandText = """
            CREATE TABLE workspace_categories(
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL CHECK(length(name) BETWEEN 1 AND 60),
                name_key TEXT NOT NULL UNIQUE,
                color INTEGER NOT NULL CHECK(color BETWEEN 0 AND 7));
            CREATE TABLE workspace_terms(
                category_id INTEGER REFERENCES workspace_categories(id) ON DELETE CASCADE,
                term TEXT NOT NULL CHECK(length(term) BETWEEN 1 AND 120),
                term_key TEXT NOT NULL);
            CREATE UNIQUE INDEX workspace_term_key ON workspace_terms(coalesce(category_id,0),term_key);
            CREATE TABLE workspace_stories(
                category_id INTEGER NOT NULL REFERENCES workspace_categories(id) ON DELETE CASCADE,
                story_id INTEGER NOT NULL REFERENCES stories(id) ON DELETE CASCADE,
                membership INTEGER NOT NULL CHECK(membership IN (-1,1)),
                PRIMARY KEY(category_id,story_id));
            CREATE INDEX workspace_by_story ON workspace_stories(story_id,membership);
            PRAGMA user_version=2;
            """;
        cmd.ExecuteNonQuery();
    }

    public WorkspaceData Workspace()
    {
        using var db = Open();
        using var tx = db.BeginTransaction(deferred: true);
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        var categories = new Dictionary<int, (string Name, int Color, List<string> Keywords,
            List<string> Included, List<string> Excluded)>();
        var starred = new List<string>();
        cmd.CommandText = "SELECT id,name,color FROM workspace_categories ORDER BY name_key";
        using (var r = cmd.ExecuteReader())
        {
            while (r.Read()) categories.Add(r.GetInt32(0), (r.GetString(1),r.GetInt32(2),[],[],[]));
        }
        cmd.CommandText = "SELECT category_id,term FROM workspace_terms ORDER BY term_key";
        using (var r = cmd.ExecuteReader())
        {
            while (r.Read())
            {
                var terms = r.IsDBNull(0) ? starred : categories[r.GetInt32(0)].Keywords;
                terms.Add(r.GetString(1));
            }
        }
        cmd.CommandText = """
            SELECT m.category_id,s.url,m.membership FROM workspace_stories m
            JOIN stories s ON s.id=m.story_id ORDER BY m.category_id,m.story_id
            """;
        using (var r = cmd.ExecuteReader())
        {
            while (r.Read())
            {
                var category = categories[r.GetInt32(0)];
                var urls = r.GetInt32(2) == 1 ? category.Included : category.Excluded;
                urls.Add(r.GetString(1));
            }
        }
        tx.Commit();
        return new WorkspaceData(categories.Select(c => new UserCategory(c.Key,c.Value.Name,c.Value.Color,
            [.. c.Value.Keywords],[.. c.Value.Included],[.. c.Value.Excluded])).ToArray(), [.. starred]);
    }

    private static string WorkspaceLabel(string? value, int limit, string field)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0 || text.Length > limit || text.Any(char.IsControl))
            throw new ArgumentException($"Enter a {field} of 1 to {limit} characters.");
        return text.Normalize(NormalizationForm.FormC);
    }

    private static void RequireCategory(SqliteCommand cmd, int id)
    {
        cmd.CommandText = "SELECT 1 FROM workspace_categories WHERE id=$category";
        cmd.Parameters.AddWithValue("$category", id);
        if (id <= 0 || cmd.ExecuteScalar() == null)
            throw new InvalidOperationException("This category no longer exists.");
    }

    public int SaveCategory(int id, string name, int color)
    {
        name = WorkspaceLabel(name, 60, "category name");
        if (color is < 0 or > 7) throw new ArgumentException("Choose a category color.");
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = id == 0
            ? "INSERT INTO workspace_categories(name,name_key,color) VALUES($name,$key,$color) RETURNING id"
            : "UPDATE workspace_categories SET name=$name,name_key=$key,color=$color WHERE id=$id RETURNING id";
        if (id != 0) cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$name", name);
        // SQLite's built-in NOCASE only folds ASCII. Store a Unicode key separately from the display name.
        cmd.Parameters.AddWithValue("$key", name.ToUpperInvariant());
        cmd.Parameters.AddWithValue("$color", color);
        try
        {
            var saved = cmd.ExecuteScalar() ?? throw new InvalidOperationException("This category no longer exists.");
            return Convert.ToInt32(saved);
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067) // SQLITE_CONSTRAINT_UNIQUE
        {
            throw new ArgumentException("A category with that name already exists.", ex);
        }
    }

    public void DeleteCategory(int id)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM workspace_categories WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id);
        if (cmd.ExecuteNonQuery() == 0) throw new InvalidOperationException("This category no longer exists.");
    }

    // A null category marks a favorite keyword, independent of any category links.
    public void StarTerm(string term, bool add) => SetTerm(null, term, add);
    public void LinkKeyword(int id, string term, bool add) => SetTerm(id, term, add);

    private void SetTerm(int? id, string term, bool add)
    {
        term = WorkspaceLabel(term, 120, "keyword");
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        if (id.HasValue) RequireCategory(cmd, id.Value);
        else cmd.Parameters.AddWithValue("$category", DBNull.Value);
        cmd.Parameters.AddWithValue("$key", term.ToUpperInvariant());
        if (add) cmd.Parameters.AddWithValue("$term", term);
        cmd.CommandText = add
            ? "INSERT INTO workspace_terms(category_id,term,term_key) VALUES($category,$term,$key) ON CONFLICT DO NOTHING"
            : "DELETE FROM workspace_terms WHERE category_id IS $category AND term_key=$key";
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    // Positive values pin an article, negatives suppress an automatic keyword match. Zero restores matching.
    public void SetMembership(int id, string url, int value)
    {
        if (value is < -1 or > 1) throw new ArgumentException("Choose a valid category action.");
        if (string.IsNullOrEmpty(url) || url.Length > 4096 || url.Any(char.IsControl))
            throw new ArgumentException("Choose an available story.");
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        RequireCategory(cmd, id);
        cmd.Parameters.AddWithValue("$url", url);
        cmd.CommandText = "SELECT id FROM stories WHERE url=$url";
        var storyId = cmd.ExecuteScalar() ?? throw new InvalidOperationException("This story is no longer available.");
        cmd.Parameters.AddWithValue("$story", storyId);
        cmd.CommandText = value == 0
            ? "DELETE FROM workspace_stories WHERE category_id=$category AND story_id=$story"
            : """
                INSERT INTO workspace_stories(category_id,story_id,membership) VALUES($category,$story,$value)
                ON CONFLICT(category_id,story_id) DO UPDATE SET membership=excluded.membership
                """;
        if (value != 0) cmd.Parameters.AddWithValue("$value", value);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
}
