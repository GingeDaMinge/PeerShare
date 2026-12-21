partial class Dashboard {
 readonly TextBox link=Field("Paste your PeerShare invite here",530,true),user=Field("Username",160),pass=Field("Password",170,true);
 readonly ListBox files=new(){Height=230};
 readonly TextBlock hostName=Txt("No host connected",16,true),info=Txt("Paste the home link below."),path=Txt("Shared with me",19,true);
 Button connect=null!,cancel=null!,back=null!,refresh=null!,open=null!,upload=null!;
 readonly TextBlock clientStatus=Txt("Paste an invite from a trusted host.",14);
 readonly ProgressBar progress=new(){Height=8,Maximum=100,Foreground=Teal};
 readonly CheckBox legacy=new(){Content="Use address and separate login instead"};
 readonly List<(Listing folder,string title)> trail=new();
 Connection? client;
 CancellationTokenSource? active;
 Guid current;
 Control ClientPage(){
  connect=Btn("Connect",Connect,true);
  back=Do("Back",()=>{trail.RemoveAt(trail.Count-1);Display();Sync();});
  refresh=Btn("Refresh",()=>Run(()=>Load(trail[^1].folder.Path,trail[^1].title,true)));
  open=Btn("Open / Download",Selected,true);
  upload=Btn("Upload",()=>Run(Send));
  cancel=Do("Cancel",()=>active?.Cancel());
  var credentials=Row(user,pass);credentials.IsVisible=false;
  legacy.IsCheckedChanged+=(_,_)=>{credentials.IsVisible=legacy.IsChecked==true;pass.Clear();};
  link.KeyDown+=async (_,e)=>{if(e.Key==Avalonia.Input.Key.Enter&&connect.IsEnabled)await Connect();};
  var tools=Card(Stack(Txt("Receive files",22,true),Row(link,connect),legacy,credentials,clientStatus,progress));
  var browser=Card(Stack(path,Row(back,refresh,open,upload,cancel),files));
  files.DoubleTapped+=async (_,_)=>await Selected();
  files.SelectionChanged+=(_,_)=>Sync();
  Sync();return Stack(tools,browser);
 }
 void ClientProgress(){
  if(active==null||!meters.TryGetValue(current,out var m))return;
  var n=Interlocked.Read(ref m.Done);
  progress.Value=m.Size>0?Math.Min(100,n*100d/m.Size.Value):0;
  clientStatus.Text=(m.Hold!=null?"Paused":m.Upload?"Uploading":"Downloading")+"   •   "+m.File+"    "+Size(n)+(m.Size!=null?" / "+Size(m.Size.Value):"");
 }
 void Sync(){
  bool idle=active==null,online=trail.Count>0;
  legacy.IsEnabled=link.IsEnabled=user.IsEnabled=pass.IsEnabled=idle&&!online;
  connect.Content=online?"Disconnect":"Connect";connect.IsEnabled=idle;
  cancel.IsEnabled=!idle;files.IsEnabled=idle&&online;
  open.IsEnabled=idle&&online&&files.SelectedIndex>=0;
  back.IsEnabled=idle&&trail.Count>1;
  refresh.IsEnabled=online&&idle;
  upload.IsEnabled=online&&idle&&trail[^1].folder.Token!=null;
  clientStatus.Text=online?"●  Connected":idle?"Disconnected":"Connecting…";


 }
 async Task Connect(){
  if(client!=null){client.Dispose();client=null;trail.Clear();files.ItemsSource=null;path.Text="Shared with me";Note("Disconnected.");Sync();return;}
  await Run(async ()=>{
   var input=link.Text??"";
   var invite=Invitation.Parse(input);
   if(invite.Token==null&&legacy.IsChecked!=true)throw new IOException("This is an address only. Ask for Copy share link or choose separate login.");
   client=new(input,user.Text??"",pass.Text??"");pass.Clear();
   hostName.Text=new Uri(invite.Home).Host;
   client.Ready=ct=>WaitForTransfer(current,ct);
   await Load("/","Shared with me",false);
   link.Clear();Note("Connected to "+hostName.Text);
  });
 }
 async Task Run(Func<Task> action){
  if(active!=null)return;
  using var cts=new CancellationTokenSource();
  active=cts;current=Guid.Empty;progress.Value=0;Sync();Note("Contacting host…");
  try{await action();Finish(current,"Complete");}
  catch(Exception ex){
   Finish(current,"Interrupted");
   if(trail.Count==0){client?.Dispose();client=null;}
   Note(ex is OperationCanceledException?"Canceled or timed out.":ex is System.Net.Http.HttpRequestException?"Cannot reach the host or verify its certificate. Check the current invite, firewall and port forwarding.":ex.Message);
  }finally{active=null;Sync();clientStatus.Text=notice.Text;}
 }
 Task Selected(){
  if(!open.IsEnabled||files.SelectedIndex<0)return Task.CompletedTask;
  var entry=trail[^1].folder.Items[files.SelectedIndex];
  return Run(()=>Load(entry.Path,entry.Name.TrimEnd(' ','/'),false));
 }
 void Display(){
  path.Text=string.Join("    /    ",trail.Select(t=>t.title));
  files.ItemsSource=trail[^1].folder.Items.Select(i=>i.Name).ToArray();
  Note(trail[^1].folder.Token==null?"Read only":"Uploads allowed");
 }
 async Task Load(string target,string title,bool replace){
  async Task<string?> Save(long? length){
   var item=await StorageProvider.SaveFilePickerAsync(new(){SuggestedFileName=Path.GetFileName(title),Title="Save to a new filename",ShowOverwritePrompt=false});
   var dest=item?.TryGetLocalPath();
   if(dest==null)return null;
   if(File.Exists(dest))throw new IOException("Choose a new filename. Existing files are protected.");
   current=Begin(title,hostName.Text!,false,length);Note("Downloading…");return dest;
  }
  var view=await client!.Open(target,Save,(n,_)=>Report(current,n),active!.Token);
  if(view==null){progress.Value=100;Note("Download complete.");return;}
  if(replace)trail.RemoveAt(trail.Count-1);
  trail.Add((view,title));Display();
 }
 async Task Send(){
  var selected=await StorageProvider.OpenFilePickerAsync(new(){Title="Upload a file",AllowMultiple=false});
  var file=selected.FirstOrDefault()?.TryGetLocalPath();
  if(file==null)throw new OperationCanceledException();
  var last=trail[^1];Note("Uploading…");
  current=Begin(Path.GetFileName(file),hostName.Text!,true,new FileInfo(file).Length);
  await client!.Upload(last.folder,file,active!.Token,n=>Report(current,n));
  Finish(current,"Complete");current=Guid.Empty;
  await Load(last.folder.Path,last.title,true);progress.Value=100;Note("Upload complete.");
 }
}




