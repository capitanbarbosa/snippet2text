# Builds x64 and ARM64 Store packages and combines them into one .msixbundle to upload.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'Snippet2Text\Snippet2Text.csproj'
[xml]$manifest = Get-Content (Join-Path $root 'Snippet2Text\Package.appxmanifest')
$version = $manifest.Package.Identity.Version

if ($manifest.Package.Identity.Publisher -eq 'CN=Snippet2Text') {
    Write-Warning 'Package.appxmanifest still has the placeholder publisher. Partner Center will reject this upload.'
}

$staging = Join-Path $root 'Snippet2Text\AppPackages\bundle-input'
$output = Join-Path $root "Snippet2Text\AppPackages\Snippet2Text_$version.msixbundle"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory $staging | Out-Null

foreach ($platform in 'x64', 'ARM64') {
    $arch = $platform.ToLower()
    dotnet publish $project -c Release -p:Platform=$platform -p:RuntimeIdentifier=win-$arch -p:StoreBuild=true
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $platform." }
    Copy-Item (Join-Path $root "Snippet2Text\AppPackages\Snippet2Text_${version}_${arch}_Test\Snippet2Text_${version}_${arch}.msix") $staging
}

$makeappx = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.windows.sdk.buildtools\*\bin\*\x64\makeappx.exe" |
    Sort-Object FullName | Select-Object -Last 1
if (-not $makeappx) { throw 'makeappx.exe was not found.' }
& $makeappx.FullName bundle /o /bv $version /d $staging /p $output
if ($LASTEXITCODE -ne 0) { throw 'Bundling failed.' }
Remove-Item $staging -Recurse -Force
Write-Host "Upload this file: $output"
