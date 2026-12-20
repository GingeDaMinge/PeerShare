partial class Dashboard {
 readonly TextBox link=Field("HTTPS or peershare:// home link",330),user=Field("Username",160),pass=Field("Password",170,true);
 readonly ListBox files=new(){Height=310};
 readonly TextBlock hostName=Txt("No host connected",16,true),info=Txt("Paste the home link below."),path=Txt("Shared with me",19,true);
 readonly Button connect,cancel,back,refresh,open,upload,browse;
 readonly List<(Listing folder,string title)> trail=new();
 Connection? client;
 CancellationTokenSource? active;
 Guid current;
 public Dashboard(bool check){
  connect=Btn("Connect",Connect,true);
  back=Do("Back",()=>{trail.RemoveAt(trail.Count-1);Display();Sync();});
  refresh=Btn("Refresh",()=>Run(()=>Load(trail[^1].folder.Path,trail[^1].title,true)));
  open=Btn("Open / Download",Selected,true);
  upload=Btn("Upload",()=>Run(Send));
  cancel=Do("Cancel transfer",()=>active?.Cancel());
  browse=Do("Browse shared files",()=>ShowPage(pages[1].page),true);
  browse.HorizontalAlignment=HorizontalAlignment.Stretch;
  var side=Stack(Txt("Current host",19,true),hostName,info,browse);
  var tools=Card(Stack(Row(link,user,pass,connect),Row(cancel,Txt("Verify the full link with the host. Passwords are not saved.",14))));
  var cancelFile=Do("Cancel",()=>active?.Cancel());
  var browser=Card(Stack(path,Row(back,refresh,open,upload,cancelFile),files,Txt("Double-click a file to save it. Uploads require a writable folder.",14)));
  files.DoubleTapped+=async (_,_)=>await Selected();
  files.SelectionChanged+=(_,_)=>Sync();
  Build("ClientSide",side,tools,("Files",browser));
  Closing+=(_,e)=>{if(active!=null){active.Cancel();e.Cancel=true;}else client?.Dispose();};
  Sync();
 }
 void UpdateSide(){}
 void Sync(){
  bool idle=active==null,online=trail.Count>0;
  link.IsEnabled=user.IsEnabled=pass.IsEnabled=idle&&!online;
  connect.Content=online?"Disconnect":"Connect";connect.IsEnabled=idle;
  cancel.IsEnabled=!idle;files.IsEnabled=idle&&online;
  open.IsEnabled=idle&&online&&files.SelectedIndex>=0;
  back.IsEnabled=idle&&trail.Count>1;
  refresh.IsEnabled=browse.IsEnabled=online&&idle;
  upload.IsEnabled=online&&idle&&trail[^1].folder.Token!=null;
  status.Text=online?"●  Connected":idle?"Disconnected":"Connecting…";
  hostName.Text=online?new Uri(link.Text!.Trim()).Host:"No host connected";
  info.Text=online?$"{user.Text}   •   {trail[0].folder.Items.Count} shared items":"Paste the home link below.";
 }
 async Task Connect(){
  if(client!=null){client.Dispose();client=null;trail.Clear();files.ItemsSource=null;path.Text="Shared with me";Note("Disconnected.");Sync();return;}
  await Run(async ()=>{
   client=new(link.Text??"",user.Text??"",pass.Text??"");pass.Clear();
   client.Ready=ct=>WaitForTransfer(current,ct);
   await Load("/","Shared with me",false);
   ShowPage(pages[1].page);
  });
 }
 async Task Run(Func<Task> action){
  if(active!=null)return;
  using var cts=new CancellationTokenSource();
  active=cts;current=Guid.Empty;Sync();Note("Contacting host…");
  try{await action();Finish(current,"Complete");}
  catch(Exception ex){
   Finish(current,"Interrupted");
   if(trail.Count==0){client?.Dispose();client=null;}
   Note(ex is OperationCanceledException?"Canceled or timed out.":ex.Message);
  }finally{active=null;Sync();}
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
   Home();current=Begin(title,user.Text!,false,length);Note("Downloading…");return dest;
  }
  var view=await client!.Open(target,Save,(n,_)=>Report(current,n),active!.Token);
  if(view==null){Note("Download complete.");return;}
  if(replace)trail.RemoveAt(trail.Count-1);
  trail.Add((view,title));Display();
 }
 async Task Send(){
  var selected=await StorageProvider.OpenFilePickerAsync(new(){Title="Upload a file",AllowMultiple=false});
  var file=selected.FirstOrDefault()?.TryGetLocalPath();
  if(file==null)throw new OperationCanceledException();
  var last=trail[^1];Home();Note("Uploading…");
  current=Begin(Path.GetFileName(file),user.Text!,true,new FileInfo(file).Length);
  await client!.Upload(last.folder,file,active!.Token,n=>Report(current,n));
  Finish(current,"Complete");current=Guid.Empty;
  await Load(last.folder.Path,last.title,true);Note("Upload complete.");
 }
}


