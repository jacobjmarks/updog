// Regenerates every committed image in docs/images (README screenshots + social preview) from synthetic data.
// Starts the app itself unless --url points at one already running.
//
//   cd scripts/demo; npm install      (once)
//   node scripts/demo/readme-images.mjs [--url http://localhost:5186] [--port 5199] [--browser <path>]
import { spawn, spawnSync } from 'node:child_process';
import { parseArgs } from 'node:util';

const { values: args } = parseArgs({
  options: {
    url: { type: 'string' },
    port: { type: 'string', default: '5199' },
    browser: { type: 'string' },
  },
});

const browser = args.browser ? ['--browser', args.browser] : [];
const run = (script, extra) => {
  const result = spawnSync(process.execPath, [`scripts/demo/${script}`, ...extra, ...browser], { stdio: 'inherit' });
  if (result.status !== 0) throw new Error(`${script} failed`);
};

let app;
let url = args.url;
if (!url) {
  url = `http://localhost:${args.port}`;
  app = spawn('dotnet', ['run', '--project', 'Updog.WebApp', '--no-launch-profile', '--urls', url],   { stdio: 'ignore' });
  const deadline = Date.now() + 300_000;
  for (;;) {
    if (await fetch(url).then((r) => r.ok, () => false)) break;
    if (Date.now() > deadline) throw new Error(`App did not start at ${url}`);
    await new Promise((r) => setTimeout(r, 1000));
  }
}

try {
  const common = ['--url', url, '--dataset', 'showcase', '--theme', 'dark', '--out', 'docs/images'];
  run('capture.mjs', [...common, '--viewport', 'desktop', '--height', '960']);
  run('capture.mjs', [...common, '--viewport', 'mobile', '--height', '700', '--pages', 'accounts,transactions,total-balance,home-loan']);
  run('social.mjs', []);
} finally {
  if (app) {
    // taskkill /T also reaches the app process dotnet run spawns.
    if (process.platform === 'win32') spawnSync('taskkill', ['/PID', String(app.pid), '/T', '/F'], { stdio: 'ignore' });
    else app.kill();
  }
}
