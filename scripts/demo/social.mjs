// Renders the 1280x640 social preview (docs/images/social-preview.png) from the README screenshots.
// Run readme-images.mjs first (or capture.mjs) so the source images exist. Offline: all network is blocked.
//
//   node scripts/demo/social.mjs [--out docs/images/social-preview.png] [--browser <path>]
import { readFile, mkdir } from 'node:fs/promises';
import { dirname } from 'node:path';
import { parseArgs } from 'node:util';
import { chromium } from 'playwright-core';

const { values: args } = parseArgs({
  options: {
    out: { type: 'string', default: 'docs/images/social-preview.png' },
    browser: { type: 'string' },
  },
});

const dataUri = async (file) => `data:image/png;base64,${(await readFile(file)).toString('base64')}`;
const desktop = await dataUri('docs/images/accounts-dark-desktop.png');
const phone = await dataUri('docs/images/transactions-dark-mobile.png');

const html = `<!doctype html>
<style>
  * { box-sizing: border-box; margin: 0; }
  body { width: 1280px; height: 640px; overflow: hidden; position: relative; color: #e6e6ee;
    font-family: 'Segoe UI', Roboto, Helvetica, Arial, sans-serif;
    background: radial-gradient(900px 600px at 85% 20%, #3a3560 0%, transparent 70%), #1f1f28; }
  .copy { position: absolute; left: 72px; top: 0; bottom: 0; width: 440px; display: flex; flex-direction: column; justify-content: center; }
  h1 { font-size: 104px; font-weight: 700; letter-spacing: -3px; line-height: 1; }
  h1 span { color: #ff7a64; }
  p { margin-top: 24px; font-size: 28px; line-height: 1.3; color: #b9b9c8; }
  .note { margin-top: 36px; font-size: 22px; color: #8c8ca0; }
  .shot { position: absolute; border-radius: 14px; box-shadow: 0 24px 60px rgba(0, 0, 0, .55); border: 1px solid #ffffff22; }
  .desktop { left: 600px; top: 70px; width: 760px; }
  .phone { left: 540px; top: 300px; width: 220px; border-radius: 22px; }
</style>
<div class="copy">
  <h1>updog<span>.</span></h1>
  <p>A personal-finance viewer<br>for Up Bank.</p>
  <div class="note">Runs entirely in your browser.</div>
</div>
<img class="shot desktop" src="${desktop}">
<img class="shot phone" src="${phone}">`;

await mkdir(dirname(args.out), { recursive: true });
const browser = await chromium.launch(args.browser ? { executablePath: args.browser } : { channel: 'msedge' });
try {
  const context = await browser.newContext({ viewport: { width: 1280, height: 640 }, deviceScaleFactor: 1 });
  await context.route('**/*', (route) => route.abort());
  const page = await context.newPage();
  await page.setContent(html);
  await page.screenshot({ path: args.out });
  console.log(args.out);
} finally {
  await browser.close();
}
