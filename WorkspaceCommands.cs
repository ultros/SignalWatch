using System.Text.Json;

namespace SignalWatch;

internal sealed partial class Dashboard
{
    // Workspace edits are separate from feed snapshots. A scan cannot roll back
    // a newer change to a user's folders or starred keywords.
    private void ChangeWorkspace(JsonElement request)
    {
        var token = request.GetProperty("token").GetInt32();
        var id = request.GetProperty("id").GetInt32();
        string Text(string key) => request.GetProperty(key).GetString()?.Trim()
            ?? throw new ArgumentException("A value is required.");
        try
        {
            switch (Text("action"))
            {
                case "category":
                    id = _store.SaveCategory(id, Text("name"), request.GetProperty("color").GetInt32());
                    break;
                case "delete":
                    _store.DeleteCategory(id);
                    break;
                case "link":
                    _store.LinkKeyword(id, Text("term"), request.GetProperty("add").GetBoolean());
                    break;
                case "star":
                    _store.StarTerm(Text("term"), request.GetProperty("add").GetBoolean());
                    break;
                case "member":
                    var url = Text("url");
                    if (url.Length > 4096 || !_report.Items.Any(i => i.Story.Url == url))
                        throw new ArgumentException("That story is no longer listed.");
                    _store.SetMembership(id, url, request.GetProperty("value").GetInt32());
                    break;
                default:
                    throw new ArgumentException("Unknown workspace action.");
            }
            Send(new { type = "workspace", token, id, library = _store.Workspace() });
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or KeyNotFoundException or Microsoft.Data.Sqlite.SqliteException)
        {
            Send(new { type = "workspace", token, error = error is Microsoft.Data.Sqlite.SqliteException
                ? "Could not save your change. Please try again." : error.Message });
        }
    }
}
