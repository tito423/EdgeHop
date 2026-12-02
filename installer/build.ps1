# Builds dist\release\EdgeHop-Setup.exe and the portable dist\release\EdgeHop-win-x64.exe.
#   powershell -ExecutionPolicy Bypass -File installer\build.ps1
# Inno Setup is fetched once as a build tool (NuGet package Tools.InnoSetup) into
# installer\tools\ (git-ignored); nothing is installed system-wide.
param(
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$InnoVersion = '6.7.1'
$InnoSha256  = '00a5a07e8a4bd3a30364cb579d744677b37adfc22e365099cb01b8bd1e651828'

$root    = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'windows\EdgeHop\EdgeHop.csproj'
$full    = Join-Path $root 'dist\full'
$release = Join-Path $root 'dist\release'
$toolDir = Join-Path $PSScriptRoot "tools\innosetup-$InnoVersion"
$iscc    = Join-Path $toolDir 'tools\ISCC.exe'

# --- Inno Setup compiler
if (-not (Test-Path $iscc)) {
    $url = "https://api.nuget.org/v3-flatcontainer/tools.innosetup/$InnoVersion/tools.innosetup.$InnoVersion.nupkg"
    $zip = Join-Path ([IO.Path]::GetTempPath()) "tools.innosetup.$InnoVersion.zip"
    Write-Host "Downloading Inno Setup $InnoVersion from nuget.org"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne $InnoSha256) { Remove-Item $zip; throw "Inno Setup package hash mismatch: $hash" }
    if (Test-Path $toolDir) { Remove-Item $toolDir -Recurse -Force }
    Expand-Archive -Path $zip -DestinationPath $toolDir
    Remove-Item $zip
}

# --- version from the csproj
$version = ([regex]'<Version>([^<]+)</Version>').Match([IO.File]::ReadAllText($project)).Groups[1].Value
if (-not $version) { throw "No <Version> in $project" }

# --- self-contained single-file exe (bundles the .NET runtime)
if (-not $SkipPublish) {
    dotnet publish $project -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o $full
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
}
$exe = Join-Path $full 'EdgeHop.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe" }

# --- installer
New-Item -ItemType Directory -Force $release | Out-Null
& $iscc /Qp "/DAppVersion=$version" "/DSourceExe=$exe" (Join-Path $PSScriptRoot 'EdgeHop.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }

Copy-Item $exe (Join-Path $release 'EdgeHop-win-x64.exe') -Force
Get-ChildItem $release -Filter 'EdgeHop*.exe' | Format-Table Name, Length -AutoSize
