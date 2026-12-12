(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Shared text / number input used by wizard fields, tag rename, and pipeline slots.
     * @param {{
     *   type?: string,
     *   id?: string,
     *   className?: string,
     *   value?: string|number,
     *   placeholder?: string,
     *   ariaLabel?: string,
     *   title?: string,
     *   name?: string,
     *   maxLength?: number,
     *   min?: string|number,
     *   step?: string|number,
     *   readOnly?: boolean,
     *   disabled?: boolean,
     *   autocomplete?: string,
     *   spellcheck?: boolean,
     *   onInput?: Function,
     *   onChange?: Function
     * }} [options]
     * @returns {HTMLInputElement}
     */
    root.createTextInput = function createTextInput(options) {
        options = options || {};
        const input = document.createElement("input");
        input.type = options.type || "text";
        if (options.id) {
            input.id = options.id;
        }
        if (options.className) {
            input.className = options.className;
        }
        if (options.name) {
            input.name = options.name;
        }
        if (options.placeholder != null) {
            input.placeholder = String(options.placeholder);
        }
        if (options.ariaLabel) {
            input.setAttribute("aria-label", options.ariaLabel);
        }
        if (options.title) {
            input.title = options.title;
        }
        if (options.maxLength != null) {
            input.maxLength = Number(options.maxLength) || 0;
        }
        if (options.min != null) {
            input.min = String(options.min);
        }
        if (options.step != null) {
            input.step = String(options.step);
        }
        if (options.autocomplete) {
            input.autocomplete = options.autocomplete;
        }
        if (typeof options.spellcheck === "boolean") {
            input.spellcheck = options.spellcheck;
        }
        if (options.value != null) {
            input.value = String(options.value);
        }
        input.readOnly = Boolean(options.readOnly);
        input.disabled = Boolean(options.disabled);
        if (typeof options.onInput === "function") {
            input.addEventListener("input", () => options.onInput(input.value, input));
        }
        if (typeof options.onChange === "function") {
            input.addEventListener("change", () => options.onChange(input.value, input));
        }
        return input;
    };

    /**
     * Plain checkbox for wizard scalar bools (not the Blur/NSFW switch chrome).
     * @param {{
     *   checked?: boolean,
     *   disabled?: boolean,
     *   ariaLabel?: string,
     *   className?: string,
     *   onChange?: Function
     * }} [options]
     * @returns {HTMLInputElement}
     */
    root.createCheckbox = function createCheckbox(options) {
        options = options || {};
        const input = document.createElement("input");
        input.type = "checkbox";
        if (options.className) {
            input.className = options.className;
        }
        if (options.ariaLabel) {
            input.setAttribute("aria-label", options.ariaLabel);
        }
        input.checked = Boolean(options.checked);
        input.disabled = Boolean(options.disabled);
        if (typeof options.onChange === "function") {
            input.addEventListener("change", () => options.onChange(input.checked, input));
        }
        return input;
    };

    /**
     * Shared textarea with optional auto-fit (delegates to createNodeEditTextarea when present).
     * @param {{
     *   id?: string,
     *   className?: string,
     *   value?: string,
     *   ariaLabel?: string,
     *   readOnly?: boolean,
     *   rows?: number,
     *   onInput?: Function,
     *   autoFit?: boolean
     * }} [options]
     * @returns {HTMLTextAreaElement}
     */
    root.createTextarea = function createTextarea(options) {
        options = options || {};
        if (options.autoFit && typeof root.createNodeEditTextarea === "function") {
            const area = root.createNodeEditTextarea({
                value: options.value,
                readOnly: options.readOnly,
                onInput: options.onInput
            });
            if (options.id) {
                area.id = options.id;
            }
            if (options.className) {
                area.className = [area.className, options.className].filter(Boolean).join(" ");
            }
            if (options.ariaLabel) {
                area.setAttribute("aria-label", options.ariaLabel);
            }
            if (options.rows) {
                area.rows = options.rows;
            }
            return area;
        }
        const area = document.createElement("textarea");
        if (options.id) {
            area.id = options.id;
        }
        if (options.className) {
            area.className = options.className;
        }
        if (options.ariaLabel) {
            area.setAttribute("aria-label", options.ariaLabel);
        }
        if (options.rows) {
            area.rows = options.rows;
        }
        area.value = options.value == null ? "" : String(options.value);
        area.readOnly = Boolean(options.readOnly);
        if (typeof options.onInput === "function") {
            area.addEventListener("input", () => options.onInput(area.value, area));
        }
        return area;
    };
})();
