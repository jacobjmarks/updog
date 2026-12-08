// Static checks for the PWA files: no browser, no build. Guards the invariants that break silently
// (icon sizes, sub-path-safe URLs, shortcut routes, drifting theme colours, manifest screenshots).
//
//   node --test "scripts/pwa/*.test.mjs"
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync } from 'node:fs';

const repo = new URL('../../', import.meta.url);
const read = (p) => readFileSync(new URL(p, repo), 'utf8');
const wwwroot = 'Updog.WebApp/wwwroot/';
const manifest = JSON.parse(read(`${wwwroot}manifest.webmanifest`));

const pngSize = (p) => {
  const b = readFileSync(new URL(p, repo));
  assert.equal(b.toString('latin1', 1, 4), 'PNG', `${p} is not a PNG`);
  return `${b.readUInt32BE(16)}x${b.readUInt32BE(20)}`;
};

// A leading "/" or a scheme would break the GitHub Pages sub-path deploy.
const isRelative = (u) => !u.startsWith('/') && !/^[a-z][a-z0-9+.-]*:/i.test(u);

test('manifest URLs are relative', () => {
  const urls = [
    manifest.id, manifest.start_url, manifest.scope,
    ...manifest.icons.map((i) => i.src),
    ...manifest.shortcuts.flatMap((s) => [s.url, ...(s.icons ?? []).map((i) => i.src)]),
    ...manifest.screenshots.map((s) => s.src),
  ];
  for (const u of urls) assert.ok(isRelative(u), `${u} must be relative`);
});

test('icons exist at their declared size, with 192, 512 and maskable 512', () => {
  for (const icon of manifest.icons) assert.equal(pngSize(wwwroot + icon.src), icon.sizes, icon.src);
  const has = (size, purpose) => manifest.icons.some((i) => i.sizes === size && i.purpose === purpose);
  assert.ok(has('192x192', 'any') && has('512x512', 'any') && has('512x512', 'maskable'));
});

test('apple-touch-icon is 180x180', () => {
  assert.equal(pngSize(`${wwwroot}apple-touch-icon.png`), '180x180');
});

test('shortcuts point at real routes', () => {
  const routes = new Set();
  const walk = (dir) => {
    for (const e of readdirSync(new URL(dir, repo), { withFileTypes: true })) {
      if (e.isDirectory()) walk(`${dir}${e.name}/`);
      else if (e.name.endsWith('.razor')) {
        for (const m of read(dir + e.name).matchAll(/^@page "\/([^"]*)"/gm)) routes.add(m[1]);
      }
    }
  };
  walk('Updog.WebApp/Pages/');
  for (const s of manifest.shortcuts) assert.ok(routes.has(s.url), `shortcut ${s.url} has no @page route`);
});

test('manifest screenshots match the README images the deploy copies', () => {
  const workflow = read('.github/workflows/build-test-deploy.yml');
  for (const s of manifest.screenshots) {
    const name = s.src.replace('screenshots/', '');
    const source = `docs/images/${name.replace(/-(desktop|mobile)\.png$/, '-dark-$1.png')}`;
    assert.ok(existsSync(new URL(source, repo)), `${source} missing`);
    assert.equal(pngSize(source), s.sizes, `${s.src} sizes must match ${source}`);
    assert.ok(workflow.includes(`${source} out/wwwroot/${s.src}`), `workflow must copy ${source} to ${s.src}`);
  }
});

test('index.html wires up the manifest, icons and theme colour; base stays "/" in source', () => {
  const html = read(`${wwwroot}index.html`);
  for (const needle of ['rel="manifest" href="manifest.webmanifest"', 'rel="apple-touch-icon" href="apple-touch-icon.png"', 'name="theme-color"', '<base href="/" />']) {
    assert.ok(html.includes(needle), `index.html missing ${needle}`);
  }
  assert.ok(existsSync(new URL(`${wwwroot}icon.svg`, repo)));
});

test('service workers are wired into the build and never touch the API', () => {
  const csproj = read('Updog.WebApp/Updog.WebApp.csproj');
  assert.match(csproj, /<ServiceWorker Include="wwwroot\\service-worker\.js" PublishedContent="wwwroot\\service-worker\.published\.js"/);
  assert.match(csproj, /<ServiceWorkerAssetsManifest>service-worker-assets\.js</);
  const published = read(`${wwwroot}service-worker.published.js`);
  const appJs = read(`${wwwroot}js/app.js`);
  assert.ok(published.includes("importScripts('./service-worker-assets.js')"));
  assert.ok(published.includes('startsWith(baseUrl)'), 'worker must only answer requests inside the app base URL');
  assert.ok(!published.includes('api.up.com.au'), 'worker must not special-case Up API requests');
  assert.ok(published.includes('SKIP_WAITING') && appJs.includes('SKIP_WAITING'));
  assert.ok(appJs.includes("register('service-worker.js', { updateViaCache: 'none' })"), 'register with a relative URL and updateViaCache none (stale imported assets manifest otherwise)');
});

test('theme colours agree between manifest, index.html, app.js and PwaService', () => {
  const dark = manifest.theme_color.toLowerCase();
  const light = /name="theme-color" content="(#[0-9a-f]{6})"/i.exec(read(`${wwwroot}index.html`))[1].toLowerCase();
  const js = read(`${wwwroot}js/app.js`).toLowerCase();
  const cs = read('Updog.WebApp/Services/PwaService.cs').toLowerCase();
  for (const [name, text] of [['app.js', js], ['PwaService.cs', cs]]) {
    assert.ok(text.includes(dark), `${name} missing dark colour ${dark}`);
    assert.ok(text.includes(light), `${name} missing light colour ${light}`);
  }
});
