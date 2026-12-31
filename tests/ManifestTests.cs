using GHelper.AutoUpdate;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

internal static class ManifestTests
{
    internal static async Task Run()
    {
        const string repository="example/test";
        const string tag="skrim-v0.291.3";
        string baseUrl=$"https://github.com/{repository}/releases";
        string latest=baseUrl+"/latest/download/"+ReleaseClient.ManifestName;
        string manifestUrl=baseUrl+"/download/"+tag+"/"+ReleaseClient.ManifestName;
        string exeUrl=baseUrl+"/download/"+tag+"/GHelper.exe";
        string cdn="https://release-assets.githubusercontent.com/github-production-release-asset/123/";
        byte[] binary=[1,2,3];
        byte[] manifest=JsonSerializer.SerializeToUtf8Bytes(new { repository,repositoryId=123,tag,size=binary.Length,digest="sha256:"+Convert.ToHexString(SHA256.HashData(binary)) });
        var responses=new Dictionary<string,HttpResponseMessage>{
            [latest]=Redirect(manifestUrl),
            [manifestUrl]=Redirect(cdn+"manifest?signature=dummy"),
            [cdn+"manifest?signature=dummy"]=Content(manifest),
            [exeUrl]=Redirect(cdn+"exe?signature=dummy"),
            [cdn+"exe?signature=dummy"]=Content(binary)
        };
        var policy=new ReleasePolicy(repository,123);
        var handler=new MockHandler(responses);
        using var http=new HttpClient(handler);
        var client=new ReleaseClient(http,policy);
        var package=await client.Latest(new Version(0,291,2,0));
        Assert(package.Version==new Version(0,291,3,0),"manifest selects correct version");
        Assert((await client.Download(package)).SequenceEqual(binary),"verified binary");
        Assert(handler.Requests==5,"only release asset requests");
        using var json=JsonDocument.Parse(manifest);
        Assert(policy.SelectManifest(json.RootElement,tag,new Version(0,291,3,0))==null,"no downgrade or same release");
        Reject(()=>policy.ManifestTag(new Uri(manifestUrl.Replace("example/test","attacker/repo"))));
        Reject(()=>policy.ManifestTag(new Uri(manifestUrl.Replace(tag,"v0.291.3"))));
        Reject(()=>policy.VerifyAssetRedirect(new Uri(cdn.Replace("/123/","/124/")+"manifest")));
        Reject(()=>policy.VerifyAssetRedirect(new Uri(cdn.Replace("release-assets.githubusercontent.com","evil.com")+"manifest")));
        Reject(()=>policy.VerifyAssetRedirect(new Uri(cdn.Replace("https://","http://")+"manifest")));
        var gate=new UpdateSchedule();
        Assert(gate.Allowed(0,true)&&gate.Allowed(0,false),"initial check");
        gate.Started(0);
        Assert(!gate.Allowed(1000,true)&&!gate.Allowed(1000,false),"button throttled");
        gate.Success(1000);
        Assert(gate.Allowed(61000,true)&&!gate.Allowed(61000,false),"manual interval and scheduled success");
        gate.Failed(62000,TimeSpan.FromMinutes(40));
        Assert(!gate.Allowed(62000+39*60000,true)&&gate.Allowed(62000+40*60000,true),"rate limit cannot be bypassed");
        var rate=new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        rate.Headers.RetryAfter=new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMinutes(12));
        using var blocked=new HttpClient(new MockHandler(new(){[latest]=rate}));
        try { await new ReleaseClient(blocked,policy).Latest(new Version(0,291,2,0));throw new Exception("Rate limit ignored");}
        catch(UpdateRateException ex){Assert(ex.Delay>=TimeSpan.FromMinutes(12),"Retry-After respected");}
        Console.WriteLine("Manifest, redirect pinning, download and rate-limit checks passed");
    }
    static void Assert(bool value,string name){if(!value)throw new Exception(name);}
    static void Reject(Action action){try{action();}catch(InvalidDataException){return;}throw new Exception("invalid redirect accepted");}
    static HttpResponseMessage Redirect(string url)=>new(HttpStatusCode.Redirect){Headers={Location=new Uri(url)}};
    static HttpResponseMessage Content(byte[] data)=>new(HttpStatusCode.OK){Content=new ByteArrayContent(data)};
    sealed class MockHandler(Dictionary<string,HttpResponseMessage> responses):HttpMessageHandler
    {
        internal int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Requests++;
            if(!responses.TryGetValue(request.RequestUri!.AbsoluteUri,out var response))
                throw new InvalidOperationException("Unexpected request");
            return Task.FromResult(response);
        }
    }
}
