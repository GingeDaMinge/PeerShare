# PeerShare for Windows

**One app, two roles.** Share a file from **Host**, or paste a private invite into **Client**. Both people use the same download. No separate client installation or password exchange is needed for invites.

| Host · manage access | Client · paste an invite |
| --- | --- |
| [![Host dashboard](screenshots/hostside.png)](screenshots/hostside.png) | [![Client invite field](screenshots/clientside.png)](screenshots/clientside.png) |

## Download 0.7.1

| Windows | Install for this user | Portable ZIP |
| --- | --- | --- |
| 64-bit | [PeerShare Setup x64](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.7.1/PeerShare-Setup-x64.exe) | [Portable x64](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.7.1/PeerShare-Portable-x64.zip) |
| 32-bit | [PeerShare Setup x86](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.7.1/PeerShare-Setup-x86.exe) | [Portable x86](https://github.com/GingeDaMinge/PeerShare/releases/download/v0.7.1/PeerShare-Portable-x86.zip) |

[Release and checksums](https://github.com/GingeDaMinge/PeerShare/releases/tag/v0.7.1) · Unsigned testing release. Use non-sensitive files. PeerShare has not been security audited.

Close previous versions before updating. Install over HostSide to reuse the Windows firewall path, or extract the entire portable ZIP. Launch **PeerShare** from Start or run **HostSide.exe** in the extracted folder. That filename preserves existing firewall rules. The old ClientSide installation is no longer required. Both roles run in the same window. Accounts and shares remain under %LOCALAPPDATA%\PeerShare. Check existing permissions before sharing.

## Send a single invite

1. **People** — Create an account with a unique password of 12 or more characters and a download limit in Mbps. Zero means unlimited. Save the password privately. The recipient does not need it when using an invite. Saving an existing username replaces its password and cap.
2. **Shares** — Select the account, then **Add files** or **Add folder**. A folder includes its contents and future additions. Enable uploads only for a dedicated writable folder before adding it.
3. **Host** — Click **Start server**. Choose **Share online** for a temporary Cloudflare tunnel or use [Direct](#direct-https) for your own address.
4. **Shares** — Select exactly one row, click **Copy share link** and confirm. On **Direct**, Copy share link also works when the account has one share. Send the entire HTTPS link through a private, trusted channel. Do not post it publicly.
5. Keep the app open and your PC awake. Choose **Revoke invites** to invalidate all invites for new requests, or stop sharing when finished.

**Treat an invite like a password.** It contains a random access token, not the account password. Anyone with the full link can access that share, including its upload permission. The host stores only a digest in memory. Invites expire after 24 hours or when sharing ends, whichever comes first. A replacement for the same item invalidates its previous invite. Revocation does not erase downloaded copies or necessarily interrupt an ongoing transfer. Clear clipboard history if needed.

## Receive files

1. Open **Client** in PeerShare 0.7.1. Confirm who sent the link. Paste the complete invite into the single field, including everything after #, then click **Connect**. The field masks the link. Use this method for automatic certificates. Older peershare:// invites remain supported in Client.
2. Double-click a shared item or choose **Open / Download**. Select a new filename. Existing files are protected. Use **Back**, **Refresh**, **Cancel** or **Upload** as needed. Upload is enabled inside writable folders.
3. Use **Host** for the combined transfer dashboard, including pause and resume. Return to **Client** and disconnect when finished. The app can host and receive at the same time.

## Direct HTTPS

![Direct settings with example addresses](screenshots/direct.png)

Start the local server first and keep Cloudflare sharing off. Enter a reachable public IPv4 or DNS name without a scheme or path. Select this PC’s local IPv4 and a TCP port such as 8443. Behind a router, reserve the local address, forward that port to the same port on this PC, and permit HostSide.exe through Windows Firewall on that port. Never forward the local HTTP port 8787. Restrict the source to a trusted peer’s public IPv4 when possible. A blank source allows anyone who can reach the port to attempt login.

Select the account and **Start direct sharing**. Direct mode displays your public address and only accepts the chosen account. Choose the automatic certificate for app-to-app transfers. PeerShare verifies the exact certificate fingerprint in the invite. A restarted session needs a fresh invite. The certificate lasts up to seven days. A firewall, carrier-grade NAT, or a router lacking NAT loopback can prevent a connection. Test from a second network.

### Browser and older clients

A direct link looks like `https://203.0.113.25:8443/invite#fingerprint.token`. The address here is an example. Update both apps and generate a fresh link. With an automatic certificate, paste the link into Client. Never bypass a browser certificate warning.

For browser access, choose Cloudflare or a publicly trusted certificate matching the IP or domain. Use **Copy share link** and click **Open share** in the browser. JavaScript and cookies are required. The page removes the token from the address bar and sets a secure session cookie for the selected share. Use a dedicated hostname with no unrelated services on other ports. Opening a new invite on the same host replaces that browser session.

**Copy address only** is separate from **Copy share link**. Use an address with **Use address and separate login instead** in Client. Older 0.6 clients also require separate credentials. For browsers, use Cloudflare HTTPS or select a trusted PFX matching your direct IP or hostname. Never share the PFX, store it inside a shared folder, or ignore certificate warnings. Use **Shares → Copy download link** for an individual browser download. That download link uses separate credentials with account-wide access.

### Transfer limits and troubleshooting

- Cloudflare Quick Tunnels are for testing. Cloudflare terminates HTTPS and can see credentials and content. Proxy limits and timeouts apply. Direct mode avoids that relay. Very large transfers such as 500 GB are unverified.
- **Invite rejected** — Ask for a fresh invite. Check that you have the whole string and that sharing is still running. An address alone requires separate login.
- **Cannot connect** — Check the host address, certificate, current session, router, source filter and firewall. For Cloudflare, keep the bundled helper next to the app.
- Only one transfer per account runs at a time. A global request limit of 60 per minute applies. Check free disk space before uploads. Long pauses may time out. Interrupted transfers restart from the beginning in Client.
- **System**, **Light**, **Dark** and **Reduce motion** control the Avalonia dashboard. Rates use bytes per second. Account and global download limits use megabits per second.

## Build

Use the .NET 8 SDK and Inno Setup 6 on Windows. Run .\package.ps1 to produce both self-contained installers, both ZIPs and checksums. PeerShare.csproj compiles both roles, including the ClientSide source directory. The optional signed x64 workflow requires Azure credentials. The bundled cloudflared helper includes its Apache 2.0 license.

