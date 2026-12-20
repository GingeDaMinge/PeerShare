static class Program {
    [STAThread] static void Main(string[] args){
        ApplicationConfiguration.Initialize();
        using var app=new ClientWindow();
        if(args.Contains("--check-runtime")){_=app.Handle;return;}
        Application.Run(app);
    }
}
sealed class ClientWindow:Form {
    readonly TextBox link=new(){PlaceholderText="https://…trycloudflare.com/",Width=420};
    readonly TextBox user=new(){PlaceholderText="Username",Width=180};
    readonly TextBox pass=new(){PlaceholderText="Password",UseSystemPasswordChar=true,Width=180};
    readonly ListView list=new(){View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,
        BorderStyle=BorderStyle.None,Dock=DockStyle.Fill,BackColor=Color.FromArgb(31,43,63),ForeColor=Color.White};
    readonly Label status=new(){AutoEllipsis=true,Dock=DockStyle.Fill,Text="Only connect to a host you trust. Your password is not saved."};
    readonly Label path=new(){AutoEllipsis=true,Dock=DockStyle.Fill};
    readonly ProgressBar meter=new(){Dock=DockStyle.Fill};
    readonly Button connect=ButtonFor("Connect",true),back=ButtonFor("Back"),refresh=ButtonFor("Refresh"),
        open=ButtonFor("Open / Download",true),upload=ButtonFor("Upload"),cancel=ButtonFor("Cancel");
    Connection? client;
    CancellationTokenSource? active;
    readonly List<(Listing View,string Name)> trail=new();
    static Button ButtonFor(string text,bool accent=false){
        var b=new Button{Text=text,AutoSize=true,Height=36,FlatStyle=FlatStyle.Flat,Padding=new(8,2,8,2),
            BackColor=accent?Color.FromArgb(30,105,202):Color.FromArgb(47,64,92),ForeColor=Color.White};
        b.FlatAppearance.BorderSize=0;
        return b;
    }
    public ClientWindow(){
        Text="ClientSide  •  PeerShare";
        Font=new("Segoe UI",10);
        BackColor=Color.FromArgb(17,26,42);ForeColor=Color.White;
        ClientSize=new(952,640);MinimumSize=new(920,540);StartPosition=FormStartPosition.CenterScreen;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,Padding=new(24),RowCount=9};
        Controls.Add(layout);
        layout.ColumnStyles.Add(new(SizeType.Percent,100));
        void Row(Control c,int h){
            int i=layout.RowStyles.Count;
            layout.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
            layout.Controls.Add(c,0,i);
        }
        void Strip(int height,params Control[] controls){
            var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Margin=Padding.Empty};
            panel.Controls.AddRange(controls); Row(panel,height);
        }
        Row(new Label{Text="ClientSide",Font=new("Segoe UI",24,FontStyle.Bold),Dock=DockStyle.Fill},56);
        Row(new Label{Text="HostSide link and account",Dock=DockStyle.Fill},25);
        Strip(58,link,user,pass);
        Strip(54,connect,back,refresh,open,upload,cancel);
        Row(path,30);
        list.Columns.Add("Shared items",620); list.Columns.Add("Action",170);
        Row(list,0);
        Row(new Label(),10);Row(meter,14);Row(status,32);
        connect.Click+=(_,_)=>{
            if(client!=null){Logout();return;}
            Run(async ct=>{
                client=new(link.Text,user.Text,pass.Text);
                pass.Clear();
                await Browse("/", "Shared with me",false,ct);
            });
        };
        refresh.Click+=(_,_)=>Run(ct=>Browse(trail[^1].View.Path,trail[^1].Name,true,ct));
        back.Click+=(_,_)=>{trail.RemoveAt(trail.Count-1);Display();Sync();};
        list.SelectedIndexChanged+=(_,_)=>Sync();
        open.Click+=(_,_)=>OpenSelected();
        list.ItemActivate+=(_,_)=>OpenSelected();
        upload.Click+=(_,_)=>{
            using var pick=new OpenFileDialog();
            if(pick.ShowDialog(this)!=DialogResult.OK)return;
            Run(async ct=>{
                var last=trail[^1];
                status.Text="Uploading "+Path.GetFileName(pick.FileName);
                await client!.Upload(last.View,pick.FileName,ct);
                await Browse(last.View.Path,last.Name,true,ct);
                status.Text="Upload complete.";
            });
        };
        cancel.Click+=(_,_)=>active?.Cancel();
        FormClosing+=(_,e)=>{if(active!=null){active.Cancel();e.Cancel=true;}else client?.Dispose();};
        Sync();
    }
    void Logout(){
        client?.Dispose();client=null;pass.Clear();trail.Clear();list.Items.Clear();
        status.Text="Disconnected.";Sync();
    }
    void Sync(){
        bool idle=active==null, online=trail.Count>0;
        link.Enabled=user.Enabled=pass.Enabled=idle&&!online;
        connect.Enabled=idle;connect.Text=online?"Disconnect":"Connect";
        back.Enabled=idle&&trail.Count>1;refresh.Enabled=idle&&online;
        open.Enabled=idle&&online&&list.SelectedItems.Count>0;
        upload.Enabled=idle&&online&&trail[^1].View.Token!=null;
        cancel.Enabled=!idle;list.Enabled=idle;
        path.Text=online?string.Join("   /   ",trail.Select(t=>t.Name)):"No host connected";
        AcceptButton=online?open:connect;
    }
    void Display(){
        list.BeginUpdate(); list.Items.Clear();
        foreach(var entry in trail[^1].View.Items){
            list.Items.Add(new ListViewItem(new[]{entry.Name,entry.Name.EndsWith(" /")?"Browse":"Open / save"}){Tag=entry});
        }
        list.EndUpdate(); status.Text=$"{list.Items.Count} items   •   "+(trail[^1].View.Token==null?"Read only":"Uploads allowed");
    }
    async void Run(Func<CancellationToken,Task> work){
        if(active!=null)return;
        using var cts=new CancellationTokenSource();
        active=cts;Sync();meter.Style=ProgressBarStyle.Marquee;status.Text="Contacting host…";
        try{await work(cts.Token);}
        catch(Exception ex){
            if(trail.Count==0)Logout();
            status.Text=ex is OperationCanceledException?"Canceled or timed out.":ex.Message;
        }finally{active=null;meter.Style=ProgressBarStyle.Blocks;meter.Value=0;Sync();}
    }
    void OpenSelected(){
        if(open.Enabled && list.SelectedItems[0].Tag is Entry e)
            Run(ct=>Browse(e.Path,e.Name.TrimEnd(' ','/'),false,ct));
    }
    async Task Browse(string target,string title,bool replace,CancellationToken ct){
        string? Save(){
            using var dialog=new SaveFileDialog{FileName=Path.GetFileName(title),OverwritePrompt=true};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return null;
            if(File.Exists(dialog.FileName))throw new IOException("Choose a new filename to avoid overwriting an existing file.");
            status.Text="Downloading "+title;
            return dialog.FileName;
        }
        var operation=active;
        void Progress(long bytes,long? length)=>BeginInvoke((Action)(()=>{
            if(active!=operation)return;
            status.Text=$"Downloading {title}   •   {bytes/1048576d:N1} MB";
            if(length>0){meter.Style=ProgressBarStyle.Blocks;meter.Value=(int)Math.Min(100,100d*bytes/length.Value);}
        }));
        var result=await client!.Open(target,Save,Progress,ct);
        if(result==null){status.Text="Download complete.";return;}
        if(replace)trail.RemoveAt(trail.Count-1);
        trail.Add((result,title));Display();
    }
}
