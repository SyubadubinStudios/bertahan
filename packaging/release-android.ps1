<#
Builds the signed Android release of Bertahan into dist/:

    Bertahan-<versi>-android.aab   upload this to Google Play
    Bertahan-<versi>-android.apk   install directly (adb install, or copy to the phone)

    powershell -ExecutionPolicy Bypass -File packaging\release-android.ps1 [-Version 1.2.0]

Signing uses the upload key. Its location and password come from environment variables
BERTAHAN_KEYSTORE, BERTAHAN_KEY_ALIAS and BERTAHAN_KEYSTORE_PASSWORD, or else from
%USERPROFILE%\.bertahan\keystore.properties (same names, KEY=VALUE lines). Never commit them.
Without a key the build falls back to the debug key (fine for testing, refused by Play).

Needs the .NET SDK with the "android" workload, a JDK and the Android SDK.
#>
param(
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$Project = Join-Path $Root "src\Bertahan.Android\Bertahan.Android.csproj"
$Dist = Join-Path $Root "dist"

if (-not $Version) {
    $Version = ([xml](Get-Content (Join-Path $Root "src\Bertahan\Version.props"))).Project.PropertyGroup.BertahanVersion
}

# --- signing key
$props = Join-Path $env:USERPROFILE ".bertahan\keystore.properties"
if (-not $env:BERTAHAN_KEYSTORE -and (Test-Path $props)) {
    foreach ($line in Get-Content $props) {
        if ($line -match '^\s*([A-Z_]+)\s*=\s*(.*)$') {
            Set-Item -Path "env:$($Matches[1])" -Value $Matches[2]
        }
    }
}

$signing = @()
if ($env:BERTAHAN_KEYSTORE -and (Test-Path $env:BERTAHAN_KEYSTORE)) {
    $alias = if ($env:BERTAHAN_KEY_ALIAS) { $env:BERTAHAN_KEY_ALIAS } else { "bertahan-upload" }
    # env: makes MSBuild read the password from the environment, so it never shows on a command line
    $signing = @(
        "-p:AndroidKeyStore=true",
        "-p:AndroidSigningKeyStore=$($env:BERTAHAN_KEYSTORE)",
        "-p:AndroidSigningKeyAlias=$alias",
        "-p:AndroidSigningStorePass=env:BERTAHAN_KEYSTORE_PASSWORD",
        "-p:AndroidSigningKeyPass=env:BERTAHAN_KEYSTORE_PASSWORD"
    )
    Write-Host "== kunci: $($env:BERTAHAN_KEYSTORE) ($alias)"
} else {
    Write-Warning "Upload key tidak ditemukan: memakai debug key (tidak bisa diunggah ke Google Play)."
}

Write-Host "== Bertahan $Version : android (arm64 + x64)"
$out = Join-Path $Root "src\Bertahan.Android\bin\Release"
# a clean build: incremental Android builds have shipped stale Java/native glue before
Remove-Item -Recurse -Force $out, (Join-Path $Root "src\Bertahan.Android\obj") -ErrorAction SilentlyContinue
dotnet publish $Project -c Release -f net10.0-android "-p:BertahanVersion=$Version" @signing
if ($LASTEXITCODE -ne 0) { throw "dotnet publish gagal" }

New-Item -ItemType Directory -Force $Dist | Out-Null
$publish = Join-Path $out "net10.0-android\publish"
Copy-Item (Join-Path $publish "com.subadubinstudios.bertahan-Signed.aab") (Join-Path $Dist "Bertahan-$Version-android.aab") -Force
Copy-Item (Join-Path $publish "com.subadubinstudios.bertahan-Signed.apk") (Join-Path $Dist "Bertahan-$Version-android.apk") -Force
Get-ChildItem $Dist -Filter "Bertahan-$Version-android.*" | ForEach-Object { "{0,-40} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB) }
