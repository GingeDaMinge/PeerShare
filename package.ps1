param([string]$Compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe")
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$files = foreach ($app in 'HostSide','ClientSide') {
  $project = if ($app -eq 'HostSide') { 'PeerShare.csproj' } else { 'ClientSide/ClientSide.csproj' }
  foreach ($arch in 'x64','x86') {
    $dir = "publish/$app/$arch"
    dotnet publish $project -c Release -r "win-$arch" --self-contained true -p:Version=0.6.0 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $dir | Out-Host
    if ($LASTEXITCODE) { throw "Publish failed for $arch" }
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead("$PWD/$dir/$app.exe"))
    try {
        $reader.BaseStream.Position = 60
        $reader.BaseStream.Position = $reader.ReadInt32() + 4
        if ($reader.ReadUInt16() -ne @{x64=0x8664;x86=0x14c}[$arch]) { throw "Incorrect binary architecture" }
    } finally { $reader.Dispose() }
    $inputs = @("$dir/$app.exe",'README.md')
    if ($app -eq 'HostSide') {
        ./helper.ps1 $arch $dir
        $inputs += @("$dir/cloudflared.exe","$dir/cloudflared-LICENSE.txt")
    }
    & $Compiler /Qp "/DTarget=$arch" "/DApp=$app" installer/PeerShare.iss | Out-Host
    if ($LASTEXITCODE) { throw "Installer failed for $arch" }
    $zip = "dist/$app-Portable-$arch.zip"
    Compress-Archive -Path $inputs -DestinationPath $zip -Force
    Get-Item $zip,"dist/$app-Setup-$arch.exe"
}
}
$files | ForEach-Object { "$((Get-FileHash $_.FullName).Hash.ToLowerInvariant())  $($_.Name)" } | Set-Content dist/SHA256SUMS.txt -Encoding ascii




