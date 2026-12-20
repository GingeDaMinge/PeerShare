# PeerShare
Native Windows Forms file-sharing prototype using ASP.NET Core. Read-only shares, per-account access and download rate limits. One concurrent download per account; zero Mbps means unlimited. Passwords are salted PBKDF2 hashes. Settings live in LocalAppData, not the repository.

## Build
Install the .NET 8 SDK on Windows, run build.bat, then launch publish/PeerShare.exe. Alternatively download the Windows build artifact from Actions.

## Use
Create an account with a unique password of at least 12 characters. Select the account, add files or folders, and start the server. Test at http://127.0.0.1:8787. To change a rate, save the account again with a password. Changes affect new requests, not active transfers.

## Remote access
The server deliberately binds to loopback only. Use a trusted HTTPS reverse proxy or authenticated private overlay that forwards to 127.0.0.1:8787. For example, a configured Cloudflare Tunnel with Access enabled can publish the local service through a domain you control. Do not expose plain HTTP or forward the port directly. Share the HTTPS address and credentials separately. PC must stay awake and app running. Review tunnel provider terms and limits for large file transfers.

## Limitations
Prototype, not security audited or Windows tested. No upload, resumable downloads, global bandwidth cap, login rate limiter, or transfer dashboard. Do not share sensitive files until reviewed; do not share directories writable by untrusted local users. Reparse points are rejected but filesystem changes during a request can race checks. Existing downloads are not revoked immediately. Use an access gateway with brute-force protection. No installer or code signing included.
