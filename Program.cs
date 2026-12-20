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
record Share(string Id,string Path,string User);
record Settings(List<Account> Accounts,List<Share> Shares);
static class Program {
 [STAThread] static void Main(){ ApplicationConfiguration.Initialize(); System.Windows.Forms.Application.Run(new Dashboard()); }
}
class Dashboard:Form {
 readonly string store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PeerShare","settings.json");
 Settings data=new(new(),new()); readonly object gate=new(); WebApplication? server;
 readonly ListBox users=new(), shares=new(); readonly TextBox name=new(), password=new(){UseSystemPasswordChar=true};
 readonly NumericUpDown speed=new(){Minimum=0,Maximum=100000,DecimalPlaces=2,Value=20};
 readonly Label status=new(){AutoSize=true,Text="Offline"}; readonly Button start=new(){Text="Start server",AutoSize=true};
 readonly ConcurrentDictionary<string,SemaphoreSlim> transfers=new();
 static string Hash(string p,byte[] salt)=>Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(p,salt,600000,HashAlgorithmName.SHA256,32));
 public Dashboard(){Text="PeerShare | Personal file server";Size=new(980,680);MinimumSize=new(800,600);BackColor=Color.FromArgb(19,25,39);ForeColor=Color.White;Font=new("Segoe UI",11);try{if(File.Exists(store))data=JsonSerializer.Deserialize<Settings>(File.ReadAllText(store))??data;}catch(Exception e){MessageBox.Show(e.Message);}
 var root=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new(24)};Controls.Add(root);
 root.Controls.Add(new Label{Text="PeerShare",Font=new("Segoe UI",30,FontStyle.Bold),AutoSize=true});root.Controls.Add(new Label{Text="Your files. Your PC. Your rules.",AutoSize=true});
 var row=new FlowLayoutPanel{Width=900,Height=65};row.Controls.Add(start);row.Controls.Add(status);root.Controls.Add(row);start.Click+=async (_,_)=>await Toggle();
 root.Controls.Add(new Label{Text="01  •  Accounts and bandwidth (Mbps; 0 = unlimited)",AutoSize=true});var inputs=new FlowLayoutPanel{Width=900,Height=65};name.PlaceholderText="Username";password.PlaceholderText="Password (12+ characters)";name.Width=160;password.Width=250;inputs.Controls.AddRange(new Control[]{name,password,speed,Btn("Save account",SaveAccount),Btn("Remove",RemoveAccount)});root.Controls.Add(inputs);users.Size=new(850,130);root.Controls.Add(users);
 root.Controls.Add(new Label{Text="02  •  Shared files and folders — select an account first",AutoSize=true});var actions=new FlowLayoutPanel{Width=900,Height=50};actions.Controls.AddRange(new Control[]{Btn("Add files",()=>Add(false)),Btn("Add folder",()=>Add(true)),Btn("Remove share",RemoveShare)});root.Controls.Add(actions);shares.Size=new(850,170);root.Controls.Add(shares);RefreshLists(); }
 Button Btn(string text,Action action){var b=new Button{Text=text,AutoSize=true,BackColor=Color.FromArgb(43,65,100),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(e.Message);}};return b;}
 void Save(){Directory.CreateDirectory(Path.GetDirectoryName(store)!);File.WriteAllText(store+".tmp",JsonSerializer.Serialize(data));File.Move(store+".tmp",store,true);RefreshLists();}
 void RefreshLists(){users.Items.Clear();foreach(var a in data.Accounts)users.Items.Add(a.Name);shares.Items.Clear();foreach(var s in data.Shares)shares.Items.Add($"{s.User}  |  {s.Path}");}
 void SaveAccount(){var n=name.Text.Trim();if(n.Length==0||n.Contains(':')||password.Text.Length<12)throw new Exception("Enter a username without colon and a password of at least 12 characters.");var salt=RandomNumberGenerator.GetBytes(16);lock(gate){data.Accounts.RemoveAll(a=>a.Name==n);data.Accounts.Add(new(n,Convert.ToBase64String(salt),Hash(password.Text,salt),(double)speed.Value));Save();}password.Clear();}
 void RemoveAccount(){if(users.SelectedItem is not string n)return;lock(gate){data.Accounts.RemoveAll(a=>a.Name==n);data.Shares.RemoveAll(s=>s.User==n);Save();}}
 void RemoveShare(){int i=shares.SelectedIndex;if(i<0)return;lock(gate){data.Shares.RemoveAt(i);Save();}}
 void Add(bool folder){if(users.SelectedItem is not string n)throw new Exception("Select an account first.");string[] paths;if(folder){using var d=new FolderBrowserDialog();if(d.ShowDialog()!=DialogResult.OK)return;paths=new[]{d.SelectedPath};}else{using var d=new OpenFileDialog{Multiselect=true};if(d.ShowDialog()!=DialogResult.OK)return;paths=d.FileNames;}lock(gate){foreach(var p in paths)data.Shares.Add(new(Guid.NewGuid().ToString("N"),p,n));Save();}}
 async Task Toggle(){start.Enabled=false;try{if(server!=null){await server.StopAsync();await server.DisposeAsync();server=null;status.Text="Offline";start.Text="Start server";return;}var b=WebApplication.CreateBuilder();b.WebHost.UseUrls("http://127.0.0.1:8787");var app=b.Build();app.Run(Handle);await app.StartAsync();server=app;status.Text="Online • http://127.0.0.1:8787";start.Text="Stop server";}catch(Exception e){MessageBox.Show(e.Message);}finally{start.Enabled=true;}}
 static string E(string s)=>WebUtility.HtmlEncode(s);
 static string Link(string id,string relative)=>"/s/"+id+"?p="+Uri.EscapeDataString(relative);
 static bool Safe(string path){for(var p=path;!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;}return true;}
 async Task Handle(HttpContext c){c.Response.Headers["Cache-Control"]="no-store";c.Response.Headers["X-Content-Type-Options"]="nosniff";c.Response.Headers["Content-Security-Policy"]="default-src 'none'; style-src 'unsafe-inline'";if(c.Request.Method!="GET"){c.Response.StatusCode=405;return;}Account? a=null;try{var h=c.Request.Headers.Authorization.ToString();if(h.StartsWith("Basic ")){var v=Encoding.UTF8.GetString(Convert.FromBase64String(h[6..])).Split(':',2);if(v.Length==2){lock(gate)a=data.Accounts.FirstOrDefault(x=>x.Name==v[0]);if(a!=null&&!CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(a.Hash),Convert.FromBase64String(Hash(v[1],Convert.FromBase64String(a.Salt)))))a=null;}}}catch{a=null;}if(a==null){await Task.Delay(500,c.RequestAborted);c.Response.StatusCode=401;c.Response.Headers.WWWAuthenticate="Basic realm=\"PeerShare\", charset=\"UTF-8\"";return;}
 Share[] allowed;lock(gate)allowed=data.Shares.Where(s=>s.User==a.Name).ToArray();var url=c.Request.Path.Value??"/";if(url=="/"){await Page(c,"Shared with you",allowed.Select(s=>(Link(s.Id,""),Path.GetFileName(s.Path.TrimEnd(Path.DirectorySeparatorChar)))));return;}var share=allowed.FirstOrDefault(s=>url=="/s/"+s.Id);if(share==null){c.Response.StatusCode=404;return;}try{var root=Path.GetFullPath(share.Path);var rel=c.Request.Query["p"].ToString();var target=Path.GetFullPath(Path.Combine(root,rel));if((target!=root&&!target.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))||!Safe(target)){c.Response.StatusCode=404;return;}if(Directory.Exists(target)){await Page(c,Path.GetFileName(target),Directory.EnumerateFileSystemEntries(target).Where(Safe).Select(p=>(Link(share.Id,Path.GetRelativePath(root,p)),Path.GetFileName(p)+(Directory.Exists(p)?" /":""))));return;}if(!File.Exists(target)){c.Response.StatusCode=404;return;}var sem=transfers.GetOrAdd(a.Name,_=>new(1));await sem.WaitAsync(c.RequestAborted);try{using var f=File.OpenRead(target);c.Response.ContentType="application/octet-stream";c.Response.Headers.ContentDisposition="attachment; filename*=UTF-8''"+Uri.EscapeDataString(Path.GetFileName(target));c.Response.ContentLength=f.Length;var buffer=new byte[65536];var clock=System.Diagnostics.Stopwatch.StartNew();long total=0;int read;while((read=await f.ReadAsync(buffer,c.RequestAborted))>0){total+=read;if(a.Mbps>0){var wait=TimeSpan.FromSeconds(total*8/(a.Mbps*1000000))-clock.Elapsed;if(wait>TimeSpan.Zero)await Task.Delay(wait,c.RequestAborted);}await c.Response.Body.WriteAsync(buffer.AsMemory(0,read),c.RequestAborted);}}finally{sem.Release();}}catch{if(!c.Response.HasStarted)c.Response.StatusCode=404;else c.Abort();}}
 static async Task Page(HttpContext c,string title,IEnumerable<(string url,string label)> links){c.Response.ContentType="text/html; charset=utf-8";await c.Response.WriteAsync("<!doctype html><meta name=viewport content='width=device-width'><title>PeerShare</title><style>body{background:#131927;color:#edf2ff;font:18px system-ui;max-width:850px;margin:60px auto;padding:24px}a{color:#9dc5ff}li{padding:15px;background:#202c42;margin:8px;border-radius:12px}</style><a href='/'>PeerShare / Home</a><h1>"+E(title)+"</h1><ul>"+string.Join("",links.Select(x=>"<li><a href='"+E(x.url)+"'>"+E(x.label)+"</a></li>"))+"</ul>");}
}
