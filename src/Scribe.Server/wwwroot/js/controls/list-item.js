(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Shared sheet list row — same chrome as Workflows/Jobs (.jobs-sheet-item).
     * Prefer this over ad-hoc project-sheet-item markup so title/meta align with View CTAs.
     *
     * Careful adoption: use for Pipelines + Projects sheets first. Workflows/Jobs keep
     * their specialized builders (batch pick, live progress) unless/until migrated.
     *
     * @param {{
     *   name?: string,
     *   nameNode?: Node,
     *   nameExtras?: Array<Node|null|undefined>,
     *   meta?: string|string[]|{text:string,className?:string}[],
     *   metaNodes?: Array<Node|null|undefined>,
     *   actions?: Array<{label:string,tone?:string,className?:string,onClick?:Function}|HTMLElement|null|undefined>,
     *   className?: string,
     *   dataset?: Record<string,string|number|null|undefined>,
     *   tagName?: string,
     *   onMainClick?: Function
     * }} options
     * @returns {HTMLElement} article/div.jobs-sheet-item
     */
    root.createSheetListItem = function createSheetListItem(options) {
        options = options || {};
        const row = document.createElement(options.tagName || "article");
        row.className = ["jobs-sheet-item", options.className || ""].filter(Boolean).join(" ");

        if (options.dataset && typeof options.dataset === "object") {
            for (const key of Object.keys(options.dataset)) {
                const value = options.dataset[key];
                if (value == null || value === "") {
                    continue;
                }
                row.dataset[key] = String(value);
            }
        }

        const main = document.createElement("div");
        main.className = "jobs-sheet-main";

        const nameRow = document.createElement("div");
        nameRow.className = "jobs-sheet-name-row";

        if (options.nameNode instanceof Node) {
            nameRow.append(options.nameNode);
        } else {
            const name = document.createElement("p");
            name.className = "jobs-sheet-name";
            name.textContent = options.name == null ? "" : String(options.name);
            nameRow.append(name);
        }

        if (Array.isArray(options.nameExtras)) {
            for (const extra of options.nameExtras) {
                if (extra) {
                    nameRow.append(extra);
                }
            }
        }

        const meta = document.createElement("div");
        meta.className = "jobs-sheet-meta";

        if (Array.isArray(options.metaNodes)) {
            for (const node of options.metaNodes) {
                if (node) {
                    meta.append(node);
                }
            }
        } else if (typeof options.meta === "string" && options.meta) {
            const span = document.createElement("span");
            span.className = "jobs-sheet-status";
            span.textContent = options.meta;
            meta.append(span);
        } else if (Array.isArray(options.meta)) {
            for (const bit of options.meta) {
                if (bit == null || bit === "") {
                    continue;
                }
                const span = document.createElement("span");
                if (typeof bit === "string") {
                    span.className = "jobs-sheet-status";
                    span.textContent = bit;
                } else {
                    span.className = bit.className || "jobs-sheet-status";
                    span.textContent = bit.text == null ? "" : String(bit.text);
                }
                meta.append(span);
            }
        }

        main.append(nameRow);
        if (meta.childNodes.length) {
            main.append(meta);
        }
        if (typeof options.onMainClick === "function") {
            main.addEventListener("click", options.onMainClick);
        }
        row.append(main);

        const actions = document.createElement("div");
        actions.className = "jobs-sheet-actions";
        if (Array.isArray(options.actions)) {
            for (const action of options.actions) {
                if (!action) {
                    continue;
                }
                if (action instanceof HTMLElement) {
                    actions.append(action);
                    continue;
                }
                const button = typeof root.createCtaButton === "function"
                    ? root.createCtaButton({
                        label: action.label,
                        tone: action.tone || "gold",
                        className: action.className,
                        onClick: action.onClick
                    })
                    : (() => {
                        const el = document.createElement("button");
                        el.type = "button";
                        el.className = "app-cta";
                        el.textContent = action.label || "";
                        if (typeof action.onClick === "function") {
                            el.addEventListener("click", action.onClick);
                        }
                        return el;
                    })();
                actions.append(button);
            }
        }
        if (actions.childNodes.length) {
            row.append(actions);
        }

        row._main = main;
        row._nameRow = nameRow;
        row._meta = meta;
        row._actions = actions;
        return row;
    };
})();
