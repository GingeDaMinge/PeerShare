using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

static class Invitation {
 public static string Pack(string home,string token){
  var u=new Uri(home);
  var fingerprint=u.Scheme=="https"?"tls":u.Fragment.TrimStart('#');
  if(u.Scheme!="https" && u.Scheme!="peershare")throw new ArgumentException("Start HTTPS sharing first.");
  return $"peershare://{u.Host}:{u.Port}/#{fingerprint}.{token}";
 }
 public static (string Home,string? Token) Parse(string input){
  var text=input.Trim();
  if(!text.StartsWith("peershare://",StringComparison.OrdinalIgnoreCase))return (text,null);
  if(!Uri.TryCreate(text,UriKind.Absolute,out var u)||u.UserInfo.Length>0||u.PathAndQuery!="/"||u.Port<1)
   throw new ArgumentException("Paste the full PeerShare invite, including the part after #.");
  var pieces=u.Fragment.TrimStart('#').Split('.');
  if(pieces.Length==1)return (text,null);
  if(pieces.Length!=2||!Regex.IsMatch(pieces[1],"^[A-F0-9]{64}$"))throw new ArgumentException("Incomplete invite. Ask the host to copy a fresh invite.");
  var home=pieces[0]=="tls"?new UriBuilder("https",u.Host,u.Port).Uri.AbsoluteUri:
    $"peershare://{u.Host}:{u.Port}/#{pieces[0]}";
  return (home,pieces[1]);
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
  Note("Invite copied. Send it privately. The recipient pastes it in Client and clicks Connect.");
 }
}
