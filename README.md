# ShootingGallery

A Simple Shooting Gallery game like Duck hunt to learn the Monogame Framework.

## Setup

Prerequisites: the **.NET 10 SDK** (pinned by `global.json`) and, for the web
head only, the `wasm-tools` workload and a locally built MonoGame clone —
see [docs/WebBuild.md](docs/WebBuild.md).

The game engine is [CoreEssentials-MonoGame](https://github.com/LeoTheLegion/core-essentials-monogame)
(`CoreEssentials-MonoGame` 0.23.1), restored from **nuget.org** — no token or
feed setup needed.

### Desktop

```powershell
dotnet build ShootingGallery.Desktop/ShootingGallery.Desktop.csproj
dotnet run --project ShootingGallery.Desktop/ShootingGallery.Desktop.csproj
```

Or build/run the whole solution (`ShootingGallery.sln`), which includes the
shared library, the Desktop head, and the Web head. The Desktop head restores
the `dotnet-mgcb` tools from the repo-root `.config/dotnet-tools.json` manifest
on build, so the manifest is found from any project folder.

### Web (WebGL2)

Requires `MONOGAME_PATH` pointing at a MonoGame clone with the WebGL2 runtime
packages built into `%MONOGAME_PATH%\Artifacts\nuget`, plus
`dotnet workload install wasm-tools`. Then:

```powershell
$env:MONOGAME_PATH = "C:\repo\MonoGame"
./scripts/serve-web.ps1
```

This publishes `ShootingGallery.Web` and serves it at
http://localhost:8080/. See [docs/WebBuild.md](docs/WebBuild.md) for details
and web limitations.

## Scope

- Start Menu
		 - **Button** to Start Gameplay
- Gameplay
		 - Left click to shoot **Target**
		 - **Target** randomly moves after being shot
		 - **Score** is based on **Target** size
		 - On time out, goes to Gameover
- Gameover
		 - **Button** to Start Gameplay

## Time Taken
Around 6 hours. 20% - 30% spend on experimentation 