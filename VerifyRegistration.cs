#if DEBUG
using System.Text.Json;
using System.Net;
using System.Text;
namespace SignalWatch;
internal sealed partial class Dashboard
{
    private sealed class TestServer:HttpMessageHandler
    {
        public int Requests;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            if (request.RequestUri?.AbsoluteUri!="https://registration.derdynerdy.com/v1/register.php" ||
                request.Method!=HttpMethod.Post || request.Content?.Headers.ContentType?.MediaType!="application/json")
                throw new Exception("Unexpected registration transport.");
            var body=await request.Content.ReadAsByteArrayAsync(token);
            using var doc=JsonDocument.Parse(body);
            var root=doc.RootElement;
            if (body.Length>512 || root.EnumerateObject().Count()!=5 ||
                !root.GetProperty("product").ValueEquals("signalwatch") ||
                !root.GetProperty("action").ValueEquals(Requests==0?"register":"delete") ||
                !root.GetProperty("version").ValueEquals(ReleaseCheck.Installed.ToString()) ||
                !root.GetProperty("token").ValueEquals(new string('a',64)) ||
                !root.GetProperty("edition").ValueEquals("free"))
                throw new Exception("Invalid registration payload.");
            Requests++;
            return new HttpResponseMessage(Requests==3?HttpStatusCode.Redirect:HttpStatusCode.OK) {
                Content=new StringContent(Requests==4?"{\"ok\":false}":"{\"ok\":true}",Encoding.UTF8,"application/json")
            };
        }
    }

    private static async Task CheckRegistrationContractAsync()
    {
        using var http=new HttpClient(new TestServer());
        var entry=new Enrollment(new string('a',64),true,null,default);
        for(int i=0;i<4;i++)
        {
            var response=await Registration.CheckInAsync(http,entry with {Active=i==0},false,CancellationToken.None);
            if(response!=(i<2)) throw new Exception("Unexpected registration response.");
        }
    }
}
#endif
