// Playwright smoke harness for the WebGL2 build of ShootingGallery.
//
// Usage (from ShootingGallery.Web/tests):
//   npm install          # once (installs Playwright; browsers via `npx playwright install chromium`)
//   node game.mjs [--url http://localhost:8080/] [--dry-run] [--headless]
//
// Prerequisite: the WebGL build must be published and served, e.g.:
//   $env:MONOGAME_PATH = "C:\repo\MonoGame"; ./scripts/serve-web.ps1
//
// What it does: loads the page, screenshots the start menu, clicks
// START MUTATION, screenshots gameplay, shoots the target under the
// crosshair, and captures the hit-ring effect mid-burst.
//
// Verified facts (12/30/2026):
// - Headless Chromium works for the WebGL2 build; `page.mouse` clicks
//   are unreliable in this environment (the MonoGame loop appears
//   throttled), so all clicks go through CDP Input.dispatchMouseEvent.
// - bringToFront() + a press-and-hold of ~400 ms is needed for the
//   START MUTATION click to register; short presses get lost.
// - Canvas box at viewport 1024x768 is x=0, y=96, w=1024, h=576, so
//   CSS = gameX * 0.8, 96 + gameY * 0.8 (game is 1280x720).
// - Grid centres: x in {128, 384, 640, 896, 1152}, y in {180, 300, 420,
//   540, 660}. Shooting (512, 528) CSS from the start shot hits the
//   (640, 540) target and its hit ring is visible ~100 ms after press.
import { chromium } from 'playwright';
import { mkdirSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const shotsDir = join(here, 'screenshots');

const args = process.argv.slice(2);
const getArg = (name, fallback) => {
  const i = args.indexOf(name);
  return i >= 0 && args[i + 1] ? args[i + 1] : fallback;
};
const url = getArg('--url', 'http://localhost:8080/');
const dryRun = args.includes('--dry-run');
const headless = !args.includes('--headed');

// Game (1280x720) -> CSS pixels at viewport 1024x768 (canvas y-offset 96).
export function toCss(gameX, gameY) {
  return { x: gameX * 0.8, y: 96 + gameY * 0.8 };
}

const START_BUTTON = { x: 640, y: 522 }; // START MUTATION / Play Again centre
const CROSSHAIR_SHOT = { x: 640, y: 540 }; // bottom-centre grid slot

async function clickCdp(page, cssX, cssY, holdMs = 400) {
  const cdp = await page.context().newCDPSession(page);
  await page.bringToFront();
  await cdp.send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: cssX, y: cssY });
  await page.waitForTimeout(200);
  await cdp.send('Input.dispatchMouseEvent', { type: 'mousePressed', x: cssX, y: cssY, button: 'left', clickCount: 1 });
  await page.waitForTimeout(holdMs);
  await cdp.send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: cssX, y: cssY, button: 'left', clickCount: 1 });
  return cdp;
}

async function shot(page, name) {
  mkdirSync(shotsDir, { recursive: true });
  const path = join(shotsDir, name);
  await page.screenshot({ path });
  console.log(`screenshot: ${path}`);
  return path;
}

if (dryRun) {
  console.log('dry run — coordinate map check:');
  console.log(' START MUTATION (640,522) ->', toCss(START_BUTTON.x, START_BUTTON.y));
  console.log(' crosshair shot (640,540) ->', toCss(CROSSHAIR_SHOT.x, CROSSHAIR_SHOT.y));
  process.exit(0);
}

const browser = await chromium.launch({ headless, args: ['--use-gl=angle', '--use-angle=swiftshader'] });
try {
  const page = await browser.newPage({ viewport: { width: 1024, height: 768 } });
  const consoleLog = [];
  page.on('console', (m) => consoleLog.push(`${m.type()}: ${m.text()}`));
  page.on('pageerror', (e) => consoleLog.push(`PAGEERROR: ${e.message}`));

  await page.goto(url, { waitUntil: 'domcontentloaded' });
  await page.waitForTimeout(4000);
  await shot(page, '01-start-menu.png');

  const start = toCss(START_BUTTON.x, START_BUTTON.y);
  await clickCdp(page, start.x, start.y);
  await page.waitForTimeout(2500);
  await shot(page, '02-gameplay.png');

  const shotAt = toCss(CROSSHAIR_SHOT.x, CROSSHAIR_SHOT.y);
  const cdp = await page.context().newCDPSession(page);
  await page.bringToFront();
  await cdp.send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: shotAt.x, y: shotAt.y });
  await page.waitForTimeout(150);
  await cdp.send('Input.dispatchMouseEvent', { type: 'mousePressed', x: shotAt.x, y: shotAt.y, button: 'left', clickCount: 1 });
  await page.waitForTimeout(100);
  await shot(page, '03-hit-mid.png');
  await page.waitForTimeout(200);
  await shot(page, '04-hit-late.png');
  await cdp.send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: shotAt.x, y: shotAt.y, button: 'left', clickCount: 1 });

  const bad = consoleLog.filter((l) => l.includes('PAGEERROR') || l.includes('Could not load') || l.includes('does not match'));
  if (bad.length > 0) {
    console.error('console warnings/errors:');
    for (const l of bad) console.error(' ', l);
    process.exitCode = 1;
  } else {
    console.log('OK: gameplay reached, no load errors.');
  }
} finally {
  await browser.close();
}
