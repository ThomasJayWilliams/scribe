(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Batch / job progress toast controller (sticky progress cards → handoff to info/error).
     * Multiple kinds stack concurrently — a new progress toast does not replace an ongoing one.
     * Toasts themselves have no dismiss X — progress uses these dedicated cards.
     */
    root.createProgressToast = function createProgressToast(options) {
        options = options || {};
        const host = options.host || document.querySelector("#toast-host");
        const selectBar = options.selectBar || document.querySelector("#select-bar");
        const batchPickBar = options.batchPickBar || document.querySelector("#batch-pick");
        const SETTLE_MS = options.settleMs || 2000;

        let stack = options.stack || document.querySelector("#progress-stack");
        if (!stack && host) {
            stack = document.createElement("div");
            stack.id = "progress-stack";
            stack.className = "progress-stack";
            host.append(stack);
        }

        let template = options.template || document.querySelector("#batch-toast-template");
        const legacyCard = options.card || document.querySelector("#batch-toast");
        if (!template && legacyCard) {
            // Promote the static markup into a reusable template once.
            template = document.createElement("template");
            template.id = "batch-toast-template";
            const clone = legacyCard.cloneNode(true);
            clone.removeAttribute("id");
            clone.querySelectorAll("[id]").forEach((node) => node.removeAttribute("id"));
            template.content.append(clone);
            if (legacyCard.parentNode) {
                legacyCard.replaceWith(template);
            }
        }

        /** @type {Map<string, {kind:string, card:HTMLElement, title:HTMLElement|null, detail:HTMLElement|null, pct:HTMLElement|null, fill:HTMLElement|null, actions:HTMLElement|null, action:HTMLElement|null, timer:number, actionHandler:Function|null}>} */
        const entries = new Map();
        // Concurrent progress kinds are rare; still cap so unique kinds cannot leak DOM.
        const MAX_PROGRESS = Math.max(1, Number(options.maxProgress) || 6);
        let lastShownKind = "";
        let seq = 1;

        function syncHostOffset() {
            if (!host) {
                return;
            }
            const raised = Boolean(selectBar && !selectBar.hidden)
                || Boolean(batchPickBar && !batchPickBar.hidden);
            host.classList.toggle("is-raised", raised);
        }

        function clearTimer(entry) {
            if (entry && entry.timer) {
                window.clearTimeout(entry.timer);
                entry.timer = 0;
            }
        }

        function buildCard() {
            if (!template || !stack) {
                return null;
            }
            const node = template.content.firstElementChild
                ? template.content.firstElementChild.cloneNode(true)
                : null;
            if (!node) {
                return null;
            }
            node.removeAttribute("id");
            node.hidden = true;
            node.classList.remove("is-visible", "is-success", "is-error", "is-partial", "is-indeterminate");
            stack.append(node);
            return {
                card: node,
                title: node.querySelector(".batch-toast-title"),
                detail: node.querySelector(".batch-toast-detail"),
                pct: node.querySelector(".batch-toast-pct"),
                fill: node.querySelector(".batch-toast-fill"),
                actions: node.querySelector(".batch-toast-actions"),
                action: node.querySelector(".batch-toast-actions button")
            };
        }

        function destroyEntry(kind) {
            const entry = entries.get(kind);
            if (!entry) {
                return;
            }
            clearTimer(entry);
            entries.delete(kind);
            if (entry.card && entry.card.parentNode) {
                entry.card.remove();
            }
            if (lastShownKind === kind) {
                lastShownKind = "";
                for (const key of entries.keys()) {
                    lastShownKind = key;
                }
            }
            syncHostOffset();
        }

        function resolveKind(opts) {
            opts = opts || {};
            if (opts.kind) {
                return String(opts.kind);
            }
            if (entries.size === 1) {
                return entries.keys().next().value;
            }
            if (lastShownKind && entries.has(lastShownKind)) {
                return lastShownKind;
            }
            return "";
        }

        function ensureEntry(kind) {
            const key = kind || ("progress-" + (seq++));
            let entry = entries.get(key);
            if (entry) {
                return entry;
            }
            while (entries.size >= MAX_PROGRESS) {
                const oldest = entries.keys().next().value;
                if (!oldest) {
                    break;
                }
                destroyEntry(oldest);
            }
            const built = buildCard();
            if (!built) {
                return null;
            }
            entry = {
                kind: key,
                card: built.card,
                title: built.title,
                detail: built.detail,
                pct: built.pct,
                fill: built.fill,
                actions: built.actions,
                action: built.action,
                timer: 0,
                actionHandler: null
            };
            if (entry.action) {
                entry.action.addEventListener("click", () => {
                    const handler = entry.actionHandler;
                    destroyEntry(entry.kind);
                    if (typeof handler === "function") {
                        handler();
                    }
                });
            }
            entries.set(key, entry);
            return entry;
        }

        function applyUpdate(entry, opts) {
            if (!entry || !entry.card) {
                return;
            }
            opts = opts || {};
            if (opts.title && entry.title) {
                entry.title.textContent = opts.title;
            }
            if (Object.prototype.hasOwnProperty.call(opts, "detail") && entry.detail) {
                entry.detail.textContent = opts.detail || "";
            }
            if (Object.prototype.hasOwnProperty.call(opts, "indeterminate")) {
                entry.card.classList.toggle("is-indeterminate", Boolean(opts.indeterminate));
            }
            let ratio = null;
            if (typeof opts.ratio === "number" && !Number.isNaN(opts.ratio)) {
                ratio = Math.max(0, Math.min(1, opts.ratio));
            } else if (typeof opts.current === "number" && typeof opts.total === "number" && opts.total > 0) {
                ratio = Math.max(0, Math.min(1, opts.current / opts.total));
            }
            if (ratio != null && entry.fill && !entry.card.classList.contains("is-indeterminate")) {
                entry.fill.style.width = Math.round(ratio * 1000) / 10 + "%";
            }
            if (entry.pct) {
                if (opts.pctText) {
                    entry.pct.textContent = opts.pctText;
                } else if (typeof opts.current === "number" && typeof opts.total === "number" && opts.total > 0) {
                    entry.pct.textContent = opts.current + "/" + opts.total;
                } else if (ratio != null && !entry.card.classList.contains("is-indeterminate")) {
                    entry.pct.textContent = Math.round(ratio * 100) + "%";
                } else if (Object.prototype.hasOwnProperty.call(opts, "pctText")) {
                    entry.pct.textContent = "";
                }
            }
            syncHostOffset();
        }

        function hide() {
            const kinds = Array.from(entries.keys());
            for (const kind of kinds) {
                destroyEntry(kind);
            }
            lastShownKind = "";
            syncHostOffset();
        }

        function hideIf(matchKind) {
            if (matchKind && entries.has(matchKind)) {
                destroyEntry(matchKind);
            }
        }

        function update(opts) {
            opts = opts || {};
            const kind = resolveKind(opts);
            const entry = kind ? entries.get(kind) : null;
            if (!entry || entry.card.hidden) {
                return;
            }
            applyUpdate(entry, opts);
        }

        function show(opts) {
            opts = opts || {};
            const kind = opts.kind ? String(opts.kind) : ("progress-" + (seq++));
            const entry = ensureEntry(kind);
            if (!entry) {
                return;
            }
            clearTimer(entry);
            entry.actionHandler = null;
            lastShownKind = kind;
            entry.card.hidden = false;
            entry.card.classList.remove("is-visible", "is-success", "is-error", "is-partial");
            entry.card.classList.toggle("is-indeterminate", Boolean(opts.indeterminate));
            if (entry.title) {
                entry.title.textContent = opts.title || "Working…";
            }
            if (entry.detail) {
                entry.detail.textContent = opts.detail || "";
            }
            if (entry.actions) {
                entry.actions.hidden = true;
            }
            if (entry.action) {
                entry.action.textContent = "";
            }
            if (entry.fill) {
                entry.fill.style.width = "0%";
            }
            if (entry.pct) {
                entry.pct.textContent = "";
            }
            // Re-append so the newest progress card stacks above older ones
            // (progress-stack uses column-reverse, matching toast-stack).
            if (stack && entry.card.parentNode === stack) {
                stack.append(entry.card);
            }
            applyUpdate(entry, opts);
            void entry.card.offsetWidth;
            requestAnimationFrame(() => {
                if (!entry.card.hidden) {
                    entry.card.classList.add("is-visible");
                    syncHostOffset();
                }
            });
        }

        function settle(opts) {
            opts = opts || {};
            const kind = resolveKind(opts);
            let entry = kind ? entries.get(kind) : null;
            if (!entry) {
                // Allow settle to open a fresh card when nothing matching is active.
                entry = ensureEntry(kind || ("progress-" + (seq++)));
            }
            if (!entry) {
                return;
            }
            clearTimer(entry);
            const state = opts.state === "error"
                ? "error"
                : (opts.state === "partial" ? "partial" : "success");
            const detail = opts.detail || "";
            const title = opts.title || (state === "success" ? "Done" : "Finished");
            const hasAction = Boolean(opts.actionLabel) && typeof opts.onAction === "function";
            const settleKind = entry.kind;

            if (entry.card.hidden) {
                entry.card.hidden = false;
                entry.card.classList.add("is-visible");
            }
            entry.card.classList.remove("is-indeterminate", "is-success", "is-error", "is-partial");
            entry.card.classList.add("is-" + state);
            if (entry.title) {
                entry.title.textContent = title;
            }
            if (entry.detail) {
                entry.detail.textContent = detail;
            }
            if (entry.fill) {
                if (typeof opts.ratio === "number") {
                    entry.fill.style.width = Math.round(Math.max(0, Math.min(1, opts.ratio)) * 100) + "%";
                } else if (state === "success") {
                    entry.fill.style.width = "100%";
                }
            }
            if (entry.pct) {
                entry.pct.textContent = opts.pctText || (state === "success" ? "100%" : "");
            }
            entry.actionHandler = null;
            if (entry.actions) {
                entry.actions.hidden = true;
            }
            if (entry.action) {
                entry.action.textContent = "";
            }
            syncHostOffset();

            const toasts = root.toasts;
            entry.timer = window.setTimeout(() => {
                entry.timer = 0;
                destroyEntry(settleKind);
                if (state === "success") {
                    if (toasts && typeof toasts.showInfo === "function") {
                        toasts.showInfo(detail || title, { title: title, success: true });
                    }
                    return;
                }
                if (toasts && typeof toasts.showError === "function") {
                    toasts.showError(detail || title, {
                        title: title,
                        actionLabel: hasAction ? opts.actionLabel : undefined,
                        onAction: hasAction ? opts.onAction : undefined
                    });
                }
            }, SETTLE_MS);
        }

        return {
            show,
            update,
            settle,
            hide,
            hideIf,
            syncHostOffset,
            isActive(kind) {
                const entry = entries.get(kind);
                return Boolean(entry && entry.card && !entry.card.hidden);
            },
            get kind() {
                if (lastShownKind && entries.has(lastShownKind)) {
                    return lastShownKind;
                }
                if (entries.size === 1) {
                    return entries.keys().next().value;
                }
                return "";
            },
            setActionHandler(fn) {
                const entry = lastShownKind ? entries.get(lastShownKind) : null;
                if (entry) {
                    entry.actionHandler = fn;
                }
            }
        };
    };
})();
