(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Shared blur / NSFW switch (.blur-switch[+ .nsfw-switch]).
     * Labels may include a single <br> via options.breakAfter (word index) or raw HTML labelHtml.
     * @param {{
     *   id?: string,
     *   checked?: boolean,
     *   label?: string,
     *   labelHtml?: string,
     *   ariaLabel?: string,
     *   nsfw?: boolean,
     *   className?: string,
     *   onChange?: Function
     * }} [options]
     * @returns {HTMLLabelElement}
     */
    root.createSwitch = function createSwitch(options) {
        options = options || {};
        const label = document.createElement("label");
        const classes = ["blur-switch"];
        if (options.nsfw) {
            classes.push("nsfw-switch");
        }
        if (options.className) {
            classes.push(options.className);
        }
        label.className = classes.join(" ");

        const input = document.createElement("input");
        input.type = "checkbox";
        if (options.id) {
            input.id = options.id;
        }
        input.checked = Boolean(options.checked);
        input.setAttribute("aria-label", options.ariaLabel || options.label || "Toggle");

        const ui = document.createElement("span");
        ui.className = "blur-switch-ui";
        ui.setAttribute("aria-hidden", "true");

        const text = document.createElement("span");
        text.className = "blur-switch-label";
        if (options.labelHtml) {
            text.innerHTML = options.labelHtml;
        } else {
            text.textContent = options.label || "";
        }

        label.append(input, ui, text);
        if (typeof options.onChange === "function") {
            input.addEventListener("change", () => options.onChange(input.checked, input));
        }
        label._input = input;
        return label;
    };

    /** Convenience NSFW switch matching edit / upload / wizard markup. */
    root.createNsfwSwitch = function createNsfwSwitch(options) {
        options = options || {};
        return root.createSwitch({
            id: options.id,
            checked: options.checked,
            label: options.label || "NSFW",
            ariaLabel: options.ariaLabel || "NSFW",
            nsfw: true,
            className: options.className,
            onChange: options.onChange
        });
    };
})();
