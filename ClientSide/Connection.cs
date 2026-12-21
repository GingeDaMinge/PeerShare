using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

record Entry(string Path,string Name);
record Listing(string Path,List<Entry> Items,string? Token);

sealed class Connection : IDisposable {
    readonly HttpClient http;
    public Func<CancellationToken,Task> Ready = _=>Task.CompletedTask;
    public Connection(string address,string username,string password){
        var parsed=Invitation.Parse(address);address=parsed.Home;
        var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false};
        if(address.Trim().StartsWith("peershare://",StringComparison.OrdinalIgnoreCase)){
            if(!Uri.TryCreate(address.Trim(),UriKind.Absolute,out var pinned)||pinned.Port<1024||
               pinned.UserInfo.Length!=0||pinned.PathAndQuery!="/"||
               !Regex.IsMatch(pinned.Fragment,"^#[a-fA-F0-9]{64}$"))
                throw new ArgumentException("Copy the complete direct link, including the certificate fingerprint.");
            var pin=pinned.Fragment.Substring(1);
            address=new UriBuilder("https",pinned.Host,pinned.Port).Uri.AbsoluteUri;
            handler.UseProxy=false;
            handler.ServerCertificateCustomValidationCallback=(_,cert,_,errors)=>
                cert!=null && DateTime.Now>=cert.NotBefore && DateTime.Now<=cert.NotAfter &&
                cert.MatchesHostname(pinned.Host,allowCommonName:false) &&
                string.Equals(cert.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256),pin,StringComparison.OrdinalIgnoreCase);
        }
        if(!Uri.TryCreate(address.Trim(),UriKind.Absolute,out var uri) ||
            !(uri.Scheme=="https" || uri.Scheme=="http" && uri.Host=="127.0.0.1") ||
            uri.UserInfo.Length!=0 || uri.PathAndQuery!="/" || uri.Fragment!="")
            throw new ArgumentException("Paste the host’s full HTTPS home link. Local testing uses http://127.0.0.1:8787/.");
        if(parsed.Token==null&&(string.IsNullOrWhiteSpace(username)||username.Contains(':')||password.Length==0))
            throw new ArgumentException("Enter the username and password supplied by the host.");
        http=new(handler){
            BaseAddress=uri,Timeout=Timeout.InfiniteTimeSpan};
        http.DefaultRequestHeaders.Authorization=parsed.Token!=null?new("Bearer",parsed.Token):new("Basic",Convert.ToBase64String(
            Encoding.UTF8.GetBytes(username.Trim()+":"+password)));
    }
    public void Dispose()=>http.Dispose();
    Uri Target(string path){
        if(path!="/" && !path.StartsWith("/s/",StringComparison.Ordinal))
            throw new InvalidDataException("Unexpected host link.");
        var u=new Uri(http.BaseAddress!,path);
        if(u.GetLeftPart(UriPartial.Authority)!=http.BaseAddress!.GetLeftPart(UriPartial.Authority))
            throw new InvalidDataException("External link refused.");
        return u;
    }
    static void Check(HttpResponseMessage reply){
        if(reply.StatusCode==HttpStatusCode.OK)return;
        throw new IOException((int)reply.StatusCode switch {
            401=>"Invite expired or revoked, or login incorrect. Ask for a fresh invite.",
            403=>"Permission denied. Refresh the folder and try again.",
            404=>"The item is no longer shared.",
            409=>"That name already exists or the account is busy.",
            413=>"This upload exceeds the connection’s size limit.",
            429=>"Too many requests. Wait a minute and retry.",
            _=>$"Host returned HTTP {(int)reply.StatusCode}. Check the current link with the host."
        });
    }
    public async Task<Listing?> Open(string path,Func<long?,Task<string?>> save,Action<long,long?> progress,CancellationToken ct){
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(35));
        using var reply=await http.GetAsync(Target(path),HttpCompletionOption.ResponseHeadersRead,deadline.Token);deadline.CancelAfter(Timeout.Infinite);
        Check(reply);
        var type=reply.Content.Headers.ContentType?.MediaType;
        if(type=="text/html"){
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(45));
            using var buffer=new MemoryStream();
            var stream=await reply.Content.ReadAsStreamAsync(limit.Token);
            var block=new byte[32768];
            int n;
            while((n=await stream.ReadAsync(block,limit.Token))>0){
                if(buffer.Length+n>16*1024*1024)throw new IOException("Folder listing too large.");
                buffer.Write(block,0,n);
            }
            // Match only the directory markup emitted by HostSide and legacy PeerShare 0.3.
            var html=Encoding.UTF8.GetString(buffer.ToArray());
            if(!html.Contains("<title>HostSide</title>")&&!html.Contains("<title>PeerShare</title>"))
                throw new InvalidDataException("This link did not return a HostSide directory.");
            var items=new List<Entry>();
            foreach(Match m in Regex.Matches(html,@"<li><a href='([^']+)'>([^<]*)</a></li>")){
                var p=WebUtility.HtmlDecode(m.Groups[1].Value);
                Target(p);
                items.Add(new(p,WebUtility.HtmlDecode(m.Groups[2].Value)));
            }
            var token=Regex.Match(html,@"name=token value='([^']+)'");
            return new(path,items,token.Success?WebUtility.HtmlDecode(token.Groups[1].Value):null);
        }
        if(path=="/" || type!="application/octet-stream")throw new IOException("Unexpected response from host.");
        var dest=await save(reply.Content.Headers.ContentLength);
        if(dest==null)throw new OperationCanceledException();
        var temp=Path.Combine(Path.GetDirectoryName(dest)!,Guid.NewGuid()+".part");
        try {
            var expected=reply.Content.Headers.ContentLength;
            long total=0;
            await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                var source=await reply.Content.ReadAsStreamAsync(ct);
                var bytes=new byte[131072];
                
                while(true){
                    await Ready(ct).ConfigureAwait(false);
                    int count=await source.ReadAsync(bytes,ct).ConfigureAwait(false);
                    if(count==0)break;
                    await output.WriteAsync(bytes.AsMemory(0,count),ct).ConfigureAwait(false);
                    total+=count;
                    progress(total,expected);
                }
            }
            ct.ThrowIfCancellationRequested();
            if(expected.HasValue && expected!=total)throw new IOException("Incomplete transfer.");
            File.Move(temp,dest,false);
        } finally {if(File.Exists(temp)) File.Delete(temp);}
        return null;
    }
    public async Task Upload(Listing folder,string file,CancellationToken ct,Action<long> progress){
        if(folder.Token==null)throw new IOException("Read-only folder.");
        using var body=new MultipartFormDataContent();
        body.Add(new StringContent(folder.Token),"token");
        body.Add(new MeasuredContent(file,progress,Ready),"file",Path.GetFileName(file));
        using var req=new HttpRequestMessage(HttpMethod.Post,Target(folder.Path)){Content=body};
        using var reply=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
        if(reply.StatusCode!=HttpStatusCode.Found)Check(reply);
    }
}


sealed class MeasuredContent(string path,Action<long> report,Func<CancellationToken,Task> ready):HttpContent {
    readonly long length=new FileInfo(path).Length;
    protected override bool TryComputeLength(out long size){size=length;return true;}
    protected override Task SerializeToStreamAsync(Stream output,TransportContext? context)=>SerializeToStreamAsync(output,context,CancellationToken.None);
    protected override async Task SerializeToStreamAsync(Stream output,TransportContext? context,CancellationToken ct){
        await using var source=File.OpenRead(path);
        var bytes=new byte[65536]; long total=0;
        int n;
        while((n=await source.ReadAsync(bytes,ct).ConfigureAwait(false))>0){
            await ready(ct).ConfigureAwait(false);
            await output.WriteAsync(bytes.AsMemory(0,n),ct).ConfigureAwait(false);
            report(total+=n);
        }
    }
}




