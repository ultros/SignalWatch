using System.Text;
using SignalWatch;

int count = 0;
void Check(bool passed, string name)
{
    if (!passed) throw new InvalidOperationException($"Failed: {name}");
    count++;
}

string Release(string version) => $$"""
    {
      "tag_name": "v{{version}}",
      "html_url": "https://github.com/ultros/SignalWatch/releases/tag/v{{version}}",
      "draft": false, "prerelease": false, "published_at": "2026-10-10T12:12:12Z",
      "assets": [
        {"name":"checksums.txt","state":"uploaded","size":103},
        {
          "name":"SignalWatch-{{version}}-win-x64-Setup.exe",
          "state":"uploaded", "size":37544186,
          "browser_download_url":"https://github.com/ultros/SignalWatch/releases/download/v{{version}}/SignalWatch-{{version}}-win-x64-Setup.exe"
        }
      ]
    }
    """;
Version Parse(string body) => ReleaseCheck.Parse(Encoding.UTF8.GetBytes(body));
void Reject(string body, string name)
{
    try { Parse(body); }
    catch (InvalidDataException) { count++; return; }
    throw new InvalidOperationException($"Accepted {name}");
}

var stable = Release("1.10.0");
Check(ReleaseCheck.Installed == new Version(1,9,0), "assembly revision ignored");
Check(Parse(stable) == new Version(1,10,0), "published release");
Check(Parse(stable) > ReleaseCheck.Installed, "numeric minor comparison");
Check(Parse(Release("1.9.0")) == ReleaseCheck.Installed, "same version");
Check(Parse(Release("1.8.99")) < ReleaseCheck.Installed, "previous version");
foreach (var version in new[]{"", "1", "1.9", "1.9.0.0", "1.02.3", "1.2.3-rc1", "+1.0.0", " 1.2.3", "1.2.3+meta", "1.2.3/other"})
    Reject(Release(version), $"noncanonical tag v{version}");
Reject(stable.Replace("v1.10.0", "V1.10.0"), "invalid prefix");
Reject(stable.Replace("\"draft\": false", "\"draft\": true"), "draft");
Reject(stable.Replace("\"prerelease\": false", "\"prerelease\": true"), "prerelease");
Reject(stable.Replace("\"prerelease\": false,", ""), "missing prerelease flag");
Reject(stable.Replace("published_at", "created_at"), "unpublished release");
Reject(stable.Replace("2026-10-10T12:12:12Z", "never"), "invalid timestamp");
Reject(stable.Replace("ultros", "another-owner"), "unrelated repository");
Reject(stable.Replace("/download/", "/external/"), "unexpected download path");
Reject(stable.Replace("Setup.exe", "Setup.cmd"), "wrong asset");
Reject(stable.Replace("37544186", "0"), "empty installer");
Reject(stable.Replace("uploaded", "starter"), "incomplete upload");
Reject(stable.Replace("\"draft\": false", "\"draft\": true, \"draft\": false"), "duplicate fields");
Reject("no json", "malformed response");
Reject("null", "missing metadata");
Reject(stable + new string(' ', 256*1024), "oversized response");

var now = DateTimeOffset.Parse("2026-11-01T20:00:00Z");
Check(ReleaseCheck.Due(true, null, now), "first launch");
Check(!ReleaseCheck.Due(false, null, now), "disabled first launch");
Check(!ReleaseCheck.Due(false, now.AddDays(-2), now), "disabled old attempt");
Check(!ReleaseCheck.Due(true, now.AddHours(-24).AddSeconds(1), now), "early check");
Check(ReleaseCheck.Due(true, now.AddDays(-1).ToOffset(TimeSpan.FromHours(-7)), now), "24 hours elapsed");
Check(ReleaseCheck.Due(true, now.AddDays(-2), now), "overdue");
Check(!ReleaseCheck.Due(true, now.AddHours(1), now), "future timestamp");
try
{
    await ReleaseCheck.LatestAsync(new CancellationToken(true));
    throw new InvalidOperationException("Cancellation ignored");
}
catch (OperationCanceledException) { count++; }
Console.WriteLine($"{count} update checks passed.");
if (args.Contains("--live"))
    Console.WriteLine($"Latest stable GitHub release with a Windows installer: v{await ReleaseCheck.LatestAsync(CancellationToken.None)}");
