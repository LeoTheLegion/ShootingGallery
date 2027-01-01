#!/usr/bin/env pwsh
# Publishes ShootingGallery.Web (MonoGame 3.8.3.1 WebGL2) to
# ShootingGallery.Web/bin/<Configuration>/net10.0/publish/wwwroot.
#
# Prerequisites:
#   - .NET 10 SDK + `dotnet workload install wasm-tools`
#   - MonoGame source at $env:MONOGAME_PATH with the browser-wasm native
#     runtime built and the WebGL2 runtime packages packed into
#     $env:MONOGAME_PATH\Artifacts\nuget (ShootingGallery.Web/nuget.config
#     points there). Set MONOGAME_PATH for this process only, e.g.:
#       $env:MONOGAME_PATH = "C:\repo\MonoGame"
#
# Usage: ./scripts/publish-web.ps1 [-Configuration Debug|Release]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug'
)

if (-not $env:MONOGAME_PATH) {
    $defaultPath = 'C:\repo\MonoGame'
    if (Test-Path $defaultPath) {
        Write-Warning "MONOGAME_PATH is not set. Falling back to '$defaultPath'."
        $env:MONOGAME_PATH = $defaultPath
    }
    else {
        Write-Error "MONOGAME_PATH is not set and '$defaultPath' was not found. Set it to the MonoGame clone root for this process, e.g. `$env:MONOGAME_PATH = 'C:\repo\MonoGame'."
        exit 1
    }
}

dotnet publish "$PSScriptRoot/../ShootingGallery.Web/ShootingGallery.Web.csproj" --configuration $Configuration
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Published to $PSScriptRoot/../ShootingGallery.Web/bin/$Configuration/net10.0/publish/wwwroot"
Write-Host "Serve it with: python -m http.server --directory <that path>"
