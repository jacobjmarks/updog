// Renders the 1280x640 social preview and the 1280x400 README banner (docs/images) from the README screenshots.
// Run readme-images.mjs first (or capture.mjs) so the source images exist. Offline: all network is blocked.
//
//   node scripts/demo/social.mjs [--browser <path>]
import { readFile, mkdir } from 'node:fs/promises';
import { parseArgs } from 'node:util';
import { chromium } from 'playwright-core';

const { values: args } = parseArgs({ options: { browser: { type: 'string' } } });

const dataUri = async (file) => `data:image/png;base64,${(await readFile(file)).toString('base64')}`;
const desktop = await dataUri('docs/images/accounts-dark-desktop.png');
const phone = await dataUri('docs/images/transactions-dark-mobile.png');

const LAYOUTS = [
  {
    out: 'docs/images/social-preview.png',
    height: 640,
    h1: 104, p: 28, note: 22, copyWidth: 440,
    desktop: 'left: 600px; top: 70px; width: 760px;',
    phone: 'left: 540px; top: 300px; width: 220px;',
  },
  {
    out: 'docs/images/banner.png',
    height: 400,
    h1: 92, p: 25, note: 20, copyWidth: 420,
    desktop: 'left: 600px; top: 44px; width: 720px;',
    phone: 'left: 540px; top: 190px; width: 190px;',
  },
];

const html = (l) => `<!doctype html>
<style>
  * { box-sizing: border-box; margin: 0; }
  body { width: 1280px; height: ${l.height}px; overflow: hidden; position: relative; color: #e6e6ee;
    font-family: 'Segoe UI', Roboto, Helvetica, Arial, sans-serif;
    background: radial-gradient(900px 600px at 85% 20%, #3a3560 0%, transparent 70%), #1f1f28; }
  .copy { position: absolute; left: 72px; top: 0; bottom: 0; width: ${l.copyWidth}px; display: flex; flex-direction: column; justify-content: center; }
  h1 { font-size: ${l.h1}px; font-weight: 700; letter-spacing: -3px; line-height: 1; }
  h1 span { color: #ff7a64; }
  .pill { align-self: flex-start; margin-bottom: 18px; padding: 5px 16px; border: 1.5px solid #ffffff55; border-radius: 999px;
    font-size: ${l.note}px; color: #c9c9d8; letter-spacing: .3px; }
  p { margin-top: 22px; font-size: ${l.p}px; line-height: 1.3; color: #b9b9c8; }
  .note { margin-top: 30px; font-size: ${l.note}px; color: #8c8ca0; }
  .shot { position: absolute; border-radius: 14px; box-shadow: 0 24px 60px rgba(0, 0, 0, .55); border: 1px solid #ffffff22; }
  .desktop { ${l.desktop} }
  .phone { ${l.phone} border-radius: 22px; }
</style>
<div class="copy">
  <div class="pill">Work in Progress</div>
  <h1>updog<span>.</span></h1>
  <p>A personal-finance viewer<br>for Up Bank.</p>
  <div class="note">Runs entirely in your browser.</div>
</div>
<img class="shot desktop" src="${desktop}">
<img class="shot phone" src="${phone}">`;

await mkdir('docs/images', { recursive: true });
const browser = await chromium.launch(args.browser ? { executablePath: args.browser } : { channel: 'msedge' });
try {
  for (const layout of LAYOUTS) {
    const context = await browser.newContext({ viewport: { width: 1280, height: layout.height }, deviceScaleFactor: 1 });
    await context.route('**/*', (route) => route.abort());
    const page = await context.newPage();
    await page.setContent(html(layout));
    await page.screenshot({ path: layout.out });
    await context.close();
    console.log(layout.out);
  }
} finally {
  await browser.close();
}
