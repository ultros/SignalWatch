using System.Text.Json;
using System.Runtime.InteropServices;

namespace SignalWatch;

internal sealed partial class Dashboard
{
    private readonly MenuStrip _bar = new();
    private readonly ToolStripMenuItem _updateLink = new() { Visible = false };
    private readonly Dictionary<string, ToolStripMenuItem> _topMenus = new();
    private ToolStripMenuItem _maximize = null!;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr wparam, IntPtr lparam);

    private void BuildMenu()
    {
        _bar.Name = "Application menu";
        _bar.Dock = DockStyle.Top;
        _bar.Font = new Font("Segoe UI", 9.5f);
        _bar.BackColor = MenuTheme.Surface;
        _bar.ForeColor = MenuTheme.TextColor;
        _bar.Renderer = new MenuTheme();
        _bar.GripStyle = ToolStripGripStyle.Hidden;
        _bar.Padding = new Padding(9, 2, 4, 3);
        _bar.ShowItemToolTips = true;
        _bar.MenuDeactivate += (_, _) => DismissFullScreenMenu();
        _bar.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || _bar.GetItemAt(e.Location) != null) return;
            if (e.Clicks > 1) SetMode(_mode == 1 ? 0 : 1);
            else if (_mode == 0) { ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0); }
        };
        MainMenuStrip = _bar;
        Controls.Add(_bar);
        var file = TopMenu("&File");
        Add(file, "&Add feed…", () => MenuCommand("source"), "Ctrl+N");
        Add(file, "New user &category…", () => MenuCommand("category"), "Ctrl+Shift+N");
        Add(file, "&Scan now", () => _ = ScanAsync(), "F5");
        Separator(file);
        Add(file, "&Export stories to CSV…", () => MenuCommand("export"), "Ctrl+E");
        Add(file, "Create Top 5 &report…", () => Route("reports"));
        Add(file, "Save &backup…", () => MenuCommand("backup"), "Ctrl+Shift+B");
        Add(file, "&Restore backup…", () => MenuCommand("restore"));
        Separator(file);
        Add(file, "Minimize to &tray", Hide);
        Add(file, "E&xit SignalWatch", Quit, "Ctrl+Q");

        var edit = TopMenu("&Edit");
        Add(edit, "&Undo", () => MenuCommand("undo"), "Ctrl+Z");
        Add(edit, "&Redo", () => MenuCommand("redo"), "Ctrl+Y");
        Separator(edit);
        Add(edit, "Cu&t", () => _ = CopySelectionAsync(true), "Ctrl+X");
        Add(edit, "&Copy", () => _ = CopySelectionAsync(false), "Ctrl+C");
        Add(edit, "&Paste", PasteText, "Ctrl+V");
        Add(edit, "Select &all", () => MenuCommand("select"), "Ctrl+A");
        Separator(edit);
        Add(edit, "&Find stories", () => MenuCommand("find"), "Ctrl+K");
        Add(edit, "Add &watch term…", () => MenuCommand("watch"), "Ctrl+Shift+W");
        Add(edit, "&Mute related alerts…", () => MenuCommand("mute"));

        var view = TopMenu("&View");
        foreach (var (caption,page) in new (string,string)[]
        {
            ("&Overview","overview"), ("&My workspace","library"), ("&News feed","feed"), ("&Emerging topics","trend"),
            ("Discovery","discovery"), ("Notebook","notebook"), ("Review center","review"),
            ("&Topic tree","tree"), ("&Hardware","hardware"), ("Favorite &stories","saved"),
            ("SEO && &AEO","seo"), ("Top 5 &reports","reports"), ("A&lerts","alerts"), ("So&urces","sources")
        }) Add(view,caption,()=>Route(page));
        Separator(view);
        var pin = Add(view, "Always on to&p", () => Persist(_config with { Topmost = !_config.Topmost }));
        var full = Add(view, "&Full screen", () => SetMode(_mode == 2 ? _beforeFullscreen : 2), "F11");
        var monitor = Add(view, "&Move to next monitor", () => MoveToMonitor(1), "Ctrl+Shift+Right");
        view.DropDownOpening += (_, _) =>
        {
            pin.Checked = _config.Topmost;
            full.Checked = _mode == 2;
            monitor.Enabled = Screen.AllScreens.Length > 1;
        };

        var tools = TopMenu("&Tools");
        var scan = Add(tools, "&Automatic news scans", () => Persist(_config with { Automatic = !_config.Automatic }));
        var alerts = Add(tools, "Tray &notifications", () => Persist(_config with { Notifications = !_config.Notifications }));
        tools.DropDownOpening += (_, _) => { scan.Checked = _config.Automatic; alerts.Checked = _config.Notifications; };
        Add(tools, "Manage &sources", () => Route("sources"));
        Add(tools, "&Feed review", () => Route("feedReview"));
        Add(tools, "Alert &rules", () => Route("alerts"));
        Add(tools, "Registration and edition", () => Route("settings"));
        Add(tools, "Toggle screen-sharing privacy", () => SetSharing(!_sharing), "Ctrl+Shift+P");
        Separator(tools);
        Add(tools, "&Settings", () => Route("settings"), "Ctrl+,");
        var help = TopMenu("&Help");
        Add(help, "&Quick start", () => MenuCommand("guide"), "F1");
        Add(help, "&Keyboard shortcuts", () => MenuCommand("keys"), "Ctrl+/");
        Add(help, "Online &guide…", () => OpenProjectLink("guide"));
        Separator(help);
        Add(help, "&Check for updates…", () => _ = CheckUpdatesAsync(manual:true));
        Add(help, "&Release history…", () => OpenProjectLink("releases"));
        Add(help, "SignalWatch on &GitHub…", () => OpenProjectLink("project"));
        Separator(help);
        Add(help, "&About SignalWatch", () => MenuCommand("about"));
        var about = TopMenu("&About");
        about.Click += (_, _) => MenuCommand("about");

        // The window buttons share the title strip with the application menu.
        WindowButton("Close", "\uE8BB", Close);
        _maximize = WindowButton("Restore", "\uE923", () => SetMode(_mode == 1 ? 0 : 1));
        WindowButton("Minimize to tray", "\uE921", Hide);
        _updateLink.Alignment = ToolStripItemAlignment.Right;
        _updateLink.ForeColor = MenuTheme.Accent;
        _updateLink.Click += (_, _) => SendUpdateState(show:true);
        _bar.Items.Add(_updateLink);
    }

    private ToolStripMenuItem TopMenu(string caption)
    {
        var item = new ToolStripMenuItem(caption)
        {
            Padding = new Padding(8,4,8,4), ForeColor = MenuTheme.TextColor,
            Name = caption.Replace("&", "")
        };
        _bar.Items.Add(item);
        _topMenus[item.Name[..1].ToLowerInvariant()] = item;
        item.DropDownClosed += (_, _) => DismissFullScreenMenu();
        return item;
    }

    private void OpenMenu(string key)
    {
        if (!_topMenus.TryGetValue(key.ToLowerInvariant(), out var item)) return;
        if (!item.HasDropDownItems) { item.PerformClick(); return; }
        _bar.Visible = true;
        _bar.Focus();
        item.Select();
        item.ShowDropDown();
    }

    private void DismissFullScreenMenu()
    {
        if (_mode != 2 || _quitting || !_bar.Visible || !IsHandleCreated) return;
        // The old list closes first when moving between File, Edit, View and Help.
        BeginInvoke(() =>
        {
            if (_mode != 2 || _quitting || !_bar.Visible ||
                _topMenus.Values.Any(item => item.HasDropDownItems && item.DropDown.Visible)) return;
            _bar.Visible = false;
            if (ContainsFocus && _ready) _view.Focus();
        });
    }

    private ToolStripMenuItem WindowButton(string label, string glyph, Action call)
    {
        var button = new ToolStripMenuItem(glyph)
        {
            AccessibleName = label, ToolTipText = label, Alignment = ToolStripItemAlignment.Right,
            Padding = new Padding(11,4,11,4), ForeColor = MenuTheme.TextColor,
            Font = new Font("Segoe MDL2 Assets", 9f)
        };
        button.Click += (_, _) => call();
        _bar.Items.Add(button);
        return button;
    }

    private static void Separator(ToolStripMenuItem parent) => parent.DropDownItems.Add(new ToolStripSeparator());

    private ToolStripMenuItem Add(ToolStripMenuItem parent, string caption, Action command, string shortcut = "")
    {
        var item = new ToolStripMenuItem(caption)
        {
            Name = caption.Replace("&",""), ShortcutKeyDisplayString = shortcut,
            ForeColor = MenuTheme.TextColor, Padding = new Padding(4,5,9,5)
        };
        parent.DropDown.Renderer = _bar.Renderer;
        parent.DropDown.BackColor = MenuTheme.Flyout;
        parent.DropDownItems.Add(item);
        item.Click += (_,_) =>
        {
            try { command(); }
            catch (Exception error) { Toast(error.Message); }
        };
        return item;
    }

    private void Route(string page) => Send(new { type = "route", page });
    private void MenuCommand(string command)
    {
        if (!_ready || _quitting) return;
        _view.Focus();
        Send(new { type = "menu", command });
    }

    private async Task CopySelectionAsync(bool cut)
    {
        if (!_ready || _quitting || _view.CoreWebView2.Source != Origin+"index.html") return;
        try
        {
            _view.Focus();
            var json = await _view.CoreWebView2.ExecuteScriptAsync("selectedText()");
            var selection = JsonSerializer.Deserialize<string>(json);
            if (string.IsNullOrEmpty(selection)) { Toast("Select text first."); return; }
            Clipboard.SetText(selection);
            if (cut) Send(new { type = "menu", command = "cut", text = selection });
        }
        catch (Exception) { Toast("Could not copy the selection. Try again."); }
    }

    // Only an explicit native Paste command reads the clipboard. Page messages cannot request it.
    private void PasteText()
    {
        if (!_ready || _quitting) return;
        var text = Clipboard.GetText();
        if (text.Length == 0) { Toast("There is no text to paste."); return; }
        _view.Focus();
        Send(new { type = "menu", command = "paste", text = text[..Math.Min(text.Length,4096)] });
    }

    private sealed class MenuTheme : ToolStripProfessionalRenderer
    {
        public static readonly Color Surface = Color.FromArgb(5,18,22);
        public static readonly Color Flyout = Color.FromArgb(9,30,36);
        public static readonly Color TextColor = Color.FromArgb(205,232,234);
        public static readonly Color Accent = Color.FromArgb(70,229,218);
        private static readonly Color Line = Color.FromArgb(27,65,72);

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) =>
            e.Graphics.Clear(e.ToolStrip is MenuStrip ? Surface : Flyout);
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected && !e.Item.Pressed) return;
            var color = e.Item.AccessibleName == "Close" ? Color.FromArgb(181,47,71) : Color.FromArgb(21,65,70);
            using var brush = new SolidBrush(color);
            e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? Color.FromArgb(118, 138, 158)
                : e.Item.Selected ? Color.White : e.Item.ForeColor;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Line);
            var r = e.ToolStrip.ClientRectangle;
            if (e.ToolStrip is MenuStrip) e.Graphics.DrawLine(pen,0,r.Height-1,r.Width,r.Height-1);
            else e.Graphics.DrawRectangle(pen,0,0,r.Width-1,r.Height-1);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Line);
            e.Graphics.DrawLine(pen,10,e.Item.Height/2,e.Item.Width-10,e.Item.Height/2);
        }
    }
}
