(() => {
    /**
     * Browser-tab session ownership for local shutdown-on-close.
     * Boot page and SPA share the same session+owner across the handoff URL.
     */
    const api = (window.ScribeSession = window.ScribeSession || {});

    let appBase = "";
    let session = "";
    let owner = "";
    let heartbeatTimer = 0;
    let handingOff = false;
    let active = false;
    let unloadBound = false;

    function endpoint(path) {
        return appBase.replace(/\/$/, "") + path;
    }

    function formBody() {
        const data = new URLSearchParams();
        data.set("session", session);
        data.set("owner", owner);
        return data;
    }

    function post(path, opts) {
        opts = opts || {};
        const body = formBody();
        if (opts.beacon && typeof navigator.sendBeacon === "function") {
            try {
                if (navigator.sendBeacon(endpoint(path), body)) {
                    return Promise.resolve(true);
                }
            } catch (_) {
                // Fall through to fetch.
            }
        }
        return fetch(endpoint(path), {
            method: "POST",
            body: body,
            mode: "cors",
            cache: "no-store",
            keepalive: Boolean(opts.keepalive)
        }).then((response) => response.ok).catch(() => false);
    }

    function onPageHide(event) {
        if (!active || handingOff || !session || !owner) {
            return;
        }
        // persisted = bfcache; still treat as leaving the session owner role for safety on local app.
        if (event && event.persisted) {
            return;
        }
        post("/api/shutdown", { beacon: true, keepalive: true });
    }

    function bindUnload() {
        if (unloadBound) {
            return;
        }
        unloadBound = true;
        window.addEventListener("pagehide", onPageHide);
        window.addEventListener("beforeunload", () => {
            if (!active || handingOff || !session || !owner) {
                return;
            }
            post("/api/shutdown", { beacon: true, keepalive: true });
        });
        document.addEventListener("visibilitychange", () => {
            if (!active || handingOff) {
                return;
            }
            if (document.visibilityState === "visible") {
                post("/api/session/heartbeat", { keepalive: true });
            }
        });
    }

    function startHeartbeat() {
        if (heartbeatTimer) {
            window.clearInterval(heartbeatTimer);
        }
        heartbeatTimer = window.setInterval(() => {
            if (!active || handingOff) {
                return;
            }
            post("/api/session/heartbeat", { keepalive: true });
        }, 5000);
    }

    api.start = function start(options) {
        options = options || {};
        appBase = String(options.appBase || location.origin || "").replace(/\/$/, "");
        session = String(options.session || "").trim();
        owner = String(options.owner || "").trim();
        if (!session || !owner || !appBase) {
            return Promise.resolve(false);
        }
        active = true;
        handingOff = false;
        bindUnload();
        return post("/api/session/claim", { keepalive: true }).then((ok) => {
            if (ok) {
                startHeartbeat();
                post("/api/session/heartbeat", { keepalive: true });
            } else {
                active = false;
            }
            return ok;
        });
    };

    /** Boot → SPA navigation: keep server alive; SPA reclaims the same owner. */
    api.handOff = function handOff() {
        handingOff = true;
        active = false;
        if (heartbeatTimer) {
            window.clearInterval(heartbeatTimer);
            heartbeatTimer = 0;
        }
    };

    api.getSession = function getSession() {
        return session;
    };

    api.getOwner = function getOwner() {
        return owner;
    };

    api.newOwnerId = function newOwnerId() {
        if (window.crypto && typeof window.crypto.randomUUID === "function") {
            return window.crypto.randomUUID().replace(/-/g, "");
        }
        return "o" + String(Date.now()) + Math.random().toString(16).slice(2);
    };
})();
