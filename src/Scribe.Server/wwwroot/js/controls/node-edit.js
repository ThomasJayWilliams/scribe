(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Shared Comfy node card chrome (title / class / id + recipe grid host).
     * Used by the Run node-edit modal, sidebar Comfy sections, workflow Nodes,
     * and job Compare — keep look identical; callers still own field widgets.
     *
     * @param {{
     *   title?: string,
     *   classType?: string,
     *   nodeId?: string|number,
     *   showClassType?: boolean,
     *   searchText?: string,
     *   variant?: "default"|"wizard"|"compare",
     *   changed?: boolean,
     *   className?: string,
     *   grid?: HTMLElement|null,
     *   createGrid?: boolean
     * }} options
     * @returns {HTMLElement} section.comfy-node
     */
    root.createNodeCard = function createNodeCard(options) {
        options = options || {};
        const variant = options.variant === "wizard" || options.variant === "compare"
            ? options.variant
            : "default";
        const title = String(options.title || "").trim() || "Node";
        const classType = String(options.classType || "").trim();
        const nodeId = options.nodeId == null || options.nodeId === ""
            ? ""
            : String(options.nodeId);

        const section = document.createElement("section");
        const classes = ["comfy-node", "node-edit-card"];
        if (variant === "wizard") {
            classes.push("cloud-wizard-node");
        }
        if (options.changed) {
            classes.push("is-changed");
        }
        if (options.className) {
            classes.push(String(options.className));
        }
        section.className = classes.join(" ");

        const heading = document.createElement("h4");
        heading.className = variant === "wizard"
            ? "comfy-node-title cloud-wizard-node-title"
            : "comfy-node-title";

        const titleText = document.createElement("span");
        titleText.className = "comfy-node-title-text";
        titleText.textContent = title;
        if (options.searchText != null) {
            titleText.dataset.searchText = String(options.searchText);
        }
        heading.append(titleText);

        const showClass = options.showClassType !== false
            && classType
            && classType !== title;
        if (showClass && variant === "wizard") {
            const typeLabel = document.createElement("span");
            typeLabel.className = "cloud-wizard-node-class";
            typeLabel.textContent = classType;
            heading.append(typeLabel);
        }

        if (nodeId) {
            const idLabel = document.createElement("span");
            idLabel.className = variant === "wizard"
                ? "cloud-wizard-node-id"
                : "comfy-node-id";
            idLabel.textContent = "#" + nodeId;
            heading.append(idLabel);
        }

        section.append(heading);

        let grid = options.grid || null;
        if (!grid && options.createGrid !== false) {
            grid = document.createElement("ul");
            grid.className = variant === "wizard"
                ? "recipe-grid cloud-wizard-grid"
                : "recipe-grid";
        }
        if (grid) {
            section.append(grid);
        }

        section._heading = heading;
        section._titleText = titleText;
        section._grid = grid;
        return section;
    };

    /**
     * Clamp horizontal overflow on a node-edit modal body / nodes host.
     * Safe to call repeatedly.
     * @param {{body?: HTMLElement|null, nodesHost?: HTMLElement|null, step?: HTMLElement|null}} parts
     */
    root.clampNodeEditOverflow = function clampNodeEditOverflow(parts) {
        parts = parts || {};
        if (parts.body) {
            parts.body.classList.add("node-edit-modal-body");
        }
        if (parts.step) {
            parts.step.classList.add("node-edit-modal-step");
        }
        if (parts.nodesHost) {
            parts.nodesHost.classList.add("node-edit-modal-nodes");
        }
    };

    /**
     * Wire the Run / Pipeline node-edit modal shell (backdrop, close, overflow clamp).
     * Does not own step navigation or Prompt mutation — only chrome + overflow.
     *
     * @param {{
     *   overlay?: HTMLElement|null,
     *   body?: HTMLElement|null,
     *   step?: HTMLElement|null,
     *   nodesHost?: HTMLElement|null,
     *   closeButton?: HTMLElement|null,
     *   onClose?: Function
     * }} options
     * @returns {{overlay: HTMLElement|null, body: HTMLElement|null, nodesHost: HTMLElement|null}}
     */
    root.wireNodeEditModal = function wireNodeEditModal(options) {
        options = options || {};
        const overlay = options.overlay || null;
        const body = options.body || null;
        const step = options.step || null;
        const nodesHost = options.nodesHost || null;
        const closeButton = options.closeButton || null;
        const onClose = options.onClose;

        if (overlay) {
            overlay.classList.add("node-edit-modal");
        }
        root.clampNodeEditOverflow({ body: body, step: step, nodesHost: nodesHost });

        if (typeof onClose === "function") {
            if (typeof root.wireModalChrome === "function") {
                root.wireModalChrome({
                    overlay: overlay,
                    closeButton: closeButton,
                    onClose: onClose
                });
            } else {
                if (typeof root.bindOverlayBackdropClose === "function") {
                    root.bindOverlayBackdropClose(overlay, onClose);
                }
                if (closeButton) {
                    closeButton.addEventListener("click", () => onClose());
                }
            }
        }

        return { overlay: overlay, body: body, nodesHost: nodesHost, step: step };
    };

    /**
     * Size a node-edit textarea to its content (grow and shrink).
     * Single-line values stay ~one control tall — no multi-line void.
     * @param {HTMLTextAreaElement|null} area
     * @param {{maxHeightPx?: number}} [options]
     */
    root.fitNodeEditTextarea = function fitNodeEditTextarea(area, options) {
        if (!area || area.tagName !== "TEXTAREA") {
            return area;
        }
        const maxHeight = options && options.maxHeightPx > 0
            ? Number(options.maxHeightPx)
            : 420;
        area.style.height = "0px";
        const next = Math.min(maxHeight, Math.max(area.scrollHeight, 0));
        area.style.height = next + "px";
        area.style.overflowY = area.scrollHeight > maxHeight ? "auto" : "hidden";
        return area;
    };

    /**
     * Create a content-sized textarea for node-edit fields.
     * @param {{
     *   value?: string,
     *   readOnly?: boolean,
     *   className?: string,
     *   ariaLabel?: string,
     *   onInput?: Function
     * }} options
     * @returns {HTMLTextAreaElement}
     */
    root.createNodeEditTextarea = function createNodeEditTextarea(options) {
        options = options || {};
        const area = document.createElement("textarea");
        area.className = ["cloud-wizard-textarea", "node-edit-textarea", options.className || ""]
            .filter(Boolean)
            .join(" ");
        area.rows = 1;
        area.value = options.value == null ? "" : String(options.value);
        area.readOnly = Boolean(options.readOnly);
        if (options.readOnly) {
            area.disabled = false;
        }
        if (options.ariaLabel) {
            area.setAttribute("aria-label", options.ariaLabel);
        }
        const sync = () => {
            root.fitNodeEditTextarea(area);
            if (typeof options.onInput === "function") {
                options.onInput(area.value);
            }
        };
        area.addEventListener("input", sync);
        // Fit after layout so scrollHeight is accurate.
        queueMicrotask(() => root.fitNodeEditTextarea(area));
        requestAnimationFrame(() => root.fitNodeEditTextarea(area));
        return area;
    };
})();
