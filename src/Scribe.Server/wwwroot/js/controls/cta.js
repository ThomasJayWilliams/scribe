(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    const TONE_CLASS = {
        green: "app-cta-green",
        red: "app-cta-red",
        gold: ""
    };

    /**
     * M3 inner-glow CTA — green Save/Add, red Delete/Cancel/Discard, gold otherwise.
     * @param {{
     *   label: string,
     *   tone?: "green"|"red"|"gold",
     *   type?: string,
     *   id?: string,
     *   className?: string,
     *   disabled?: boolean,
     *   onClick?: Function
     * }} options
     * @returns {HTMLButtonElement}
     */
    root.createCtaButton = function createCtaButton(options) {
        options = options || {};
        const tone = options.tone === "green" || options.tone === "red" ? options.tone : "gold";
        const button = document.createElement("button");
        button.type = options.type || "button";
        if (options.id) {
            button.id = options.id;
        }
        const extras = ["app-cta", TONE_CLASS[tone], options.className || ""].filter(Boolean);
        button.className = extras.join(" ");
        button.textContent = options.label || "";
        if (options.disabled) {
            button.disabled = true;
        }
        if (typeof options.onClick === "function") {
            button.addEventListener("click", options.onClick);
        }
        return button;
    };

    /** Apply M3 tone class to an existing button without rebuilding it. */
    root.applyCtaTone = function applyCtaTone(button, tone) {
        if (!button) {
            return button;
        }
        button.classList.add("app-cta");
        button.classList.toggle("app-cta-green", tone === "green");
        button.classList.toggle("app-cta-red", tone === "red");
        return button;
    };

    /**
     * Wire a list of existing buttons onto the shared CTA control.
     * @param {Array<[HTMLElement|null|undefined, "green"|"red"|"gold"]>} entries
     */
    root.wireCtaButtons = function wireCtaButtons(entries) {
        if (!Array.isArray(entries)) {
            return;
        }
        for (const entry of entries) {
            if (!entry || !entry[0]) {
                continue;
            }
            root.applyCtaTone(entry[0], entry[1] || "gold");
        }
    };

    /**
     * Compact sidebar Links "View" pill (.section-action-pill) — not a full M3 CTA.
     * @param {{
     *   label?: string,
     *   ariaLabel?: string,
     *   className?: string,
     *   onClick?: Function
     * }} [options]
     * @returns {HTMLButtonElement}
     */
    root.createSectionAction = function createSectionAction(options) {
        options = options || {};
        const button = document.createElement("button");
        button.type = "button";
        button.className = ["section-action-pill", options.className || ""].filter(Boolean).join(" ");
        button.textContent = options.label || "View";
        button.setAttribute("aria-label", options.ariaLabel || options.label || "View");
        if (typeof options.onClick === "function") {
            button.addEventListener("click", (event) => {
                event.preventDefault();
                event.stopPropagation();
                options.onClick(event);
            });
        }
        return button;
    };
})();
