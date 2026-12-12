(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});
    const icons = root.icons || {};

    /**
     * Message toasts — info / success / error. Auto-dismiss ~4s. No dismiss X.
     */
    root.createToastHost = function createToastHost(options) {
        options = options || {};
        const toastStack = options.stack || document.querySelector("#toast-stack");
        const toastHost = options.host || document.querySelector("#toast-host");
        const selectBar = options.selectBar || document.querySelector("#select-bar");
        const batchPickBar = options.batchPickBar || document.querySelector("#batch-pick");
        const INFO_MS = options.infoMs || 4000;
        const ERROR_MS = options.errorMs || 4000;
        // Cap concurrent message toasts so spam cannot grow the DOM without bound.
        const MAX_TOASTS = Math.max(1, Number(options.maxToasts) || 8);
        const timers = new Map();
        let seq = 1;

        function syncHostOffset() {
            if (!toastHost) {
                return;
            }
            const raised = Boolean(selectBar && !selectBar.hidden)
                || Boolean(batchPickBar && !batchPickBar.hidden);
            toastHost.classList.toggle("is-raised", raised);
        }

        function clearTimer(id) {
            const timer = timers.get(id);
            if (timer) {
                window.clearTimeout(timer);
                timers.delete(id);
            }
        }

        function dismiss(el) {
            if (!el) {
                return;
            }
            const id = el.dataset.toastId;
            if (id) {
                clearTimer(id);
            }
            el.classList.remove("is-visible");
            window.setTimeout(() => {
                if (el.parentNode) {
                    el.remove();
                }
            }, 200);
        }

        function showMessage(opts) {
            if (!toastStack) {
                return null;
            }
            opts = opts || {};
            const type = opts.type === "error"
                ? "error"
                : (opts.type === "success" ? "success" : "info");
            const id = String(seq++);
            const toast = document.createElement("div");
            toast.className = "toast is-" + type;
            toast.dataset.toastId = id;
            toast.setAttribute("role", type === "error" ? "alert" : "status");

            const card = document.createElement("div");
            card.className = "toast-card";

            const head = document.createElement("div");
            head.className = "toast-head";

            const mark = document.createElement("span");
            mark.className = "toast-mark";
            mark.setAttribute("aria-hidden", "true");
            mark.innerHTML = type === "error"
                ? (icons.TOAST_ERR || "")
                : (type === "success" ? (icons.TOAST_OK || "") : (icons.TOAST_INFO || ""));
            head.append(mark);

            const copy = document.createElement("div");
            copy.className = "toast-copy";
            const titleText = opts.title
                || (type === "error" ? "Error" : (type === "success" ? "Done" : "Notice"));
            const title = document.createElement("p");
            title.className = "toast-title";
            title.textContent = titleText;
            copy.append(title);
            const detailText = opts.detail || opts.message || "";
            if (detailText && detailText !== titleText) {
                const detail = document.createElement("p");
                detail.className = "toast-detail";
                detail.textContent = detailText;
                copy.append(detail);
            } else if (!opts.title && detailText) {
                title.textContent = detailText;
            }
            head.append(copy);
            card.append(head);

            const hasAction = Boolean(opts.actionLabel) && typeof opts.onAction === "function";
            if (hasAction) {
                const actions = document.createElement("div");
                actions.className = "toast-actions";
                const button = document.createElement("button");
                button.type = "button";
                button.textContent = opts.actionLabel;
                const dismissOnAction = opts.dismissOnAction !== false;
                button.addEventListener("click", () => {
                    const handler = opts.onAction;
                    if (dismissOnAction) {
                        dismiss(toast);
                    } else {
                        // Sticky toast (Details): keep visible briefly, then auto-dismiss.
                        clearTimer(id);
                        timers.set(id, window.setTimeout(() => {
                            timers.delete(id);
                            dismiss(toast);
                        }, INFO_MS));
                    }
                    if (typeof handler === "function") {
                        handler();
                    }
                });
                actions.append(button);
                card.append(actions);
            }

            // Intentionally no dismiss X on toasts.
            toast.append(card);
            toastStack.append(toast);
            // Cap must remove synchronously — dismiss() animates out over 200ms and
            // would otherwise spin forever in this while-loop.
            while (toastStack.children.length > MAX_TOASTS) {
                const oldest = toastStack.firstElementChild;
                if (!oldest || oldest === toast) {
                    break;
                }
                const oldId = oldest.dataset.toastId;
                if (oldId) {
                    clearTimer(oldId);
                }
                oldest.remove();
            }
            syncHostOffset();
            void toast.offsetWidth;
            requestAnimationFrame(() => toast.classList.add("is-visible"));

            const requestedHide = Number(opts.autoHideMs);
            const autoHide = Number.isFinite(requestedHide)
                ? requestedHide
                : (type === "error" ? ERROR_MS : INFO_MS);
            if (autoHide > 0) {
                timers.set(id, window.setTimeout(() => {
                    timers.delete(id);
                    dismiss(toast);
                }, autoHide));
            }
            return toast;
        }

        function showError(message, opts) {
            opts = opts || {};
            const detail = message || opts.detail || opts.message || "Something went wrong.";
            const toastOptions = {
                type: "error",
                title: opts.title || "Error",
                detail: detail,
                actionLabel: opts.actionLabel,
                onAction: opts.onAction,
                dismissOnAction: opts.dismissOnAction
            };
            if (Number.isFinite(Number(opts.autoHideMs))) {
                toastOptions.autoHideMs = Number(opts.autoHideMs);
            }
            return showMessage(toastOptions);
        }

        function showInfo(message, opts) {
            opts = opts || {};
            const detail = message || opts.detail || opts.message || "";
            if (!detail && !opts.title) {
                return null;
            }
            const toastOptions = {
                type: opts.success ? "success" : "info",
                title: opts.title || (opts.success ? "Done" : "Notice"),
                detail: detail,
                actionLabel: opts.actionLabel,
                onAction: opts.onAction,
                dismissOnAction: opts.dismissOnAction
            };
            if (Number.isFinite(Number(opts.autoHideMs))) {
                toastOptions.autoHideMs = Number(opts.autoHideMs);
            }
            return showMessage(toastOptions);
        }

        const api = {
            showMessage,
            showError,
            showInfo,
            dismiss,
            syncHostOffset,
            INFO_MS,
            ERROR_MS
        };
        root.toasts = api;
        return api;
    };
})();
