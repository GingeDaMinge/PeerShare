# PeerShare

Native Windows Forms file-sharing prototype using ASP.NET Core. Share files and folders from your Windows PC using per-account permissions, password authentication, optional uploads, resumable downloads, bandwidth controls and a live transfer dashboard.

## Windows downloads

[PeerShare 0.3.0](https://github.com/GingeDaMinge/PeerShare/releases/tag/v0.3.0) is an unsigned prototype. Windows may show an unknown publisher warning. Check downloads against SHA256SUMS.txt on the release page.

| Windows | Install for the current user | Portable (no installation) |
| --- | --- | --- |
| 64-bit | [Setup EXE](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.3.0/PeerShare-Setup-x64.exe) | [Portable ZIP](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.3.0/PeerShare-Portable-x64.zip) |
| 32-bit | [Setup EXE](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.3.0/PeerShare-Setup-x86.exe) | [Portable ZIP](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.3.0/PeerShare-Portable-x86.zip) |

Choose x64 for most PCs. Run the installer or extract the ZIP and open PeerShare.exe. Both include .NET and use %LOCALAPPDATA%\PeerShare\settings.json on this PC. Portable copies leave settings and runtime cache files on the host. The server starts only when you click **Start server**.

### Prerequisites

Setup requires Windows 10 build 14393 or newer and checks architecture and installation space. Before copying files, it runs an offline test of the included .NET 8 Windows Forms and ASP.NET Core components without starting the server. The app carries its own runtime even when system .NET is missing. No separate SDK, runtime installer or administrator access is needed. Unsupported Windows versions require an OS upgrade.

## Large files

PeerShare imposes no configured file-size limit on downloads or uploads. Both transfer directions use bounded streaming buffers and 64-bit byte counts. Uploads stream directly into a temporary file on the destination volume, rather than buffering the complete request in memory or a system temporary directory. Completed uploads are renamed without overwriting existing files. Interrupted uploads are cleaned up when possible; uploads themselves are not resumable. A compatible download client can resume a download using a single HTTP byte range.

A 500 GB file is within the intended size range, subject to available disk space, filesystem maximum file size (use NTFS or another large-file-capable filesystem), client behavior, and any reverse proxy or tunnel limits. PeerShare cannot override limits imposed by an external provider. For large uploads, choose a transport that supports streaming arbitrarily large request bodies and long-lived connections. Keep the PC awake for the duration. No 500 GB end-to-end transfer has been verified yet.

## Build and packages

On Windows with the .NET 8 SDK and Inno Setup 6, run .\package.ps1 in PowerShell to create both installers, portable ZIPs and checksums in dist/. The optional signed x64 workflow requires Azure signing credentials and is started manually.

## Use

Create an account with a unique password of at least 12 characters. Select the account, add files or folders, and start the server. Test at http://127.0.0.1:8787. To allow uploads, check the upload option before adding a folder share. Files are read-only by default. Set per-user and global download Mbps; zero means unlimited. One transfer at a time per account. The global cap applies to outbound downloads, not inbound uploads. The transfer dashboard reports bytes and speed.

## Remote access

1. Extract the whole ZIP or install the update. Close any earlier PeerShare instance.
2. Add a unique account, select it, and assign a non-sensitive test file. Review all accounts and shares before going online.
3. Click **Start server**, then **Share online** and confirm. Wait for **Copy public link** to become available. PeerShare checks that the public address requests a login.
4. Send the https://...trycloudflare.com/ link. Send credentials separately. The recipient opens the link in a browser, signs in, and selects a file. No app is needed on their end.
5. Leave the computer awake and PeerShare open. **Stop sharing** ends the tunnel. **Stop server** also stops local access. A new session gets a different address. Never forward port 8787.

The local address is only for this computer. The included unmodified cloudflared 2026.12.2 helper (Apache 2.0) creates an outbound [Cloudflare Quick Tunnel](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/). This testing service has no uptime guarantee. Cloudflare terminates HTTPS and can see passwords and content. Use disposable credentials. Large downloads may disconnect and uploads are subject to proxy limits. An existing cloudflared config file or a network blocking outbound tunnels can interfere. For production use, configure a trusted private network or managed HTTPS gateway.

## Security and limitations

Prototype, not security audited. A global authentication request limit applies to all requests, including legitimate users. Use an access gateway with additional brute-force protection. Do not share sensitive files before review; do not share directories writable by untrusted local users. Reparse points are rejected but filesystem changes during requests can race checks. Existing downloads are not immediately revoked. Uploads need sufficient free disk space; there is no disk quota. A crash may leave partial files in the destination directory.



