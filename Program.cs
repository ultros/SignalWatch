using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace SignalWatch;

internal static class Program
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Contains("--desktop")) FreeConsole();
        ApplicationConfiguration.Initialize();
        var verify = false;
#if DEBUG
        verify = args.Contains("--verify");
#endif
        var soaking = verify && args.Contains("--soak");
        var suffix = soaking ? ".Soak" : verify ? ".Verification" : "";
#if STORE_EDITION
        if (!verify) suffix = ".Plus";
#endif
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SignalWatch" + suffix);
        var key = @"Local\SignalWatch.Desktop" + suffix;
        using var single = new Mutex(true, key, out bool first);
        using var activate = new EventWaitHandle(false, EventResetMode.AutoReset, key + ".Activate");
        if (!first) { activate.Set(); return; }
        try
        {
            Directory.CreateDirectory(folder);
            using var window = new Dashboard(folder, verify, args.Contains("--tray"), activate);
            Application.Run(window);
        }
        catch (Exception ex)
        {
            if (verify) File.WriteAllText(Path.Combine(folder, "error.log"), ex.ToString());
            else MessageBox.Show(ex.Message, "SignalWatch could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.ExitCode = 1;
        }
    }

    internal static void SetStartup(bool enable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enable)
        {
            var exe = Environment.ProcessPath!;
            var dll = Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
                ? $" \"{typeof(Program).Assembly.Location}\" --desktop" : "";
            key.SetValue("SignalWatch", $"\"{exe}\"{dll} --tray");
        }
        else key.DeleteValue("SignalWatch", false);
    }

    internal static void Open(string link)
    {
        if (Feeds.ValidUrl(link) && Uri.TryCreate(link, UriKind.Absolute, out var uri)
            && MessageBox.Show(Form.ActiveForm, $"Open {uri.IdnHost} in your default browser?\n\n{uri.AbsoluteUri}\n\nExternal pages can run their own scripts.",
                "Leave SignalWatch", MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    internal static void WriteExport(string path, Action<Stream> write)
    {
        var temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Path.GetRandomFileName());
        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            try { write(stream); stream.Flush(true); }
            catch { stream.Dispose(); File.Delete(temp); throw; }
        }
        try { File.Move(temp, path, true); }
        finally { File.Delete(temp); }
    }

    // Quoting by itself does not prevent a spreadsheet from interpreting a formula.
    internal static void SaveCsv(string path, IEnumerable<IEnumerable<string>> rows)
    {
        static string Cell(string value)
        {
            value = value.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');
            foreach (var c in value)
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c) ||
                    char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) continue;
                if ("=+-@＝＋－＠".Contains(c)) value = "'" + value;
                break;
            }
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        WriteExport(path, stream =>
        {
            using var output = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true);
            foreach (var row in rows) output.WriteLine(string.Join(",", row.Select(Cell)));
        });
    }
}
