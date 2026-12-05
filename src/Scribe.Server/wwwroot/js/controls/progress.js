(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Batch / job progress toast controller (sticky progress card → handoff to info/error toasts).
     * Toasts themselves have no dismiss X — progress uses this dedicated card.
     */
    root.createProgressToast = function createProgressToast(options) {
        options = options || {};
        const els = {
            host: options.host || document.querySelector("#toast-host"),
            card: options.card || document.querySelector("#batch-toast"),
            title: options.title || document.querySelector("#batch-toast-title"),
            detail: options.detail || document.querySelector("#batch-toast-detail"),
            pct: options.pct || document.querySelector("#batch-toast-pct"),
            fill: options.fill || document.querySelector("#batch-toast-fill"),
            actions: options.actions || document.querySelector("#batch-toast-actions"),
            action: options.action || document.querySelector("#batch-toast-action"),
            selectBar: options.selectBar || document.querySelector("#select-bar"),
            batchPickBar: options.batchPickBar || document.querySelector("#batch-pick")
        };

        const SETTLE_MS = options.settleMs || 2000;
        let kind = "";
        let timer = 0;
        let actionHandler = null;

        function clearTimer() {
            if (timer) {
                window.clearTimeout(timer);
                timer = 0;
            }
        }

        function syncHostOffset() {
            if (!els.host) {
                return;
            }
            const raised = Boolean(els.selectBar && !els.selectBar.hidden)
                || Boolean(els.batchPickBar && !els.batchPickBar.hidden);
            els.host.classList.toggle("is-raised", raised);
        }

        function hide() {
            if (!els.card) {
                return;
            }
            clearTimer();
            kind = "";
            actionHandler = null;
            els.card.classList.remove("is-visible", "is-success", "is-error", "is-partial", "is-indeterminate");
            els.card.hidden = true;
            if (els.fill) {
                els.fill.style.width = "0%";
            }
            if (els.pct) {
                els.pct.textContent = "";
            }
            if (els.detail) {
                els.detail.textContent = "";
            }
            if (els.actions) {
                els.actions.hidden = true;
            }
            if (els.action) {
                els.action.textContent = "";
            }
            syncHostOffset();
        }

        function hideIf(matchKind) {
            if (kind === matchKind) {
                hide();
            }
        }

        function update(opts) {
            if (!els.card || els.card.hidden) {
                return;
            }
            opts = opts || {};
            if (opts.title && els.title) {
                els.title.textContent = opts.title;
            }
            if (Object.prototype.hasOwnProperty.call(opts, "detail") && els.detail) {
                els.detail.textContent = opts.detail || "";
            }
            if (Object.prototype.hasOwnProperty.call(opts, "indeterminate")) {
                els.card.classList.toggle("is-indeterminate", Boolean(opts.indeterminate));
            }
            let ratio = null;
            if (typeof opts.ratio === "number" && !Number.isNaN(opts.ratio)) {
                ratio = Math.max(0, Math.min(1, opts.ratio));
            } else if (typeof opts.current === "number" && typeof opts.total === "number" && opts.total > 0) {
                ratio = Math.max(0, Math.min(1, opts.current / opts.total));
            }
            if (ratio != null && els.fill && !els.card.classList.contains("is-indeterminate")) {
                els.fill.style.width = Math.round(ratio * 1000) / 10 + "%";
            }
            if (els.pct) {
                if (opts.pctText) {
                    els.pct.textContent = opts.pctText;
                } else if (typeof opts.current === "number" && typeof opts.total === "number" && opts.total > 0) {
                    els.pct.textContent = opts.current + "/" + opts.total;
                } else if (ratio != null && !els.card.classList.contains("is-indeterminate")) {
                    els.pct.textContent = Math.round(ratio * 100) + "%";
                } else if (Object.prototype.hasOwnProperty.call(opts, "pctText")) {
                    els.pct.textContent = "";
                }
            }
            syncHostOffset();
        }

        function show(opts) {
            if (!els.card) {
                return;
            }
            opts = opts || {};
            clearTimer();
            kind = opts.kind || "";
            actionHandler = null;
            els.card.hidden = false;
            els.card.classList.remove("is-visible", "is-success", "is-error", "is-partial");
            els.card.classList.toggle("is-indeterminate", Boolean(opts.indeterminate));
            if (els.title) {
                els.title.textContent = opts.title || "Working…";
            }
            if (els.detail) {
                els.detail.textContent = opts.detail || "";
            }
            if (els.actions) {
                els.actions.hidden = true;
            }
            if (els.action) {
                els.action.textContent = "";
            }
            update(opts);
            void els.card.offsetWidth;
            requestAnimationFrame(() => {
                if (!els.card.hidden) {
                    els.card.classList.add("is-visible");
                    syncHostOffset();
                }
            });
        }

        function settle(opts) {
            if (!els.card) {
                return;
            }
            opts = opts || {};
            clearTimer();
            const state = opts.state === "error"
                ? "error"
                : (opts.state === "partial" ? "partial" : "success");
            const detail = opts.detail || "";
            const title = opts.title || (state === "success" ? "Done" : "Finished");
            const hasAction = Boolean(opts.actionLabel) && typeof opts.onAction === "function";

            if (els.card.hidden) {
                els.card.hidden = false;
                els.card.classList.add("is-visible");
            }
            els.card.classList.remove("is-indeterminate", "is-success", "is-error", "is-partial");
            els.card.classList.add("is-" + state);
            if (els.title) {
                els.title.textContent = title;
            }
            if (els.detail) {
                els.detail.textContent = detail;
            }
            if (els.fill) {
                if (typeof opts.ratio === "number") {
                    els.fill.style.width = Math.round(Math.max(0, Math.min(1, opts.ratio)) * 100) + "%";
                } else if (state === "success") {
                    els.fill.style.width = "100%";
                }
            }
            if (els.pct) {
                els.pct.textContent = opts.pctText || (state === "success" ? "100%" : "");
            }
            actionHandler = null;
            if (els.actions) {
                els.actions.hidden = true;
            }
            if (els.action) {
                els.action.textContent = "";
            }
            syncHostOffset();

            const toasts = root.toasts;
            timer = window.setTimeout(() => {
                timer = 0;
                hide();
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

        if (els.action) {
            els.action.addEventListener("click", () => {
                const handler = actionHandler;
                hide();
                if (typeof handler === "function") {
                    handler();
                }
            });
        }

        return {
            show,
            update,
            settle,
            hide,
            hideIf,
            syncHostOffset,
            get kind() {
                return kind;
            },
            setActionHandler(fn) {
                actionHandler = fn;
            }
        };
    };
})();
