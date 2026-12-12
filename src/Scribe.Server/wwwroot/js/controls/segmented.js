(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Three-position (or N-position) segmented switch — same chrome as Assets|Workflows|Jobs.
     * @param {{
     *   id?: string,
     *   className?: string,
     *   ariaLabel?: string,
     *   value?: string,
     *   options: Array<{ value: string, label: string, description?: string }>,
     *   onChange?: Function
     * }} options
     * @returns {HTMLElement} root wrap with ._input value via dataset / getValue
     */
    root.createSegmentedControl = function createSegmentedControl(options) {
        options = options || {};
        const entries = Array.isArray(options.options) ? options.options.filter(Boolean) : [];
        const wrap = document.createElement("div");
        wrap.className = ["app-segmented", options.className || ""].filter(Boolean).join(" ");
        if (options.id) {
            wrap.id = options.id;
        }

        const switchEl = document.createElement("div");
        switchEl.className = "mode-switch app-segmented-switch";
        switchEl.setAttribute("role", "tablist");
        if (options.ariaLabel) {
            switchEl.setAttribute("aria-label", options.ariaLabel);
        }

        const slider = document.createElement("span");
        slider.className = "mode-slider";
        slider.setAttribute("aria-hidden", "true");
        switchEl.append(slider);

        const buttons = [];
        entries.forEach((entry, index) => {
            const tab = document.createElement("div");
            tab.className = "mode-tab";
            const button = document.createElement("button");
            button.type = "button";
            button.className = "mode-main";
            button.setAttribute("role", "tab");
            button.dataset.value = String(entry.value);
            button.dataset.index = String(index);
            const label = document.createElement("span");
            label.className = "mode-label";
            label.textContent = entry.label || String(entry.value);
            button.append(label);
            tab.append(button);
            switchEl.append(tab);
            buttons.push({ button: button, tab: tab, entry: entry, index: index });
        });

        const description = document.createElement("p");
        description.className = "app-segmented-description settings-hint";
        description.setAttribute("aria-live", "polite");

        function paint(value) {
            const selected = String(value || "");
            let activeIndex = buttons.findIndex((row) => row.entry.value === selected);
            if (activeIndex < 0) {
                activeIndex = 0;
            }
            const active = buttons[activeIndex];
            wrap.dataset.value = active ? String(active.entry.value) : "";
            switchEl.dataset.index = String(activeIndex);
            for (const row of buttons) {
                const on = row.index === activeIndex;
                row.button.classList.toggle("is-selected", on);
                row.button.setAttribute("aria-selected", on ? "true" : "false");
                row.tab.classList.toggle("is-selected", on);
            }
            description.textContent = active && active.entry.description
                ? String(active.entry.description)
                : "";
            description.hidden = !description.textContent;
        }

        for (const row of buttons) {
            row.button.addEventListener("click", () => {
                const next = String(row.entry.value);
                if (wrap.dataset.value === next) {
                    return;
                }
                paint(next);
                if (typeof options.onChange === "function") {
                    options.onChange(next, wrap);
                }
            });
        }

        paint(options.value != null ? options.value : (entries[0] && entries[0].value));

        wrap.append(switchEl, description);
        wrap.getValue = function getValue() {
            return wrap.dataset.value || "";
        };
        wrap.setValue = function setValue(value, silent) {
            const prev = wrap.dataset.value;
            paint(value);
            if (!silent && wrap.dataset.value !== prev && typeof options.onChange === "function") {
                options.onChange(wrap.dataset.value, wrap);
            }
        };
        return wrap;
    };
})();
