# Nabiz_portable.exe ve (Inno Setup 6 kuruluysa) NabizSetup.exe üretir. Kullanım: .\build.ps1  (gerekirse -Sdk <klasör>)
# SDK yalnızca derlemek için gerekir; üretilen exe'nin ona ihtiyacı yoktur.
param([string]$Sdk = "$env:USERPROFILE\dotnet-sdk")
$ErrorActionPreference = 'Stop'

$dotnet = Join-Path $Sdk 'dotnet.exe'
if (-not (Test-Path $dotnet)) { throw "SDK bulunamadı: $dotnet. Kurmak için https://dot.net/v1/dotnet-install.ps1 -Channel LTS -InstallDir `"$Sdk`" -NoPath" }

# Derleme önbelleği de SDK klasöründe dursun; klasör silinince iz kalmaz.
$env:DOTNET_CLI_HOME = $Sdk
$env:NUGET_PACKAGES = Join-Path $Sdk 'nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'

& $dotnet build "$PSScriptRoot\src\Nabiz.csproj" -c Release --disable-build-servers
if ($LASTEXITCODE -ne 0) { throw 'Derleme başarısız.' }

Copy-Item "$PSScriptRoot\src\bin\Release\net462\Nabiz.exe" "$PSScriptRoot\Nabiz_portable.exe" -Force

$iscc = "${env:ProgramFiles(x86)}", $env:ProgramFiles, "$env:LOCALAPPDATA\Programs" |
    ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) {
    & $iscc /Qp "$PSScriptRoot\installer\nabiz.iss"
    if ($LASTEXITCODE -ne 0) { throw 'Kurulum dosyası üretilemedi.' }
} else { Write-Warning 'Inno Setup 6 yok, kurulum dosyası üretilmedi: winget install --id JRSoftware.InnoSetup' }

Get-Item "$PSScriptRoot\Nabiz_portable.exe", "$PSScriptRoot\NabizSetup.exe" -ErrorAction Ignore | Select-Object FullName, Length
