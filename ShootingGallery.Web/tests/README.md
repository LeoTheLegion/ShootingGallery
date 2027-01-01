# WebGL Playwright smoke tests

Reproducible browser check for the MonoGame WebGL2 build. It loads the
page, captures the start menu, clicks START MUTATION through CDP, shoots
the target under the crosshair, and captures the hit-ring effect mid-burst
into `screenshots/`.

## Prerequisites

Publish and serve the WebGL build first (see `docs/WebBuild.md`):

```powershell
$env:MONOGAME_PATH = "C:\repo\MonoGame"
./scripts/serve-web.ps1
```

## Setup

```powershell
cd ShootingGallery.Web/tests
npm install
npx playwright install chromium
```

## Run

```powershell
npm run test:game            # headless, http://localhost:8080/
node game.mjs --headed       # visible browser
node game.mjs --dry-run      # print the game->CSS coordinate map only
node game.mjs --url http://localhost:9090/
```

A non-zero exit code means console load errors or `PAGEERROR`s appeared.
Screenshots always land in `screenshots/` (`01-start-menu.png`,
`02-gameplay.png`, `03-hit-mid.png`, `04-hit-late.png`), ignored by git.

## Why CDP clicks?

Plain Playwright `mouse` clicks are unreliable against this build in the
automation environment (the render loop appears throttled behind a hidden
tab). The harness therefore dispatches `Input.dispatchMouseEvent` over CDP,
with `bringToFront()` and a ~400 ms press-and-hold — the combination that
reliably registers START MUTATION. The canvas sits at CSS `x=0, y=96`,
1024×576 at a 1024×768 viewport, so game coordinates map with
`x * 0.8, 96 + y * 0.8` (game resolution 1280×720). See the header of
`game.mjs` for the verified values.
