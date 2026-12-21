global using Avalonia;
global using Avalonia.Controls;
global using Avalonia.Layout;
global using Avalonia.Media;
global using Avalonia.Platform.Storage;
global using Avalonia.Threading;
global using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Controls.ApplicationLifetimes;
using System.Collections.Concurrent;
using System.Diagnostics;

class PulseApp : Application {
 [STAThread] static void Main(string[] args)=>AppBuilder.Configure<PulseApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
 public override void Initialize()=>Styles.Add(new FluentTheme());
 public override void OnFrameworkInitializationCompleted(){
  var desktop=(IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!;
  var check=desktop.Args?.Contains("--check-runtime")==true;
  var win=new Dashboard(check);
  desktop.MainWindow=win;
  if(check){
   win.ShowInTaskbar=false;win.Opacity=0;
   win.Opened+=(_,_)=>Dispatcher.UIThread.Post(()=>desktop.Shutdown(),DispatcherPriority.Background);
  }
  base.OnFrameworkInitializationCompleted();
 }
}

sealed class Meter {
 public readonly string File,User;
 public readonly bool Upload;
 public readonly long? Size;
 public long Done;
 public volatile TaskCompletionSource? Hold;
 public Task Ready(CancellationToken ct)=>Hold?.Task.WaitAsync(ct)??Task.CompletedTask;
 public void Toggle(){
  var old=Hold;
  if(old==null) Hold=new(TaskCreationOptions.RunContinuationsAsynchronously);
  else {Hold=null;old.TrySetResult();}
 }
 public string? State; public long Last; public double Rate;
 public Meter(string file,string user,bool up,long? size){File=file;User=user;Upload=up;Size=size;}
}

class Chart : Control {
 public readonly double[][] History={new double[121],new double[121]};
 public double Phase;
 public override void Render(DrawingContext dc){
  double w=Bounds.Width,h=Bounds.Height;
  if(w<1||h<1)return;
  double peak=Math.Max(1,History.Max(a=>a.Max())*1.12);
  for(int j=1;j<=4;j++)dc.DrawLine(new Pen(Brush.Parse("#325A5C")),new Point(0,h*j/4),new Point(w,h*j/4));
  for(int n=0;n<2;n++){
   var a=History[n];var color=n==0?"56E5BF":"C3ACFF";
   Point At(int j)=>new((j-Phase)*w/119,h-3-(h-8)*a[j]/peak);
   using var clip=dc.PushClip(new Rect(0,0,w,h));
   for(int f=0;f<2;f++){
    var geo=new StreamGeometry();
    using(var ctx=geo.Open()){
     ctx.BeginFigure(f==0?new Point(0,h):At(0),f==0);
     for(int j=0;j<a.Length;j++)ctx.LineTo(At(j));
     if(f==0)ctx.LineTo(new Point(w,h));
     ctx.EndFigure(f==0);
    }
    dc.DrawGeometry(f==0?Brush.Parse("#24"+color):null,f==1?new Pen(Brush.Parse("#"+color),2.6):null,geo);
   }
  }
 }
}

partial class Dashboard : Window {
 static IBrush ColorOf(string s)=>Brush.Parse(s);
 static readonly IBrush Teal=ColorOf("#007970");
 static TextBlock Txt(string text,int size=15,bool strong=false)=>new(){Text=text,FontSize=size,FontWeight=strong?FontWeight.SemiBold:FontWeight.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 static StackPanel Stack(params Control[] items){
  var p=new StackPanel{Spacing=14};foreach(var c in items)p.Children.Add(c);return p;
 }
 static StackPanel Row(params Control[] items){
  var p=Stack(items);p.Orientation=Orientation.Horizontal;p.Spacing=10;return p;
 }
 static Grid Pair(Control a,Control b,string widths="*,*"){
  var grid=new Grid{ColumnDefinitions=new ColumnDefinitions(widths)};
  grid.Children.Add(a);grid.Children.Add(b);Grid.SetColumn(b,1);return grid;
 }
 static TextBox Field(string hint,int width,bool secret=false)=>new(){Watermark=hint,Width=width,PasswordChar=secret?'●':'\0',MinHeight=39,VerticalContentAlignment=VerticalAlignment.Center,CornerRadius=new(8)};
 Button Btn(string label,Func<Task> action,bool primary=false){
  var b=new Button{Content=label,MinHeight=39,Padding=new Thickness(16,8),CornerRadius=new(9),HorizontalContentAlignment=HorizontalAlignment.Center};
  if(primary){b.Background=Teal;b.Foreground=Brushes.White;}
  b.Click+=async (_,_)=>{try{await action();}catch(Exception e){Note(e.Message);}};
  return b;
 }
 Button Do(string label,Action action,bool primary=false)=>Btn(label,()=>{action();return Task.CompletedTask;},primary);
 readonly List<Border> surfaces=new();
 Border Card(Control child){
  var b=new Border{Padding=new Thickness(23),CornerRadius=new(18),Child=child,Background=Surface};
  surfaces.Add(b);return b;
 }
 bool Dark=>ActualThemeVariant==ThemeVariant.Dark;
 IBrush Surface=>Dark?ColorOf("#1B2332"):Brushes.White;
 void Paint(){
  Background=ColorOf(Dark?"#10151F":"#EFF3F8");Foreground=ColorOf(Dark?"#F1F5FF":"#172138");
  foreach(var b in surfaces)b.Background=Surface;
 }
 readonly TextBlock notice=Txt(""),status=Txt("",14,true),down=Txt("↓   0 B/s",19,true),up=Txt("↑   0 B/s",19,true);
 readonly Chart chart=new(){Height=131,ClipToBounds=true};
 readonly ContentControl body=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch};
 readonly StackPanel nav=Row(); readonly Avalonia.Controls.Primitives.UniformGrid feed=new(){Columns=1};
 readonly CheckBox reduce=new(){Content="Reduce motion",VerticalAlignment=VerticalAlignment.Center};
 readonly List<(Button button,Control page)> pages=new();
 readonly ConcurrentDictionary<Guid,Meter> meters=new();
 readonly Dictionary<Guid,(Border box,TextBlock desc,ProgressBar bar,TextBlock count,Button pause)> rows=new();
 readonly long[] traffic=new long[2];
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(33)};
 partial void AnimatePeople(double seconds);
 readonly Stopwatch clock=Stopwatch.StartNew();
 double sampled;
 void Note(string message){notice.Text=message;}
 void PageTab(string name,Control page){
  var b=Do(name,()=>ShowPage(page));pages.Add((b,page));if(name=="Client")nav.Children.Insert(1,b);else nav.Children.Add(b);
 }
 void ShowPage(Control page){
  foreach(var item in pages){
   item.button.Background=item.page==page?Teal:Brushes.Transparent;
   if(item.page==page)item.button.Foreground=Brushes.White;else item.button.ClearValue(Button.ForegroundProperty);
  }
  body.Content=page;
 }
 void Home()=>ShowPage(pages[0].page);
 void Build(string title,Control side,Control tools,params (string title,Control page)[] tabs){
  Title=title+"   •   PeerShare";Width=1140;Height=810;MinWidth=1030;MinHeight=690;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
    var preferences=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PeerShare",title+".appearance");
  var mode=new ComboBox{ItemsSource=new[]{"System","Light","Dark"},SelectedIndex=0,Width=112,VerticalAlignment=VerticalAlignment.Center};
    void Apply()=>Application.Current!.RequestedThemeVariant=mode.SelectedIndex switch{1=>ThemeVariant.Light,2=>ThemeVariant.Dark,_=>ThemeVariant.Default};
  try{
   if(File.Exists(preferences)){
    var pref=int.Parse(File.ReadAllText(preferences));
    mode.SelectedIndex=Math.Clamp(pref%3,0,2);
    reduce.IsChecked=pref>=3;
   }
  }catch(Exception){Note("Using default appearance.");}
  Apply();
  void Remember(){
   Apply();
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(preferences)!);
    File.WriteAllText(preferences,(mode.SelectedIndex+(reduce.IsChecked==true?3:0)).ToString());
   }catch(Exception){Note("Could not save appearance.");}
  }
  mode.SelectionChanged+=(_,_)=>Remember();
  reduce.IsCheckedChanged+=(_,_)=>Remember();
  var mark=Txt("⇄",23,true);mark.Foreground=Brushes.White;mark.HorizontalAlignment=HorizontalAlignment.Center;
  var brand=Row(new Border{Background=Teal,CornerRadius=new(10),Width=39,Height=39,Child=mark},Txt(title,22,true));
  brand.Margin=new Thickness(0,0,21,0);
  var top=Pair(Row(brand,nav),Row(reduce,mode),"*,Auto");
  down.Foreground=ColorOf("#56E5BF");up.Foreground=ColorOf("#C3ACFF");
  var heading=Txt("Network activity",19,true);heading.Foreground=Brushes.White;
  var legend=Txt("Last 60 seconds",13);legend.Foreground=ColorOf("#A8D8D3");
  var graph=new Border{CornerRadius=new(18),Padding=new Thickness(24),Background=ColorOf("#103F41"),Margin=new Thickness(0,0,16,0),
    Child=Stack(Pair(heading,legend,"*,Auto"),chart,Pair(down,up))};
  var overview=Stack(Pair(graph,Card(side),"1.8*,1*"),tools,Txt("Transfers",19,true),feed);
  PageTab("Host",overview);
  foreach(var t in tabs)PageTab(t.title,t.page);
  Home();
  notice.TextWrapping=TextWrapping.Wrap;notice.FontSize=14;
  var root=new DockPanel{Margin=new Thickness(28,22)};
  top.Margin=new Thickness(0,0,0,20);
  DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
  var footer=Pair(status,notice,"Auto,*");notice.Margin=new Thickness(20,0,0,0);footer.Margin=new Thickness(0,13,0,0);
  DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
  root.Children.Add(new ScrollViewer{Content=body,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled});
  Content=root;
  ActualThemeVariantChanged+=(_,_)=>Paint();Paint();
  timer.Tick+=(_,_)=>Tick();timer.Start();Closed+=(_,_)=>timer.Stop();
  Tick();
 }
 readonly TextBlock idle=Txt("No transfers yet. Live progress will appear here.",15);
 Guid Begin(string file,string user,bool upload,long? size){
  foreach(var item in meters.Where(m=>m.Value.State!=null).Take(Math.Max(0,meters.Count-5)))meters.TryRemove(item.Key,out _);
  var id=Guid.NewGuid();meters[id]=new(file,user,upload,size);return id;
 }
 void Report(Guid id,long bytes){
  if(!meters.TryGetValue(id,out var m))return;
  long old=Interlocked.Exchange(ref m.Done,bytes);
  Interlocked.Add(ref traffic[m.Upload?1:0],bytes-old);
 }
 Task WaitForTransfer(Guid id,CancellationToken ct)=>meters.TryGetValue(id,out var meter)?meter.Ready(ct):Task.CompletedTask;
 void Finish(Guid id,string state){if(meters.TryGetValue(id,out var m))Volatile.Write(ref m.State,state);}
 static string Size(long bytes)=>bytes switch{<1000=>bytes+" B",<1000000=>$"{bytes/1000d:0.#} KB",<1000000000=>$"{bytes/1e6:0.00} MB",_=>$"{bytes/1e9:0.00} GB"};
 void Tick(){
  ClientProgress();
  var dt=clock.Elapsed.TotalSeconds-sampled;
  bool sample=dt>=.5;
  if(sample){
   sampled=clock.Elapsed.TotalSeconds;
   for(int i=0;i<2;i++){
    var a=chart.History[i];Array.Copy(a,1,a,0,a.Length-1);
    a[^1]=Interlocked.Exchange(ref traffic[i],0)/dt;
    (i==0?down:up).Text=(i==0?"↓   ":"↑   ")+Size((long)a[^1])+"/s";
   }
   UpdateSide();
  }
  AnimatePeople(reduce.IsChecked==true?0:clock.Elapsed.TotalSeconds);
  if(sample||reduce.IsChecked!=true && (meters.Count>0 && chart.History.Any(a=>a.Any(x=>x>0)))){
   chart.Phase=sample||reduce.IsChecked==true?0:Math.Min(1,dt*2);chart.InvalidateVisual();
  }
  foreach(var key in rows.Keys.Where(k=>!meters.ContainsKey(k)).ToArray()){
   var box=rows[key].box;feed.Children.Remove(box);surfaces.Remove(box);rows.Remove(key);
  }
  if(rows.Count==0&&feed.Children.Count==0)feed.Children.Add(idle);
  foreach(var (id,m) in meters){
   if(!rows.TryGetValue(id,out var row)){
    feed.Children.Remove(idle);
    var count=Txt("",14,true);var desc=Txt("",14);var bar=new ProgressBar{Minimum=0,Maximum=100,Height=8,Foreground=ColorOf(m.Upload?"#9061DB":"#079C8B"),CornerRadius=new(4)};
    var pause=Do("Pause",()=>m.Toggle());pause.MinHeight=28;pause.Padding=new Thickness(10,3);
    var box=Card(Stack(Pair(Txt((m.Upload?"↑   ":"↓   ")+m.File,17,true),count,"*,Auto"),bar,Pair(desc,pause,"*,Auto")));
    box.Margin=new Thickness(4,5);rows[id]=row=(box,desc,bar,count,pause);feed.Children.Insert(0,box);feed.Columns=rows.Count>1?2:1;
   }
   long done=Interlocked.Read(ref m.Done);var end=Volatile.Read(ref m.State);
   if(sample){m.Rate=(done-m.Last)/dt;m.Last=done;} double value=end=="Complete"?100:m.Size>0?Math.Min(99.9,100d*done/m.Size.Value):0;
   var diff=value-row.bar.Value;
   row.bar.Value=reduce.IsChecked==true||Math.Abs(diff)<.1?value:row.bar.Value+diff*.28;
   row.bar.IsIndeterminate=m.Size==null&&end==null&&reduce.IsChecked!=true;
   row.pause.IsVisible=end==null;
   row.pause.Content=m.Hold==null?"Pause":"Resume";
   if(m.Hold!=null && end==null){end="Paused";row.bar.IsIndeterminate=false;}
   row.count.Text=Size(done)+(m.Size.HasValue?" / "+Size(m.Size.Value):"");
   row.desc.Text=m.User+"    •    "+(m.Upload?"Upload":"Download")+"    •    "+(end??(m.Size.HasValue?$"{value:F1}%":"Receiving"))+(end==null?"    •    "+Size((long)m.Rate)+"/s":"");
  }
 }
}





