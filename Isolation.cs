using Microsoft.Web.WebView2.Core;

namespace SignalWatch;

internal sealed partial class Dashboard
{
    // The dashboard has no server, writable asset directory, browser navigation or network dependency.
    // The C# collector is the only component that requests data from publishers.
    private static void IsolateDashboard(CoreWebView2 web, CoreWebView2Environment environment)
    {
        const string policy = "default-src 'none'; base-uri 'none'; object-src 'none'; form-action 'none'; " +
            "frame-ancestors 'none'; frame-src 'none'; worker-src 'none'; script-src 'self'; " +
            "script-src-attr 'none'; style-src 'self'; connect-src 'self'; " +
            "require-trusted-types-for 'script'; trusted-types 'none'";
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["index.html"] = "text/html", ["dashboard.css"] = "text/css",
            ["locations.js"] = "text/javascript", ["ui.js"] = "text/javascript",
            ["charts.js"] = "text/javascript", ["pages.js"] = "text/javascript", ["seo.js"] = "text/javascript",
            ["app.js"] = "text/javascript", ["earth.json"] = "application/json",
            ["relief.bin"] = "application/octet-stream", ["map.js"] = "text/javascript",
            ["console.js"] = "text/javascript", ["console.css"] = "text/css",
            ["actions.js"] = "text/javascript", ["category-match.js"] = "text/javascript",
            ["workspace.js"] = "text/javascript", ["workspace.css"] = "text/css",
            ["context.js"] = "text/javascript", ["context.css"] = "text/css",
            ["reports.js"] = "text/javascript", ["menu.js"] = "text/javascript",
            ["discovery.js"] = "text/javascript", ["discovery.css"] = "text/css",
            ["notebook.js"] = "text/javascript", ["notebook.css"] = "text/css",
            ["feed-review.js"] = "text/javascript", ["feed-review.css"] = "text/css",
            ["protection.js"] = "text/javascript", ["review.js"] = "text/javascript",
            ["review.css"] = "text/css", ["feed-directory.json"] = "application/json"
        };
        web.Settings.AreDefaultScriptDialogsEnabled = false;
        web.Settings.IsPasswordAutosaveEnabled = false;
        web.Settings.IsGeneralAutofillEnabled = false;
        web.FrameNavigationStarting += (_, e) => e.Cancel = true;
        web.DownloadStarting += (_, e) => e.Cancel = true;
        web.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
            CoreWebView2WebResourceRequestSourceKinds.All);
        web.WebResourceRequested += (_, e) =>
        {
            var request = e.Request;
            var file = request.Uri.StartsWith(Origin, StringComparison.Ordinal) ? request.Uri[Origin.Length..] : "";
            if (request.Method != "GET" || !files.TryGetValue(file, out var contentType)
                || typeof(Dashboard).Assembly.GetManifestResourceStream("UI." + file) is not { } stream)
            {
                e.Response = environment.CreateWebResourceResponse(null, 403, "Blocked", "Cache-Control: no-store");
                return;
            }
            e.Response = environment.CreateWebResourceResponse(stream, 200, "OK",
                $"Content-Type: {contentType}; charset=utf-8\r\nCache-Control: no-store\r\n" +
                $"Content-Security-Policy: {policy}\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer");
        };
    }
}
