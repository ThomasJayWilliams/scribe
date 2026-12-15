(() => {
    /**
     * Browser-tab session ownership + tab-close shutdown policy.
     * Boot page and SPA share the same session+owner across the handoff URL.
     * Tab-close behavior follows Settings → Server (shutdown | ask | keep).
     * Explicit Shutdown always stops the background host.
     */
    const api = (window.ScribeSession = window.ScribeSession || {});

    const MODE_SHUTDOWN = "shutdown";
    const MODE_ASK = "ask";
    const MODE_KEEP = "keep";

    let appBase = "";
    let session = "";
    let owner = "";
    let heartbeatTimer = 0;
    let handingOff = false;
    let active = false;
    let tabCloseMode = MODE_KEEP;
    let allowUnload = false;
    let askDecision = null; // "shutdown" | "keep" | null
    let unloadHandlersBound = false;
    let askPromptTimer = 0;
    let onAskPrompt = null;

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

    function normalizeMode(mode) {
        const value = String(mode || "").trim().toLowerCase();
        if (value === MODE_SHUTDOWN || value === MODE_ASK) {
            return value;
        }
        return MODE_KEEP;
    }

    function shouldShutdownOnUnload() {
        if (handingOff) {
            return false;
        }
        if (askDecision === MODE_SHUTDOWN) {
            return true;
        }
        if (askDecision === MODE_KEEP) {
            return false;
        }
        return tabCloseMode === MODE_SHUTDOWN;
    }

    function signalShutdownBestEffort() {
        if (!session || !owner || !appBase) {
            return;
        }
        void post("/api/shutdown", { beacon: true, keepalive: true });
    }

    function onPageHide(event) {
        if (event && event.persisted) {
            return;
        }
        if (handingOff || !active) {
            return;
        }
        if (shouldShutdownOnUnload()) {
            signalShutdownBestEffort();
        }
    }

    function onBeforeUnload(event) {
        if (handingOff || allowUnload || !active) {
            return;
        }
        if (tabCloseMode !== MODE_ASK || askDecision) {
            return;
        }
        // Pause the leave long enough that Cancel → Stay can open the Scribe prompt.
        event.preventDefault();
        event.returnValue = "";
        if (askPromptTimer) {
            window.clearTimeout(askPromptTimer);
        }
        askPromptTimer = window.setTimeout(() => {
            askPromptTimer = 0;
            if (handingOff || allowUnload || askDecision || document.hidden) {
                return;
            }
            if (typeof onAskPrompt === "function") {
                onAskPrompt();
            }
        }, 50);
    }

    function bindUnloadHandlers() {
        if (unloadHandlersBound || typeof window === "undefined") {
            return;
        }
        unloadHandlersBound = true;
        // pagehide is the reliable unload signal (bfcache-aware).
        window.addEventListener("pagehide", onPageHide);
        window.addEventListener("beforeunload", onBeforeUnload);
    }

    function beat() {
        if (!active || handingOff) {
            return;
        }
        void post("/api/session/heartbeat", { keepalive: true });
    }

    function startHeartbeat() {
        if (heartbeatTimer) {
            window.clearInterval(heartbeatTimer);
        }
        // Skip network while the tab is hidden; resume immediately on visible.
        heartbeatTimer = window.setInterval(() => {
            if (typeof document !== "undefined" && document.hidden) {
                return;
            }
            beat();
        }, 15000);
        if (typeof document !== "undefined" && !document.__scribeSessionVisBound) {
            document.__scribeSessionVisBound = true;
            document.addEventListener("visibilitychange", () => {
                if (!document.hidden && active && !handingOff) {
                    beat();
                }
            });
        }
    }

    api.start = function start(options) {
        options = options || {};
        appBase = String(options.appBase || location.origin || "").replace(/\/$/, "");
        session = String(options.session || "").trim();
        owner = String(options.owner || "").trim();
        if (options.tabCloseMode != null) {
            tabCloseMode = normalizeMode(options.tabCloseMode);
        }
        if (typeof options.onAskPrompt === "function") {
            onAskPrompt = options.onAskPrompt;
        }
        if (!session || !owner || !appBase) {
            return Promise.resolve(false);
        }
        active = true;
        handingOff = false;
        allowUnload = false;
        askDecision = null;
        bindUnloadHandlers();
        return post("/api/session/claim", { keepalive: true }).then((ok) => {
            if (ok) {
                startHeartbeat();
                void post("/api/session/heartbeat", { keepalive: true });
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
        allowUnload = true;
        if (heartbeatTimer) {
            window.clearInterval(heartbeatTimer);
            heartbeatTimer = 0;
        }
        if (askPromptTimer) {
            window.clearTimeout(askPromptTimer);
            askPromptTimer = 0;
        }
    };

    /** Explicit Shutdown from Settings — stops the background host (+ Seaweed). */
    api.requestShutdown = function requestShutdown() {
        if (!session || !owner || !appBase) {
            return Promise.resolve(false);
        }
        allowUnload = true;
        askDecision = MODE_SHUTDOWN;
        return post("/api/shutdown", { keepalive: true });
    };

    api.setTabCloseMode = function setTabCloseMode(mode) {
        tabCloseMode = normalizeMode(mode);
        askDecision = null;
        allowUnload = false;
        bindUnloadHandlers();
        return tabCloseMode;
    };

    api.getTabCloseMode = function getTabCloseMode() {
        return tabCloseMode;
    };

    api.setAskPromptHandler = function setAskPromptHandler(handler) {
        onAskPrompt = typeof handler === "function" ? handler : null;
    };

    /**
     * Resolve Ask prompt: "shutdown" | "keep" | "cancel".
     * keep → next tab close leaves the host up without re-prompting once.
     */
    api.resolveAskPrompt = function resolveAskPrompt(decision) {
        const value = String(decision || "").trim().toLowerCase();
        if (value === MODE_SHUTDOWN) {
            askDecision = MODE_SHUTDOWN;
            allowUnload = true;
            return MODE_SHUTDOWN;
        }
        if (value === MODE_KEEP) {
            askDecision = MODE_KEEP;
            allowUnload = true;
            // Brief window to close without re-prompt; then Ask again next time.
            window.setTimeout(() => {
                if (askDecision === MODE_KEEP) {
                    askDecision = null;
                    allowUnload = false;
                }
            }, 8000);
            return MODE_KEEP;
        }
        askDecision = null;
        allowUnload = false;
        return "cancel";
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
        if (window.crypto && typeof window.crypto.getRandomValues === "function") {
            const bytes = new Uint8Array(16);
            window.crypto.getRandomValues(bytes);
            return Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
        }
        // Last resort without Web Crypto: time-based id (not Math.random).
        return "o" + String(Date.now()) + String(performance.now()).replace(".", "");
    };
})();
