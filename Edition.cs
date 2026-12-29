namespace SignalWatch;

internal sealed partial class Dashboard
{
#if STORE_EDITION
    private static bool StoreEdition => true;
#else
    private static bool StoreEdition => false;
#endif
    private bool _licensed;
    private bool Plus => _verify || StoreEdition && _licensed;
    private async Task CheckEditionAsync()
    {
        _licensed=false;
#if STORE_EDITION
        if (_verify) return;
        try
        {
            var context = Windows.Services.Store.StoreContext.GetDefault();
            WinRT.Interop.InitializeWithWindow.Initialize(context, Handle);
            var license = await context.GetAppLicenseAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(12));
            _licensed=license.IsActive && !license.IsTrial;
            var task=await Windows.ApplicationModel.StartupTask.GetAsync("SignalWatchStartup");
            _config=_config with {AutoStart=task.State==Windows.ApplicationModel.StartupTaskState.Enabled};
        }
        catch (Exception) { Toast("Store services unavailable. Check your Microsoft Store sign-in and retry in Settings."); }
#else
        await Task.CompletedTask;
#endif
    }

    private async Task StoreStartupAsync()
    {
#if STORE_EDITION
        try
        {
            var task=await Windows.ApplicationModel.StartupTask.GetAsync("SignalWatchStartup");
            if (task.State==Windows.ApplicationModel.StartupTaskState.Enabled) task.Disable();
            else await task.RequestEnableAsync();
            _config=_config with {AutoStart=task.State==Windows.ApplicationModel.StartupTaskState.Enabled};
            SendConfig();
            if (task.State==Windows.ApplicationModel.StartupTaskState.DisabledByUser) Toast("Use Windows Startup Apps to enable SignalWatch.");
        }
        catch(Exception) { Toast("Could not change startup. Use Windows Startup Apps."); }
#else
        await Task.CompletedTask;
#endif
    }
}
