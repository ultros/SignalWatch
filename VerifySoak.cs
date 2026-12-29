#if DEBUG
using System.Diagnostics;
using System.Net.NetworkInformation;
namespace SignalWatch;

internal sealed partial class Dashboard
{
    private readonly bool _soaking = Environment.GetCommandLineArgs().Contains("--verify") &&
        Environment.GetCommandLineArgs().Contains("--soak");
    private int _cycle;
    private FetchResult SimulatedNews(Source source)
    {
        var now=DateTimeOffset.UtcNow;
        if (_cycle%12==2) return new(source with { Checked=now, Error="Simulated outage" },[]);
        var article=new Story("https://example.org/daily/"+(_cycle/4), "National rail confirms nationwide outage after data breach",
            "Synthetic verification story", source.Name,source.Url,now,now,[]);
        return new(source with { Checked=now, Count=1, Error=null },[article]);
    }

    private async Task RunSoakAsync()
    {
        var shortRun = Environment.GetCommandLineArgs().Contains("--short");
        var log = Path.Combine(_folder,shortRun ? "smoke.tsv" : "soak.tsv");
        var end=DateTimeOffset.UtcNow.AddHours(48);
        var interval=TimeSpan.FromMinutes(5);
        foreach (var s in _store.Sources()) _store.RemoveSource(s.Url);
        _store.SaveSource(new("Test publisher","https://example.org/feed","Test"));
        _config=_config with { AlertThreshold=50, Notifications=true, Automatic=true, WatchTerms=["outage"] };
        Hide();
        File.WriteAllText(log,"utc\tcycle\tprivateMB\thandles\tdisplays\tnetwork\twakeGapSec\tlateScans\tduplicateAlerts\tstatus\n");
        using var proc = Process.GetCurrentProcess();
        var next=DateTimeOffset.UtcNow;
        int missed=0;
        do
        {
            if (_quitting) return;
            var now=DateTimeOffset.UtcNow;
            var gap=Math.Max(0,(now-next).TotalSeconds);
            missed+=(int)(gap/interval.TotalSeconds);
            if (File.Exists(Path.Combine(_folder,"stop.txt"))) break;
            _cycle++;
            var last=_config.LastRun;
            await ScanAsync();
            var failed=_cycle%12==2;
            if (failed != (_retryAfter>now) || (failed && last!=_config.LastRun) || (!failed && _config.LastRun < now))
                throw new Exception("Unexpected scheduler state during soak.");
            var duplicates=_store.Notices().GroupBy(n=>n.Url).Sum(g=>g.Count()-1);
            proc.Refresh();
            var status=failed?"offline":_cycle%12==3?"recovered":"ok";
            File.AppendAllText(log,$"{now:O}\t{_cycle}\t{proc.PrivateMemorySize64/1048576}\t{proc.HandleCount}\t{Screen.AllScreens.Length}\t{NetworkInterface.GetIsNetworkAvailable()}\t{(long)gap}\t{missed}\t{duplicates}\t{status}\n");
            if (duplicates!=0) throw new Exception("Duplicate alert");
            if (shortRun && _cycle>=8 || now>=end) break;
            next=now+interval;
            await Task.Delay(shortRun?TimeSpan.FromMilliseconds(120):interval);
        } while (!_quitting);
        File.AppendAllText(log,$"Finished\t{DateTimeOffset.UtcNow:O}\n");
        Quit();
    }
}
#endif
