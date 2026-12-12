(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});
    const icons = root.icons || {};

    /**
     * Shared dismiss / clear X control (.app-x + _DismissXIcon stroke).
     * @param {{
     *   id?: string,
     *   ariaLabel?: string,
     *   className?: string,
     *   onClick?: Function
     * }} [options]
     * @returns {HTMLButtonElement}
     */
    root.createDismissX = function createDismissX(options) {
        options = options || {};
        const button = document.createElement("button");
        button.type = "button";
        button.className = ["app-x", options.className || ""].filter(Boolean).join(" ");
        if (options.id) {
            button.id = options.id;
        }
        button.setAttribute("aria-label", options.ariaLabel || "Close");
        button.innerHTML = icons.DISMISS_X || "";
        if (typeof options.onClick === "function") {
            button.addEventListener("click", options.onClick);
        }
        return button;
    };

    /**
     * Replace a static Index .app-x button with createDismissX (keeps id/classes/aria-label).
     * @param {HTMLElement|null|undefined} button
     * @returns {HTMLButtonElement|null}
     */
    root.adoptDismissX = function adoptDismissX(button) {
        if (!button || !button.replaceWith) {
            return null;
        }
        const extras = Array.from(button.classList || []).filter((name) => name && name !== "app-x");
        const next = root.createDismissX({
            id: button.id || undefined,
            ariaLabel: button.getAttribute("aria-label") || "Close",
            className: extras.join(" ")
        });
        button.replaceWith(next);
        return next;
    };

    /**
     * Adopt every matching static dismiss X into createDismissX.
     * Call once at SPA boot before wiring click handlers / caching element refs.
     * @param {ParentNode|null|undefined} [scope]
     * @returns {HTMLButtonElement[]}
     */
    root.wireDismissXButtons = function wireDismissXButtons(scope) {
        const rootNode = scope || document;
        const nodes = rootNode.querySelectorAll
            ? rootNode.querySelectorAll("button.app-x")
            : [];
        const adopted = [];
        for (const button of Array.from(nodes)) {
            const next = root.adoptDismissX(button);
            if (next) {
                adopted.push(next);
            }
        }
        return adopted;
    };
})();
