(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});
    const icons = (root.icons = root.icons || {});

    // Shared glyphs used by toasts / dismiss X. Keep stroke metrics identical.
    icons.TOAST_INFO =
        '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9" fill="none" stroke="currentColor" stroke-width="2" /><path d="M12 10 V17 M12 7 V8.2" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" /></svg>';
    icons.TOAST_OK =
        '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 13 L10 18 L19 7" fill="none" stroke="currentColor" stroke-width="2.25" stroke-linecap="round" stroke-linejoin="round" /></svg>';
    icons.TOAST_ERR =
        '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M7 7 L17 17 M17 7 L7 17" fill="none" stroke="currentColor" stroke-width="2.25" stroke-linecap="round" /></svg>';
    icons.DISMISS_X =
        '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6 L18 18 M18 6 L6 18" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" /></svg>';
})();
