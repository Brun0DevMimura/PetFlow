// INT-08: Cache Client-Side de alta capacidade usando IndexedDB (com TTL por chave) + Web Notifications API (NOTIF-01)
window.localCacheDb = (() => {
    const DB_NAME = "MeufisioCacheDB";
    const STORE_NAME = "kv_cache";
    const DB_VERSION = 1;

    function openDb() {
        return new Promise((resolve, reject) => {
            if (!window.indexedDB) {
                resolve(null);
                return;
            }
            const req = indexedDB.open(DB_NAME, DB_VERSION);
            req.onupgradeneeded = (e) => {
                const db = e.target.result;
                if (!db.objectStoreNames.contains(STORE_NAME)) {
                    db.createObjectStore(STORE_NAME, { keyPath: "key" });
                }
            };
            req.onsuccess = () => resolve(req.result);
            req.onerror = () => reject(req.error);
        });
    }

    async function setItem(key, jsonValue, ttlSeconds = 300) {
        const db = await openDb();
        if (!db) return false;
        return new Promise((resolve) => {
            const tx = db.transaction(STORE_NAME, "readwrite");
            const store = tx.objectStore(STORE_NAME);
            store.put({
                key,
                value: jsonValue,
                expiresAt: Date.now() + ttlSeconds * 1000
            });
            tx.oncomplete = () => resolve(true);
            tx.onerror = () => resolve(false);
        });
    }

    async function getItem(key) {
        const db = await openDb();
        if (!db) return null;
        return new Promise((resolve) => {
            const tx = db.transaction(STORE_NAME, "readonly");
            const store = tx.objectStore(STORE_NAME);
            const req = store.get(key);
            req.onsuccess = () => {
                const record = req.result;
                if (!record) return resolve(null);
                if (record.expiresAt && record.expiresAt < Date.now()) {
                    removeItem(key);
                    return resolve(null);
                }
                resolve(record.value);
            };
            req.onerror = () => resolve(null);
        });
    }

    async function removeItem(key) {
        const db = await openDb();
        if (!db) return false;
        return new Promise((resolve) => {
            const tx = db.transaction(STORE_NAME, "readwrite");
            tx.objectStore(STORE_NAME).delete(key);
            tx.oncomplete = () => resolve(true);
            tx.onerror = () => resolve(false);
        });
    }

    async function clearAll() {
        const db = await openDb();
        if (!db) return false;
        return new Promise((resolve) => {
            const tx = db.transaction(STORE_NAME, "readwrite");
            tx.objectStore(STORE_NAME).clear();
            tx.oncomplete = () => resolve(true);
            tx.onerror = () => resolve(false);
        });
    }

    async function requestPushPermission() {
        if (!("Notification" in window)) return "unsupported";
        if (Notification.permission === "granted") return "granted";
        return await Notification.requestPermission();
    }

    function showBrowserNotification(title, body) {
        if ("Notification" in window && Notification.permission === "granted") {
            try {
                new Notification(title, { body, icon: "/favicon.png" });
            } catch { }
        }
    }

    return { setItem, getItem, removeItem, clearAll, requestPushPermission, showBrowserNotification };
})();
