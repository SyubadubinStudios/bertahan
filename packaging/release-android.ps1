<#
Builds the signed Android release of Bertahan into dist/:

    Bertahan-<versi>-android.aab   upload this to Google Play
    Bertahan-<versi>-android.apk   install directly (adb install, or copy to the phone)
    Bertahan-<versi>-playstore\    (and .zip) the .aab, listing texts and graphics, upload guide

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

# --- Play Store kit: the bundle plus listing texts and graphics in the fastlane "supply" layout
#     (fastlane/metadata/android/<locale>/...), usable by hand in Play Console or by an upload tool
$parts = $Version.Split('.') + @('0', '0')
$code = [int]$parts[0] * 10000 + [int]$parts[1] * 100 + [int]$parts[2]
$store = Join-Path $Root "packaging\android\playstore"
$kit = Join-Path $Dist "Bertahan-$Version-playstore"
Remove-Item -Recurse -Force $kit, "$kit.zip" -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $kit | Out-Null
Copy-Item (Join-Path $Dist "Bertahan-$Version-android.aab") $kit
Copy-Item (Join-Path $Root "docs\playstore.md") (Join-Path $kit "PANDUAN-PLAYSTORE.md")
Copy-Item (Join-Path $Root "docs\kebijakan-privasi.md") $kit
# Play shows the screenshots in this order
$shots = "01-gelombang", "02-bos", "03-kutukan", "04-sawah", "08-zona", "05-keluarga", "06-peta", "07-judul"
foreach ($lang in Get-ChildItem (Join-Path $store "listing") -Directory) {
    $meta = Join-Path $kit "fastlane\metadata\android\$($lang.Name)"
    New-Item -ItemType Directory -Force (Join-Path $meta "changelogs") | Out-Null
    foreach ($f in "title", "short_description", "full_description") {
        Copy-Item (Join-Path $lang.FullName "$f.txt") $meta
    }
    Copy-Item (Join-Path $lang.FullName "release_notes.txt") (Join-Path $meta "changelogs\$code.txt")
    $img = Join-Path $meta "images"
    New-Item -ItemType Directory -Force $img | Out-Null
    Copy-Item (Join-Path $store "icon-512.png") (Join-Path $img "icon.png")
    Copy-Item (Join-Path $store "feature-graphic.png") (Join-Path $img "featureGraphic.png")
    foreach ($kind in "phoneScreenshots", "sevenInchScreenshots", "tenInchScreenshots") {
        $dir = Join-Path $img $kind
        New-Item -ItemType Directory -Force $dir | Out-Null
        for ($i = 0; $i -lt $shots.Count; $i++) {
            Copy-Item (Join-Path $store "screenshots\$($shots[$i]).png") (Join-Path $dir ("{0}_{1}.png" -f ($i + 1), $shots[$i].Substring(3)))
        }
    }
}
Compress-Archive -Path "$kit\*" -DestinationPath "$kit.zip"
Write-Host "== kit Play Store: $kit (versionCode $code)"

Get-ChildItem $Dist -Filter "Bertahan-$Version-*" -File | ForEach-Object { "{0,-40} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB) }
