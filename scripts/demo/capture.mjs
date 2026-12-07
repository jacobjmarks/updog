// Screenshots a locally running updog against synthetic data. The Up API is answered in the browser from
// fixtures.mjs, so no real key or account is ever involved.
//
//   dotnet run --project Updog.WebApp --no-launch-profile --urls http://localhost:5186   (separate terminal)
//   node scripts/demo/capture.mjs --dataset showcase --out docs/images
//
// Options (all optional):
//   --url        app origin                     http://localhost:5186
//   --dataset    showcase | gallery             showcase
//   --theme      dark | light | both            both
//   --viewport   desktop | mobile | both        desktop
//   --pages      comma list, or "all"           all   (accounts,transactions,spending,total-balance,home-loan; salary only by name)
//   --out        output directory               demo-out/<dataset>
//   --scale      device scale factor            1 (desktop), 2 (mobile)
//   --full-page  capture the whole page, not just the viewport
//   --height     viewport height in CSS pixels (default 800 desktop, 844 mobile)
//   --clip       x,y,width,height crop in page coordinates (implies --full-page)
//   --suffix     text added to each file name, e.g. "-top"
//   --browser    path to a Chromium/Edge binary (default: the installed Edge)
import { mkdir } from 'node:fs/promises';
import { join } from 'node:path';
import { parseArgs } from 'node:util';
import { chromium } from 'playwright-core';
import { NOW, TZ, buildDataset, DATASETS } from './fixtures.mjs';
import { handle } from './mockApi.mjs';

const PAGES = {
  accounts: { path: 'accounts', ready: '.acct-item' },
  transactions: { path: 'transactions', ready: '.txn-item' },
  spending: { path: 'insights/spending', ready: '.mud-chart svg' },
  'total-balance': { path: 'insights/total-balance', ready: '.mud-chart svg' },
  salary: { path: 'insights/salary', ready: '.mud-chart svg' },
  'home-loan': { path: 'home-loan', ready: '.mud-chart svg' },
};

const VIEWPORTS = {
  desktop: { viewport: { width: 1280, height: 800 }, scale: 1, mobile: false },
  mobile: { viewport: { width: 390, height: 844 }, scale: 2, mobile: true },
};

const API_HOST = 'api.up.com.au';
// Static assets only (no cookies, no user data); the app loads its web font from here.
const ALLOWED_PASSTHROUGH_HOSTS = new Set(['fonts.googleapis.com', 'fonts.gstatic.com']);
const FAKE_TOKEN = 'up:yeah:demo-token-not-a-real-key';

const { values: args } = parseArgs({
  options: {
    url: { type: 'string', default: 'http://localhost:5186' },
    dataset: { type: 'string', default: 'showcase' },
    theme: { type: 'string', default: 'both' },
    viewport: { type: 'string', default: 'desktop' },
    pages: { type: 'string', default: 'all' },
    out: { type: 'string' },
    scale: { type: 'string' },
    'full-page': { type: 'boolean', default: false },
    clip: { type: 'string' },
    height: { type: 'string' },
    suffix: { type: 'string' },
    browser: { type: 'string' },
  },
});

if (!DATASETS.includes(args.dataset)) throw new Error(`--dataset must be one of ${DATASETS.join(', ')}`);

const choose = (value, all, label) => {
  if (value === 'both' || value === 'all') return all;
  const picked = value.split(',').map((v) => v.trim());
  const unknown = picked.filter((v) => !all.includes(v));
  if (unknown.length) throw new Error(`Unknown ${label}: ${unknown.join(', ')}. Use: ${all.join(', ')}`);
  return picked;
};

const themes = choose(args.theme, ['dark', 'light'], 'theme');
const viewports = choose(args.viewport, Object.keys(VIEWPORTS), 'viewport');
// Salary is left out of the default set until its Sankey chart is reliable; ask for it with --pages salary.
const pages = args.pages === 'all' ? Object.keys(PAGES).filter((p) => p !== 'salary') : choose(args.pages, Object.keys(PAGES), 'page');
const outDir = args.out ?? join('demo-out', args.dataset);
const origin = new URL(args.url).origin;
const clip = args.clip ? Object.fromEntries(['x', 'y', 'width', 'height'].map((k, i) => [k, Number(args.clip.split(',')[i])])) : undefined;
const suffix = args.suffix ?? '';

const dataset = buildDataset(args.dataset);
const violations = [];

async function installGuards(context) {
  await context.route('**/*', async (route) => {
    const request = route.request();
    const url = new URL(request.url());

    if (url.origin === origin) return route.continue();

    if (url.hostname === API_HOST) {
      const cors = {
        'access-control-allow-origin': '*',
        'access-control-allow-headers': 'authorization, content-type',
        'access-control-allow-methods': 'GET, OPTIONS',
      };
      if (request.method() === 'OPTIONS') return route.fulfill({ status: 204, headers: cors });
      if (request.method() !== 'GET') {
        violations.push(`${request.method()} ${url.href}`);
        return route.abort();
      }
      const { status, body } = handle(dataset, url);
      return route.fulfill({ status, headers: { ...cors, 'content-type': 'application/json' }, body: JSON.stringify(body) });
    }

    if (ALLOWED_PASSTHROUGH_HOSTS.has(url.hostname) && request.method() === 'GET') return route.continue();

    violations.push(`${request.method()} ${url.href}`);
    return route.abort();
  });
}

async function login(page) {
  await page.goto(`${origin}/login`);
  await page.locator('input[type="password"]').fill(FAKE_TOKEN);
  await page.getByRole('button', { name: 'Continue' }).click();
  await page.getByRole('button', { name: 'Proceed' }).click();
  // Proceed runs a full refresh against the fake API, then lands on the home page.
  await page.waitForURL((u) => u.pathname === '/' || u.pathname === '', { timeout: 120_000 });
}

async function capture(page, name, file, fullPage, clip) {
  const { path, ready } = PAGES[name];
  await page.evaluate((p) => window.Blazor.navigateTo(p), path);
  await page.locator(ready).first().waitFor({ timeout: 60_000 });
  await page.locator('.mud-skeleton').first().waitFor({ state: 'detached', timeout: 60_000 }).catch(() => {});
  await page.waitForTimeout(1200); // chart entrance animations and font swap
  await page.screenshot({ path: file, fullPage, clip, animations: 'disabled' });
  console.log(`  ${file}`);
}

await mkdir(outDir, { recursive: true });
const browser = await chromium.launch(args.browser ? { executablePath: args.browser } : { channel: 'msedge' });

try {
  for (const viewportName of viewports) {
    for (const theme of themes) {
      const preset = VIEWPORTS[viewportName];
      const context = await browser.newContext({
        viewport: args.height ? { ...preset.viewport, height: Number(args.height) } : preset.viewport,
        deviceScaleFactor: args.scale ? Number(args.scale) : preset.scale,
        isMobile: preset.mobile,
        hasTouch: preset.mobile,
        colorScheme: theme,
        locale: 'en-AU',
        timezoneId: TZ,
        serviceWorkers: 'block',
      });
      await context.clock.setFixedTime(NOW);
      await installGuards(context);

      const page = await context.newPage();
      page.on('pageerror', (e) => console.warn(`  [pageerror] ${e.message}`));
      page.on('console', (m) => { if (m.type() === 'error') console.warn(`  [console] ${m.text()}`); });

      console.log(`${args.dataset} / ${viewportName} / ${theme}`);
      await login(page);
      for (const name of pages) {
        try {
          await capture(page, name, join(outDir, `${name}${suffix}-${theme}-${viewportName}.png`), args['full-page'] || !!clip, clip);
        } catch (e) {
          console.error(`  ${name} failed: ${e.message.split('\n')[0]}`);
          process.exitCode = 1;
        }
      }
      await context.close();
    }
  }
} finally {
  await browser.close();
}

if (violations.length) {
  console.error(`Blocked ${violations.length} unexpected request(s):\n${[...new Set(violations)].join('\n')}`);
  process.exitCode = 1;
}
