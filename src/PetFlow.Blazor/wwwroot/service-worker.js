// PWA-01 / TH2-04: Service Worker seguro do PetFlow (Network-First para assets estáticos; NUNCA armazena /api/* ou /hubs/*)
const CACHE_NAME = "petflow-shell-v9";
const CORE_SHELL = [
    "/",
    "/index.html",
    "/manifest.json",
    "/favicon.png",
    "/favicon.ico",
    "/icons/petflow-icon.svg",
    "/icons/icon-192.png",
    "/icons/icon-512.png",
    "/icons/apple-touch-icon.png"
];

self.addEventListener("install", (event) => {
    event.waitUntil(
        caches.open(CACHE_NAME)
            .then((cache) => cache.addAll(CORE_SHELL).catch(() => {}))
            .then(() => self.skipWaiting())
    );
});

self.addEventListener("activate", (event) => {
    event.waitUntil(
        caches.keys().then((keys) =>
            Promise.all(keys.filter((k) => k !== CACHE_NAME).map((k) => caches.delete(k)))
        ).then(() => self.clients.claim())
    );
});

self.addEventListener("fetch", (event) => {
    const req = event.request;
    if (req.method !== "GET") return;

    const url = new URL(req.url);
    // Isolamento estrito Multi-Tenant (SEC-05): jamais interceptar API, SignalR Hubs ou origens externas
    if (url.origin !== self.location.origin ||
        url.pathname.startsWith("/api") ||
        url.pathname.startsWith("/hubs") ||
        url.pathname.startsWith("/health")) {
        return;
    }

    event.respondWith(
        fetch(req)
            .then((networkResp) => {
                if (networkResp && networkResp.status === 200 && networkResp.type === "basic") {
                    const clone = networkResp.clone();
                    caches.open(CACHE_NAME).then((cache) => cache.put(req, clone)).catch(() => {});
                }
                return networkResp;
            })
            .catch(() => caches.match(req).then((cached) => cached || caches.match("/index.html")))
    );
});
