// PWA glue: service worker registration/updates, the install prompt and the browser theme colour.
// Loaded before Blazor so early events (beforeinstallprompt) aren't missed; Blazor reads it via PwaService.
window.updogPwa = (() => {
    const listeners = new Set();
    let installPrompt = null;
    let waitingWorker = null;

    const notify = () => listeners.forEach(l => l());

    const isStandalone = () =>
        window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;

    window.addEventListener('beforeinstallprompt', e => {
        e.preventDefault();
        installPrompt = e;
        notify();
    });

    window.addEventListener('appinstalled', () => {
        installPrompt = null;
        notify();
    });

    const setWaiting = worker => {
        waitingWorker = worker;
        notify();
    };

    // Only a worker that replaces an active one is an "update"; the very first install is not.
    const trackInstalling = worker => worker.addEventListener('statechange', () => {
        if (worker.state === 'installed' && navigator.serviceWorker.controller) {
            setWaiting(worker);
        }
    });

    if ('serviceWorker' in navigator) {
        // updateViaCache 'none': GitHub Pages sends max-age=600, and a stale cached service-worker-assets.js would give the
        // waiting worker the old cache name, so it would overwrite the running version's cache instead of getting its own.
        navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' }).then(registration => {
            if (registration.waiting && navigator.serviceWorker.controller) {
                setWaiting(registration.waiting);
            }
            registration.addEventListener('updatefound', () => trackInstalling(registration.installing));
            // Installed apps can stay open for days, so look for new versions periodically.
            setInterval(() => registration.update().catch(() => { }), 60 * 60 * 1000);
        });
    }

    const setThemeColor = color => {
        document.querySelectorAll('meta[name="theme-color"]').forEach(m => m.setAttribute('content', color));
    };

    setThemeColor(window.matchMedia('(prefers-color-scheme: dark)').matches ? '#27272f' : '#594AE2');

    const state = () => ({
        canInstall: !!installPrompt,
        isInstalled: isStandalone(),
        isIos: /iphone|ipad|ipod/i.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1),
        updateAvailable: !!waitingWorker,
    });

    return {
        getState: state,
        subscribe: dotNetRef => {
            listeners.add(() => dotNetRef.invokeMethodAsync('OnChanged').catch(() => { }));
        },
        promptInstall: async () => {
            if (!installPrompt) {
                return 'unavailable';
            }
            const prompt = installPrompt;
            installPrompt = null;
            await prompt.prompt();
            const { outcome } = await prompt.userChoice;
            notify();
            return outcome;
        },
        applyUpdate: () => {
            if (!waitingWorker) {
                return;
            }
            navigator.serviceWorker.addEventListener('controllerchange', () => location.reload(), { once: true });
            waitingWorker.postMessage({ type: 'SKIP_WAITING' });
        },
        setThemeColor,
    };
})();
