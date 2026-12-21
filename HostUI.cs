partial class Dashboard {
 readonly TextBox name=Field("Username",190),password=Field("Password • 12+ characters",240,true);
 readonly NumericUpDown speed=new(){Minimum=0,Maximum=100000,Value=20,Width=130},global=new(){Minimum=0,Maximum=100000,Width=130};
 readonly CheckBox writable=new(){Content="Allow uploads to new folder share"};
 readonly ListBox users=new(){Height=205},shares=new(){Height=263};
 readonly StackPanel activity=Stack(); string summary=""; readonly TextBlock address=Txt("Start the server to enable Internet sharing.",14);
 readonly Button start,internet,copyLink,direct;
 readonly ComboBox account=new(){Width=234,PlaceholderText="Select account"};
 readonly Dictionary<string,DateTime> recent=new();
 public Dashboard(bool check){
  if(!check && File.Exists(store))try{data=System.Text.Json.JsonSerializer.Deserialize<Settings>(File.ReadAllText(store))??data;}catch(Exception e){throw new IOException("Cannot read host settings",e);}
  global.Value=(decimal)data.GlobalMbps;
  start=Btn("Start server",Toggle,true);
  internet=Btn("Share online",()=>listener!=null?StopDirect():ShareOnline());internet.IsEnabled=false;
  copyLink=Btn("Copy address only",async ()=>{await Clipboard!.SetTextAsync(directLink??address.Text);Note("Address only. Use Shares → Copy share link to include access.");},true);
  copyLink.IsEnabled=false;copyLink.HorizontalAlignment=HorizontalAlignment.Stretch;
  direct=Btn("Copy download link",CopyDownload,true);direct.IsEnabled=false;
  var side=Stack(Txt("Recent users",19,true),activity,copyLink);
  activity.Height=108;activity.Spacing=9;
  var tools=Card(Stack(Row(start,internet,Do("Manage accounts",()=>ShowPage(pages[1].page)),Do("Shares & invites",()=>ShowPage(pages[2].page))),address));
  var people=Card(Stack(Txt("Accounts",24,true),Txt("Save an existing username to replace its password and download limit. Zero means unlimited."),
    Row(name,password,speed,Txt("Mbps"),Do("Save account",SaveAccount,true)),users,
    Row(Btn("Remove account",async ()=>{if(users.SelectedIndex>=0&&await Ask("Remove this account and all its shares?")){lock(gate){var n=data.Accounts[users.SelectedIndex].Name;data.Accounts.RemoveAll(a=>a.Name==n);data.Shares.RemoveAll(s=>s.User==n);Save();}}})),
    Txt("Global download limit",17,true),Row(global,Txt("Mbps"),Do("Apply cap",()=>{lock(gate){data=data with{GlobalMbps=(double)(global.Value??0)};Save();Note("Global cap updated.");}}))));
  var files=Card(Stack(Txt("Shared files and folders",24,true),Txt("Choose an account before adding files. Folder access includes future additions."),
    Row(account,Btn("Add files",()=>Add(false)),Btn("Add folder",()=>Add(true)),writable),shares,
    Row(Btn("Copy share link",CopyInvite,true),Do("Revoke invites",()=>{Revoke();Note("All invite links revoked for new requests.");}),direct,Do("Remove share",RemoveShare)),Txt("Browser links require Cloudflare sharing or Direct with a trusted PFX certificate.",14)));
  users.SelectionChanged+=(_,_)=>{if(users.SelectedIndex>=0){var a=data.Accounts[users.SelectedIndex];name.Text=a.Name;speed.Value=(decimal)a.Mbps;account.SelectedItem=a.Name;}};
  RefreshLists();status.Text="Offline";
  Build("PeerShare",side,tools,("People",people),("Shares",files),("Direct",DirectPage()),("Client",ClientPage()));
  Closing+=(_,e)=>{if(active!=null){active.Cancel();e.Cancel=true;return;}client?.Dispose();Disconnect();};
  if(check){using var probe=WebApplication.CreateSlimBuilder().Build();}
 }
 void UpdateSide(){
  lock(recent){
   var online=recent.Where(k=>DateTime.UtcNow-k.Value<TimeSpan.FromMinutes(5)).Select(k=>k.Key)
    .Union(meters.Values.Where(m=>m.State==null).Select(m=>m.User)).ToList();
   var names=string.Join("|",online);
   if(names!=summary||activity.Children.Count==0){
    summary=names;activity.Children.Clear();
    if(online.Count==0)activity.Children.Add(Txt("No users in the last 5 minutes",14));
    foreach(var user in online.Take(2)){
     var letter=Txt(user.Substring(0,1).ToUpperInvariant(),15,true);letter.Foreground=Brushes.White;letter.HorizontalAlignment=HorizontalAlignment.Center;
     var avatar=new Border{Width=36,Height=36,Background=Teal,CornerRadius=new(18),Child=letter};
     var who=Txt(user,15,true);who.MaxWidth=210;
     var dot=new Border{Width=9,Height=9,CornerRadius=new(5),Background=ColorOf("#11B98B"),Tag=user};
     activity.Children.Add(Row(avatar,who,dot));
    }
    if(online.Count>2)activity.Children.Add(Txt($"+ {online.Count-2} more",12));
   }
  }
  status.Text=listener!=null?"●  Direct HTTPS":copyLink.IsEnabled?"●  Sharing online":server==null?"Offline":"Local  •  http://127.0.0.1:8787";
 }
 async Task<bool> Ask(string text){
  var win=new Window{Title="PeerShare",Width=510,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,CanResize=false};
  var msg=Txt(text);msg.TextWrapping=TextWrapping.Wrap;
  var content=Stack(msg,Row(Do("Cancel",()=>win.Close(false)),Do("Continue",()=>win.Close(true),true)));
  content.Margin=new Thickness(25);win.Content=content;
  return await win.ShowDialog<bool>(this);
 }
 void RefreshLists(){
  var selected=account.SelectedItem as string;
  users.ItemsSource=data.Accounts.Select(a=>$"{a.Name}     •     {(a.Mbps==0?"Unlimited":a.Mbps+" Mbps")}").ToArray();
  var prev=directUser.SelectedItem;directUser.ItemsSource=data.Accounts.Select(a=>a.Name).ToArray();directUser.SelectedItem=prev;
  account.ItemsSource=data.Accounts.Select(a=>a.Name).ToArray();
  account.SelectedItem=selected;
  shares.ItemsSource=data.Shares.Select(s=>$"{s.User}   •   {(s.Upload?"Read/write":"Read only")}   •   {s.Path}").ToArray();
 }
 async Task Add(bool folder){
  if(account.SelectedItem is not string user)throw new Exception("Select an account first.");
  var paths=folder?(await StorageProvider.OpenFolderPickerAsync(new(){AllowMultiple=false})).Select(x=>x.TryGetLocalPath()):
    (await StorageProvider.OpenFilePickerAsync(new(){AllowMultiple=true})).Select(x=>x.TryGetLocalPath());
  lock(gate){foreach(var p in paths)if(p!=null)data.Shares.Add(new(Guid.NewGuid().ToString("N"),p,user,folder&&writable.IsChecked==true));Save();}
 }
 async Task CopyDownload(){
  if(shares.SelectedIndex<0)throw new Exception("Select a shared item first.");
  var share=data.Shares[shares.SelectedIndex];
  if(listener!=null && (permitted!=share.User || !direct.IsEnabled))throw new IOException("Choose a share for the active browser account.");
  var file=share.Path;
  if(Directory.Exists(file)){
   var selection=await StorageProvider.OpenFilePickerAsync(new(){SuggestedStartLocation=await StorageProvider.TryGetFolderFromPathAsync(file),Title="Choose one file inside the shared folder"});
   if(selection.Count==0)return;
   file=selection[0].TryGetLocalPath()!;
  }
  if(!copyLink.IsEnabled||(listener==null && tunnel is not {HasExited:false}))throw new Exception("Start Internet sharing first.");
  await Clipboard!.SetTextAsync(DownloadLink(address.Text!,share,file));
  Note($"Link copied for {share.User}. Send the password separately.");
 }
}



partial class Dashboard {
 partial void AnimatePeople(double seconds){
  foreach(var item in activity.Children.OfType<StackPanel>()){
   var dot=(Border)item.Children[2];
   bool busy=meters.Values.Any(m=>m.User==(string?)dot.Tag&&m.State==null&&m.Hold==null);
   dot.Opacity=busy&&seconds!=0?.68+.32*Math.Cos(seconds*4):1;
  }
 }
}




