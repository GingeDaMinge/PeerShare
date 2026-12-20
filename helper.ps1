param([string]$arch,[string]$dir)
$ErrorActionPreference='Stop'
$cpu = @{x64='amd64';x86='386'}[$arch]
$expected = @{x64='6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264';x86='017709a6d7e6bebb1e6691a0e856002a78ba1431531a31495ce85a04c69305b1'}[$arch]
$path = "$dir/cloudflared.exe"
Invoke-WebRequest "https://github.com/cloudflare/cloudflared/releases/download/2026.12.2/cloudflared-windows-$cpu.exe" -OutFile $path
if ((Get-FileHash $path).Hash -ne $expected) {throw "Unexpected cloudflared checksum"}
Copy-Item cloudflared-LICENSE.txt $dir -Force
