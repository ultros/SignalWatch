using System.Net;
using System.Text.Json;

namespace SignalWatch;

internal static class ReleaseCheck
{
    private const string Endpoint = "https://api.github.com/repos/ultros/SignalWatch/releases/latest";
    private const string Releases = "https://github.com/ultros/SignalWatch/releases";
    private const int MaxBytes = 256 * 1024;
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(15),
        MaxResponseContentBufferSize = MaxBytes
    };

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        AllowDuplicateProperties = false,
        MaxDepth = 16
    };
    private sealed record Release(string? TagName, string? HtmlUrl, bool? Draft, bool? Prerelease,
        DateTimeOffset? PublishedAt, Asset?[]? Assets);
    private sealed record Asset(string? Name, string? State, long Size, string? BrowserDownloadUrl);

    internal static Version Installed { get; } = ReadInstalled();

    private static Version ReadInstalled()
    {
        var version = typeof(ReleaseCheck).Assembly.GetName().Version!;
        // A four-part assembly version must compare equal to a three-part release tag.
        return new Version(version.Major, version.Minor, Math.Max(0, version.Build));
    }

    internal static bool Due(bool enabled, DateTimeOffset? lastAttempt, DateTimeOffset now) =>
        enabled && (lastAttempt is null || now - lastAttempt.Value >= TimeSpan.FromHours(24));

    internal static async Task<Version> LatestAsync(CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint);
        request.Headers.UserAgent.ParseAdd($"SignalWatch/{Installed}");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        try
        {
            // ResponseContentRead keeps the time and size limits active through the entire body.
            using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseContentRead,
                token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                throw new InvalidDataException("GitHub limited this update check. Try again later.");
            if (response.StatusCode != HttpStatusCode.OK)
                throw new InvalidDataException($"GitHub could not provide a release (HTTP {(int)response.StatusCode}). Try again later.");
            var body = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            return Parse(body);
        }
        catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("GitHub took too long to respond. Try again later.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new HttpRequestException("Could not retrieve update information from GitHub. Check your connection and try again.", ex);
        }
    }

    internal static Version Parse(ReadOnlySpan<byte> body)
    {
        const string invalid = "GitHub did not return a valid, published SignalWatch release.";
        if (body.Length > MaxBytes) throw new InvalidDataException(invalid);
        Release? release;
        try { release = JsonSerializer.Deserialize<Release>(body, Json); }
        catch (JsonException ex) { throw new InvalidDataException(invalid, ex); }

        if (release is not { Draft: false, Prerelease: false, PublishedAt: not null, TagName: { Length: > 1 } tag }
            || !Version.TryParse(tag.AsSpan(1), out var version)
            || version.Build < 0 || version.Revision != -1 || tag != $"v{version}"
            || release.HtmlUrl != $"{Releases}/tag/{tag}")
            throw new InvalidDataException(invalid);

        // Treat URLs as metadata only. Never follow a link from a response or run a download.
        string name = $"SignalWatch-{version}-win-x64-Setup.exe";
        if (release.Assets?.Any(a => a is { State: "uploaded", Size: > 0 } && a.Name == name &&
            a.BrowserDownloadUrl == $"{Releases}/download/{tag}/{name}") != true)
            throw new InvalidDataException("A matching Windows installer is not available yet. Try again later.");
        return version;
    }
}
