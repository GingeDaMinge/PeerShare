# PeerShare for Windows

Share selected files from one PC with another person. **HostSide** runs on the PC that holds the files. The recipient can use **ClientSide** or just a browser. Both computers need to be online at the same time.

[Windows downloads](https://github.com/GingeDaMinge/PeerShare/releases/tag/v0.6.0) · [Direct HTTPS setup](#direct-https) · [Troubleshooting](#troubleshooting)

| HostSide · share from your PC | ClientSide · browse and transfer |
| --- | --- |
| [![Dark HostSide dashboard](screenshots/hostside.png)](screenshots/hostside.png) | [![Light ClientSide dashboard](screenshots/clientside.png)](screenshots/clientside.png) |

*App screenshots use sample data. Click either image to enlarge.*

## Pulse dashboard

Both Windows apps use Avalonia UI. Select **System** to follow the Windows light or dark appearance, or choose **Light** or **Dark** independently. **Reduce motion** disables smooth scrolling of the chart and progress interpolation. Each app remembers its preferences in the current Windows profile.

The **Overview** chart measures file data over the last minute. Green is downloads and purple is uploads, named from the recipient’s perspective in both apps. The graph shows bytes per second. Account caps use bits per second. HostSide shows recently authenticated users, not a guaranteed list of open browsers. A pulsing dot indicates an active transfer.

Open **Overview** to see active and recent transfers. Use **Pause** and **Resume** during a transfer. Pausing temporarily stops the app from processing more chunks. Buffered data may still move and long pauses can time out. This does not resume an interrupted session. Browser uploads without a known file length show bytes received instead of a percentage.

## Which option do I need?

| What you want to do | What to use | Link to send or request |
| --- | --- | --- |
| Share files and decide who gets access | **HostSide** | Generate either link below |
| Browse folders and transfer files in a Windows app | **ClientSide** | **Copy direct link** or **Copy public link** |
| Browse in a web browser without installing anything | **Any browser** | Cloudflare or a trusted HTTPS link |
| Download one file in a browser | **Any browser** | **Copy download link** from the host |

> **Testing release.** Use non-sensitive files and a unique password. In Cloudflare mode, Cloudflare handles HTTPS and can see credentials and contents. These builds are unsigned and have not been security audited.

## Windows downloads · 0.6.0

Choose **64-bit** for most PCs. Check **Settings → System → About → System type** if unsure. Choose just one package for your role.

| App | Windows | Installer EXE | No installation ZIP |
| --- | --- | --- | --- |
| **HostSide** | 64-bit (x64) | [Install HostSide](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/HostSide-Setup-x64.exe) | [Portable HostSide](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/HostSide-Portable-x64.zip) |
| **HostSide** | 32-bit (x86) | [Install HostSide](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/HostSide-Setup-x86.exe) | [Portable HostSide](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/HostSide-Portable-x86.zip) |
| **ClientSide** | 64-bit (x64) | [Install ClientSide](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/ClientSide-Setup-x64.exe) | [Portable ClientSide](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/ClientSide-Portable-x64.zip) |
| **ClientSide** | 32-bit (x86) | [Install ClientSide](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/ClientSide-Setup-x86.exe) | [Portable ClientSide](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/ClientSide-Portable-x86.zip) |

[All release files](https://github.com/GingeDaMinge/PeerShare/releases/tag/v0.6.0) · [SHA-256 checksums](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.6.0/SHA256SUMS.txt)

- **Installer** — Installs for the current user. Setup checks Windows compatibility and tests the bundled runtime before copying files. Windows may show an unknown publisher warning. Verify the file using PowerShell `Get-FileHash .\filename.exe` and compare it with the checksum list.
- **Portable** — Extract the entire ZIP into a new folder. Open **HostSide.exe** or **ClientSide.exe**. Leave the host’s cloudflared.exe beside HostSide.exe. Both apps include .NET 8. The client needs no tunnel software.
- **Upgrading from PeerShare 0.3–0.5** — Close the old host, then install HostSide or extract its ZIP separately. HostSide uses the previous settings at `%LOCALAPPDATA%\PeerShare\settings.json` for the current Windows user, even in portable mode. Review existing users and paths before going online. Only one host can use the local port at a time.

## HostSide · share from your PC

1. Open **People** and create a username without a colon and a unique password of at least 12 characters. Enter the account’s download limit in Mbps and click **Save account**. Saving the same name replaces its password and cap. Keep passwords separate from the link.
2. Open **Shares** and select that account. Choose **Add files** for specific files or **Add folder** for a directory and its contents. Folders include future additions. To permit uploads, check **Allow uploads to new folder share** before adding the folder. Use a dedicated empty folder for incoming files. Files alone are read-only.
3. Review every account and share. The public connection serves all configured accounts, each with its own permissions. The global download limit applies across accounts. Click **Apply cap** after changing it. Zero means unlimited. For example, 8 Mbps is roughly 1 MB/s before overhead. Uploads are not bandwidth capped.
4. Return to **Overview** and click **Start server**. Test the login locally at http://127.0.0.1:8787/ on the host PC. That address only works on the host. Do not forward port 8787.
5. **Choose one route.** For your own IP address, follow [Direct HTTPS](#direct-https) below. For Cloudflare, click **Share online** and confirm. Wait for the public login check to finish. The app uses a temporary HTTPS address ending in trycloudflare.com. No domain or router changes are needed.
6. Choose a link below. Send it to the intended person and send their login details separately. Keep HostSide open, the PC awake and the files in place.
7. **Stop sharing** ends internet access. **Stop server** also stops local access. A new Quick Tunnel gets a new URL. Use **Remove share** to revoke a path or **Remove** to remove an account and its shares. Already downloaded copies remain with the recipient. An active download can continue after a permission change.

### Give access to a collection

Click **Copy public link**. The recipient can paste this home link into ClientSide or open it in a browser. Each account sees only the items assigned to it.

### Send one browser download

Open **Shares**, select a row in the shared items list and click **Copy download link** below it. For a shared folder, choose a file inside it. Paste the copied link into a message. The recipient opens it in a browser, signs in if prompted, and saves the file. The browser may remember the login for that session.

The link contains no password. It is a shortcut to the file, not a one-time permission. For access to just one file, create an account with only that file assigned. A folder share grants access to its other contents too.

## Direct HTTPS

Use this option for trusted peers when you control a reachable public IPv4 address. File traffic goes straight to HostSide. Direct mode does not use cloudflared or its proxy limits. It does not impose an application file-size cap. Available storage, bandwidth, filesystem limits and connection stability still matter.

![Direct HTTPS settings using example addresses](screenshots/direct.png)

1. **Prepare one account.** Assign only the intended files. On **Overview**, select **Start server**. Leave **Share online** off, or stop the current tunnel.
2. **Select Direct.** Enter your static public IPv4 address or a DNS hostname pointing directly to it. Do not include a scheme, port or path. Choose the PC’s local IPv4 in **This PC**. The screenshot uses example addresses.
3. **Allow a route to the PC.** If behind a router, reserve the PC’s local address and forward TCP 8443 to the same port on that address, or use another matching port. Allow inbound TCP on that port for HostSide in Windows Firewall, preferably restricted to your peer’s source IP. Never forward 8787. HostSide does not change firewall or router settings.
4. **Select the trusted account.** Only this account can authenticate on the direct listener. For additional protection enter the peer’s public IPv4. A blank filter allows anyone who can reach that port to attempt login. A peer behind a shared IP still needs the password.
5. **Choose a connection type** below, then click **Start direct sharing** and confirm. **Copy direct link** and send it through a trusted channel. Send the account credentials separately. Test from outside your home network.
6. **Stop direct sharing** after the transfer. Remove the port forwarding and firewall allowance when no longer needed. Direct sharing starts off every time. It reveals your public IP to the recipient.

### ClientSide with an automatic certificate

No domain or purchased certificate is required. Paste the complete **peershare://** link including the fingerprint after the # into ClientSide 0.6 or later. This is an app link to paste, not a browser URL. Verify the entire link with the sender before entering a password. The client checks the exact certificate, host and validity dates before sending credentials. No certificate is installed in the recipient’s trust store. The temporary certificate lasts up to seven days. Restarting direct mode generates a new link and invalidates the previous fingerprint.

### Browser or ClientSide with a trusted certificate

Choose **Browser + ClientSide** and select a PFX containing the server certificate and its private key. It must be current, trusted and match the public DNS name or IP in its subject alternative names. Keep the PFX outside all shared folders. Never send the PFX or its password. HostSide clears the password field after setup. Use **Copy direct link** for the HTTPS home page, or **Shares → Copy download link** for a specific file assigned to the chosen account. Do not bypass browser certificate warnings. These URLs can work again when the same endpoint and shares are restarted. Remove access or change the account password to revoke it.

## ClientSide · receive files

1. Verify who sent the address. Ask for the **public home link** and your assigned username and password. Use direct file links in a browser.
2. Open ClientSide. Paste the full HTTPS home address or peershare:// link, enter the credentials and click **Connect**. The client does not save the password to disk.
3. Double-click an item or select **Open / Download**. Folders open in the list. For a file, choose a new destination filename. Existing files are never overwritten. Watch progress on **Overview**. **Cancel transfer** stops the operation. Retry a canceled download from the beginning.
4. Use **Back** to return to the parent listing or **Refresh** for changes. **Upload** is available only inside a writable folder. Choose one file with a new name. Confirm it appears after refresh.
5. Click **Disconnect** to end the session before connecting to a different host.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Direct connection times out | Listening means the PC bound its local port. It does not prove outside connectivity. Check port forwarding, firewall scope, DNS, your peer’s public IP and ISP filtering. A static LAN address alone is insufficient. Carrier-grade NAT may require a public address from your ISP. Test from a different network. |
| Direct login or certificate error | Ask for the current full link and credentials. Check both clocks, the selected account and any peer filter. For browsers check the certificate name and trust chain. |
| No public link | Start the server, assign a file to an account and click Share online. Check that cloudflared.exe is present. Existing cloudflared configuration or a restrictive network can prevent a Quick Tunnel. |
| Link stopped working | Ask for the current session’s link. The host must stay awake and connected. |
| Wrong account or repeated browser prompts | Confirm the exact username and password. Try a private browser window to avoid cached credentials. |
| Item missing or access denied | Confirm the share belongs to this account and still exists. HostSide rejects reparse points such as junctions. |
| Upload unavailable | Open a writable folder. Check host disk space, duplicate names and proxy size limits. |
| Slow or interrupted transfer | Check both download caps and the host’s upstream speed. One active transfer per account is supported. There is a shared request limit of 60 per minute. Wait a minute after a rate-limit response. |

### Transfer limits and privacy

HostSide streams files using 64-bit byte counts and supports single HTTP byte ranges. ClientSide restarts interrupted transfers. Uploads use temporary files on the destination volume. There is no disk quota. A crash may leave partial files. Avoid paths writable by untrusted local users. File changes during requests can race permission checks.

[Cloudflare Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/) are for testing and have no uptime guarantee. Very large transfers, including 500 GB, have not been verified. Use a properly reviewed private network or authenticated gateway for sensitive or production use.

## Building from source

With the .NET 8 SDK and Inno Setup 6 on Windows, run `.\package.ps1` in PowerShell. The script builds both apps for x64 and x86, checks the host helper against pinned hashes, and writes four installers, four ZIPs and SHA256SUMS.txt into dist. The host project is PeerShare.csproj. The client project is ClientSide/ClientSide.csproj. Only the host bundles cloudflared 2026.12.2 under its included Apache 2.0 license. The optional signed x64 host workflow requires separate signing credentials.



