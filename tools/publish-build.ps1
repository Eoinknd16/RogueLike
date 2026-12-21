# Publishes a Windows build as the latest GitHub release, where the ClashPoint launcher picks it up.
#
#   powershell -ExecutionPolicy Bypass -File tools\publish-build.ps1 -Build E:\Unity\FPS\Builds\RogueLike -Version 0.1.1 -Notes "What changed"
#
# The release tag is v<Version>. The launcher offers an update whenever the newest tag differs
# from the installed one, so every publish needs a new version number.
param(
    [Parameter(Mandatory = $true)][string]$Build,
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Notes = "",
    [string]$Repo = "Eoinknd16/RogueLike",
    [string]$Exe = "RogueLike.exe"
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$Build = (Resolve-Path $Build).Path
if (-not (Test-Path (Join-Path $Build $Exe))) { throw "No $Exe in $Build. Point -Build at the folder Unity built into." }
$Version = $Version.TrimStart("v")
$tag = "v$Version"
$name = "RogueLike-$Version-win64.zip"
$outDir = Join-Path $env:TEMP "RogueLikePublish"
New-Item -ItemType Directory -Force $outDir | Out-Null
$zip = Join-Path $outDir $name
if (Test-Path $zip) { Remove-Item $zip -Force }

# Unity writes debug folders next to the game that must not ship.
$skip = @("_BurstDebugInformation_DoNotShip", "_BackUpThisFolder_ButDontShipItWithYourGame")
Write-Host "Zipping $Build ..."
$archive = [System.IO.Compression.ZipFile]::Open($zip, "Create")
try {
    foreach ($file in Get-ChildItem $Build -Recurse -File) {
        $rel = $file.FullName.Substring($Build.Length).TrimStart("\")
        $top = $rel.Split("\")[0]
        if ($skip | Where-Object { $top.EndsWith($_) }) { continue }
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $rel.Replace("\", "/"), "Optimal") | Out-Null
    }
} finally { $archive.Dispose() }

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
$shaFile = "$zip.sha256"
Set-Content -Path $shaFile -Value "$hash  $name" -Encoding ascii -NoNewline
$mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "$name  $mb MB  sha256 $hash"

if ([string]::IsNullOrWhiteSpace($Notes)) { $Notes = "RogueLike $Version" }
gh release create $tag $zip $shaFile --repo $Repo --title "RogueLike $Version" --notes $Notes --latest
if ($LASTEXITCODE -ne 0) { throw "gh release create failed." }
Write-Host "Published $tag. Launchers see it on their next check."
