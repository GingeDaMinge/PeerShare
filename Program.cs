using System.Windows.Forms;
using System.Drawing;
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
static class Program {
 [STAThread] static void Main(string[] args){
   ApplicationConfiguration.Initialize();
   if(args.Length==1 && args[0]=="--check-runtime"){
     try {
       using var form = new Form();
       _ = form.Handle;
       var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args=Array.Empty<string>(), ContentRootPath=AppContext.BaseDirectory });
       using var app = builder.Build();
       Environment.ExitCode=0;
     } catch { Environment.ExitCode=1; }
     return;
   }
   System.Windows.Forms.Application.Run(new Dashboard()); }
}
partial class Dashboard:Form {
 readonly string store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PeerShare","settings.json");
 Settings data=new(new(),new()); readonly object gate=new(); WebApplication? server;
 readonly ListBox users=new(), shares=new(); readonly TextBox name=new(), password=new(){UseSystemPasswordChar=true};
 readonly NumericUpDown speed=new(){Minimum=0,Maximum=100000,DecimalPlaces=2,Value=20};
 readonly NumericUpDown global=new(){Maximum=100000,DecimalPlaces=2,Width=100};
 readonly CheckBox writable=new(){Text="Allow uploads to new folder share",AutoSize=true};
 readonly ListBox activity=new(){Width=850,Height=150};
 readonly ConcurrentDictionary<Guid,string> live=new();
 readonly System.Windows.Forms.Timer refresh=new(){Interval=500};
 readonly SemaphoreSlim globalGate=new(1);
 readonly System.Threading.RateLimiting.TokenBucketRateLimiter authLimit=new(new System.Threading.RateLimiting.TokenBucketRateLimiterOptions{TokenLimit=60,TokensPerPeriod=60,ReplenishmentPeriod=TimeSpan.FromMinutes(1),AutoReplenishment=true,QueueLimit=0});
 readonly byte[] csrfKey=RandomNumberGenerator.GetBytes(32);
 readonly Label status=new(){AutoSize=true,Text="Offline"}; readonly Button start=new(){Text="Start server",AutoSize=true};
 readonly ConcurrentDictionary<string,SemaphoreSlim> transfers=new();
 static string Hash(string p,byte[] salt)=>Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(p,salt,600000,HashAlgorithmName.SHA256,32));
 public Dashboard(){Text="HostSide | Personal file server";Size=new(1020,900);MinimumSize=new(800,600);BackColor=Color.FromArgb(19,25,39);ForeColor=Color.White;Font=new("Segoe UI",11);try{if(File.Exists(store))data=JsonSerializer.Deserialize<Settings>(File.ReadAllText(store))??data;}catch(Exception e){MessageBox.Show(e.Message);}
 var root=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new(24)};Controls.Add(root);
 root.Controls.Add(new Label{Text="HostSide",Font=new("Segoe UI",30,FontStyle.Bold),AutoSize=true});root.Controls.Add(new Label{Text="Your files. Your PC. Your rules.",AutoSize=true});
 var row=new FlowLayoutPanel{Width=900,Height=65};row.Controls.Add(start);row.Controls.Add(status);row.Controls.Add(new Label{Text="Global download Mbps (0=unlimited)",AutoSize=true});global.Value=(decimal)data.GlobalMbps;row.Controls.Add(global);row.Controls.Add(Btn("Apply cap",()=>{lock(gate){data=data with {GlobalMbps=(double)global.Value};Save();}}));root.Controls.Add(row);AddSharing(root);start.Click+=async (_,_)=>await Toggle();
 root.Controls.Add(new Label{Text="01  •  Accounts and bandwidth (Mbps; 0 = unlimited)",AutoSize=true});var inputs=new FlowLayoutPanel{Width=900,Height=65};name.PlaceholderText="Username";password.PlaceholderText="Password (12+ characters)";name.Width=160;password.Width=250;inputs.Controls.AddRange(new Control[]{name,password,speed,Btn("Save account",SaveAccount),Btn("Remove",RemoveAccount)});root.Controls.Add(inputs);users.Size=new(850,130);root.Controls.Add(users);
 root.Controls.Add(new Label{Text="02  •  Shared files and folders — select an account first",AutoSize=true});var actions=new FlowLayoutPanel{Width=900,Height=50};actions.Controls.AddRange(new Control[]{Btn("Add files",()=>Add(false)),Btn("Add folder",()=>Add(true)),Btn("Remove share",RemoveShare),writable});root.Controls.Add(actions);shares.Size=new(850,170);root.Controls.Add(shares);root.Controls.Add(direct);root.Controls.Add(new Label{Text="03  •  Live transfers",AutoSize=true});root.Controls.Add(activity);refresh.Tick+=(_,_)=>{activity.Items.Clear();foreach(var v in live.Values)activity.Items.Add(v);};refresh.Start();FormClosed+=(_,_)=>refresh.Dispose();RefreshLists(); }
 Button Btn(string text,Action action){var b=new Button{Text=text,AutoSize=true,BackColor=Color.FromArgb(43,65,100),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(e.Message);}};return b;}
 void Save(){Directory.CreateDirectory(Path.GetDirectoryName(store)!);File.WriteAllText(store+".tmp",JsonSerializer.Serialize(data));File.Move(store+".tmp",store,true);RefreshLists();}
 void RefreshLists(){users.Items.Clear();foreach(var a in data.Accounts)users.Items.Add(a.Name);shares.Items.Clear();foreach(var s in data.Shares)shares.Items.Add($"{s.User}  |  {(s.Upload?"Read/write":"Read only")}  |  {s.Path}");}
 void SaveAccount(){var n=name.Text.Trim();if(n.Length==0||n.Contains(':')||password.Text.Length<12)throw new Exception("Enter a username without colon and a password of at least 12 characters.");var salt=RandomNumberGenerator.GetBytes(16);lock(gate){data.Accounts.RemoveAll(a=>a.Name==n);data.Accounts.Add(new(n,Convert.ToBase64String(salt),Hash(password.Text,salt),(double)speed.Value));Save();}password.Clear();}
 void RemoveAccount(){if(users.SelectedItem is not string n)return;lock(gate){data.Accounts.RemoveAll(a=>a.Name==n);data.Shares.RemoveAll(s=>s.User==n);Save();}}
 void RemoveShare(){int i=shares.SelectedIndex;if(i<0)return;lock(gate){data.Shares.RemoveAt(i);Save();}}
 void Add(bool folder){if(users.SelectedItem is not string n)throw new Exception("Select an account first.");string[] paths;if(folder){using var d=new FolderBrowserDialog();if(d.ShowDialog()!=DialogResult.OK)return;paths=new[]{d.SelectedPath};}else{using var d=new OpenFileDialog{Multiselect=true};if(d.ShowDialog()!=DialogResult.OK)return;paths=d.FileNames;}lock(gate){foreach(var p in paths)data.Shares.Add(new(Guid.NewGuid().ToString("N"),p,n,folder&&writable.Checked));Save();}}
 async Task Toggle(){start.Enabled=false;try{if(server!=null){Disconnect();internet.Enabled=false;address.Text="Start the server to enable Internet sharing.";await server.StopAsync();await server.DisposeAsync();server=null;status.Text="Offline";start.Text="Start server";return;}var b=WebApplication.CreateBuilder();b.WebHost.UseUrls("http://127.0.0.1:8787");b.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=null);var app=b.Build();app.Run(c=>{var host=c.Request.Host.Host;if(host!="127.0.0.1" && host!="localhost" && host!=publicHost){c.Response.StatusCode=404;return Task.CompletedTask;}return HandleRequest(c);});await app.StartAsync();server=app;internet.Enabled=true;address.Text="Choose Share online for a public link.";status.Text="This PC • http://127.0.0.1:8787";start.Text="Stop server";}catch(Exception e){MessageBox.Show(e.Message);}finally{start.Enabled=true;}}
 static string E(string s)=>WebUtility.HtmlEncode(s);
 static string Link(string id,string relative)=>"/s/"+id+"?p="+Uri.EscapeDataString(relative);
 static bool Safe(string path){for(var p=path;!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;}return true;}
 async Task HandleRequest(HttpContext c){c.Response.Headers["Cache-Control"]="no-store";c.Response.Headers["X-Content-Type-Options"]="nosniff";c.Response.Headers["Content-Security-Policy"]="default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'";if(c.Request.Method!="GET"&&c.Request.Method!="POST"){c.Response.StatusCode=405;return;}Account? a=null;using var budget=authLimit.AttemptAcquire(1);if(!budget.IsAcquired){c.Response.StatusCode=429;c.Response.Headers["Retry-After"]="60";return;}try{var h=c.Request.Headers.Authorization.ToString();if(h.StartsWith("Basic ")&&h.Length<=4096){var v=Encoding.UTF8.GetString(Convert.FromBase64String(h[6..])).Split(':',2);if(v.Length==2){lock(gate)a=data.Accounts.FirstOrDefault(x=>x.Name==v[0]);if(a!=null&&!CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(a.Hash),Convert.FromBase64String(Hash(v[1],Convert.FromBase64String(a.Salt)))))a=null;}}}catch{a=null;}if(a==null){await Task.Delay(500,c.RequestAborted);c.Response.StatusCode=401;c.Response.Headers.WWWAuthenticate="Basic realm=\"HostSide\", charset=\"UTF-8\"";return;}
 Share[] allowed;lock(gate)allowed=data.Shares.Where(s=>s.User==a.Name).ToArray();var url=c.Request.Path.Value??"/";if(url=="/"){if(c.Request.Method!="GET"){c.Response.StatusCode=405;return;}await Page(c,"Shared with you",allowed.Select(s=>(Link(s.Id,""),Path.GetFileName(s.Path.TrimEnd(Path.DirectorySeparatorChar)))));return;}var share=allowed.FirstOrDefault(s=>url=="/s/"+s.Id);if(share==null){c.Response.StatusCode=404;return;}try{var root=Path.GetFullPath(share.Path);var rel=c.Request.Query["p"].ToString();var target=Path.GetFullPath(Path.Combine(root,rel));if(Path.GetFileName(target).StartsWith(".peershare-",StringComparison.OrdinalIgnoreCase)||rel.Contains(':')){c.Response.StatusCode=404;return;}if((target!=root&&!target.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))||!Safe(target)){c.Response.StatusCode=404;return;}if(Directory.Exists(target)){if(c.Request.Method=="POST"){await Upload(c,a,share,target);return;}await Page(c,Path.GetFileName(target),Directory.EnumerateFileSystemEntries(target).Where(p=>!Path.GetFileName(p).StartsWith(".peershare-",StringComparison.OrdinalIgnoreCase)&&Safe(p)).Select(p=>(Link(share.Id,Path.GetRelativePath(root,p)),Path.GetFileName(p)+(Directory.Exists(p)?" /":""))),share.Upload?Token(a,share,target):null);return;}if(c.Request.Method!="GET"){c.Response.StatusCode=405;return;}if(!File.Exists(target)){c.Response.StatusCode=404;return;}await Download(c,a,target);}catch{if(!c.Response.HasStarted)c.Response.StatusCode=404;else c.Abort();}}
 static async Task Page(HttpContext c,string title,IEnumerable<(string url,string label)> links,string? token=null){c.Response.ContentType="text/html; charset=utf-8";await c.Response.WriteAsync("<!doctype html><meta name=viewport content='width=device-width'><title>HostSide</title><style>body{background:#131927;color:#edf2ff;font:18px system-ui;max-width:850px;margin:60px auto;padding:24px}a{color:#9dc5ff}li{padding:15px;background:#202c42;margin:8px;border-radius:12px}</style><a href='/'>HostSide / Home</a><h1>"+E(title)+"</h1><ul>"+string.Join("",links.Select(x=>"<li><a href='"+E(x.url)+"'>"+E(x.label)+"</a></li>"))+"</ul>"+(token==null?"":"<form method=post enctype=multipart/form-data><input type=hidden name=token value='"+E(token)+"'><input type=file name=file required><button>Upload</button></form>"));}

 string Token(Account a,Share s,string target)=>Convert.ToHexString(HMACSHA256.HashData(csrfKey,Encoding.UTF8.GetBytes(a.Name+"|"+s.Id+"|"+target)));
 async Task Pace(int bytes,double mbps,System.Diagnostics.Stopwatch clock,long total,CancellationToken ct){
 if(mbps>0){var d=TimeSpan.FromSeconds(total*8/(mbps*1000000))-clock.Elapsed;if(d>TimeSpan.Zero)await Task.Delay(d,ct);}
 await globalGate.WaitAsync(ct);try{double cap;lock(gate)cap=data.GlobalMbps;if(cap>0)await Task.Delay(TimeSpan.FromSeconds(bytes*8/(cap*1000000)),ct);}finally{globalGate.Release();}
 }
 async Task Download(HttpContext c,Account a,string target){
 var sem=transfers.GetOrAdd(a.Name,_=>new(1));await sem.WaitAsync(c.RequestAborted);var id=Guid.NewGuid();try{
 using var f=File.OpenRead(target);long len=f.Length,first=0,last=len-1;var etag="\""+len.ToString("X")+"-"+File.GetLastWriteTimeUtc(target).Ticks.ToString("X")+"\"";c.Response.Headers.ETag=etag;c.Response.Headers.AcceptRanges="bytes";var range=c.Request.Headers.Range.ToString();var ir=c.Request.Headers.IfRange.ToString();
 if(range.Length>0&&(ir.Length==0||ir==etag)){var m=System.Text.RegularExpressions.Regex.Match(range,@"^bytes=(\d*)-(\d*)$");bool ok=m.Success&&len>0;
 if(ok){var l=m.Groups[1].Value;var h=m.Groups[2].Value;if(l.Length==0){ok=long.TryParse(h,out var suffix)&&suffix>0;if(ok)first=Math.Max(0,len-suffix);}else{ok=long.TryParse(l,out first)&&first>=0&&first<len;if(ok&&h.Length>0){ok=long.TryParse(h,out last)&&last>=first;last=Math.Min(last,len-1);}}}
 if(!ok){c.Response.StatusCode=416;c.Response.Headers.ContentRange=$"bytes */{len}";return;}c.Response.StatusCode=206;c.Response.Headers.ContentRange=$"bytes {first}-{last}/{len}";}
 f.Position=first;long remaining=last-first+1,total=0;c.Response.ContentLength=remaining;c.Response.ContentType="application/octet-stream";c.Response.Headers.ContentDisposition="attachment; filename*=UTF-8''"+Uri.EscapeDataString(Path.GetFileName(target));var buf=new byte[65536];var clock=System.Diagnostics.Stopwatch.StartNew();
 while(remaining>0){var n=await f.ReadAsync(buf.AsMemory(0,(int)Math.Min(buf.Length,remaining)),c.RequestAborted);if(n==0)break;total+=n;await Pace(n,a.Mbps,clock,total,c.RequestAborted);await c.Response.Body.WriteAsync(buf.AsMemory(0,n),c.RequestAborted);remaining-=n;live[id]=$"{a.Name} | Download | {Path.GetFileName(target)} | {total:N0}/{last-first+1:N0} B | {total*8/Math.Max(.01,clock.Elapsed.TotalSeconds)/1000000:F2} Mbps";}}
 finally{live.TryRemove(id,out _);sem.Release();}
 }
 async Task Upload(HttpContext c,Account a,Share share,string target){
 if(!share.Upload||!Microsoft.Net.Http.Headers.MediaTypeHeaderValue.TryParse(c.Request.ContentType,out var media)||!string.Equals(media.MediaType.Value,"multipart/form-data",StringComparison.OrdinalIgnoreCase)){c.Response.StatusCode=403;return;}
 var boundary=Microsoft.Net.Http.Headers.HeaderUtilities.RemoveQuotes(media.Boundary).Value;
 if(string.IsNullOrWhiteSpace(boundary)||boundary.Length>128){c.Response.StatusCode=400;return;}
 var sem=transfers.GetOrAdd(a.Name,_=>new(1));await sem.WaitAsync(c.RequestAborted);var id=Guid.NewGuid();string? temp=null;try{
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
 live[id]=$"{a.Name} | Upload | {name} | Starting";
 using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous|FileOptions.SequentialScan)){
 var buf=new byte[65536];long total=0;var clock=System.Diagnostics.Stopwatch.StartNew();int n;
 while((n=await section.Body.ReadAsync(buf.AsMemory(),c.RequestAborted))>0){
 await output.WriteAsync(buf.AsMemory(0,n),c.RequestAborted);total+=n;
 live[id]=$"{a.Name} | Upload | {name} | {total:N0} B | {total*8.0/Math.Max(.01,clock.Elapsed.TotalSeconds)/1000000:F2} Mbps";
 }
 await output.FlushAsync(c.RequestAborted);
 }
 if(await reader.ReadNextSectionAsync(c.RequestAborted)!=null){c.Response.StatusCode=400;return;}
 if(!Safe(target)){c.Response.StatusCode=403;return;}
 lock(gate){if(!data.Shares.Any(x=>x.Id==share.Id&&x.User==a.Name&&x.Upload)||!data.Accounts.Contains(a)){c.Response.StatusCode=403;return;}File.Move(temp,dest,false);}
 temp=null;var relative=Path.GetRelativePath(share.Path,target);c.Response.Redirect(Link(share.Id,relative=="."?"":relative));
 }catch(InvalidDataException){if(!c.Response.HasStarted)c.Response.StatusCode=400;else c.Abort();}
 catch(IOException){if(!c.Response.HasStarted)c.Response.StatusCode=507;else c.Abort();}
 finally{if(temp!=null)try{File.Delete(temp);}catch{}live.TryRemove(id,out _);sem.Release();}
 }
}




