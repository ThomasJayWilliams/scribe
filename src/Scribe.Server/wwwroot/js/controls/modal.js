(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Backdrop click closes an overlay when the event target is the overlay itself.
     * @param {HTMLElement|null} overlay
     * @param {Function} closeFn
     */
    root.bindOverlayBackdropClose = function bindOverlayBackdropClose(overlay, closeFn) {
        if (!overlay || typeof closeFn !== "function") {
            return;
        }
        overlay.addEventListener("click", (event) => {
            if (event.target === overlay) {
                closeFn();
            }
        });
    };

    // Alias used by some call sites (project sheet, etc.).
    root.bindOverlayDismiss = root.bindOverlayBackdropClose;

    /**
     * Show / hide a modal overlay while toggling aria-hidden.
     * Used by SPA dialog open/close (confirm, upload, settings, job/workflow sheets).
     * @param {HTMLElement|null} overlay
     * @param {boolean} open
     */
    root.setOverlayOpen = function setOverlayOpen(overlay, open) {
        if (!overlay) {
            return;
        }
        overlay.hidden = !open;
        if (open) {
            overlay.removeAttribute("aria-hidden");
        } else {
            overlay.setAttribute("aria-hidden", "true");
        }
    };

    /**
     * Documented overlay stacking bands (site.css) — do not invent a job-sheet
     * factory until open/close patterns are unified; callers set z-index via CSS.
     *   40  .overlay default
     *   50  .job-sheet (Job / Workflow / Pipeline View)
     *   55  .settings-sheet
     *   60  .cloud-wizard / .pipeline-setup-wizard (Runner above views)
     *   70  confirm / project-picker / project-edit / project-delete
     *   90  tag-picker / cloud-asset-picker
     */

    /**
     * Shared modal chrome helpers for panels that already exist in Index.cshtml.
     * Returns references so callers can wire close buttons consistently.
     */
    root.wireModalChrome = function wireModalChrome(options) {
        options = options || {};
        const overlay = options.overlay;
        const closeButton = options.closeButton;
        const closeFn = options.onClose;
        if (typeof closeFn === "function") {
            root.bindOverlayBackdropClose(overlay, closeFn);
            if (closeButton) {
                closeButton.addEventListener("click", () => closeFn());
            }
        }
        return { overlay, closeButton, close: closeFn };
    };
})();
