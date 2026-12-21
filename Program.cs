using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Net;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;

record Account(string Name,string Salt,string Hash,double Mbps);
record Share(string Id,string Path,string User,bool Upload=false);
record Settings(List<Account> Accounts,List<Share> Shares,double GlobalMbps=0);
partial class Dashboard {
 readonly string store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PeerShare","settings.json");
 Settings data=new(new(),new()); readonly object gate=new(); WebApplication? server;
 readonly SemaphoreSlim globalGate=new(1);
 readonly System.Threading.RateLimiting.TokenBucketRateLimiter authLimit=new(new System.Threading.RateLimiting.TokenBucketRateLimiterOptions{TokenLimit=60,TokensPerPeriod=60,ReplenishmentPeriod=TimeSpan.FromMinutes(1),AutoReplenishment=true,QueueLimit=0});
 readonly byte[] csrfKey=RandomNumberGenerator.GetBytes(32);
 readonly ConcurrentDictionary<string,SemaphoreSlim> transfers=new();
 static string Hash(string p,byte[] salt)=>Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(p,salt,600000,HashAlgorithmName.SHA256,32));
 void Save(){Directory.CreateDirectory(Path.GetDirectoryName(store)!);File.WriteAllText(store+".tmp",JsonSerializer.Serialize(data));File.Move(store+".tmp",store,true);RefreshLists();}
 void SaveAccount(){var n=(name.Text??"").Trim();if(n.Length==0||n.Contains(':')||(password.Text??"").Length<12)throw new Exception("Enter a username without colon and a password of at least 12 characters.");var salt=RandomNumberGenerator.GetBytes(16);lock(gate){data.Accounts.RemoveAll(a=>a.Name==n);data.Accounts.Add(new(n,Convert.ToBase64String(salt),Hash(password.Text!,salt),(double)(speed.Value??0)));Save();}password.Clear();}
 void RemoveShare(){int i=shares.SelectedIndex;if(i<0)return;lock(gate){data.Shares.RemoveAt(i);Save();}}
 async Task Toggle(){start.IsEnabled=false;try{if(server!=null){await StopDirect();start.IsEnabled=false;Disconnect();internet.IsEnabled=false;address.Text="Start the server to enable Internet sharing.";await server.StopAsync();await server.DisposeAsync();server=null;status.Text="Offline";start.Content="Start server";return;}var b=WebApplication.CreateBuilder();b.WebHost.UseUrls("http://127.0.0.1:8787");b.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=null);var app=b.Build();app.Run(c=>{var host=c.Request.Host.Host;if(host!="127.0.0.1" && host!="localhost" && host!=publicHost){c.Response.StatusCode=404;return Task.CompletedTask;}return HandleRequest(c);});await app.StartAsync();server=app;internet.IsEnabled=true;address.Text="Choose Share online for Cloudflare or open Direct for your own IP address.";status.Text="This PC • http://127.0.0.1:8787";start.Content="Stop server";}catch(Exception e){Note(e.Message);}finally{start.IsEnabled=true;}}
 static string E(string s)=>WebUtility.HtmlEncode(s);
 static string Link(string id,string relative)=>"/s/"+id+"?p="+Uri.EscapeDataString(relative);
 static bool Safe(string path){for(var p=path;!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;}return true;}
 async Task HandleRequest(HttpContext c,string? only=null){c.Response.Headers["Cache-Control"]="no-store";c.Response.Headers["X-Content-Type-Options"]="nosniff";c.Response.Headers["Content-Security-Policy"]="default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'";if(c.Request.Method!="GET"&&c.Request.Method!="POST"){c.Response.StatusCode=405;return;}if(c.Request.Path=="/invite" && c.Request.Method=="GET"){await Landing(c);return;}string? invited=null;Account? a=null;using var budget=authLimit.AttemptAcquire(1);if(!budget.IsAcquired){c.Response.StatusCode=429;c.Response.Headers["Retry-After"]="60";return;}try{var h=c.Request.Headers.Authorization.ToString();if(!h.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase) && c.Request.Cookies.TryGetValue("__Host-ps",out var cookie))h="Bearer "+cookie;if(h.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase)&&h.Length==71){
 lock(gate){
  if(grants.TryGetValue(Digest(h[7..]),out var grant)&&grant.Until>DateTime.UtcNow&&
   (only==null||only==grant.Owner.Name)&&data.Accounts.Contains(grant.Owner)&&data.Shares.Contains(grant.Item)){
   a=grant.Owner;invited=grant.Item.Id;
  }
 }
}else if(h.StartsWith("Basic ")&&h.Length<=4096){var v=Encoding.UTF8.GetString(Convert.FromBase64String(h[6..])).Split(':',2);if(v.Length==2){lock(gate)a=data.Accounts.FirstOrDefault(x=>x.Name==v[0]&&(only==null||only==x.Name));if(a!=null&&!CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(a.Hash),Convert.FromBase64String(Hash(v[1],Convert.FromBase64String(a.Salt)))))a=null;}}}catch{a=null;}if(a==null){if(c.Request.Cookies.ContainsKey("__Host-ps"))c.Response.Cookies.Delete("__Host-ps",new CookieOptions{Secure=true,Path="/"});await Task.Delay(500,c.RequestAborted);c.Response.StatusCode=401;if(c.Request.Path!="/invite/session")c.Response.Headers.WWWAuthenticate="Basic realm=\"HostSide\", charset=\"UTF-8\"";return;}
 if(c.Request.Path=="/invite/session"){
  var auth=c.Request.Headers.Authorization.ToString();
  if(c.Request.Method!="POST"||invited==null||!auth.StartsWith("Bearer ",StringComparison.Ordinal)){c.Response.StatusCode=403;return;}
  c.Response.Cookies.Append("__Host-ps",auth[7..],new CookieOptions{Path="/",HttpOnly=true,Secure=true,SameSite=SameSiteMode.Strict});
  c.Response.StatusCode=204;return;
 }
 lock(recent)recent[a.Name]=DateTime.UtcNow; Share[] allowed;lock(gate)allowed=data.Shares.Where(s=>s.User==a.Name&&(invited==null||s.Id==invited)).ToArray();var url=c.Request.Path.Value??"/";if(url=="/"){if(c.Request.Method!="GET"){c.Response.StatusCode=405;return;}await Page(c,"Shared with you",allowed.Select(s=>(Link(s.Id,""),Path.GetFileName(s.Path.TrimEnd(Path.DirectorySeparatorChar)))));return;}var share=allowed.FirstOrDefault(s=>url=="/s/"+s.Id);if(share==null){c.Response.StatusCode=404;return;}try{var root=Path.GetFullPath(share.Path);var rel=c.Request.Query["p"].ToString();var target=Path.GetFullPath(Path.Combine(root,rel));if(Path.GetFileName(target).StartsWith(".peershare-",StringComparison.OrdinalIgnoreCase)||rel.Contains(':')){c.Response.StatusCode=404;return;}if((target!=root&&!target.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))||!Safe(target)){c.Response.StatusCode=404;return;}if(Directory.Exists(target)){if(c.Request.Method=="POST"){await Upload(c,a,share,target);return;}await Page(c,Path.GetFileName(target),Directory.EnumerateFileSystemEntries(target).Where(p=>!Path.GetFileName(p).StartsWith(".peershare-",StringComparison.OrdinalIgnoreCase)&&Safe(p)).Select(p=>(Link(share.Id,Path.GetRelativePath(root,p)),Path.GetFileName(p)+(Directory.Exists(p)?" /":""))),share.Upload?Token(a,share,target):null);return;}if(c.Request.Method!="GET"){c.Response.StatusCode=405;return;}if(!File.Exists(target)){c.Response.StatusCode=404;return;}await Download(c,a,target);}catch{if(!c.Response.HasStarted)c.Response.StatusCode=404;else c.Abort();}}
 static async Task Page(HttpContext c,string title,IEnumerable<(string url,string label)> links,string? token=null){c.Response.ContentType="text/html; charset=utf-8";await c.Response.WriteAsync("<!doctype html><meta name=viewport content='width=device-width'><title>HostSide</title><style>body{background:#131927;color:#edf2ff;font:18px system-ui;max-width:850px;margin:60px auto;padding:24px}a{color:#9dc5ff}li{padding:15px;background:#202c42;margin:8px;border-radius:12px}</style><a href='/'>HostSide / Home</a><h1>"+E(title)+"</h1><ul>"+string.Join("",links.Select(x=>"<li><a href='"+E(x.url)+"'>"+E(x.label)+"</a></li>"))+"</ul>"+(token==null?"":"<form method=post enctype=multipart/form-data><input type=hidden name=token value='"+E(token)+"'><input type=file name=file required><button>Upload</button></form>"));}

 string Token(Account a,Share s,string target)=>Convert.ToHexString(HMACSHA256.HashData(csrfKey,Encoding.UTF8.GetBytes(a.Name+"|"+s.Id+"|"+target)));
 async Task Pace(int bytes,double mbps,System.Diagnostics.Stopwatch clock,long total,CancellationToken ct){
 if(mbps>0){var d=TimeSpan.FromSeconds(total*8/(mbps*1000000))-clock.Elapsed;if(d>TimeSpan.Zero)await Task.Delay(d,ct);}
 await globalGate.WaitAsync(ct);try{double cap;lock(gate)cap=data.GlobalMbps;if(cap>0)await Task.Delay(TimeSpan.FromSeconds(bytes*8/(cap*1000000)),ct);}finally{globalGate.Release();}
 }
 async Task Download(HttpContext c,Account a,string target){
 var sem=transfers.GetOrAdd(a.Name,_=>new(1));await sem.WaitAsync(c.RequestAborted);var id=Guid.Empty;try{
 using var f=File.OpenRead(target);long len=f.Length,first=0,last=len-1;var etag="\""+len.ToString("X")+"-"+File.GetLastWriteTimeUtc(target).Ticks.ToString("X")+"\"";c.Response.Headers.ETag=etag;c.Response.Headers.AcceptRanges="bytes";var range=c.Request.Headers.Range.ToString();var ir=c.Request.Headers.IfRange.ToString();
 if(range.Length>0&&(ir.Length==0||ir==etag)){var m=System.Text.RegularExpressions.Regex.Match(range,@"^bytes=(\d*)-(\d*)$");bool ok=m.Success&&len>0;
 if(ok){var l=m.Groups[1].Value;var h=m.Groups[2].Value;if(l.Length==0){ok=long.TryParse(h,out var suffix)&&suffix>0;if(ok)first=Math.Max(0,len-suffix);}else{ok=long.TryParse(l,out first)&&first>=0&&first<len;if(ok&&h.Length>0){ok=long.TryParse(h,out last)&&last>=first;last=Math.Min(last,len-1);}}}
 if(!ok){c.Response.StatusCode=416;c.Response.Headers.ContentRange=$"bytes */{len}";return;}c.Response.StatusCode=206;c.Response.Headers.ContentRange=$"bytes {first}-{last}/{len}";}
 id=Begin(Path.GetFileName(target),a.Name,false,last-first+1); f.Position=first;long remaining=last-first+1,total=0;c.Response.ContentLength=remaining;c.Response.ContentType="application/octet-stream";c.Response.Headers.ContentDisposition="attachment; filename*=UTF-8''"+Uri.EscapeDataString(Path.GetFileName(target));var buf=new byte[65536];var clock=System.Diagnostics.Stopwatch.StartNew();
 while(remaining>0){await WaitForTransfer(id,c.RequestAborted);var n=await f.ReadAsync(buf.AsMemory(0,(int)Math.Min(buf.Length,remaining)),c.RequestAborted);if(n==0)break;total+=n;await Pace(n,a.Mbps,clock,total,c.RequestAborted);await c.Response.Body.WriteAsync(buf.AsMemory(0,n),c.RequestAborted);remaining-=n;Report(id,total);}Finish(id,remaining==0?"Complete":"Interrupted");}
 finally{if(meters.TryGetValue(id,out var m)&&m.State==null)Finish(id,"Interrupted");sem.Release();}
 }
 async Task Upload(HttpContext c,Account a,Share share,string target){
 if(!share.Upload||!Microsoft.Net.Http.Headers.MediaTypeHeaderValue.TryParse(c.Request.ContentType,out var media)||!string.Equals(media.MediaType.Value,"multipart/form-data",StringComparison.OrdinalIgnoreCase)){c.Response.StatusCode=403;return;}
 var boundary=Microsoft.Net.Http.Headers.HeaderUtilities.RemoveQuotes(media.Boundary).Value;
 if(string.IsNullOrWhiteSpace(boundary)||boundary.Length>128){c.Response.StatusCode=400;return;}
 var sem=transfers.GetOrAdd(a.Name,_=>new(1));await sem.WaitAsync(c.RequestAborted);var id=Guid.Empty;string? temp=null;try{
 // Stream directly to the destination volume. Only metadata is bounded, not file bytes.
 var reader=new Microsoft.AspNetCore.WebUtilities.MultipartReader(boundary,c.Request.Body){BodyLengthLimit=null,HeadersCountLimit=16,HeadersLengthLimit=16384};
 var tokenSection=await reader.ReadNextSectionAsync(c.RequestAborted);
 if(tokenSection==null||!Microsoft.Net.Http.Headers.ContentDispositionHeaderValue.TryParse(tokenSection.ContentDisposition,out var tokenHeader)||!string.Equals(tokenHeader.DispositionType.Value,"form-data",StringComparison.OrdinalIgnoreCase)||Microsoft.Net.Http.Headers.HeaderUtilities.RemoveQuotes(tokenHeader.Name).Value!="token"||tokenHeader.FileName.HasValue||tokenHeader.FileNameStar.HasValue){c.Response.StatusCode=403;return;}
 var tokenBytes=new byte[65];int tokenLength=0;
 while(tokenLength<tokenBytes.Length){int n=await tokenSection.Body.ReadAsync(tokenBytes.AsMemory(tokenLength),c.RequestAborted);if(n==0)break;tokenLength+=n;}
 var expected=Encoding.ASCII.GetBytes(Token(a,share,target));
 if(tokenLength!=expected.Length||!CryptographicOperations.FixedTimeEquals(tokenBytes.AsSpan(0,tokenLength),expected)){c.Response.StatusCode=403;return;}
 var section=await reader.ReadNextSectionAsync(c.RequestAborted);
 if(section==null||!Microsoft.Net.Http.Headers.ContentDispositionHeaderValue.TryParse(section.ContentDisposition,out var disposition)||!string.Equals(disposition.DispositionType.Value,"form-data",StringComparison.OrdinalIgnoreCase)||Microsoft.Net.Http.Headers.HeaderUtilities.RemoveQuotes(disposition.Name).Value!="file"){c.Response.StatusCode=400;return;}
 var name=Microsoft.Net.Http.Headers.HeaderUtilities.RemoveQuotes(disposition.FileNameStar.HasValue?disposition.FileNameStar:disposition.FileName).Value??"";
 if(name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.Length==0||name.EndsWith('.')||name.EndsWith(' ')||name.StartsWith(".peershare-",StringComparison.OrdinalIgnoreCase)||System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])(?:\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)){c.Response.StatusCode=400;return;}
 var dest=Path.Combine(target,name);if(File.Exists(dest)||Directory.Exists(dest)){c.Response.StatusCode=409;return;}
 if(!Safe(target)){c.Response.StatusCode=403;return;}
 temp=Path.Combine(target,".peershare-"+Guid.NewGuid().ToString("N")+".partial");
 id=Begin(name,a.Name,true,null);
 using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous|FileOptions.SequentialScan)){
 var buf=new byte[65536];long total=0;var clock=System.Diagnostics.Stopwatch.StartNew();int n;
 while((n=await section.Body.ReadAsync(buf.AsMemory(),c.RequestAborted))>0){
 await WaitForTransfer(id,c.RequestAborted);await output.WriteAsync(buf.AsMemory(0,n),c.RequestAborted);total+=n;
 Report(id,total);
 }
 await output.FlushAsync(c.RequestAborted);
 }
 if(await reader.ReadNextSectionAsync(c.RequestAborted)!=null){c.Response.StatusCode=400;return;}
 if(!Safe(target)){c.Response.StatusCode=403;return;}
 lock(gate){if(!data.Shares.Any(x=>x.Id==share.Id&&x.User==a.Name&&x.Upload)||!data.Accounts.Contains(a)){c.Response.StatusCode=403;return;}File.Move(temp,dest,false);}
 Finish(id,"Complete");temp=null;var relative=Path.GetRelativePath(share.Path,target);c.Response.Redirect(Link(share.Id,relative=="."?"":relative));
 }catch(InvalidDataException){if(!c.Response.HasStarted)c.Response.StatusCode=400;else c.Abort();}
 catch(IOException){if(!c.Response.HasStarted)c.Response.StatusCode=507;else c.Abort();}
 finally{if(temp!=null)try{File.Delete(temp);}catch{}if(meters.TryGetValue(id,out var m)&&m.State==null)Finish(id,"Interrupted");sem.Release();}
 }
}







