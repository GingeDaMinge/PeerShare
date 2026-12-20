# PeerShare

Native Windows Forms file-sharing prototype using ASP.NET Core. Share files and folders from your Windows PC using per-account permissions, password authentication, optional uploads, resumable downloads, bandwidth controls and a live transfer dashboard.

## Large files

PeerShare imposes no configured file-size limit on downloads or uploads. Both transfer directions use bounded streaming buffers and 64-bit byte counts. Uploads stream directly into a temporary file on the destination volume, rather than buffering the complete request in memory or a system temporary directory. Completed uploads are renamed without overwriting existing files. Interrupted uploads are cleaned up when possible; uploads themselves are not resumable. A compatible download client can resume a download using a single HTTP byte range.

A 500 GB file is within the intended size range, subject to available disk space, filesystem maximum file size (use NTFS or another large-file-capable filesystem), client behavior, and any reverse proxy or tunnel limits. PeerShare cannot override limits imposed by an external provider. For large uploads, choose a transport that supports streaming arbitrarily large request bodies and long-lived connections. Keep the PC awake for the duration. No 500 GB end-to-end transfer has been verified yet.

## Build and packages

Install the .NET 8 SDK on Windows, run build.bat, then launch publish/PeerShare.exe. GitHub Actions is configured to build MSI, EXE installer and portable ZIP packages. The release pipeline requires trusted Authenticode signing credentials before publication. See the workflow for configuration; never commit secrets. Windows compilation, installation and signed release publication are not yet verified.

## Use

Create an account with a unique password of at least 12 characters. Select the account, add files or folders, and start the server. Test at http://127.0.0.1:8787. To allow uploads, check the upload option before adding a folder share. Files are read-only by default. Set per-user and global download Mbps; zero means unlimited. One transfer at a time per account. The global cap applies to outbound downloads, not inbound uploads. The transfer dashboard reports bytes and speed.

## Remote access

The server binds to loopback only. Use a trusted HTTPS reverse proxy or authenticated private overlay. Do not expose plain HTTP or forward port 8787 directly. External tunnels may impose upload size and duration limits; verify these before selecting a provider for very large files.

## Security and limitations

Prototype, not security audited. A global authentication request limit applies to all requests, including legitimate users. Use an access gateway with additional brute-force protection. Do not share sensitive files before review; do not share directories writable by untrusted local users. Reparse points are rejected but filesystem changes during requests can race checks. Existing downloads are not immediately revoked. Uploads need sufficient free disk space; there is no disk quota. A crash may leave partial files in the destination directory.
