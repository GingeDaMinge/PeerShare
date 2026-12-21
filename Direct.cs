using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

partial class Dashboard {
 readonly TextBox publicName=Field("Static IPv4 or DNS name",285), peerAddress=Field("Optional peer IPv4",214),
   pfxPass=Field("PFX password",225,true);
 readonly NumericUpDown publicPort=new(){Minimum=1024,Maximum=65535,Value=8443,FormatString="0",Width=122};
 readonly ComboBox adapter=new(){Width=205,PlaceholderText="Local IPv4"},
   directUser=new(){Width=220,PlaceholderText="Select one account"},
   certificateMode=new(){Width=345,ItemsSource=new[]{"PeerShare  •  automatic certificate","Browser + PeerShare  •  trusted PFX"},SelectedIndex=0};
 readonly TextBlock pfxFile=Txt("No certificate chosen",13),directHint=Txt("",14);
 Button directSwitch=null!,copySession=null!;
 StackPanel directFields=null!;
 WebApplication? listener;
 X509Certificate2? activeCertificate;
 string? permitted;
 string? pfxPath;
 bool changing;
 string? directLink;

 Control DirectPage(){
  var ips=NetworkInterface.GetAllNetworkInterfaces()
    .Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)
    .SelectMany(n=>n.GetIPProperties().UnicastAddresses)
    .Select(u=>u.Address).Where(ip=>ip.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(ip))
    .Select(ip=>ip.ToString()).Distinct().ToArray();
  adapter.ItemsSource=ips;
  if(ips.Length==1)adapter.SelectedIndex=0;
  var pick=Btn("Choose PFX",async ()=>{
   var files=await StorageProvider.OpenFilePickerAsync(new(){Title="TLS certificate with private key",FileTypeFilter=new[]{new FilePickerFileType("Certificate"){Patterns=new[]{"*.pfx","*.p12"}}}});
   if(files.FirstOrDefault()?.TryGetLocalPath() is string path){pfxPath=path;pfxFile.Text=Path.GetFileName(path);}
  });
  pfxFile.MaxWidth=220;
  var certRow=Row(pick,pfxPass,pfxFile);certRow.IsVisible=false;
  certificateMode.SelectionChanged+=(_,_)=>{certRow.IsVisible=certificateMode.SelectedIndex==1;if(!certRow.IsVisible)pfxPass.Clear();};
  directSwitch=Btn("Start direct sharing",SwitchDirect,true);
  copySession=Btn("Copy share link",async ()=>{
   var options=data.Shares.Where(s=>s.User==permitted).ToArray();
   if(options.Length==1)shares.SelectedIndex=data.Shares.IndexOf(options[0]);
   else {ShowPage(pages[2].page);Note("Select one item for the direct account, then click Copy share link.");return;}
   await CopyInvite();
  });copySession.IsEnabled=false;
  directHint.TextWrapping=TextWrapping.Wrap;
  directHint.Text="Start the server on Host first. Keep Cloudflare sharing off.";
  directFields=Stack(Txt("Network",18,true),
    Row(publicName,Txt("TCP port"),publicPort,Txt("This PC"),adapter),
    Txt("Forward the same TCP port to this PC’s selected address. Never forward the local HTTP port 8787.",14),
    Txt("Trusted peer",18,true),Row(directUser,peerAddress),
    Txt("Only the selected account can sign in. Enter the peer’s public IPv4 to also restrict the source network.",14),
    Txt("Connection type",18,true),certificateMode,certRow);
  return Card(Stack(Txt("Direct HTTPS",24,true),Txt("Share straight from this PC without a relay. Your public address is visible to recipients."),
   directFields,Row(directSwitch,copySession),directHint));
 }
 static X509Certificate2 TemporaryCertificate(string host){
  using var key=RSA.Create(2048);
  var req=new CertificateRequest("CN=HostSide",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
  var names=new SubjectAlternativeNameBuilder();
  if(IPAddress.TryParse(host,out var ip))names.AddIpAddress(ip);else names.AddDnsName(host);
  req.CertificateExtensions.Add(names.Build());
  req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
  req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection{new Oid("1.3.6.1.5.5.7.3.1")},false));
  using var cert=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddDays(7));
  return new X509Certificate2(cert.Export(X509ContentType.Pfx),(string?)null,X509KeyStorageFlags.UserKeySet);
 }
 static X509Certificate2 BrowserCertificate(string file,string? password,string host){
  var cert=new X509Certificate2(file,password,X509KeyStorageFlags.UserKeySet);
  try{
   if(!cert.HasPrivateKey||!cert.MatchesHostname(host,allowCommonName:false)||!cert.Verify())
    throw new IOException("Choose a valid, trusted server certificate matching the public address, including its private key.");
   return cert;
  }catch{cert.Dispose();throw;}
 }
 async Task SwitchDirect(){
  if(changing)return;
  if(listener!=null){await StopDirect();return;}
  if(server==null||session!=null)throw new IOException("Start the local server and stop Cloudflare sharing first.");
  if(adapter.SelectedItem is not string local || !IPAddress.TryParse(local,out var bind))throw new IOException("Select this PC’s local IPv4 address.");
  if(directUser.SelectedItem is not string user||!data.Shares.Any(s=>s.User==user))throw new IOException("Choose an account with at least one share.");
  var host=(publicName.Text??"").Trim().ToLowerInvariant();
  if(Uri.CheckHostName(host) is not (UriHostNameType.IPv4 or UriHostNameType.Dns)||host.Contains('_')||host.EndsWith('.'))
   throw new IOException("Enter just an IPv4 address or hostname, without a scheme, port or path.");
  if(IPAddress.TryParse(host,out var canonical))host=canonical.ToString();
  int port=(int)(publicPort.Value??0);
  if(port is <1024 or >65535 or 8787)throw new IOException("Choose a port from 1024 to 65535 other than 8787.");
  IPAddress? peer=null;
  var source=peerAddress.Text?.Trim();
  if(!string.IsNullOrEmpty(source)&&(!IPAddress.TryParse(source,out peer)||peer.AddressFamily!=AddressFamily.InterNetwork))
   throw new IOException("The peer filter must be one IPv4 address.");
  bool pinned=certificateMode.SelectedIndex==0;
  if(!pinned&&pfxPath==null)throw new IOException("Choose a PFX containing a trusted server certificate.");
  if(!await Ask($"Listen on {bind}:{port} for {user}? This makes the login reachable from "+(peer==null?"any network allowed by your router and firewall":peer.ToString())+". Your public IP will be visible. Share only with people you trust."))return;
  changing=true;start.IsEnabled=internet.IsEnabled=directSwitch.IsEnabled=directFields.IsEnabled=false;
  try{
   activeCertificate=pinned?TemporaryCertificate(host):BrowserCertificate(pfxPath!,pfxPass.Text,host);
   string link=pinned?$"https://{host}:{port}/#{activeCertificate.GetCertHashString(HashAlgorithmName.SHA256)}":$"https://{host}:{port}/";
   listener=await OpenHttps(bind,port,host,peer,user,activeCertificate);
   permitted=user;directLink=link;
   address.Text=link;copyLink.Content="Copy address only";copyLink.IsEnabled=copySession.IsEnabled=true;
   direct.IsEnabled=!pinned;
   directSwitch.Content="Stop direct sharing";internet.Content="Stop direct sharing";
   directHint.Text=$"Listening on {bind}:{port} for {user}. "+(pinned?"Paste the HTTPS invite in PeerShare Client. Browsers require a trusted PFX. Certificate expires "+activeCertificate.NotAfter.ToShortDateString()+".":"Copy share link works in browsers and PeerShare.")+" Test from another network.";
   Note("Direct HTTPS is listening. External reachability has not been tested.");
  }catch{
   activeCertificate?.Dispose();activeCertificate=null;throw;
  }finally{
   changing=false;pfxPass.Clear();start.IsEnabled=internet.IsEnabled=directSwitch.IsEnabled=true;directFields.IsEnabled=listener==null;
  }
 }
 async Task<WebApplication> OpenHttps(IPAddress bind,int port,string host,IPAddress? peer,string user,X509Certificate2 cert){
  var b=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=Array.Empty<string>(),ContentRootPath=AppContext.BaseDirectory});
  b.Configuration.Sources.Clear();
  b.Logging.ClearProviders();
  b.WebHost.ConfigureKestrel(k=>{
   k.Limits.MaxRequestBodySize=null;
   k.Listen(bind,port,endpoint=>endpoint.UseHttps(cert));
  });
  var app=b.Build();
  app.Run(c=>{
   if(!c.Request.IsHttps||!string.Equals(c.Request.Host.Host,host,StringComparison.OrdinalIgnoreCase)||
      (peer!=null&&!peer.Equals(c.Connection.RemoteIpAddress))){
    c.Response.StatusCode=403;return Task.CompletedTask;
   }
   return HandleRequest(c,user);
  });
  try{await app.StartAsync();return app;}catch{await app.DisposeAsync();throw;}
 }
 async Task StopDirect(){
  if(listener==null||changing)return;
  Revoke();changing=true;directSwitch.IsEnabled=start.IsEnabled=internet.IsEnabled=false;
  direct.IsEnabled=copySession.IsEnabled=copyLink.IsEnabled=false;
  try{
   using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(2));
   try{await listener.StopAsync(deadline.Token);}catch(OperationCanceledException){}
   await listener.DisposeAsync();
  }finally{
   listener=null;activeCertificate?.Dispose();activeCertificate=null;permitted=null;directLink=null;
   changing=false;directFields.IsEnabled=directSwitch.IsEnabled=start.IsEnabled=internet.IsEnabled=true;
   copyLink.Content="Copy address only";directSwitch.Content="Start direct sharing";internet.Content="Share online";
   directHint.Text=address.Text="Direct sharing stopped.";Note("Direct HTTPS is off.");
  }
 }
}




