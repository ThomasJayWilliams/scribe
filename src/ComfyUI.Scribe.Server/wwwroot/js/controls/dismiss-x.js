(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});
    const icons = root.icons || {};

    /**
     * Shared dismiss / clear X control (.app-x + _DismissXIcon stroke).
     * @param {{ ariaLabel?: string, className?: string, onClick?: Function }} [options]
     * @returns {HTMLButtonElement}
     */
    root.createDismissX = function createDismissX(options) {
        options = options || {};
        const button = document.createElement("button");
        button.type = "button";
        button.className = ["app-x", options.className || ""].filter(Boolean).join(" ");
        button.setAttribute("aria-label", options.ariaLabel || "Close");
        button.innerHTML = icons.DISMISS_X || "";
        if (typeof options.onClick === "function") {
            button.addEventListener("click", options.onClick);
        }
        return button;
    };
})();
