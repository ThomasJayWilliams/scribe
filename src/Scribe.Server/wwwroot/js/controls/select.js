(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Shared gold-glow native select (.app-select) — toolbar / filter / wizard chrome.
     * @param {{
     *   id?: string,
     *   className?: string,
     *   ariaLabel?: string,
     *   value?: string,
     *   options?: Array<{ value: string, label: string, disabled?: boolean, selected?: boolean }>,
     *   onChange?: Function
     * }} [options]
     * @returns {HTMLSelectElement}
     */
    root.createSelect = function createSelect(options) {
        options = options || {};
        const select = document.createElement("select");
        const extras = ["app-select", options.className || ""].filter(Boolean);
        select.className = extras.join(" ");
        if (options.id) {
            select.id = options.id;
        }
        if (options.ariaLabel) {
            select.setAttribute("aria-label", options.ariaLabel);
        }
        for (const entry of options.options || []) {
            if (!entry) {
                continue;
            }
            const opt = document.createElement("option");
            opt.value = entry.value == null ? "" : String(entry.value);
            opt.textContent = entry.label == null ? opt.value : String(entry.label);
            if (entry.disabled) {
                opt.disabled = true;
            }
            if (entry.selected) {
                opt.selected = true;
            }
            select.append(opt);
        }
        if (options.value != null) {
            select.value = String(options.value);
        }
        if (typeof options.onChange === "function") {
            select.addEventListener("change", () => options.onChange(select.value, select));
        }
        return select;
    };

    /**
     * Apply shared gold select chrome to an existing <select>.
     * @param {HTMLSelectElement|null|undefined} select
     * @param {string} [className]
     * @returns {HTMLSelectElement|null|undefined}
     */
    root.applySelectChrome = function applySelectChrome(select, className) {
        if (!select) {
            return select;
        }
        select.classList.add("app-select");
        if (className) {
            select.classList.add(className);
        }
        return select;
    };
})();
