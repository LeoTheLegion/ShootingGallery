# Web & Desktop Builds

## Project layout

| Project | Role |
|---|---|
| `ShootingGallery/` | Shared library: game components, `GameBoot`, and the shared `Content/` sources (XML scenes, prefabs, sprites, audio, effects, fonts). No platform runtime of its own. |
| `ShootingGallery.Desktop/` | Desktop deployment head (DesktopGL). Builds the shared Content for DesktopGL and runs the game natively. |
| `ShootingGallery.Web/` | Web deployment head (WebGL2, `browser-wasm`). Builds the shared Content for WebGL2 into `wwwroot/Content` and publishes a static site. |
| `ShootingGallery.sln` | All three projects. |
| `.config/dotnet-tools.json` | Repo-root `dotnet-mgcb` tool manifest, so `dotnet tool restore` finds it from any project folder. |
| `scripts/publish-web.ps1`, `scripts/serve-web.ps1` | Publish the web head; publish + serve it over HTTP. |

Each head builds the shared `ShootingGallery/Content/Content.mgcb` for its own
platform via its own `MonoGameContentReference`. CoreEssentials-MonoGame
(0.23.1) restores from nuget.org; no GitHub Packages token is needed.

## Desktop

Prerequisite: .NET 10 SDK (pinned by `global.json`).

```powershell
dotnet build ShootingGallery.Desktop/ShootingGallery.Desktop.csproj
dotnet run --project ShootingGallery.Desktop/ShootingGallery.Desktop.csproj
```

Or build the whole solution:

```powershell
dotnet build ShootingGallery.sln
```

## Web

### Prerequisites

- .NET 10 SDK (pinned by `global.json`).
- `wasm-tools` workload:

  ```powershell
  dotnet workload install wasm-tools
  ```

- **`MONOGAME_PATH`** — set for the process (not persisted) to the root of a
  MonoGame clone that has been built so the WebGL2 runtime packages are packed
  into `%MONOGAME_PATH%\Artifacts\nuget` and the content builder DLL exists at
  `%MONOGAME_PATH%\Artifacts\MonoGame.Content.Builder\Release\mgcb.dll`:

  ```powershell
  $env:MONOGAME_PATH = "C:\repo\MonoGame"
  ```

  `ShootingGallery.Web/nuget.config` adds `%MONOGAME_PATH%/Artifacts/nuget` as
  a local feed alongside nuget.org; restore fails with NU1301 if
  `MONOGAME_PATH` is unset. The web head pins MonoGame 3.8.3.1
  (`MonoGame.Framework.Native`, `MonoGame.Runtime.Browser.WebGL2`,
  `MonoGame.Content.Builder.Task`).

### Build / publish

```powershell
$env:MONOGAME_PATH = "C:\repo\MonoGame"
./scripts/publish-web.ps1 [-Configuration Debug|Release]
```

Output: `ShootingGallery.Web/bin/<Configuration>/net10.0/publish/wwwroot`.

### Serve

```powershell
$env:MONOGAME_PATH = "C:\repo\MonoGame"
./scripts/serve-web.ps1 [-Configuration Debug|Release] [-Port 8080]
```

Publishes, then serves the published `wwwroot` over HTTP (Python's
`http.server`) at http://localhost:8080/. Open that URL in a browser.
Ctrl+C stops the server. In VS Code, the `build-web` task runs this script and
the `ShootingGallery (Web)` launch config attaches Edge to it via the
`prepare-web` task.

## Web limitations

- **No coreclr debugging.** `browser-wasm` cannot be debugged with the .NET
  debugger; use the browser's DevTools and rebuild + refresh.
- **Audio autoplay policy.** Browsers block audio before a user gesture, so
  background music may not start until the player clicks (e.g. START).
- **No command line.** The web head always boots the default scene.
- **Local MonoGame feed required.** Unlike the desktop head, the web head
  cannot restore from nuget.org alone; it needs the `MONOGAME_PATH` clone
  built and packed as described above.
- **Release uses AOT compilation** (`RunAOTCompilation` in Release), which
  takes longer to build; Debug is faster for iteration.
