using System.Text.Json;
namespace SignalWatch;

internal sealed partial class Dashboard
{
    private async Task ReceiveAsync(JsonElement data)
    {
        string Read(string key, int max = 4096)
        {
            var value = (data.GetProperty(key).GetString() ?? "").Trim();
            if (value.Length == 0 || value.Length > max || value.Any(char.IsControl))
                throw new ArgumentException($"Enter a valid {key} (up to {max} characters).");
            return value;
        }
        var op = Read("op", 32);
        if (!_ready && op != "ready") return;
        if (_sharing && op is not ("share" or "min" or "close" or "full" or "quit" or "max")) return;
        switch (op)
        {
            case "ready":
                if (_ready) return;
                _ready = true;
                if (Opacity == 0) Hide();
                SendProtection();
                SendRegistration();
                await CheckEditionAsync();
                if (!_verify) _view.ZoomFactor = _config.ScalePercent / 100d;
                Send(new { type = "workspace", library = _store.Workspace() });
                await RefreshAsync();
                SendUpdateState();
                _clock.Start();
                Tick();
#if DEBUG
                if (_verify && _soaking) await RunSoakAsync();
                else if (_verify) await VerifyAsync();
#endif
                break;
            case "scan": await ScanAsync(); break;
            case "feedReview": await FeedReviewCommandAsync(data, Read("action",32)); break;
            case "share": SetSharing(!_sharing); break;
            case "registration": await RegisterAsync(Read("action",32)); break;
            case "storeStartup": await StoreStartupAsync(); break;
            case "license": await CheckEditionAsync(); await RefreshAsync(); break;
            case "preview": if (Plus) await PreviewAsync(data); break;
            case "notebook": ChangeNotebook(data); break;
            case "protection": await ProtectionAsync(Read("action",32)); break;
            case "mutePreview": await MutePreviewAsync(Read("term",120)); break;
            case "revisions": case "reviewChange": case "clearRatings": await HistoryCommandAsync(data,op); break;
            case "scanOne": await ScanAsync(Read("url")); break;
            case "snooze": Snooze(data.GetProperty("hours").GetInt32()); break;
            case "restore": await RestoreAsync(); break;
            case "library": ChangeWorkspace(data); break;
            case "copyText":
                var plain = data.GetProperty("text").GetString();
                if (!string.IsNullOrEmpty(plain) && plain.Length <= 65536 && !plain.Contains('\0'))
                {
                    Clipboard.SetText(plain);
                    Toast("Copied to the clipboard.");
                }
                break;
            case "checkUpdates": await CheckUpdatesAsync(manual: true); break;
            case "projectLink": OpenProjectLink(Read("page")); break;
            case "accessMenu": OpenMenu(Read("key", 1)); break;
            case "toggleMenu": OpenMenu("f"); break;
            case "monitor":
                var step = data.TryGetProperty("direction", out var direction) ? direction.GetInt32() : 1;
                if (step is -1 or 1) MoveToMonitor(step);
                break;
            case "min": Hide(); break;
            case "max": SetMode(_mode == 1 ? 0 : 1); break;
            case "full": SetMode(_mode == 2 ? _beforeFullscreen : 2); break;
            case "close": Close(); break;
            case "quit": Quit(); break;
            case "readAlerts": Persist(_config with { AlertsRead = DateTimeOffset.UtcNow }); break;
            case "test": if (!_verify) Balloon("Test notification", "Critical stories will appear here. Click to open alerts."); break;
            case "settings":
                Persist(ApplyPreferences(_config, data.GetProperty("config")));
                break;
            case "watch":
            case "mute":
                var term = Read("term", 120);
                if (!term.Any(char.IsLetterOrDigit)) throw new ArgumentException("Include a word or number.");
                var terms = (op == "mute" ? _config.Muted : _config.WatchTerms).ToList();
                var index = terms.FindIndex(s => string.Equals(term, s, StringComparison.OrdinalIgnoreCase));
                var add = data.GetProperty("add").GetBoolean();
                if (index >= 0 && !add) terms.RemoveAt(index);
                else if (index < 0 && add) terms.Add(term);
                else { Toast("Already in this list."); break; }
                if (terms.Count>2000) throw new ArgumentException("This list is full.");
                var expiry = new Dictionary<string,DateTimeOffset>(_config.MuteExpiry, StringComparer.OrdinalIgnoreCase);
                if (op=="mute")
                {
                    expiry.Remove(term);
                    if (add && data.TryGetProperty("days",out var days) && days.GetInt32() is 1 or 7 or 30)
                        expiry[term]=DateTimeOffset.UtcNow.AddDays(days.GetInt32());
                }
                Persist(op == "mute" ? _config with { Muted = [.. terms], MuteExpiry=expiry } : _config with { WatchTerms = [.. terms] });
                Toast(op == "mute" ? (add ? "Muted alerts for " : "Restored alerts for ") + term :
                    (add ? "Watching " : "Stopped watching ") + term);
                if (op == "watch") await RefreshAsync();
                break;
            case "save":
            case "seen":
            case "vote":
                var url = Read("url");
                var value = data.GetProperty("value").GetInt32();
                if (value is < -1 or > 1 || value < 0 && op != "vote" ||
                    !_report.Items.Any(i => i.Story.Url == url)) return;
                if (op == "vote") _store.Feedback(url, vote: value);
                if (op == "save") _store.Feedback(url, saved: value == 1);
                if (op == "seen") _store.Feedback(url, seen: value == 1);
                if (op != "seen") Toast(op == "save" ? (value == 1 ? "Added to favorites" : "Removed from favorites") :
                    value == 0 ? "Feedback cleared" : "Feedback saved. Updating related scores.");
                if (op == "vote") await RefreshAsync();
                else
                {
                    if (_refreshCount > 0) _feedback[(op, url)] = value == 1;
                    Send(new { type = "feedback", op, url, value = value == 1 });
                }
                break;
            case "open":
                var link = Read("url");
                if (NotebookEntry.ContainsUrl(_config.Notebook,link) || _report.Items.Any(i => i.Story.Url == link || i.Story.Profiles.Contains(link)) ||
                    _store.Notices().Any(n => n.Url == link) || _store.Sources().Any(s => s.Url == link))
                    Program.Open(link);
                break;
            case "source":
                var name = Read("name", 80);
                var feed = Read("url");
                if (!Feeds.ValidUrl(feed)) throw new ArgumentException("Use the public HTTPS URL of an RSS or Atom feed.");
                if (_store.AddMissingSources([new Source(name, feed, Read("group", 50))]).Count == 0)
                    throw new ArgumentException("That feed is already listed.");
                if (_retryAfter == DateTimeOffset.MaxValue) _retryAfter = default;
                Send(new { type = "added" });
                await RefreshAsync();
                if (!_scanning) await ScanAsync(feed);
                else Toast("Source added for the next scan.");
                break;
            case "toggle":
            case "remove":
                var target = Read("url");
                var source = _store.Sources().First(s => s.Url == target);
                if (op == "toggle") _store.SaveSource(source with { Enabled = !source.Enabled });
                else _store.RemoveSource(target);
                if (!source.Enabled && op == "toggle" && _retryAfter == DateTimeOffset.MaxValue) _retryAfter = default;
                await RefreshAsync();
                break;
            case "addDirectory":
                var selection = Feeds.Selection(data.GetProperty("indexes").Deserialize<int[]>());
                var added = _store.AddMissingSources(selection);
                if (added.Count == 0) { Toast("These feeds are already in your library."); break; }
                if (_retryAfter == DateTimeOffset.MaxValue) _retryAfter = default;
                Send(new { type = "added" });
                await RefreshAsync();
                if (!_scanning) await ScanAsync(added: added);
                else Toast($"{added.Count} feeds added. Check them with Scan now after the current scan.");
                break;
            case "png":
                var b64 = Read("base64", 16 * 1024 * 1024);
                var bytes = Convert.FromBase64String(b64);
                if (!bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return;
                using (var png = new SaveFileDialog
                {
                    FileName = $"SignalWatch-Top5-{DateTime.Now:yyyy-MM-dd}.png", Filter = "PNG image|*.png"
                })
                {
                    if (png.ShowDialog(this) != DialogResult.OK || !png.FileName.EndsWith(".png",StringComparison.OrdinalIgnoreCase)) return;
                    await Task.Run(() => Program.WriteExport(png.FileName, stream => stream.Write(bytes)));
                    Toast("Saved " + Path.GetFileName(png.FileName));
                }
                break;
            case "backup":
            case "export":
                if (op=="backup" && _store.IsEncrypted) { await ProtectionAsync("portable"); return; }
                if (op=="backup" && MessageBox.Show(this,"This backup is unencrypted. Use Settings → Password backup to protect it. Continue with an unencrypted copy?",
                    "Plaintext backup",MessageBoxButtons.YesNo, MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                var rows = op == "export" ? ExportRows(data.GetProperty("rows")) : null;
                using (var dialog = new SaveFileDialog
                {
                    FileName = $"SignalWatch-{DateTime.Now:yyyy-MM-dd-HHmm}" + (op == "backup" ? ".sqlite.gz" : ".csv"),
                    Filter = op == "backup" ? "Compressed backup|*.gz" : "CSV table|*.csv"
                })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    if (!dialog.FileName.EndsWith(op == "backup" ? ".gz" : ".csv", StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException("Please keep the original file extension.");
                    if (rows != null) await Task.Run(() => Program.SaveCsv(dialog.FileName, rows));
                    else
                    {
                        if (_backingUp || _restoring) return;
                        _backingUp = true;
                        try { await Task.Run(() => _store.Backup(dialog.FileName)); }
                        finally { _backingUp = false; }
                    }
                    Toast("Saved " + Path.GetFileName(dialog.FileName));
                }
                break;
            default: throw new ArgumentException("Unsupported dashboard action.");
        }
    }
}
