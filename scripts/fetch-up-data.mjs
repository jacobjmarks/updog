// Fetches every record of accounts, savers, transactions, categories and tags from the Up API,
// following pagination to the end, then writes <outDir>/<resource>.json and
// <outDir>/<resource>.schema.json (quicktype).
//
//   UP_API_KEY=<personal access token> node scripts/fetch-up-data.mjs [outDir]
//
// outDir defaults to ./up-data (git-ignored: it contains personal financial data).

import { spawnSync } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';

const API_BASE = 'https://api.up.com.au/api/v1';
const API_ORIGIN = new URL(API_BASE).origin;
// 1000 is the largest page[size] Up accepts (1001 is a 400), on accounts, savers, tags and transactions.
const PAGE_SIZE = 1000;
const MAX_RETRIES = 5;
const BACKOFF_BASE_MS = 1000;

// Categories is the only resource the API does not paginate.
const RESOURCES = [
  { name: 'accounts', path: 'accounts', paged: true },
  { name: 'savers', path: 'savers', paged: true },
  { name: 'transactions', path: 'transactions', paged: true, dated: true },
  { name: 'categories', path: 'categories', paged: false },
  { name: 'tags', path: 'tags', paged: true },
];

const QUICKTYPE = 'npx -y quicktype -s json -l schema --telemetry disable --no-combine-classes --no-integer-strings --no-boolean-strings';

const interactive = process.stdout.isTTY === true;
let renderStatus = null;

// \r returns to column 0 and \x1b[2K erases the line, so the status line is redrawn in place.
function draw() {
  if (interactive && renderStatus) process.stdout.write(`\r\x1b[2K${renderStatus()}`);
}

function setStatus(render) {
  renderStatus = render;
  draw();
}

function clearStatus() {
  renderStatus = null;
  if (interactive) process.stdout.write('\r\x1b[2K');
}

function log(text) {
  clearStatus();
  console.log(text);
}

function formatElapsed(ms) {
  const s = Math.floor(ms / 1000);
  return s < 60 ? `${s}s` : `${Math.floor(s / 60)}m${String(s % 60).padStart(2, '0')}s`;
}

function progressBar(fraction, width = 20) {
  const filled = Math.round(fraction * width);
  return `[${'#'.repeat(filled)}${'-'.repeat(width - filled)}] ${String(Math.floor(fraction * 100)).padStart(3)}%`;
}

// Transactions are newest first, so the oldest date fetched so far moves from the newest
// transaction towards the earliest account opening date (no transaction predates it).
function dateProgress(floorMs) {
  let newestMs = null;
  let oldestMs = null;
  return {
    update(records) {
      for (const { attributes } of records) {
        const t = Date.parse(attributes.createdAt);
        newestMs = newestMs === null ? t : Math.max(newestMs, t);
        oldestMs = oldestMs === null ? t : Math.min(oldestMs, t);
      }
    },
    fraction() {
      if (newestMs === null || newestMs <= floorMs) return undefined;
      return Math.min(1, (newestMs - oldestMs) / (newestMs - floorMs));
    },
  };
}

const sleep = (ms) => new Promise((done) => setTimeout(done, ms));

// Retry-After is either delay-seconds or an HTTP-date.
function retryAfterMs(header) {
  if (!header) return null;
  const seconds = Number(header);
  if (Number.isFinite(seconds)) return Math.max(0, seconds) * 1000;
  const date = Date.parse(header);
  return Number.isNaN(date) ? null : Math.max(0, date - Date.now());
}

async function getJson(url, apiKey, onRetry) {
  const { origin } = new URL(url);
  if (origin !== API_ORIGIN) throw new Error(`refusing to send the API key to ${origin}`);

  for (let retries = 0; ; retries++) {
    const res = await fetch(url, { headers: { Authorization: `Bearer ${apiKey}` } });
    if (res.status === 429 && retries < MAX_RETRIES) {
      const delayMs = retryAfterMs(res.headers.get('Retry-After')) ?? BACKOFF_BASE_MS * 2 ** retries;
      onRetry(delayMs, retries + 1);
      await sleep(delayMs);
      continue;
    }
    if (!res.ok) throw new Error(`GET ${url} failed: HTTP ${res.status}`);
    return res.json();
  }
}

async function fetchAll(apiKey, { name, path, paged }, label, progress = null) {
  const started = Date.now();
  const first = new URL(`${API_BASE}/${path}`);
  if (paged) first.searchParams.set('page[size]', String(PAGE_SIZE));

  const records = [];
  const seen = new Set();
  let pages = 0;
  let note = '';
  let url = first.href;

  const statusLine = () => {
    const fraction = progress?.fraction();
    const bar = fraction === undefined ? '' : `${progressBar(fraction)} `;
    return `${label} ${name} ${bar}page ${pages + 1}, ${records.length.toLocaleString('en-AU')} records, ${formatElapsed(Date.now() - started)}${note}`;
  };
  const onRetry = (delayMs, attempt) => {
    const wait = `rate limited, retry ${attempt}/${MAX_RETRIES} in ${Math.ceil(delayMs / 1000)}s`;
    if (interactive) {
      note = ` · ${wait}`;
      draw();
    } else {
      log(`${label} ${name}: ${wait}`);
    }
  };
  setStatus(statusLine);

  while (url) {
    if (seen.has(url)) throw new Error(`${path}: pagination loop at ${url}`);
    seen.add(url);

    const page = await getJson(url, apiKey, onRetry);
    note = '';
    if (!Array.isArray(page.data)) throw new Error(`${path}: unexpected response shape`);
    records.push(...page.data);
    progress?.update(page.data);
    pages++;

    const next = page.links?.next;
    url = next ? new URL(next, url).href : null;
  }
  return { records, pages, elapsedMs: Date.now() - started };
}

async function main() {
  const apiKey = process.env.UP_API_KEY;
  if (!apiKey) {
    console.error('Set UP_API_KEY to your Up personal access token.');
    process.exit(1);
  }
  const outDir = resolve(process.argv[2] ?? 'up-data');
  const started = Date.now();
  const ticker = interactive ? setInterval(draw, 1000) : null;

  try {
    const fetched = new Map();
    for (const [i, resource] of RESOURCES.entries()) {
      const label = `[${i + 1}/${RESOURCES.length}]`;
      // Accounts are the first resource, so their opening dates are known before transactions.
      const progress = resource.dated
        ? dateProgress(Math.min(...fetched.get('accounts').map(({ attributes }) => Date.parse(attributes.createdAt))))
        : null;
      const { records, pages, elapsedMs } = await fetchAll(apiKey, resource, label, progress);
      log(`${label} ${resource.name}: ${records.length.toLocaleString('en-AU')} records in ${pages} page(s), ${formatElapsed(elapsedMs)}`);
      fetched.set(resource.name, records);
    }

    mkdirSync(outDir, { recursive: true });
    for (const [name, records] of fetched) {
      writeFileSync(resolve(outDir, `${name}.json`), JSON.stringify(records, null, 2) + '\n');
    }

    // Runs with outDir as cwd so the shell command needs no path quoting.
    const names = [...fetched.keys()];
    for (const [i, name] of names.entries()) {
      setStatus(() => `generating schema ${i + 1}/${names.length}: ${name}`);
      // npx prints npm notices to stderr on every run; only surface it on failure.
      const result = spawnSync(`${QUICKTYPE} ${name}.json -o ${name}.schema.json`, {
        cwd: outDir,
        shell: true,
        encoding: 'utf8',
        stdio: 'pipe',
      });
      if (result.status !== 0) throw new Error(`quicktype failed for ${name}:\n${result.error ?? result.stderr}`);
    }

    log(`Wrote ${names.length} data files and schemas to ${outDir} in ${formatElapsed(Date.now() - started)}`);
  } finally {
    clearInterval(ticker);
    clearStatus();
  }
}

await main();
