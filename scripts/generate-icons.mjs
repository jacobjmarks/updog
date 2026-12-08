// Renders the PNG app icons in Updog.WebApp/wwwroot from icon.svg (rounded square, doubles as the favicon).
// The maskable and Apple icons are full-bleed (the OS applies its own mask); the glyph already sits inside the
// maskable safe zone. Needs `npm install` in scripts/demo once (for playwright-core). Offline.
//
//   node scripts/generate-icons.mjs [--browser <path>]
import { readFile, writeFile } from 'node:fs/promises';
import { createRequire } from 'node:module';
import { parseArgs } from 'node:util';

const { chromium } = createRequire(new URL('./demo/', import.meta.url))('playwright-core');
const { values: args } = parseArgs({ options: { browser: { type: 'string' } } });

const wwwroot = new URL('../Updog.WebApp/wwwroot/', import.meta.url);
const rounded = await readFile(new URL('icon.svg', wwwroot), 'utf8');
const fullBleed = rounded.replace(' rx="112"', '');

const ICONS = [
  { file: 'icon-192.png', size: 192, svg: rounded, transparent: true },
  { file: 'icon-512.png', size: 512, svg: rounded, transparent: true },
  { file: 'icon-maskable-512.png', size: 512, svg: fullBleed },
  { file: 'apple-touch-icon.png', size: 180, svg: fullBleed },
];

const browser = await chromium.launch(args.browser ? { executablePath: args.browser } : { channel: 'msedge' });
try {
  const page = await browser.newPage();
  for (const { file, size, svg, transparent } of ICONS) {
    await page.setViewportSize({ width: size, height: size });
    await page.setContent(`<style>*{margin:0}svg{display:block;width:${size}px;height:${size}px}</style>${svg}`);
    await writeFile(new URL(file, wwwroot), await page.screenshot({ omitBackground: !!transparent }));
    console.log(`  ${file}`);
  }
} finally {
  await browser.close();
}
