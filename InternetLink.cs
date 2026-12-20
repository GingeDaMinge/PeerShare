using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

partial class Dashboard {
    readonly Button direct=new(){Text="Copy download link",AutoSize=true,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(43,65,100),Enabled=false};

    static string DownloadLink(string home,Share share,string selected){
        var root=Path.GetFullPath(share.Path);
        var file=Path.GetFullPath(selected);
        var relative=Path.GetRelativePath(root,file);
        if(relative=="." && File.Exists(root))relative="";
        else if(!Directory.Exists(root)||Path.IsPathRooted(relative)||relative==".."||
                relative.StartsWith("..\\",StringComparison.Ordinal)||relative.Contains(':'))
            throw new IOException("Choose a file inside the selected shared folder.");
        if(!File.Exists(file)||!Safe(file)||Path.GetFileName(file).StartsWith(".peershare-",StringComparison.OrdinalIgnoreCase))
            throw new IOException("This file is unavailable for sharing.");
        return new Uri(new Uri(home),Link(share.Id,relative)).AbsoluteUri;
    }

    void CopyDownload(){
        try {
            if(shares.SelectedIndex<0){MessageBox.Show("Select a file or folder in the shared items list first.");return;}
            var share=data.Shares[shares.SelectedIndex];
            var file=share.Path;
            if(Directory.Exists(file)){
                using var picker=new OpenFileDialog{InitialDirectory=file,Title="Choose one file inside the shared folder",RestoreDirectory=true};
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                file=picker.FileName;
            }
            if(!copyLink.Enabled || tunnel is not {HasExited:false})throw new IOException("Start Internet sharing first.");
            Clipboard.SetText(DownloadLink(address.Text,share,file));
            MessageBox.Show(this,$"Browser download link copied for {Path.GetFileName(file)}. The recipient must sign in as {share.User}. Send the password separately.","HostSide");
        }catch(Exception ex){MessageBox.Show(ex.Message,"Download link");}
    }
    readonly TextBox address=new(){Width=410,ReadOnly=true,Text="Start the server to enable Internet sharing."};
    readonly Button internet=new(){Text="Share online",AutoSize=true,Enabled=false};
    readonly Button copyLink=new(){Text="Copy public link",AutoSize=true,Enabled=false};
    volatile string? publicHost;
    Process? tunnel;
    CancellationTokenSource? session;

    void AddSharing(FlowLayoutPanel root){
        var row=new FlowLayoutPanel{Width=910,Height=52};
        row.Controls.AddRange(new Control[]{internet,address,copyLink});
        direct.Click+=(_,_)=>CopyDownload();
        copyLink.EnabledChanged+=(_,_)=>direct.Enabled=copyLink.Enabled;
        root.Controls.Add(row);
        internet.Click+=async (_,_)=>await ShareOnline();
        copyLink.Click+=(_,_)=>{
            try { Clipboard.SetText(address.Text); }
            catch(Exception ex){MessageBox.Show(ex.Message);}
        };
        FormClosing+=(_,_)=>Disconnect();
    }

    void Disconnect(){
        publicHost=null; session?.Cancel();
        session=null;
        var child=tunnel;
        tunnel=null;
        try { if(child is {HasExited:false}) child.Kill(); }
        catch(InvalidOperationException){}
        catch(System.ComponentModel.Win32Exception ex){ MessageBox.Show("Check cloudflared in Task Manager: "+ex.Message); }
        child?.Dispose();
        copyLink.Enabled=false;
        internet.Text="Share online";
        address.Text="Internet sharing off";
    }

    async Task ShareOnline(){
        if(session!=null){Disconnect();return;}
        if(server==null)return;
        if(!data.Shares.Any(s=>data.Accounts.Any(a=>a.Name==s.User))){
            MessageBox.Show("Create an account and assign a file or folder first.");return;
        }
        if(MessageBox.Show(this,"Create a temporary public link through Cloudflare? All configured accounts and their shares will be available behind the login. Cloudflare terminates HTTPS and can see credentials and file contents. Use unique passwords and non-sensitive test files only. Large transfers may be interrupted.","Share online",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        using var current=new CancellationTokenSource();
        session=current;
        var token=current.Token;
        internet.Text="Stop sharing";
        try{
            address.Text="Checking Cloudflare helper...";
            var path=Path.Combine(AppContext.BaseDirectory,"cloudflared.exe");
            var hash=Environment.Is64BitProcess ?
                "6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264" :
                "017709a6d7e6bebb1e6691a0e856002a78ba1431531a31495ce85a04c69305b1";
            using(var file=File.OpenRead(path)){
                if(!Convert.ToHexString(await SHA256.HashDataAsync(file,token)).Equals(hash,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Cloudflare helper mismatch. Extract the complete ZIP or reinstall.");
            }
            token.ThrowIfCancellationRequested();
            address.Text="Connecting to Cloudflare...";
            var ready=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            publicHost=Guid.NewGuid().ToString("N")+".invalid";
            var child=new Process { StartInfo=new ProcessStartInfo(path,$"tunnel --no-autoupdate --http-host-header {publicHost} --url http://127.0.0.1:8787"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,
                WorkingDirectory=AppContext.BaseDirectory
            }};
            void Read(object sender,DataReceivedEventArgs e){
                var m=Regex.Match(e.Data??"", @"https://[a-z0-9-]+\.trycloudflare\.com(?=[\s/|]|$)");
                if(m.Success)ready.TrySetResult(m.Value+"/");
            }
            child.ErrorDataReceived+=Read;
            child.OutputDataReceived+=Read;
            child.Start();
            tunnel=child;
            child.BeginErrorReadLine();
            child.BeginOutputReadLine();
            var exit=child.WaitForExitAsync(token);
            var timeout=Task.Delay(45000,token);
            var first=await Task.WhenAny(exit,ready.Task,timeout);
            token.ThrowIfCancellationRequested();
            if(first!=ready.Task)throw new IOException("Cloudflare connection failed. Check your connection and any existing cloudflared configuration.");
            var url=await ready.Task;
            address.Text="Checking public login...";
            using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(5)};
            for(int i=0;i<20 && !exit.IsCompleted;i++){
                try {
                    using var reply=await http.GetAsync(url,token);
                    if((int)reply.StatusCode==401 && reply.Headers.WwwAuthenticate.Any(h=>h.Scheme=="Basic" && h.Parameter=="realm=\"HostSide\", charset=\"UTF-8\"")){
                        token.ThrowIfCancellationRequested();
                        address.Text=url;
                        copyLink.Enabled=true;
                        await exit;
                        token.ThrowIfCancellationRequested();
                        throw new IOException("The tunnel closed. Choose Share online to reconnect.");
                    }
                }catch(HttpRequestException){}catch(TaskCanceledException)when(!token.IsCancellationRequested){}
                await Task.Delay(1500,token);
            }
            throw new IOException("The public login did not respond. Check your network and try again.");
        }catch(Exception ex){
            if(session==current){Disconnect();MessageBox.Show(ex.Message,"Internet sharing");}
        }
    }
}



