// Caches the app shell for offline start-up. Only GETs inside the app's own base URL are answered here;
// everything else (the Up API, web fonts) is left to the browser, so it always goes straight to the network.
self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('activate', event => event.waitUntil(onActivate()));
self.addEventListener('fetch', event => {
    if (event.request.method === 'GET' && event.request.url.startsWith(baseUrl)) {
        event.respondWith(onFetch(event.request));
    }
});
// A new version waits until the page asks for it (see updogPwa.applyUpdate), so a running session
// never has its assets swapped out from under it.
self.addEventListener('message', event => {
    if (event.data?.type === 'SKIP_WAITING') {
        self.skipWaiting();
    }
});

const cacheNamePrefix = 'offline-cache-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const offlineAssetsInclude = [/\.dll$/, /\.pdb$/, /\.wasm$/, /\.html$/, /\.js$/, /\.json$/, /\.css$/, /\.woff2?$/, /\.png$/, /\.svg$/, /\.ico$/, /\.blat$/, /\.dat$/, /\.webmanifest$/];
const offlineAssetsExclude = [/^service-worker\.js$/, /^404\.html$/];

// The service worker lives at the app root, so its directory is the (sub-path safe) app base.
const baseUrl = new URL('./', self.location).href;
const indexUrl = new URL('index.html', baseUrl).href;

async function onInstall() {
    // No integrity checks: the deploy workflow rewrites index.html after publish.
    const assetsRequests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        .map(asset => new Request(new URL(asset.url, baseUrl), { cache: 'no-cache' }));
    await caches.open(cacheName).then(cache => cache.addAll(assetsRequests));
}

async function onActivate() {
    const cacheKeys = await caches.keys();
    await Promise.all(cacheKeys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));
    await self.clients.claim();
}

async function onFetch(request) {
    const cache = await caches.open(cacheName);
    const cached = request.mode === 'navigate'
        ? await cache.match(indexUrl)
        : await cache.match(request);
    return cached || fetch(request);
}
