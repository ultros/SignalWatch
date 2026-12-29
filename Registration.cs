using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace SignalWatch;

internal sealed record Enrollment(string Token, bool Active, DateTimeOffset? Confirmed, DateTimeOffset Retry);

internal static class Registration
{
    internal const string Endpoint="https://registration.derdynerdy.com/v1/register.php";
    internal static readonly HttpClient Client=new(new SocketsHttpHandler
    {
        AllowAutoRedirect=false, UseCookies=false, UseProxy=false, MaxResponseHeadersLength=16,
        PooledConnectionLifetime=TimeSpan.FromMinutes(5)
    }) { Timeout=TimeSpan.FromSeconds(12), MaxResponseContentBufferSize=4096 };

    public static async Task<bool> CheckInAsync(HttpClient client,Enrollment state,bool store,CancellationToken token)
    {
        var payload=new {product="signalwatch",token=state.Token,action=state.Active?"register":"delete",
            edition=store?"store":"free",version=ReleaseCheck.Installed.ToString()};
        using var response=await client.PostAsJsonAsync(Endpoint,payload,token);
        if(response.StatusCode!=HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType!="application/json") return false;
        using var document=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token),
            new JsonDocumentOptions {AllowDuplicateProperties=false,MaxDepth=3});
        var root=document.RootElement;
        return root.ValueKind==JsonValueKind.Object && root.TryGetProperty("ok",out var result) &&
            result.ValueKind==JsonValueKind.True;
    }
}

internal sealed partial class Dashboard
{
    private Enrollment? _registration;
    private bool _registrationBusy;
    private string? _registrationError;
    private string RegistrationPath=>Path.Combine(_folder,"registration.dat");
    private void LoadRegistration()
    {
        if (_verify || !File.Exists(RegistrationPath)) return;
        try
        {
            var payload=ProtectedData.Unprotect(File.ReadAllBytes(RegistrationPath),null,DataProtectionScope.CurrentUser);
            var saved=JsonSerializer.Deserialize<Enrollment>(payload);
            if (saved?.Token is not { Length:64 } || !saved.Token.All(char.IsAsciiHexDigit)) throw new InvalidDataException();
            _registration=saved;
        }
        catch (Exception) { _registrationError="Could not read this Windows account’s registration. Automatic contact is paused."; }
    }
    private void SaveRegistration(Enrollment? entry)
    {
        if(entry==null) File.Delete(RegistrationPath);
        else
        {
            var protectedBytes=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(entry),null,DataProtectionScope.CurrentUser);
            Program.WriteExport(RegistrationPath,s=>s.Write(protectedBytes));
        }
        _registration=entry;
    }
    private void SendRegistration()=>Send(new { type="registration", active=_registration?.Active==true,
        deleting=_registration?.Active==false,last=_registration?.Confirmed,busy=_registrationBusy,error=_registrationError });
    private void RegistrationTick(DateTimeOffset now)
    {
        if (!_verify && !_registrationBusy && !_sharing && _registration is { Active:true } e && now>=e.Retry)
            _=RegisterAsync("scheduled");
    }
    private async Task RegisterAsync(string action)
    {
        if (_registrationBusy || _quitting || _verify || action is not ("enable" or "delete" or "retry" or "scheduled")) return;
        if (action=="enable")
        {
            if (_registration!=null || MessageBox.Show(this,
                "Register this installation with registration.derdynerdy.com?\n\nOnce a week SignalWatch will send a random installation token, product, version and edition. Your IP address is visible to the host. No feed, account name or workspace data is sent. Inactive registrations expire after 90 days. Registration is optional.",
                "Online registration",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        }
        else if (_registration==null) return;
        _registrationBusy=true;
        _registrationError=null;
        try
        {
            var entry=_registration??new Enrollment(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),true,null,default);
            if(action=="delete") entry=entry with {Active=false};
            SaveRegistration(entry with {Retry=DateTimeOffset.UtcNow.AddHours(24)});
            SendRegistration();
            if(!await Registration.CheckInAsync(Registration.Client,entry,StoreEdition,_shutdown.Token))
                throw new InvalidDataException();
            var now=DateTimeOffset.UtcNow;
            SaveRegistration(entry.Active?entry with {Confirmed=now,Retry=now.AddDays(7)}:null);
        }
        catch (Exception e) when (e is IOException or CryptographicException or UnauthorizedAccessException)
        {
            _registration=null;
            _registrationError="Could not save the registration change. Automatic contact is paused for this session.";
        }
        catch (Exception)
        {
            _registrationError=_registration?.Active==true?"Service unavailable. Retrying in 24 hours. Local monitoring continues.":
                "Automatic contact stopped. Retry deletion when the service is available.";
        }
        finally { _registrationBusy=false;SendRegistration(); }
    }
}
