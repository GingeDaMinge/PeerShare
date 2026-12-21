using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

static class Invitation {
 public static string Pack(string home,string token){
  var u=new Uri(home);
  if(u.Scheme!="https")throw new ArgumentException("Start HTTPS sharing first.");
  var certificate=u.Fragment.Length>0?u.Fragment[1..]:"tls";
  return u.GetLeftPart(UriPartial.Authority)+"/invite#"+certificate+"."+token;
 }
 public static (string Home,string? Token) Parse(string input){
  var text=input.Trim();
  if(!Uri.TryCreate(text,UriKind.Absolute,out var u)||u.UserInfo.Length>0||u.Port<1)
   throw new ArgumentException("Paste the complete link supplied by the host.");
  bool legacy=u.Scheme=="peershare";
  if(!legacy && u.Scheme!="https")return (text,null);
  if(u.PathAndQuery!="/" && u.PathAndQuery!="/invite")
   throw new ArgumentException("Use Copy share link on the host, not an individual download URL.");
  if(u.PathAndQuery=="/" && u.Fragment.Length==0 && !legacy)return (text,null);
  var parts=u.Fragment.TrimStart('#').Split('.');
  bool pinned=Regex.IsMatch(parts[0],"^[a-fA-F0-9]{64}$");
  if(parts.Length==1 && pinned && u.PathAndQuery=="/")
   return (new UriBuilder("https",u.Host,u.Port){Fragment=parts[0]}.Uri.AbsoluteUri,null);
  if(parts.Length!=2||(!pinned&&parts[0]!="tls")||!Regex.IsMatch(parts[1],"^[A-F0-9]{64}$"))
   throw new ArgumentException("Incomplete invite. Copy the whole link including everything after #.");
  return (new UriBuilder("https",u.Host,u.Port){Fragment=pinned?parts[0]:""}.Uri.AbsoluteUri,parts[1]);
 }
}
partial class Dashboard {
 record Grant(Share Item,Account Owner,DateTime Until);
 readonly Dictionary<string,Grant> grants=new();
 static string Digest(string secret)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(secret)));
 void Revoke(){lock(gate)grants.Clear();}
 string Issue(Share share,string home){
  var secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
  var invite=Invitation.Pack(home,secret);
  lock(gate){
   if(!data.Shares.Contains(share)||permitted!=null&&permitted!=share.User)
    throw new IOException("Choose a share belonging to the current direct account.");
   foreach(var old in grants.Where(x=>x.Value.Item.Id==share.Id||x.Value.Until<=DateTime.UtcNow).ToArray())grants.Remove(old.Key);
   grants[Digest(secret)]=new(share,data.Accounts.Single(a=>a.Name==share.User),DateTime.UtcNow.AddHours(24));
  }
  return invite;
 }
 async Task CopyInvite(){
  if(!copyLink.IsEnabled)throw new IOException("Start Direct or Cloudflare sharing first.");
  if(shares.SelectedIndex<0)throw new IOException("Select one file or folder in Shares.");
  var share=data.Shares[shares.SelectedIndex];
  var home=directLink??address.Text!;
  if(!await Ask($"Anyone with the invite can access {share.Path}"+(share.Upload?" and upload files":" (read only)")+". It expires after 24 hours or when sharing stops. This replaces any previous invite for this share."))return;
  if(!copyLink.IsEnabled||home!=(directLink??address.Text))throw new IOException("Session changed. Try again.");
  await Clipboard!.SetTextAsync(Issue(share,home));
  Note(home.Contains('#')?"Link copied. Send privately. Paste in PeerShare Client and click Connect.":"Link copied. Send privately. Open in a browser or paste in PeerShare Client.");
 }
}

partial class Dashboard {
 static async Task Landing(HttpContext c){
  var nonce=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
  c.Response.Headers["Referrer-Policy"]="no-referrer";
  c.Response.Headers["Content-Security-Policy"]=$"default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-{nonce}'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'";
  c.Response.ContentType="text/html; charset=utf-8";
  await c.Response.WriteAsync($$$"""
<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width">
<title>PeerShare invitation</title>
<style>body{background:#10151f;color:#eff6ff;font:18px/1.6 system-ui;margin:12vh auto;max-width:32rem;padding:2rem}b{color:#60dfbd}button{font:inherit;background:#60dfbd;border:0;border-radius:10px;padding:.6rem 1rem;cursor:pointer}</style>
<b>PeerShare</b><h1>Shared with you</h1>
<p id="status">Use the full invitation link with JavaScript enabled.</p>
<button hidden id="open">Open share</button>
<script nonce="{{{nonce}}}">
const statusText=document.querySelector('#status'),button=document.querySelector('#open');
const share=location.hash.match(/^#tls\.([A-F0-9]{64})$/);
if(share){
 history.replaceState(null,'','/invite');
 statusText.textContent='Only open files from someone you trust. This invitation gives access to one shared item.';
 button.hidden=false;
 button.onclick=async()=>{
  button.disabled=true;
  try{
   const res=await fetch('/invite/session',{method:'POST',credentials:'same-origin',redirect:'error',headers:{Authorization:'Bearer '+share[1]}});
   if(res.status!==204)throw Error();
   location.replace('/');
  }catch{statusText.textContent='This invitation could not be opened. Ask the host for a new link.';button.disabled=false;}
 };
}else{statusText.textContent='Paste the complete invite into PeerShare Client or ask the host for a browser link.'}
</script>
""");
 }
}
