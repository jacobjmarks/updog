// Browser check of a published build's PWA behaviour, against synthetic data (see scripts/demo): service worker
// caching, manifest/installability, the install UI, a cold offline start on a deep link, and the update flow.
// Needs Edge (or --browser) and `npm install` in scripts/demo once. Offline apart from localhost.
//
//   dotnet publish Updog.WebApp -o out
//   node scripts/pwa/verify.mjs [--dir out/wwwroot] [--browser <path>]
//
// Exits non-zero if any check fails. A headless context is "incognito" to Chrome, so that installability
// error is ignored; a real install prompt still needs checking by hand on the deployed site.
import http from 'node:http';
import { readFile, cp, mkdir, mkdtemp, rm } from 'node:fs/promises';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { extname, join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { fileURLToPath } from 'node:url';
import { NOW, TZ, buildDataset } from '../demo/fixtures.mjs';
import { handle } from '../demo/mockApi.mjs';

const { chromium } = createRequire(new URL('../demo/', import.meta.url))('playwright-core');
const { values: args } = parseArgs({ options: { dir: { type: 'string', default: 'out/wwwroot' }, browser: { type: 'string' } } });

const repo = fileURLToPath(new URL('../../', import.meta.url));
const root = resolve(args.dir);

// Mirror the deploy workflow, which adds the manifest screenshots after publish.
const staging = await mkdtemp(join(tmpdir(), 'updog-pwa-'));
await cp(root, staging, { recursive: true });
await mkdir(join(staging, 'screenshots'), { recursive: true });
for (const form of ['desktop', 'mobile']) {
  await cp(join(repo, `docs/images/accounts-dark-${form}.png`), join(staging, `screenshots/accounts-${form}.png`));
}

const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.wasm': 'application/wasm', '.png': 'image/png', '.svg': 'image/svg+xml', '.webmanifest': 'application/manifest+json' };
let bumpVersion = false; // simulates a new deploy by changing the service worker's asset manifest version
const server = http.createServer(async (req, res) => {
  const path = new URL(req.url, 'http://x').pathname;
  const file = path === '/' ? '/index.html' : decodeURIComponent(path);
  try {
    let body = await readFile(join(staging, file));
    if (bumpVersion && file === '/service-worker-assets.js') body = Buffer.from(body.toString().replace(/"version": "[^"]+"/, '"version": "bumped"'));
    res.writeHead(200, { 'content-type': MIME[extname(file)] ?? 'application/octet-stream', 'cache-control': 'max-age=600' }); // as GitHub Pages does
    res.end(body);
  } catch {
    res.writeHead(404);
    res.end();
  }
});
await new Promise((r) => server.listen(0, r));
const origin = `http://localhost:${server.address().port}`;

const dataset = buildDataset('showcase');
let apiOffline = false;
const results = [];
const check = (name, ok, detail = '') => {
  results.push(ok);
  console.log(`${ok ? 'PASS' : 'FAIL'} ${name}${detail ? ` (${detail})` : ''}`);
};

const browser = await chromium.launch(args.browser ? { executablePath: args.browser } : { channel: 'msedge' });
try {
  const context = await browser.newContext({ viewport: { width: 1280, height: 800 }, locale: 'en-AU', timezoneId: TZ });
  await context.clock.setFixedTime(NOW);
  await context.route('**/*', async (route) => {
    const url = new URL(route.request().url());
    if (url.origin === origin) return route.continue();
    if (url.hostname !== 'api.up.com.au') return route.abort(); // fonts etc.
    if (apiOffline) return route.abort('internetdisconnected');
    const cors = { 'access-control-allow-origin': '*', 'access-control-allow-headers': 'authorization, content-type', 'access-control-allow-methods': 'GET, OPTIONS' };
    if (route.request().method() === 'OPTIONS') return route.fulfill({ status: 204, headers: cors });
    const { status, body } = handle(dataset, url);
    return route.fulfill({ status, headers: { ...cors, 'content-type': 'application/json' }, body: JSON.stringify(body) });
  });
  const page = await context.newPage();
  page.on('pageerror', (e) => console.warn('  [pageerror]', e.message));
  page.on('console', (m) => {
    // Aborted fonts and the deliberately offline requests are expected noise.
    if (m.type() === 'error' && !m.text().startsWith('Failed to load resource')) console.warn('  [console]', m.text().slice(0, 600));
  });

  // Service worker + cache
  await page.goto(`${origin}/`);
  await page.evaluate(() => navigator.serviceWorker.ready);
  await page.reload();
  check('service worker controls the page', await page.evaluate(() => !!navigator.serviceWorker.controller));
  const cacheKeys = await page.evaluate(() => caches.keys());
  check('one versioned cache', cacheKeys.length === 1 && cacheKeys[0].startsWith('offline-cache-'), cacheKeys.join());
  const cachedCount = await page.evaluate(async () => (await (await caches.open((await caches.keys())[0])).keys()).length);
  check('app shell cached', cachedCount > 20, String(cachedCount));

  // Manifest + installability
  const cdp = await context.newCDPSession(page);
  const errors = (await cdp.send('Page.getInstallabilityErrors')).installabilityErrors.filter((e) => e.errorId !== 'in-incognito');
  check('no installability errors', errors.length === 0, JSON.stringify(errors));
  const { errors: manifestErrors } = await cdp.send('Page.getAppManifest');
  check('manifest parses without errors', manifestErrors.length === 0, JSON.stringify(manifestErrors));
  for (const u of ['manifest.webmanifest', 'icon-192.png', 'icon-512.png', 'icon-maskable-512.png', 'apple-touch-icon.png', 'icon.svg', 'screenshots/accounts-desktop.png', 'screenshots/accounts-mobile.png']) {
    check(`GET ${u}`, (await page.request.get(`${origin}/${u}`)).ok());
  }

  // Install UI (headless never fires beforeinstallprompt, so fake it)
  await page.evaluate(() => window.Blazor.navigateTo('about'));
  await page.getByText('Install as an app').waitFor();
  await page.evaluate(() => {
    const e = new Event('beforeinstallprompt');
    e.prompt = async () => { window.__prompted = true; };
    e.userChoice = Promise.resolve({ outcome: 'accepted' });
    window.dispatchEvent(e);
  });
  await page.getByRole('button', { name: 'Install', exact: true }).waitFor({ timeout: 5000 });
  check('app bar install button appears', (await page.getByLabel('Install updog as an app').count()) === 1);
  await page.getByRole('button', { name: 'Install', exact: true }).click();
  await page.waitForFunction(() => window.__prompted === true);
  await page.getByLabel('Install updog as an app').waitFor({ state: 'detached', timeout: 5000 }).then(
    () => check('install UI hides after the prompt', true),
    () => check('install UI hides after the prompt', false));

  // Cold offline start on a deep link
  await page.goto(`${origin}/login`);
  await page.locator('input[type="password"]').fill('up:yeah:demo-token-not-a-real-key');
  await page.getByRole('button', { name: 'Continue' }).click();
  await page.getByRole('button', { name: 'Proceed' }).click();
  await page.waitForURL((u) => u.pathname === '/', { timeout: 120_000 });
  apiOffline = true;
  await context.setOffline(true);
  await page.goto(`${origin}/accounts`);
  const rendered = await page.locator('.acct-item').first().waitFor({ timeout: 60_000 }).then(() => true, () => false);
  check('offline deep link renders cached data', rendered);
  check('offline start keeps the user signed in', !page.url().includes('login'), page.url());
  await context.setOffline(false);
  apiOffline = false;

  // Update flow: a changed asset manifest means a new version, applied only when the user asks
  bumpVersion = true;
  await page.evaluate(async () => (await navigator.serviceWorker.getRegistration()).update());
  const prompted = await page.getByText('A new version of updog is available.').waitFor({ timeout: 20_000 }).then(() => true, () => false);
  check('update snackbar shown', prompted);
  if (prompted) {
    // The waiting version must get its own cache and leave the running version's untouched.
    const waiting = await page.evaluate(() => caches.keys());
    check('waiting version has its own cache', waiting.length === 2 && waiting.some((k) => k.endsWith('bumped')), waiting.join());
    const reloaded = page.waitForEvent('load', { timeout: 30_000 }).then(() => true, () => false);
    await page.getByRole('button', { name: 'Reload' }).click();
    check('reloads onto the new version', await reloaded);
    await page.locator('.acct-item').first().waitFor({ timeout: 60_000 });
    const keys = await page.evaluate(() => caches.keys());
    check('old cache dropped', keys.length === 1 && keys[0].endsWith('bumped'), keys.join());
  }
} finally {
  await browser.close();
  server.close();
  await rm(staging, { recursive: true, force: true });
}

console.log(results.every(Boolean) ? 'ALL PASS' : 'SOME FAILED');
process.exitCode = results.every(Boolean) ? 0 : 1;
