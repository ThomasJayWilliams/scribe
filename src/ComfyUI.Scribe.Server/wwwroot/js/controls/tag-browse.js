(() => {
    const root = (window.ScribeControls = window.ScribeControls || {});

    /**
     * Tag editor shell — pills + optional Name/Add + Browse CTA.
     * Browse-only mode (asset sidebar edit / Cloud Runner ingest) omits textbox/Add.
     *
     * @param {{
     *   host: HTMLElement,
     *   tone?: string,
     *   browseOnly?: boolean,
     *   label?: string,
     *   onBrowse?: Function,
     *   onAdd?: Function,
     *   validateName?: Function
     * }} options
     * @returns {{
     *   section: HTMLElement,
     *   pills: HTMLElement,
     *   browse: HTMLButtonElement,
     *   input: HTMLInputElement|null,
     *   add: HTMLButtonElement|null,
     *   state: Array,
     *   clear: Function,
     *   load: Function,
     *   value: Function,
     *   render: Function,
     *   addNamed: Function
     * }}
     */
    root.mountTagEditor = function mountTagEditorControl(options) {
        options = options || {};
        const host = options.host;
        if (!host) {
            return null;
        }
        const tone = host.dataset.tone || options.tone || "asset";
        const browseOnly = Boolean(
            options.browseOnly
            || host.dataset.browseOnly === "true"
            || host.closest(".edit-section")
            || host.closest("#cloud-wizard-ingest-form")
            || host.closest("#upload-form")
        );

        const section = document.createElement("section");
        section.className = "tag-editor tone-" + tone + (browseOnly ? " is-browse-only" : "");
        const pills = document.createElement("div");
        pills.className = "tag-editor-pills";
        const row = document.createElement("div");
        row.className = "tag-editor-add";

        let input = null;
        let add = null;
        if (!browseOnly) {
            const field = document.createElement("div");
            field.className = "tag-editor-field";
            const nameLabel = document.createElement("label");
            nameLabel.append(document.createTextNode("Name"));
            input = document.createElement("input");
            input.type = "text";
            input.maxLength = 30;
            input.autocomplete = "off";
            input.spellcheck = false;
            input.placeholder = "New tag";
            input.setAttribute("aria-label", "New tag name");
            nameLabel.append(input);
            field.append(nameLabel);
            add = root.createCtaButton
                ? root.createCtaButton({ label: "Add", tone: "green", className: "tag-add" })
                : (() => {
                    const button = document.createElement("button");
                    button.type = "button";
                    button.className = "tag-add";
                    button.textContent = "Add";
                    return button;
                })();
            // createCtaButton already sets type=button; keep classic class for CSS hooks.
            add.classList.add("tag-add");
            add.classList.remove("app-cta");
            row.append(field, add);
        }

        const browse = root.createCtaButton
            ? root.createCtaButton({ label: "Browse", tone: "gold", className: "tag-browse" })
            : (() => {
                const button = document.createElement("button");
                button.type = "button";
                button.className = "tag-browse";
                button.textContent = "Browse";
                return button;
            })();
        browse.classList.add("tag-browse");
        browse.classList.remove("app-cta");
        row.append(browse);

        if (!browseOnly) {
            const label = document.createElement("span");
            label.className = "tag-editor-label";
            label.textContent = host.dataset.label || options.label || "Tags";
            section.append(label);
        }
        section.append(pills, row);
        host.append(section);

        const state = [];

        function render() {
            pills.replaceChildren();
            for (const entry of state) {
                const pill = document.createElement("button");
                pill.type = "button";
                pill.className = "tag tag-custom";
                if (entry.color) {
                    pill.style.setProperty("--tag-color", entry.color);
                }
                pill.textContent = entry.name;
                pill.title = "Remove tag";
                pill.addEventListener("click", () => {
                    const index = state.findIndex(
                        (item) => item.name.toLowerCase() === entry.name.toLowerCase()
                    );
                    if (index >= 0) {
                        state.splice(index, 1);
                        render();
                    }
                });
                pills.append(pill);
            }
        }

        function clear() {
            state.length = 0;
            if (input) {
                input.value = "";
            }
            render();
        }

        function load(tags) {
            state.length = 0;
            const seen = new Set();
            for (const entry of tags || []) {
                const name = String(entry && entry.name || "").trim();
                const key = name.toLowerCase();
                if (!name || seen.has(key)) {
                    continue;
                }
                seen.add(key);
                state.push({ name: name, color: entry.color || "" });
            }
            if (input) {
                input.value = "";
            }
            render();
        }

        function value() {
            return state.map((entry) => entry.name);
        }

        function addNamed(name) {
            if (typeof options.onAdd === "function") {
                return options.onAdd(name, state, { input, render });
            }
            const trimmed = String(name || "").trim();
            if (!trimmed) {
                return;
            }
            if (state.some((entry) => entry.name.toLowerCase() === trimmed.toLowerCase())) {
                return;
            }
            state.push({ name: trimmed, color: "" });
            if (input) {
                input.value = "";
            }
            render();
        }

        function addTag() {
            if (!input) {
                return;
            }
            addNamed(input.value);
        }

        if (add) {
            add.addEventListener("click", addTag);
        }
        browse.addEventListener("click", () => {
            if (typeof options.onBrowse === "function") {
                options.onBrowse(api);
            }
        });
        if (input) {
            input.addEventListener("keydown", (event) => {
                if (event.key === "Enter") {
                    event.preventDefault();
                    addTag();
                }
            });
        }

        const api = {
            section,
            pills,
            browse,
            input,
            add,
            state,
            clear,
            load,
            value,
            render,
            addNamed,
            browseOnly
        };
        render();
        return api;
    };
})();
