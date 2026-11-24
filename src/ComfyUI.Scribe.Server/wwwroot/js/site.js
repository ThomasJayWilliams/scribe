(() => {
    const viewer = document.querySelector("#viewer");
    if (!viewer) {
        return;
    }

    const searchInput = document.querySelector("#search");
    const searchCount = document.querySelector("#search-count");
    const searchGo = document.querySelector("#search-go");
    const typeInput = document.querySelector("#file-type");
    const loraFilter = document.querySelector("#lora-filter");
    const modelFilter = document.querySelector("#model-filter");
    const tagFilter = document.querySelector("#tag-filter");
    const filtersClear = document.querySelector("#filters-clear");
    const widthInput = document.querySelector("#width");
    const heightInput = document.querySelector("#height");
    const status = document.querySelector("#status");
    const loadMark = document.querySelector("#load-mark");
    const cards = document.querySelector("#cards");
    const pagePrev = document.querySelector("#page-prev");
    const pageNext = document.querySelector("#page-next");
    const pageLabel = document.querySelector("#page-label");
    const place = document.querySelector("#place");
    const placeLabel = document.querySelector("#place-label");
    const placePrevThumb = document.querySelector("#place-prev-thumb");
    const placeNextThumb = document.querySelector("#place-next-thumb");
    const form = document.querySelector("#filters");
    const libraryMenu = document.querySelector("#library-menu");
    const filtersToggle = document.querySelector("#filters-toggle");
    const filterPanel = document.querySelector("#filter-panel");
    const nsfwBlurInput = document.querySelector("#nsfw-blur");
    const nsfwHideInput = document.querySelector("#nsfw-hide");
    const scrim = document.querySelector("#scrim");
    const sidebar = document.querySelector("#sidebar");
    const sidebarLoadMark = document.querySelector("#sidebar-load-mark");
    const sidebarMedia = document.querySelector("#sidebar-media");
    const sidebarPayload = document.querySelector("#sidebar-payload");
    const sidebarClose = document.querySelector("#sidebar-close");
    const sidebarExport = document.querySelector("#sidebar-export");
    const sidebarPublish = document.querySelector("#sidebar-publish");
    const sidebarDownload = document.querySelector("#sidebar-download");
    const sidebarFind = document.querySelector("#sidebar-find");
    const sidebarTitle = document.querySelector("#sidebar-title");
    const sidebarHead = document.querySelector("#sidebar-head");
    const sidebarTags = document.querySelector("#sidebar-tags");
    const sidebarVersions = document.querySelector("#sidebar-versions");
    const sidebarCivitai = document.querySelector("#sidebar-civitai");
    const editButton = document.querySelector("#sidebar-edit");
    const sidebarUpload = document.querySelector("#sidebar-upload");
    const sidebarAddCancel = document.querySelector("#sidebar-add-cancel");
    const deleteButton = document.querySelector("#sidebar-delete");
    const sidebarGhostNote = document.querySelector("#sidebar-ghost-note");
    const sidebarGhostError = document.querySelector("#sidebar-ghost-error");
    const sidebarGhostShow = document.querySelector("#sidebar-ghost-show");
    const discardButton = document.querySelector("#sidebar-discard");
    const saveButton = document.querySelector("#sidebar-save");
    const editForm = document.querySelector("#edit-form");
    const editNsfw = document.querySelector("#edit-nsfw");
    const editComment = document.querySelector("#edit-comment");
    const editError = document.querySelector("#edit-error");
    const editShow = document.querySelector("#edit-show");
    const revealButton = document.querySelector("#reveal");
    const lightbox = document.querySelector("#lightbox");
    const lightboxImage = document.querySelector("#lightbox-image");
    const lightboxClose = document.querySelector("#lightbox-close");
    const uploadOpen = document.querySelector("#upload-open");
    const uploadDialog = document.querySelector("#upload-dialog");
    const uploadForm = document.querySelector("#upload-form");
    const uploadFile = document.querySelector("#upload-file");
    const uploadBrowse = document.querySelector("#upload-browse");
    const uploadFileName = document.querySelector("#upload-file-name");
    const uploadPreview = document.querySelector("#upload-preview");
    const uploadPreviewMedia = document.querySelector("#upload-preview-media");
    const uploadReveal = document.querySelector("#upload-reveal");
    const uploadNsfw = document.querySelector("#upload-nsfw");
    const uploadError = document.querySelector("#upload-error");
    const uploadShow = document.querySelector("#upload-show");
    const uploadSubmit = document.querySelector("#upload-submit");
    const uploadLoadMark = document.querySelector("#upload-load-mark");
    const uploadCancel = document.querySelector("#upload-cancel");
    const batchToggle = document.querySelector("#batch-toggle");
    const batchPanel = document.querySelector("#batch-panel");
    const batchDownload = document.querySelector("#batch-download");
    const batchPublish = document.querySelector("#batch-publish");
    const batchDelete = document.querySelector("#batch-delete");
    const batchPickBar = document.querySelector("#batch-pick");
    const batchPickCount = document.querySelector("#batch-pick-count");
    const batchPickAll = document.querySelector("#batch-pick-all");
    const batchPickGo = document.querySelector("#batch-pick-go");
    const batchPickCancel = document.querySelector("#batch-pick-cancel");
    const batchDialog = document.querySelector("#batch-dialog");
    const batchForm = document.querySelector("#batch-form");
    const batchFile = document.querySelector("#batch-file");
    const batchBrowse = document.querySelector("#batch-browse");
    const batchNsfw = document.querySelector("#batch-nsfw");
    const batchError = document.querySelector("#batch-error");
    const batchCancel = document.querySelector("#batch-cancel");
    const batchStage = document.querySelector("#batch-stage");
    const batchCount = document.querySelector("#batch-count");
    const batchStatus = document.querySelector("#batch-status");
    const batchLoadMark = document.querySelector("#batch-load-mark");
    const batchSave = document.querySelector("#batch-save");
    const batchClose = document.querySelector("#batch-close");
    const batchCards = document.querySelector("#batch-cards");
    const uploadComment = document.querySelector("#upload-comment");
    const uploadReferences = document.querySelector("#upload-references");
    const uploadAddReference = document.querySelector("#upload-add-reference");
    const uploadReferenceRows = document.querySelector("#upload-reference-rows");
    const editReferences = document.querySelector("#edit-references");
    const editAddReference = document.querySelector("#edit-add-reference");
    const editReferenceRows = document.querySelector("#edit-reference-rows");
    const referencePicker = document.querySelector("#reference-picker");
    const referencePickerCards = document.querySelector("#reference-picker-cards");
    const referencePickerClose = document.querySelector("#reference-picker-close");
    const referenceSearch = document.querySelector("#reference-search");
    const referenceSearchGo = document.querySelector("#reference-search-go");
    const referencePagePrev = document.querySelector("#reference-page-prev");
    const referencePageNext = document.querySelector("#reference-page-next");
    const referencePageLabel = document.querySelector("#reference-page-label");
    const referenceType = document.querySelector("#reference-type");
    const referenceLora = document.querySelector("#reference-lora");
    const referenceModel = document.querySelector("#reference-model");
    const referenceWidth = document.querySelector("#reference-width");
    const referenceHeight = document.querySelector("#reference-height");
    const referenceClear = document.querySelector("#reference-clear");
    const referenceStatus = document.querySelector("#reference-status");
    const referenceLoadMark = document.querySelector("#reference-load-mark");
    const modeSwitch = document.querySelector(".mode-switch");
    const modeAssets = document.querySelector("#mode-assets");
    const modeLoras = document.querySelector("#mode-loras");
    const modeModels = document.querySelector("#mode-models");
    const modeAssetTab = modeAssets.closest(".mode-tab");
    const modeLoraTab = modeLoras.closest(".mode-tab");
    const modeModelTab = modeModels.closest(".mode-tab");
    const infoAssets = document.querySelector("#info-assets");
    const infoLoras = document.querySelector("#info-loras");
    const infoModels = document.querySelector("#info-models");
    const infoDialog = document.querySelector("#info-dialog");
    const infoTitle = document.querySelector("#info-title");
    const infoBody = document.querySelector("#info-body");
    const infoLoadMark = document.querySelector("#info-load-mark");
    const infoClose = document.querySelector("#info-close");
    const loraDialog = document.querySelector("#lora-dialog");
    const loraForm = document.querySelector("#lora-form");
    const loraFile = document.querySelector("#lora-file");
    const loraBrowse = document.querySelector("#lora-browse");
    const loraFileName = document.querySelector("#lora-file-name");
    const loraDisplay = document.querySelector("#lora-display");
    const loraUnique = document.querySelector("#lora-unique");
    const loraPrompt = document.querySelector("#lora-prompt");
    const loraBase = document.querySelector("#lora-base");
    const loraDownload = document.querySelector("#lora-download");
    const loraComment = document.querySelector("#lora-comment");
    const loraNsfw = document.querySelector("#lora-nsfw");
    const loraError = document.querySelector("#lora-error");
    const loraSubmit = document.querySelector("#lora-submit");
    const loraLoadMark = document.querySelector("#lora-load-mark");
    const loraCancel = document.querySelector("#lora-cancel");
    const loraEditForm = document.querySelector("#lora-edit-form");
    const loraEditDisplay = document.querySelector("#lora-edit-display");
    const loraEditUnique = document.querySelector("#lora-edit-unique");
    const loraEditPrompt = document.querySelector("#lora-edit-prompt");
    const loraEditComment = document.querySelector("#lora-edit-comment");
    const loraEditBase = document.querySelector("#lora-edit-base");
    const loraEditDownload = document.querySelector("#lora-edit-download");
    const loraEditNsfw = document.querySelector("#lora-edit-nsfw");
    const loraEditVersion = document.querySelector("#lora-edit-version");
    const loraEditAddVersion = document.querySelector("#lora-edit-add-version");
    const loraEditNewVersion = document.querySelector("#lora-edit-new-version");
    const loraEditNewName = document.querySelector("#lora-edit-new-name");
    const loraEditNewFilename = document.querySelector("#lora-edit-new-filename");
    const loraEditNewNsfw = document.querySelector("#lora-edit-new-nsfw");
    const loraEditFile = document.querySelector("#lora-edit-file");
    const loraEditBrowse = document.querySelector("#lora-edit-browse");
    const loraEditFileName = document.querySelector("#lora-edit-file-name");
    const loraEditError = document.querySelector("#lora-edit-error");
    const modelDialog = document.querySelector("#model-dialog");
    const modelForm = document.querySelector("#model-form");
    const modelDisplay = document.querySelector("#model-display");
    const modelUnique = document.querySelector("#model-unique");
    const modelBase = document.querySelector("#model-base");
    const modelDownload = document.querySelector("#model-download");
    const modelComment = document.querySelector("#model-comment");
    const modelNsfw = document.querySelector("#model-nsfw");
    const modelResolutions = document.querySelector("#model-resolutions");
    const modelResolutionAdd = document.querySelector("#model-resolution-add");
    const modelError = document.querySelector("#model-error");
    const modelSubmit = document.querySelector("#model-submit");
    const modelLoadMark = document.querySelector("#model-load-mark");
    const modelCancel = document.querySelector("#model-cancel");
    const modelEditForm = document.querySelector("#model-edit-form");
    const modelEditDisplay = document.querySelector("#model-edit-display");
    const modelEditUnique = document.querySelector("#model-edit-unique");
    const modelEditBase = document.querySelector("#model-edit-base");
    const modelEditDownload = document.querySelector("#model-edit-download");
    const modelEditComment = document.querySelector("#model-edit-comment");
    const modelEditNsfw = document.querySelector("#model-edit-nsfw");
    const modelEditVersion = document.querySelector("#model-edit-version");
    const modelEditAddVersion = document.querySelector("#model-edit-add-version");
    const modelEditNewVersion = document.querySelector("#model-edit-new-version");
    const modelEditNewName = document.querySelector("#model-edit-new-name");
    const modelEditNewFilename = document.querySelector("#model-edit-new-filename");
    const modelEditNewNsfw = document.querySelector("#model-edit-new-nsfw");
    const modelEditResolutions = document.querySelector("#model-edit-resolutions");
    const modelEditResolutionAdd = document.querySelector("#model-edit-resolution-add");
    const modelEditError = document.querySelector("#model-edit-error");
    const modelFile = document.querySelector("#model-file");
    const modelBrowse = document.querySelector("#model-browse");
    const modelFileName = document.querySelector("#model-file-name");
    const modelEditFile = document.querySelector("#model-edit-file");
    const modelEditBrowse = document.querySelector("#model-edit-browse");
    const modelEditFileName = document.querySelector("#model-edit-file-name");
    const confirmTitle = document.querySelector("#confirm-title");
    const confirmDialog = document.querySelector("#confirm-dialog");
    const confirmText = document.querySelector("#confirm-text");
    const confirmDelete = document.querySelector("#confirm-delete");
    const confirmCancel = document.querySelector("#confirm-cancel");
    const tagPicker = document.querySelector("#tag-picker");
    const tagPickerSearch = document.querySelector("#tag-picker-search");
    const tagPickerList = document.querySelector("#tag-picker-list");
    const tagPickerClose = document.querySelector("#tag-picker-close");
    const tagPickerSelect = document.querySelector("#tag-picker-select");
    const tagPickerNote = document.querySelector("#tag-picker-note");
    const tagList = document.querySelector("#tag-list");
    const tagListClose = document.querySelector("#tag-list-close");
    const tagListPills = document.querySelector("#tag-list-pills");
    const tagsOpen = document.querySelector("#tags-open");
    const civitaiOpen = document.querySelector("#civitai-open");
    const civitaiDialog = document.querySelector("#civitai-dialog");
    const civitaiForm = document.querySelector("#civitai-form");
    const civitaiKey = document.querySelector("#civitai-key");
    const civitaiKeySave = document.querySelector("#civitai-key-save");
    const civitaiKeyNote = document.querySelector("#civitai-key-note");
    const civitaiUrl = document.querySelector("#civitai-url");
    const civitaiError = document.querySelector("#civitai-error");
    const civitaiLoad = document.querySelector("#civitai-load");
    const civitaiLoadMark = document.querySelector("#civitai-load-mark");
    const civitaiClose = document.querySelector("#civitai-close");
    const tagSheet = document.querySelector("#tag-sheet");
    const tagSheetSearch = document.querySelector("#tag-sheet-search");
    const tagSheetCount = document.querySelector("#tag-sheet-count");
    const tagSheetClose = document.querySelector("#tag-sheet-close");
    const tagSheetCreate = document.querySelector("#tag-sheet-create");
    const tagSheetError = document.querySelector("#tag-sheet-error");
    const tagSheetList = document.querySelector("#tag-sheet-list");
    const loraLayer = document.querySelector("#lora-layer");
    const layerMedia = document.querySelector("#lora-layer-media");
    const layerPayload = document.querySelector("#lora-layer-payload");
    const layerClose = document.querySelector("#lora-layer-close");
    const layerCivitai = document.querySelector("#lora-layer-civitai");
    const layerEdit = document.querySelector("#lora-layer-edit");
    const layerDelete = document.querySelector("#lora-layer-delete");
    const layerTitle = document.querySelector("#lora-layer-title");
    const layerHead = document.querySelector("#lora-layer-head");
    const layerTags = document.querySelector("#lora-layer-tags");
    const layerVersions = document.querySelector("#lora-layer-versions");
    const layerFind = document.querySelector("#lora-layer-find");
    const layerSave = document.querySelector("#lora-layer-save");
    const loraLayerLoadMark = document.querySelector("#lora-layer-load-mark");
    const layerDiscard = document.querySelector("#lora-layer-discard");
    const layerForm = document.querySelector("#lora-layer-form");
    const layerDisplay = document.querySelector("#lora-layer-display");
    const layerUnique = document.querySelector("#lora-layer-unique");
    const layerPrompt = document.querySelector("#lora-layer-prompt");
    const layerComment = document.querySelector("#lora-layer-comment");
    const layerBase = document.querySelector("#lora-layer-base");
    const layerDownload = document.querySelector("#lora-layer-download");
    const layerNsfw = document.querySelector("#lora-layer-nsfw");
    const layerVersion = document.querySelector("#lora-layer-version");
    const layerAddVersion = document.querySelector("#lora-layer-add-version");
    const layerNewVersion = document.querySelector("#lora-layer-new-version");
    const layerNewName = document.querySelector("#lora-layer-new-name");
    const layerNewFilename = document.querySelector("#lora-layer-new-filename");
    const layerNewNsfw = document.querySelector("#lora-layer-new-nsfw");
    const layerFile = document.querySelector("#lora-layer-file");
    const layerBrowse = document.querySelector("#lora-layer-browse");
    const layerFileName = document.querySelector("#lora-layer-file-name");
    const layerError = document.querySelector("#lora-layer-error");
    const layerReveal = document.querySelector("#lora-layer-reveal");
    const modelLayer = document.querySelector("#model-layer");
    const modelLayerMedia = document.querySelector("#model-layer-media");
    const modelLayerPayload = document.querySelector("#model-layer-payload");
    const modelLayerClose = document.querySelector("#model-layer-close");
    const modelLayerCivitai = document.querySelector("#model-layer-civitai");
    const modelLayerEdit = document.querySelector("#model-layer-edit");
    const modelLayerDelete = document.querySelector("#model-layer-delete");
    const modelLayerTitle = document.querySelector("#model-layer-title");
    const modelLayerHead = document.querySelector("#model-layer-head");
    const modelLayerTags = document.querySelector("#model-layer-tags");
    const modelLayerVersions = document.querySelector("#model-layer-versions");
    const modelLayerFind = document.querySelector("#model-layer-find");
    const modelLayerSave = document.querySelector("#model-layer-save");
    const modelLayerLoadMark = document.querySelector("#model-layer-load-mark");
    const modelLayerDiscard = document.querySelector("#model-layer-discard");
    const modelLayerForm = document.querySelector("#model-layer-form");
    const modelLayerDisplay = document.querySelector("#model-layer-display");
    const modelLayerUnique = document.querySelector("#model-layer-unique");
    const modelLayerBase = document.querySelector("#model-layer-base");
    const modelLayerDownload = document.querySelector("#model-layer-download");
    const modelLayerComment = document.querySelector("#model-layer-comment");
    const modelLayerResolutions = document.querySelector("#model-layer-resolutions");
    const modelLayerResolutionAdd = document.querySelector("#model-layer-resolution-add");
    const modelLayerError = document.querySelector("#model-layer-error");
    const modelLayerFile = document.querySelector("#model-layer-file");
    const modelLayerBrowse = document.querySelector("#model-layer-browse");
    const modelLayerFileName = document.querySelector("#model-layer-file-name");
    const modelLayerNsfw = document.querySelector("#model-layer-nsfw");
    const modelLayerReveal = document.querySelector("#model-layer-reveal");
    const modelLayerVersion = document.querySelector("#model-layer-version");
    const modelLayerAddVersion = document.querySelector("#model-layer-add-version");
    const modelLayerNewVersion = document.querySelector("#model-layer-new-version");
    const modelLayerNewName = document.querySelector("#model-layer-new-name");
    const modelLayerNewFilename = document.querySelector("#model-layer-new-filename");
    const modelLayerNewNsfw = document.querySelector("#model-layer-new-nsfw");
    const assetLayer = document.querySelector("#asset-layer");
    const assetLayerMedia = document.querySelector("#asset-layer-media");
    const assetLayerPayload = document.querySelector("#asset-layer-payload");
    const assetLayerClose = document.querySelector("#asset-layer-close");
    const assetLayerTitle = document.querySelector("#asset-layer-title");
    const assetLayerHead = document.querySelector("#asset-layer-head");
    const assetLayerTags = document.querySelector("#asset-layer-tags");
    const assetLayerFind = document.querySelector("#asset-layer-find");
    const assetLayerReveal = document.querySelector("#asset-layer-reveal");
    const uploadReferenceHost = {
        rows: [],
        container: uploadReferenceRows,
        errorEl: uploadError,
        nsfwChecked: () => uploadNsfw.checked
    };
    const editReferenceHost = {
        rows: [],
        container: editReferenceRows,
        errorEl: editError,
        nsfwChecked: () => editNsfw.checked
    };

    const tagEditors = new Map();
    let tagCatalog = [];
    let tagCatalogTicket = 0;
    let tagSheetItems = [];
    let tagSheetEditing = 0;
    let tagSheetDraft = "";
    let tagSheetRowError = "";
    let tagSheetTicket = 0;
    let tagSheetBusy = false;
    let tagRemovalId = 0;
    let tagRemovalName = "";
    let tagPickerEditor = null;
    const tagPickerSelected = new Set();
    let listRequest = null;
    let listTicket = 0;
    let batchPick = "";
    let batchPickBusy = false;
    let batchPickToken = 0;
    let batchPickAbort = null;
    const batchPicked = new Set();
    let searchTimer = 0;
    let assetPage = 1;
    let loraPage = 1;
    let modelPage = 1;
    let appliedSearch = "";
    let referencePage = 1;
    let appliedReferenceSearch = "";
    let searchLock = false;
    let referenceSearchLock = false;
    let contentRequest = null;
    let loadTicket = 0;
    let activeUrl = null;
    let activeItem = null;
    let revealed = false;
    const revealedIds = new Set();
    let editing = false;
    let placeTicket = 0;
    let placeMove = false;
    let placeBody = null;
    let mode = "assets";
    let infoTicket = 0;
    let infoKind = "";
    let layerItem = null;
    let layerUrl = null;
    let layerTicket = 0;
    let layerRevealed = false;
    let modelLayerRevealed = false;
    let layerEditing = false;
    let modelLayerItem = null;
    let modelLayerUrl = null;
    let modelLayerTicket = 0;
    let modelLayerEditing = false;
    let assetLayerItem = null;
    let assetLayerUrl = null;
    let assetLayerTicket = 0;
    let assetLayerRequest = null;
    let assetLayerRevealed = false;
    let editLoading = false;
    let lightboxZoomed = false;
    let lightboxX = 0;
    let lightboxY = 0;
    let lightboxDrag = null;
    let lightboxIgnoreClick = false;
    let removalKind = "library";
    let batchGhosts = [];
    let batchSerial = 0;
    let batchGhost = false;
    let addGhost = null;
    let addGhostOpen = false;
    let addLeaveAfter = null;
    let addPreviewAbort = null;
    let addUploading = false;
    let civitaiGhost = null;
    let civitaiGhostOpen = false;
    let civitaiLeaveAfter = null;
    let civitaiLoading = false;
    let civitaiUploading = false;
    let civitaiTicket = 0;
    let batchSaving = false;
    let batchPreviewToken = 0;
    let batchPreviewAbort = null;
    const batchMaxBytes = 1024 * 1024 * 1024;
    const previewUrls = { sidebar: null, layer: null, model: null };
    let uploadPreviewUrl = null;
    let uploadPreviewShown = false;
    let referenceRowId = 0;
    let referencePickerHost = null;
    let referencePickerRow = null;
    let referencePickerTicket = 0;
    let referencePickerTimer = 0;
    let referencePickerRequest = null;
    let loraTip = null;

    form.addEventListener("submit", (event) => {
        event.preventDefault();
        commitSearch();
    });
    filtersToggle.addEventListener("click", () => {
        const willOpen = filterPanel.hidden;
        filterPanel.hidden = !willOpen;
        filtersToggle.setAttribute("aria-expanded", willOpen ? "true" : "false");
    });
    nsfwBlurInput.addEventListener("change", () => {
        revealed = false;
        revealedIds.clear();
        layerRevealed = false;
        modelLayerRevealed = false;
        assetLayerRevealed = false;
        for (const host of [uploadReferenceHost, editReferenceHost]) {
            for (const row of host.rows) {
                if (row.kind === "asset") {
                    row.shown = false;
                }
            }
        }
        applyBlur();
    });
    nsfwHideInput.addEventListener("change", async () => {
        const hide = nsfwHideInput.checked;
        if (hide && layerItem && (layerItem.entityNsfw || layerItem.nsfw)) {
            closeLayer();
        }
        if (hide && modelLayerItem && (modelLayerItem.entityNsfw || modelLayerItem.nsfw)) {
            closeModelLayer();
        }
        if (hide && assetLayerItem && assetLayerItem.nsfw) {
            closeAssetLayer();
        }
        await loadLoraFilterOptions({ skipRefresh: true });
        loadLibrary();
        assetPage = 1;
        loraPage = 1;
        modelPage = 1;
        referencePage = 1;
        const keepId = activeItem && !(hide && (activeItem.entityNsfw || activeItem.nsfw)) ? activeItem.id : null;
        refresh(keepId ? { keepId: keepId } : undefined);
        if (!referencePicker.hidden) {
            copySelectOptions(loraFilter, referenceLora, true);
            copySelectOptions(modelFilter, referenceModel, true);
            refreshReferencePicker();
        }
    });
    editNsfw.addEventListener("change", () => {
        for (const row of editReferenceHost.rows) {
            if (row.kind === "file") {
                row.shown = false;
            }
        }
        applyBlur();
        applyReferenceBlur();
    });
    loraEditNsfw.addEventListener("change", applyBlur);
    modelEditNsfw.addEventListener("change", applyBlur);
    modelLayerNsfw.addEventListener("change", applyBlur);
    wireAddVersion(loraEditAddVersion, loraEditNewVersion, loraEditNewName);
    wireAddVersion(modelEditAddVersion, modelEditNewVersion, modelEditNewName);
    wireAddVersion(layerAddVersion, layerNewVersion, layerNewName);
    wireAddVersion(modelLayerAddVersion, modelLayerNewVersion, modelLayerNewName);
    layerNsfw.addEventListener("change", applyBlur);
    revealButton.addEventListener("click", () => {
        revealed = !revealed;
        if (activeItem) {
            setCardRevealed(activeItem, revealed);
            if (assetLayerItem && String(assetLayerItem.id) === String(activeItem.id)) {
                assetLayerRevealed = revealed;
            }
        }
        applyBlur();
    });
    searchInput.addEventListener("input", () => {
        if (searchInput.value.trim() !== appliedSearch) {
            searchInput.classList.remove("is-empty");
            searchInput.removeAttribute("title");
        }
    });
    searchInput.addEventListener("search", commitSearch);
    searchGo.addEventListener("click", commitSearch);
    sidebarFind.addEventListener("input", () => {
        applyPromptSearch(sidebarPayload, sidebarFind.value, sidebarFind);
    });
    layerFind.addEventListener("input", () => {
        applyPromptSearch(layerPayload, layerFind.value, layerFind);
    });
    modelLayerFind.addEventListener("input", () => {
        applyPromptSearch(modelLayerPayload, modelLayerFind.value, modelLayerFind);
    });
    typeInput.addEventListener("change", refreshAssetFilters);
    loraFilter.addEventListener("change", refreshAssetFilters);
    modelFilter.addEventListener("change", refreshAssetFilters);
    tagFilter.addEventListener("change", refreshAssetFilters);
    filtersClear.addEventListener("click", clearFilters);
    document.addEventListener("click", (event) => {
        const button = event.target.closest(".search-clear");
        if (!button) {
            return;
        }
        const field = button.closest(".search-field");
        const input = field && field.querySelector("input[type='search']");
        if (!input || input.disabled) {
            return;
        }
        input.value = "";
        input.dispatchEvent(new Event("input", { bubbles: true }));
        input.dispatchEvent(new Event("search", { bubbles: true }));
        input.focus();
    });
    tagPickerSearch.addEventListener("input", renderTagPicker);
    tagPickerClose.addEventListener("click", closeTagPicker);
    tagPickerSelect.addEventListener("click", applyTagPicker);
    tagListClose.addEventListener("click", closeTagList);
    widthInput.addEventListener("input", scheduleRefresh);
    heightInput.addEventListener("input", scheduleRefresh);
    window.addEventListener("resize", () => {
        fitLoraNames(sidebarPayload);
        fitLoraNames(assetLayerPayload);
        layoutTagRows(document);
        if (!batchStage.hidden) {
            placeBatchStage();
        }
        if (!lightbox.hidden) {
            layoutLightbox(lightboxZoomed && lightboxExceedsScreen());
        }
    });
    sidebarClose.addEventListener("click", closeSidebar);
    sidebarExport.addEventListener("click", () => {
        if (!activeItem || mode !== "assets" || ghostSidebar()) {
            return;
        }
        exportWorkflow(activeItem.id, activeItem.hasWorkflow);
    });
    sidebarPublish.addEventListener("click", () => {
        if (!activeItem || mode !== "assets" || ghostSidebar()) {
            return;
        }
        publishAsset(activeItem);
    });
    sidebarDownload.addEventListener("click", () => {
        if (!activeItem || mode !== "assets" || ghostSidebar()) {
            return;
        }
        downloadAsset(activeItem);
    });
    sidebarUpload.addEventListener("click", () => {
        if (civitaiGhostOpen) {
            uploadCivitaiGhost();
            return;
        }
        uploadAddGhost();
    });
    sidebarAddCancel.addEventListener("click", () => {
        if (civitaiGhostOpen) {
            closeCivitai(false);
            return;
        }
        cancelAddGhost();
    });
    sidebarGhostShow.addEventListener("click", () => {
        const fileId = Number(sidebarGhostShow.dataset.fileId);
        if (fileId > 0) {
            showDuplicate(fileId, false);
        }
    });
    sidebarPayload.addEventListener("scroll", hideLoraTip);
    editButton.addEventListener("click", enterEdit);
    deleteButton.addEventListener("click", openConfirm);
    discardButton.addEventListener("click", exitEdit);
    editForm.addEventListener("submit", (event) => {
        event.preventDefault();
        saveEdit();
    });
    scrim.addEventListener("click", () => {
        if (modelLayerEditing || layerEditing) {
            return;
        }
        if (!modelLayer.hidden) {
            closeModelLayer();
            return;
        }
        if (!loraLayer.hidden) {
            closeLayer();
            return;
        }
        if (!assetLayer.hidden) {
            closeAssetLayer();
            return;
        }
        if (!editing) {
            closeSidebar();
        }
    });
    pagePrev.addEventListener("click", () => stepPage(-1));
    pageNext.addEventListener("click", () => stepPage(1));
    modeAssets.addEventListener("click", () => setMode("assets", { manual: true }));
    modeLoras.addEventListener("click", () => setMode("loras", { manual: true }));
    modeModels.addEventListener("click", () => setMode("models", { manual: true }));
    infoAssets.addEventListener("click", () => openInfo("assets"));
    infoLoras.addEventListener("click", () => openInfo("loras"));
    infoModels.addEventListener("click", () => openInfo("models"));
    infoClose.addEventListener("click", closeInfo);
    infoDialog.addEventListener("click", (event) => {
        if (event.target === infoDialog) {
            closeInfo();
        }
    });
    uploadOpen.addEventListener("click", openUpload);
    tagsOpen.addEventListener("click", openTagSheet);
    civitaiOpen.addEventListener("click", openCivitaiDialog);
    civitaiClose.addEventListener("click", closeCivitaiDialog);
    civitaiKeySave.addEventListener("click", saveCivitaiKey);
    civitaiKey.addEventListener("input", () => {
        civitaiKeyNote.textContent = "";
    });
    civitaiKey.addEventListener("keydown", (event) => {
        if (event.key !== "Enter") {
            return;
        }
        event.preventDefault();
        saveCivitaiKey();
    });
    civitaiForm.addEventListener("submit", (event) => {
        event.preventDefault();
        loadCivitai();
    });
    civitaiDialog.addEventListener("click", (event) => {
        if (event.target === civitaiDialog) {
            closeCivitaiDialog();
        }
    });
    tagSheetClose.addEventListener("click", closeTagSheet);
    tagSheetSearch.addEventListener("input", () => {
        if (tagSheetEditing) {
            tagSheetEditing = 0;
            tagSheetDraft = "";
            tagSheetRowError = "";
        }
        renderTagSheet();
    });
    tagSheetSearch.addEventListener("keydown", (event) => {
        if (event.key !== "Enter") {
            return;
        }
        event.preventDefault();
        createCatalogTag();
    });
    tagSheetCreate.addEventListener("click", () => createCatalogTag());
    batchToggle.addEventListener("click", () => {
        const willOpen = batchPanel.hidden;
        batchPanel.hidden = !willOpen;
        batchToggle.setAttribute("aria-expanded", willOpen ? "true" : "false");
    });
    batchDownload.addEventListener("click", () => beginBatchPick("download"));
    batchPublish.addEventListener("click", () => beginBatchPick("publish"));
    batchDelete.addEventListener("click", () => beginBatchPick("delete"));
    batchPickAll.addEventListener("click", toggleBatchAll);
    batchPickGo.addEventListener("click", runBatchPick);
    batchPickCancel.addEventListener("click", cancelBatchPick);
    batchBrowse.addEventListener("click", () => batchFile.click());
    batchFile.addEventListener("change", acceptBatchFiles);
    batchCancel.addEventListener("click", confirmBatchDialogCancel);
    batchForm.addEventListener("submit", (event) => {
        event.preventDefault();
    });
    batchSave.addEventListener("click", saveBatch);
    batchClose.addEventListener("click", confirmBatchStageCancel);
    batchCards.addEventListener("click", (event) => {
        const show = event.target.closest(".batch-show");
        if (!show) {
            return;
        }
        event.preventDefault();
        event.stopPropagation();
        showBatchDuplicate(Number(show.dataset.fileId));
    });
    uploadBrowse.addEventListener("click", () => uploadFile.click());
    uploadFile.addEventListener("change", () => {
        const count = uploadFile.files ? uploadFile.files.length : 0;
        if (count === 0) {
            uploadFileName.textContent = "No file chosen";
            return;
        }
        beginAddGhost();
    });
    uploadNsfw.addEventListener("change", () => {
        uploadPreviewShown = false;
        for (const row of uploadReferenceHost.rows) {
            if (row.kind === "file") {
                row.shown = false;
            }
        }
        applyUploadPreviewBlur();
    });
    uploadAddReference.addEventListener("click", () => {
        const file = uploadFile.files && uploadFile.files[0];
        if (!file || !chosenFileIsVideo(file)) {
            return;
        }
        addReferenceRow(uploadReferenceHost);
    });
    editAddReference.addEventListener("click", () => {
        if (!editing || !activeItem || activeItem.type !== "video") {
            return;
        }
        addReferenceRow(editReferenceHost);
    });
    referencePickerClose.addEventListener("click", closeReferencePicker);
    referenceSearch.addEventListener("input", () => {
        if (referenceSearch.value.trim() !== appliedReferenceSearch) {
            referenceSearch.classList.remove("is-empty");
            referenceSearch.removeAttribute("title");
        }
    });
    referenceSearch.addEventListener("search", commitReferenceSearch);
    referenceSearch.addEventListener("keydown", (event) => {
        if (event.key === "Enter") {
            event.preventDefault();
            commitReferenceSearch();
        }
    });
    referenceSearchGo.addEventListener("click", commitReferenceSearch);
    referencePagePrev.addEventListener("click", () => {
        if (referencePage <= 1) {
            return;
        }
        referencePage -= 1;
        refreshReferencePicker();
    });
    referencePageNext.addEventListener("click", () => {
        referencePage += 1;
        refreshReferencePicker();
    });
    referenceLora.addEventListener("change", refreshReferenceFilters);
    referenceModel.addEventListener("change", refreshReferenceFilters);
    referenceWidth.addEventListener("input", scheduleReferenceRefresh);
    referenceHeight.addEventListener("input", scheduleReferenceRefresh);
    referenceClear.addEventListener("click", clearReferenceFilters);
    uploadReveal.addEventListener("click", () => {
        uploadPreviewShown = !uploadPreviewShown;
        applyUploadPreviewBlur();
    });
    uploadCancel.addEventListener("click", closeUpload);
    uploadShow.addEventListener("click", () => {
        const fileId = Number(uploadShow.dataset.fileId);
        if (fileId > 0) {
            showDuplicate(fileId, false);
        }
    });
    editShow.addEventListener("click", () => {
        const fileId = Number(editShow.dataset.fileId);
        if (fileId > 0) {
            showDuplicate(fileId, true);
        }
    });
    uploadForm.addEventListener("submit", (event) => {
        event.preventDefault();
        submitUpload();
    });
    loraBrowse.addEventListener("click", () => loraFile.click());
    loraFile.addEventListener("change", () => {
        const file = loraFile.files && loraFile.files[0];
        loraFileName.textContent = file ? file.name : "No thumbnail chosen";
    });
    loraCancel.addEventListener("click", closeLoraDialog);
    loraForm.addEventListener("submit", (event) => {
        event.preventDefault();
        submitLora();
    });
    loraEditBrowse.addEventListener("click", () => loraEditFile.click());
    loraEditFile.addEventListener("change", () => {
        const file = loraEditFile.files && loraEditFile.files[0];
        loraEditFileName.textContent = file ? file.name : keptThumbnailLabel(activeItem);
        showThumbnailChoice("sidebar", sidebarMedia, file, activeUrl, (activeItem && activeItem.displayName) || "LoRA", "lora");
    });
    loraEditForm.addEventListener("submit", (event) => {
        event.preventDefault();
        saveEdit();
    });
    layerClose.addEventListener("click", closeLayer);
    layerEdit.addEventListener("click", enterLayerEdit);
    layerDelete.addEventListener("click", openLayerConfirm);
    layerDiscard.addEventListener("click", exitLayerEdit);
    layerBrowse.addEventListener("click", () => layerFile.click());
    layerFile.addEventListener("change", () => {
        const file = layerFile.files && layerFile.files[0];
        layerFileName.textContent = file ? file.name : keptThumbnailLabel(layerItem);
        showThumbnailChoice("layer", layerMedia, file, layerUrl, (layerItem && layerItem.displayName) || "LoRA", "lora");
    });
    layerForm.addEventListener("submit", (event) => {
        event.preventDefault();
        saveLayer();
    });
    modelBrowse.addEventListener("click", () => modelFile.click());
    modelFile.addEventListener("change", () => {
        const file = modelFile.files && modelFile.files[0];
        modelFileName.textContent = file ? file.name : "No thumbnail chosen";
    });
    modelEditBrowse.addEventListener("click", () => modelEditFile.click());
    modelEditFile.addEventListener("change", () => {
        const file = modelEditFile.files && modelEditFile.files[0];
        modelEditFileName.textContent = file ? file.name : keptThumbnailLabel(activeItem);
        showThumbnailChoice("sidebar", sidebarMedia, file, activeUrl, (activeItem && activeItem.displayName) || "Model", "model");
    });
    modelLayerBrowse.addEventListener("click", () => modelLayerFile.click());
    modelLayerFile.addEventListener("change", () => {
        const file = modelLayerFile.files && modelLayerFile.files[0];
        modelLayerFileName.textContent = file ? file.name : keptThumbnailLabel(modelLayerItem);
        showThumbnailChoice("model", modelLayerMedia, file, modelLayerUrl, (modelLayerItem && modelLayerItem.displayName) || "Model", "model");
    });
    modelCancel.addEventListener("click", closeModelDialog);
    modelForm.addEventListener("submit", (event) => {
        event.preventDefault();
        submitModel();
    });
    modelResolutionAdd.addEventListener("click", () => {
        modelResolutions.append(resolutionRow("", ""));
    });
    modelEditResolutionAdd.addEventListener("click", () => {
        modelEditResolutions.append(resolutionRow("", ""));
    });
    modelEditForm.addEventListener("submit", (event) => {
        event.preventDefault();
        saveEdit();
    });
    modelLayerClose.addEventListener("click", closeModelLayer);
    modelLayerEdit.addEventListener("click", enterModelLayerEdit);
    modelLayerDelete.addEventListener("click", openModelLayerConfirm);
    modelLayerDiscard.addEventListener("click", exitModelLayerEdit);
    modelLayerResolutionAdd.addEventListener("click", () => {
        modelLayerResolutions.append(resolutionRow("", ""));
    });
    modelLayerForm.addEventListener("submit", (event) => {
        event.preventDefault();
        saveModelLayer();
    });
    layerReveal.addEventListener("click", () => {
        layerRevealed = !layerRevealed;
        applyBlur();
    });
    modelLayerReveal.addEventListener("click", () => {
        modelLayerRevealed = !modelLayerRevealed;
        applyBlur();
    });
    assetLayerClose.addEventListener("click", closeAssetLayer);
    assetLayerReveal.addEventListener("click", () => {
        assetLayerRevealed = !assetLayerRevealed;
        if (assetLayerItem) {
            setCardRevealed(assetLayerItem, assetLayerRevealed);
            if (activeItem && String(activeItem.id) === String(assetLayerItem.id)) {
                revealed = assetLayerRevealed;
            }
        }
        applyBlur();
    });
    assetLayerFind.addEventListener("input", () => {
        applyPromptSearch(assetLayerPayload, assetLayerFind.value, assetLayerFind);
    });
    assetLayerPayload.addEventListener("scroll", hideLoraTip);
    confirmCancel.addEventListener("click", closeConfirm);
    confirmDelete.addEventListener("click", confirmRemoval);
    lightboxClose.addEventListener("click", closeLightbox);
    lightbox.addEventListener("click", (event) => {
        if (event.target === lightbox) {
            closeLightbox();
        }
    });
    lightboxImage.addEventListener("dragstart", (event) => {
        event.preventDefault();
    });
    lightboxImage.addEventListener("click", (event) => {
        if (lightboxIgnoreClick) {
            lightboxIgnoreClick = false;
            return;
        }
        if (lightboxZoomed || !lightbox.classList.contains("is-zoomable")) {
            return;
        }
        const rect = lightboxImage.getBoundingClientRect();
        if (!rect.width || !rect.height) {
            return;
        }
        const relX = (event.clientX - rect.left) / rect.width;
        const relY = (event.clientY - rect.top) / rect.height;
        lightboxX = event.clientX - relX * lightboxImage.naturalWidth;
        lightboxY = event.clientY - relY * lightboxImage.naturalHeight;
        layoutLightbox(true);
    });
    lightboxImage.addEventListener("pointerdown", (event) => {
        if (!lightboxZoomed || event.button !== 0) {
            return;
        }
        lightboxDrag = {
            pointerId: event.pointerId,
            startX: event.clientX,
            startY: event.clientY,
            originX: lightboxX,
            originY: lightboxY,
            moved: false
        };
        lightbox.classList.add("is-dragging");
        try {
            lightboxImage.setPointerCapture(event.pointerId);
        } catch (error) {
            // A pointer that is already gone cannot be captured.
        }
        event.preventDefault();
    });
    lightboxImage.addEventListener("pointermove", (event) => {
        if (!lightboxDrag || event.pointerId !== lightboxDrag.pointerId) {
            return;
        }
        const dx = event.clientX - lightboxDrag.startX;
        const dy = event.clientY - lightboxDrag.startY;
        if (Math.abs(dx) > 3 || Math.abs(dy) > 3) {
            lightboxDrag.moved = true;
        }
        lightboxX = lightboxDrag.originX + dx;
        lightboxY = lightboxDrag.originY + dy;
        clampLightboxPosition();
        applyLightboxPosition();
    });
    lightboxImage.addEventListener("pointerup", endLightboxDrag);
    lightboxImage.addEventListener("pointercancel", endLightboxDrag);
    document.addEventListener("keydown", (event) => {
        if (event.key !== "Escape") {
            return;
        }
        if (!lightbox.hidden) {
            closeLightbox();
            return;
        }
        if (!assetLayer.hidden && assetLayer.classList.contains("is-picker")) {
            closeAssetLayer();
            return;
        }
        if (!referencePicker.hidden) {
            closeReferencePicker();
            return;
        }
        if (!confirmDialog.hidden) {
            closeConfirm();
            return;
        }
        if (!tagSheet.hidden) {
            closeTagSheet();
            return;
        }
        if (!tagPicker.hidden) {
            closeTagPicker();
            return;
        }
        if (!tagList.hidden) {
            closeTagList();
            return;
        }
        if (!uploadDialog.hidden) {
            closeUpload();
            return;
        }
        if (!loraDialog.hidden) {
            closeLoraDialog();
            return;
        }
        if (!modelDialog.hidden) {
            closeModelDialog();
            return;
        }
        if (!civitaiDialog.hidden) {
            closeCivitaiDialog();
            return;
        }
        if (!infoDialog.hidden) {
            closeInfo();
            return;
        }
        if (batchPick) {
            leaveBatchPick();
            return;
        }
        if (modelLayerEditing) {
            exitModelLayerEdit();
            return;
        }
        if (!modelLayer.hidden) {
            closeModelLayer();
            return;
        }
        if (layerEditing) {
            exitLayerEdit();
            return;
        }
        if (!loraLayer.hidden) {
            closeLayer();
            return;
        }
        if (!assetLayer.hidden) {
            closeAssetLayer();
            return;
        }
        if (editing) {
            exitEdit();
            return;
        }
        if (!sidebar.hidden) {
            closeSidebar();
        }
    });

    mountTagEditors();
    loadLoraFilterOptions();
    loadModelFilterOptions();
    loadTagCatalog();
    loadLibrary();
    refresh();

    function pageOfMode() {
        if (mode === "loras") {
            return loraPage;
        }
        if (mode === "models") {
            return modelPage;
        }
        return assetPage;
    }

    function setPageOfMode(value) {
        const page = value > 0 ? value : 1;
        if (mode === "loras") {
            loraPage = page;
        } else if (mode === "models") {
            modelPage = page;
        } else {
            assetPage = page;
        }
    }

    function stepPage(delta) {
        const current = pageOfMode();
        if (delta < 0 && current <= 1) {
            return;
        }
        setPageOfMode(current + delta);
        refresh();
    }

    function markOpenCard(id) {
        const key = String(id);
        for (const card of cards.querySelectorAll(".card")) {
            const versions = card._versionIds || [];
            card.classList.toggle("is-open", card.dataset.id === key || versions.indexOf(key) >= 0);
        }
    }

    function releaseCardThumbs() {
        for (const card of cards.querySelectorAll(".card")) {
            if (card._thumbUrl) {
                URL.revokeObjectURL(card._thumbUrl);
                card._thumbUrl = "";
            }
        }
    }

    function findGroupCard(id, items) {
        const key = String(id);
        const listed = [...cards.querySelectorAll(".card")];
        const direct = listed.find((entry) => entry.dataset.id === key);
        if (direct) {
            return direct;
        }
        const match = (items || []).find((item) => Array.isArray(item.versions) && item.versions.some((version) => String(version.id) === key));
        if (!match) {
            return listed.find((entry) => (entry._versionIds || []).indexOf(key) >= 0) || null;
        }
        const groupId = String(match.groupId || match.id);
        return listed.find((entry) => entry.dataset.groupId === groupId) || null;
    }

    function syncPlaceLock() {
        const locked = editing || placeMove || batchSaving;
        place.classList.toggle("is-locked", locked);
        if (!placeBody || placeBody.index == null) {
            placeLabel.textContent = "";
            return;
        }
        const total = Math.max(1, Number(placeBody.total) || 1);
        let current = Number(placeBody.index) || 1;
        if (current < 1) {
            current = 1;
        }
        if (current > total) {
            current = total;
        }
        placeLabel.textContent = current + " / " + total;
    }

    function renderPlaceThumb(host, item) {
        host.replaceChildren();
        if (!item) {
            host.hidden = true;
            return;
        }
        const frame = thumbnail(item, () => openNeighbor(item));
        if (!frame) {
            host.hidden = true;
            return;
        }
        frame.dataset.id = String(item.id);
        host.hidden = false;
        host.append(frame);
    }

    function renderPlace(body) {
        placeBody = body || null;
        const outside = !placeBody || placeBody.index == null;
        renderPlaceThumb(placePrevThumb, outside ? null : placeBody.previous);
        renderPlaceThumb(placeNextThumb, outside ? null : placeBody.next);
        syncPlaceLock();
        applyBlur();
    }

    function renderBatchPlace() {
        if (!batchGhost || !activeItem || sidebar.hidden) {
            return;
        }
        const index = batchGhosts.findIndex((ghost) => ghost.key === String(activeItem.id));
        if (index < 0) {
            renderPlace(null);
            return;
        }
        const previous = index > 0 ? ghostItem(batchGhosts[index - 1]) : null;
        const next = index + 1 < batchGhosts.length ? ghostItem(batchGhosts[index + 1]) : null;
        renderPlace({
            index: index + 1,
            total: batchGhosts.length,
            previous: previous,
            next: next
        });
    }

    function placeQuery() {
        if (mode === "assets") {
            const width = wholeNumber(widthInput.value);
            const height = wholeNumber(heightInput.value);
            if (width === false || height === false) {
                return null;
            }
            const params = new URLSearchParams(queryString(width, height).replace(/^\?/, ""));
            params.delete("page");
            const text = params.toString();
            return text ? "?" + text : "";
        }
        const params = new URLSearchParams();
        if (appliedSearch) {
            params.set("search", appliedSearch);
        }
        if ((mode === "loras" || mode === "models") && nsfwHideInput.checked) {
            params.set("hideNsfw", "true");
        }
        const text = params.toString();
        return text ? "?" + text : "";
    }

    async function loadPlace() {
        const item = activeItem;
        if (!item || sidebar.hidden) {
            return;
        }
        const ticket = ++placeTicket;
        const query = placeQuery();
        if (query === null) {
            renderPlace(null);
            return;
        }
        const root = mode === "loras" ? "/api/loras/" : mode === "models" ? "/api/models/" : "/api/files/";
        try {
            const response = await fetch(root + item.id + "/place" + query);
            if (ticket !== placeTicket) {
                return;
            }
            if (!response.ok || !activeItem || String(activeItem.id) !== String(item.id)) {
                renderPlace(null);
                return;
            }
            renderPlace(await response.json());
        } catch (error) {
            if (ticket !== placeTicket) {
                return;
            }
            renderPlace(null);
        }
    }

    async function openNeighbor(item) {
        if (!item || placeMove || editing || sidebar.hidden || !placeBody || placeBody.index == null) {
            return;
        }
        if (batchGhost) {
            const ghost = ghostByKey(item.id);
            if (ghost) {
                openBatchGhost(ghost);
            }
            return;
        }
        let neighborIndex = 0;
        if (placeBody.previous && String(placeBody.previous.id) === String(item.id)) {
            neighborIndex = placeBody.index - 1;
        } else if (placeBody.next && String(placeBody.next.id) === String(item.id)) {
            neighborIndex = placeBody.index + 1;
        }
        if (neighborIndex < 1) {
            return;
        }
        placeMove = true;
        syncPlaceLock();
        const page = Math.ceil(neighborIndex / 50);
        const currentPage = pageOfMode();
        try {
            const card = findGroupCard(item.id, [item]);
            if (card && card.dataset.id !== String(item.id)) {
                await selectCardVersion(card, item.id);
            }
            await loadFile(null, item, card);
            if (sidebar.hidden || !activeItem || String(activeItem.id) !== String(item.id)) {
                return;
            }
            if (page !== currentPage) {
                setPageOfMode(page);
                await refresh({ keepOpen: true, keepId: item.id });
            }
            await loadPlace();
        } finally {
            placeMove = false;
            syncPlaceLock();
        }
    }

    function commitSearch() {
        if (searchLock) {
            return;
        }
        searchLock = true;
        queueMicrotask(() => {
            searchLock = false;
        });
        appliedSearch = searchInput.value.trim();
        setPageOfMode(1);
        window.clearTimeout(searchTimer);
        refresh();
    }

    function refreshAssetFilters() {
        assetPage = 1;
        window.clearTimeout(searchTimer);
        refresh();
    }

    function showLibraryCount(total) {
        if (!searchCount) {
            return;
        }
        const count = Math.max(0, Number(total) || 0);
        searchCount.hidden = false;
        searchCount.textContent = String(count);
        searchCount.classList.toggle("is-zero", count === 0);
        searchCount.setAttribute("aria-label", count === 1 ? "1 item" : count + " items");
    }

    function showLibraryPage(page, total, size) {
        showLibraryCount(total);
        return showPager(pagePrev, pageNext, pageLabel, page, total, size);
    }

    function showPager(prev, next, label, page, total, size) {
        const pageSize = size > 0 ? size : 50;
        const count = Math.max(0, Number(total) || 0);
        const pages = Math.max(1, Math.ceil(count / pageSize));
        let current = Number(page) || 1;
        if (current < 1) {
            current = 1;
        }
        if (current > pages) {
            current = pages;
        }
        label.textContent = current + " / " + pages;
        prev.disabled = current <= 1;
        next.disabled = current >= pages;
        return current;
    }

    function scheduleRefresh() {
        window.clearTimeout(searchTimer);
        searchTimer = window.setTimeout(() => {
            assetPage = 1;
            refresh();
        }, 250);
    }

    async function setMode(next, options) {
        const manual = Boolean(options && options.manual);
        const keepFilters = Boolean(options && options.keepFilters);
        const keepSidebar = Boolean(options && options.keepSidebar);
        if ((addGhostOpen || addGhost) && next !== mode && !keepSidebar) {
            askLeaveAddGhost(() => setMode(next, options));
            return;
        }
        if ((civitaiGhostOpen || civitaiGhost) && next !== mode && !keepSidebar) {
            askLeaveCivitai(() => setMode(next, options));
            return;
        }
        if (!batchStage.hidden && next !== mode) {
            return;
        }
        if (next === mode) {
            if (keepFilters) {
                setPageOfMode(1);
                refresh();
            }
            return;
        }
        mode = next;
        const loras = mode === "loras";
        const models = mode === "models";
        viewer.classList.toggle("is-loras", loras);
        viewer.classList.toggle("is-models", models);
        sidebar.classList.toggle("is-model-detail", models);
        modeAssets.classList.toggle("is-selected", mode === "assets");
        modeLoras.classList.toggle("is-selected", loras);
        modeModels.classList.toggle("is-selected", models);
        modeAssetTab.classList.toggle("is-selected", mode === "assets");
        modeLoraTab.classList.toggle("is-selected", loras);
        modeModelTab.classList.toggle("is-selected", models);
        modeAssets.setAttribute("aria-selected", mode === "assets" ? "true" : "false");
        modeLoras.setAttribute("aria-selected", loras ? "true" : "false");
        modeModels.setAttribute("aria-selected", models ? "true" : "false");
        modeSwitch.dataset.index = models ? "2" : loras ? "1" : "0";
        searchInput.placeholder = "Search...";
        sidebarFind.placeholder = "Search...";
        layerFind.placeholder = "Search...";
        modelLayerFind.placeholder = "Search...";
        assetLayerFind.placeholder = "Search...";
        if (mode !== "assets") {
            filterPanel.hidden = true;
            filtersToggle.setAttribute("aria-expanded", "false");
        }
        if (keepFilters) {
            setPageOfMode(1);
        }
        if (manual) {
            clearLibraryInputs();
            filterPanel.hidden = true;
            filtersToggle.setAttribute("aria-expanded", "false");
            batchPanel.hidden = true;
            batchToggle.setAttribute("aria-expanded", "false");
        }
        closeUpload();
        closeBatchDialog();
        closeLoraDialog();
        closeModelDialog();
        closeCivitaiDialog();
        closeTagSheet();
        closeConfirm();
        closeInfo();
        if (mode === "assets") {
            await loadLoraFilterOptions();
            await loadModelFilterOptions();
        }
        refresh(keepSidebar ? { keepOpen: true } : undefined);
    }

    function clearLibraryInputs() {
        window.clearTimeout(searchTimer);
        searchInput.value = "";
        appliedSearch = "";
        assetPage = 1;
        loraPage = 1;
        modelPage = 1;
        markQuery(searchInput, "", true);
        typeInput.value = "";
        loraFilter.value = "";
        modelFilter.value = "";
        tagFilter.value = "";
        widthInput.value = "";
        heightInput.value = "";
    }

    function clearFilters() {
        window.clearTimeout(searchTimer);
        typeInput.value = "";
        loraFilter.value = "";
        modelFilter.value = "";
        tagFilter.value = "";
        widthInput.value = "";
        heightInput.value = "";
        assetPage = 1;
        filterPanel.hidden = true;
        filtersToggle.setAttribute("aria-expanded", "false");
        refresh();
    }

    function exploreLora(uniqueName) {
        const go = () => {
            ensureLoraOption(uniqueName);
            filterPanel.hidden = false;
            filtersToggle.setAttribute("aria-expanded", "true");
            filtersToggle.setAttribute("aria-controls", "filter-panel");
            setMode("assets", { keepFilters: true });
        };
        if (addGhostOpen || addGhost) {
            askLeaveAddGhost(go);
            return;
        }
        if (civitaiGhostOpen || civitaiGhost) {
            askLeaveCivitai(go);
            return;
        }
        if (!closeSidebar()) {
            return;
        }
        go();
    }

    function exploreModel(uniqueName) {
        const go = () => {
            ensureModelOption(uniqueName);
            filterPanel.hidden = false;
            filtersToggle.setAttribute("aria-expanded", "true");
            filtersToggle.setAttribute("aria-controls", "filter-panel");
            setMode("assets", { keepFilters: true });
        };
        if (addGhostOpen || addGhost) {
            askLeaveAddGhost(go);
            return;
        }
        if (civitaiGhostOpen || civitaiGhost) {
            askLeaveCivitai(go);
            return;
        }
        if (!closeSidebar()) {
            return;
        }
        go();
    }

    function setSidebarOpen(open) {
        const ghost = ghostSidebar();
        sidebar.hidden = !open;
        scrim.hidden = !open;
        sidebarExport.hidden = !open || ghost || mode !== "assets" || !(activeItem && activeItem.hasWorkflow);
        sidebarPublish.hidden = !open || ghost || mode !== "assets";
        sidebarDownload.hidden = !open || ghost || mode !== "assets";
        place.hidden = !open || addGhostOpen || civitaiGhostOpen;
        libraryMenu.hidden = open;
        if (open) {
            requestAnimationFrame(() => {
                fitLoraNames(sidebarPayload);
                layoutTagRows(sidebar);
            });
            if (batchGhost) {
                renderBatchPlace();
            } else if (!addGhostOpen && !civitaiGhostOpen) {
                loadPlace();
            }
        } else {
            placeTicket += 1;
            placeBody = null;
        }
        syncAddGhostActions();
    }

    function setToolEditing(root, on) {
        root.classList.toggle("is-editing", on);
        for (const button of root.querySelectorAll(".view-action")) {
            button.hidden = on;
        }
        for (const button of root.querySelectorAll(".edit-action")) {
            button.hidden = !on;
        }
        for (const button of root.querySelectorAll(".sidebar-tools button")) {
            if (button.classList.contains("sidebar-x") || button.classList.contains("view-action") || button.classList.contains("edit-action")) {
                continue;
            }
            button.disabled = on;
        }
        const find = root.querySelector(".sidebar-find");
        if (find) {
            find.disabled = on;
        }
        if (root === sidebar) {
            syncAddGhostActions();
        }
    }

    function showThumbnailChoice(slot, container, file, savedUrl, alt, kind) {
        if (previewUrls[slot]) {
            URL.revokeObjectURL(previewUrls[slot]);
            previewUrls[slot] = null;
        }
        if (file) {
            previewUrls[slot] = URL.createObjectURL(file);
            showStill(container, previewUrls[slot], alt, "");
        } else {
            showStill(container, savedUrl, alt, savedUrl ? "" : kind);
        }
        applyBlur();
    }

    function releasePreview(slot) {
        const url = previewUrls[slot];
        if (!url) {
            return;
        }
        URL.revokeObjectURL(url);
        previewUrls[slot] = null;
        if (slot === "sidebar" && activeItem && mode !== "assets") {
            const kind = mode === "models" ? "model" : "lora";
            showStill(sidebarMedia, activeUrl, activeItem.displayName || (kind === "model" ? "Model" : "LoRA"), activeUrl ? "" : kind);
        } else if (slot === "layer" && layerItem) {
            showStill(layerMedia, layerUrl, layerItem.displayName || "LoRA", layerUrl ? "" : "lora");
        } else if (slot === "model" && modelLayerItem) {
            showStill(modelLayerMedia, modelLayerUrl, modelLayerItem.displayName || "Model", modelLayerUrl ? "" : "model");
        }
    }

    function exitEdit() {
        closeTagPicker();
        editing = false;
        setToolEditing(sidebar, false);
        editForm.hidden = true;
        loraEditForm.hidden = true;
        modelEditForm.hidden = true;
        sidebarPayload.hidden = false;
        setFormError(editError, editShow, "", 0);
        loraEditError.textContent = "";
        modelEditError.textContent = "";
        saveButton.disabled = false;
        saveButton.setAttribute("form", "edit-form");
        editReferences.hidden = true;
        clearReferenceRows(editReferenceHost);
        releasePreview("sidebar");
        applyBlur();
        syncPlaceLock();
        requestAnimationFrame(() => fitLoraNames(sidebarPayload));
    }

    function wireAddVersion(button, panel, focus) {
        if (!button || !panel) {
            return;
        }
        button.addEventListener("click", () => {
            panel.hidden = false;
            if (focus) {
                focus.focus();
            }
        });
    }

    function resetVersionEditor(section, versionInput, panel, nameInput, filenameInput, nsfwInput, item) {
        if (versionInput) {
            versionInput.value = item && item.versionName || "";
        }
        if (panel) {
            panel.hidden = true;
        }
        if (nameInput) {
            nameInput.value = "";
        }
        if (filenameInput) {
            filenameInput.value = "";
        }
        if (nsfwInput) {
            nsfwInput.checked = false;
        }
        if (section) {
            section.hidden = false;
        }
    }

    function lockRecipeForm(form, locked) {
        if (!form) {
            return;
        }
        for (const field of form.querySelectorAll("input, textarea, button")) {
            const currentNsfw = field.type === "checkbox" && /-nsfw$/.test(field.id) && field.id.indexOf("new-") < 0;
            field.disabled = Boolean(locked) && !currentNsfw;
        }
    }

    function bindRecipeEdit(form, section, item) {
        const imported = Boolean(item && item.civitaiModelId);
        if (section) {
            section.hidden = imported || civitaiGhostOpen;
        }
        lockRecipeForm(form, imported && !civitaiGhostOpen);
    }

    function readNewVersion(nameInput, filenameInput, lengthMessage) {
        const versionName = nameInput.value.trim();
        const filename = filenameInput.value.trim();
        if (!versionName) {
            return { error: "Version name is required." };
        }
        if (!filename) {
            return { error: "Filename is required." };
        }
        if (versionName.length > 500 || filename.length > 500) {
            return { error: lengthMessage };
        }
        return { versionName: versionName, filename: filename };
    }

    async function postRecipeVersion(root, sourceId, body) {
        return fetch(root + sourceId + "/versions", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(body)
        });
    }

    function entityRemovalCopy(noun, item) {
        const many = item && Array.isArray(item.versions) && item.versions.length > 1;
        if (noun === "model") {
            return ["Delete this model?", many ? "Every version of this model will be removed." : "This model will be removed."];
        }
        return ["Delete this LoRA?", many ? "Every version of this LoRA will be removed." : "This LoRA will be removed."];
    }

    async function enterEdit() {
        if (batchSaving || !activeItem || editing || editLoading) {
            return;
        }
        if (mode === "loras") {
            enterLoraEdit();
            return;
        }
        if (mode === "models") {
            enterModelEdit();
            return;
        }
        if (activeItem.type === "video" && !ghostSidebar()) {
            editLoading = true;
            const references = await loadFullReferences(activeItem.id);
            editLoading = false;
            if (!activeItem || editing) {
                return;
            }
            if (!references) {
                status.textContent = "The references could not be loaded.";
                return;
            }
            activeItem.references = references;
        }
        editing = true;
        editNsfw.checked = Boolean(activeItem.nsfw);
        editComment.value = activeItem.comment || "";
        loadEditorTags(editForm, activeItem);
        setFormError(editError, editShow, "", 0);
        if (activeItem.type === "video") {
            editReferences.hidden = false;
            if (ghostSidebar()) {
                seedGhostReferences(ghostByKey(activeItem.id));
            } else {
                seedEditReferences(activeItem);
            }
        } else {
            editReferences.hidden = true;
            clearReferenceRows(editReferenceHost);
        }
        setToolEditing(sidebar, true);
        sidebarPayload.hidden = true;
        loraEditForm.hidden = true;
        modelEditForm.hidden = true;
        editForm.hidden = false;
        saveButton.setAttribute("form", "edit-form");
        applyBlur();
        syncPlaceLock();
        editNsfw.focus();
    }

    function enterLoraEdit() {
        editing = true;
        loraEditDisplay.value = activeItem.displayName || "";
        loraEditUnique.value = activeItem.filename || "";
        loraEditPrompt.value = activeItem.prompt || "";
        loraEditComment.value = activeItem.comment || "";
        loraEditBase.value = activeItem.baseModel || "";
        loraEditDownload.value = activeItem.downloadUrl || "";
        loraEditNsfw.checked = Boolean(activeItem.nsfw);
        resetVersionEditor(null, loraEditVersion, loraEditNewVersion, loraEditNewName, loraEditNewFilename, loraEditNewNsfw, activeItem);
        loraEditFile.value = "";
        loraEditFileName.textContent = ghostFileLabel(activeItem);
        loraEditError.textContent = "";
        bindRecipeEdit(loraEditForm, document.querySelector("#lora-edit-version-section"), activeItem);
        setToolEditing(sidebar, true);
        sidebarPayload.hidden = true;
        editForm.hidden = true;
        modelEditForm.hidden = true;
        loraEditForm.hidden = false;
        saveButton.setAttribute("form", "lora-edit-form");
        applyBlur();
        syncPlaceLock();
        loraEditDisplay.focus();
    }

    function enterModelEdit() {
        editing = true;
        modelEditDisplay.value = activeItem.displayName || "";
        modelEditUnique.value = activeItem.filename || "";
        modelEditBase.value = activeItem.baseModel || "";
        modelEditDownload.value = activeItem.downloadUrl || "";
        modelEditComment.value = activeItem.comment || "";
        modelEditNsfw.checked = Boolean(activeItem.nsfw);
        fillResolutions(modelEditResolutions, activeItem.resolutions);
        resetVersionEditor(null, modelEditVersion, modelEditNewVersion, modelEditNewName, modelEditNewFilename, modelEditNewNsfw, activeItem);
        modelEditFile.value = "";
        modelEditFileName.textContent = ghostFileLabel(activeItem);
        modelEditError.textContent = "";
        bindRecipeEdit(modelEditForm, document.querySelector("#model-edit-version-section"), activeItem);
        setToolEditing(sidebar, true);
        sidebarPayload.hidden = true;
        editForm.hidden = true;
        loraEditForm.hidden = true;
        modelEditForm.hidden = false;
        saveButton.setAttribute("form", "model-edit-form");
        applyBlur();
        syncPlaceLock();
        modelEditDisplay.focus();
    }

    function releaseActive() {
        hideLoraTip();
        closeLayer();
        closeModelLayer();
        closeAssetLayer();
        closeLightbox();
        exitEdit();
        if (activeUrl) {
            URL.revokeObjectURL(activeUrl);
            activeUrl = null;
        }
        activeItem = null;
        revealed = false;
        sidebarMedia.replaceChildren();
        delete sidebarMedia.dataset.placeholder;
        sidebarPayload.replaceChildren();
        clearSidebarTitle(sidebarTitle);
        sidebarFind.value = "";
        markSearch(sidebarFind, true);
        applyBlur();
        setSidebarOpen(false);
    }

    function applyBlur() {
        let sidebarNsfw = Boolean(activeItem && activeItem.nsfw);
        if (editing && mode === "assets") {
            sidebarNsfw = editNsfw.checked;
        } else if (editing && mode === "loras") {
            sidebarNsfw = loraEditNsfw.checked;
        } else if (editing && mode === "models") {
            sidebarNsfw = modelEditNsfw.checked;
        }
        const sidebarPlaceholder = sidebarMedia.dataset.placeholder === "true";
        const blurOn = nsfwBlurInput.checked && sidebarNsfw && !revealed && !sidebarPlaceholder;
        sidebarMedia.classList.toggle("is-blurred", blurOn);
        revealButton.hidden = !(nsfwBlurInput.checked && sidebarNsfw && !sidebarPlaceholder);
        revealButton.setAttribute("aria-pressed", revealed ? "true" : "false");
        const noun = mode === "loras" ? "LoRA" : mode === "models" ? "model" : "file";
        revealButton.setAttribute("aria-label", revealed ? "Blur this " + noun : "Show this " + noun);
        const layerIsNsfw = layerEditing ? layerNsfw.checked : Boolean(layerItem && layerItem.nsfw);
        const layerPlaceholder = layerMedia.dataset.placeholder === "true";
        const layerBlur = nsfwBlurInput.checked && layerIsNsfw && !layerRevealed && !layerPlaceholder;
        layerMedia.classList.toggle("is-blurred", layerBlur);
        layerReveal.hidden = !(nsfwBlurInput.checked && layerIsNsfw && !layerPlaceholder);
        layerReveal.setAttribute("aria-pressed", layerRevealed ? "true" : "false");
        layerReveal.setAttribute("aria-label", layerRevealed ? "Blur this LoRA" : "Show this LoRA");
        const modelLayerIsNsfw = modelLayerEditing ? modelLayerNsfw.checked : Boolean(modelLayerItem && modelLayerItem.nsfw);
        const modelLayerPlaceholder = modelLayerMedia.dataset.placeholder === "true";
        const modelLayerBlur = nsfwBlurInput.checked && modelLayerIsNsfw && !modelLayerRevealed && !modelLayerPlaceholder;
        modelLayerMedia.classList.toggle("is-blurred", modelLayerBlur);
        modelLayerReveal.hidden = !(nsfwBlurInput.checked && modelLayerIsNsfw && !modelLayerPlaceholder);
        modelLayerReveal.setAttribute("aria-pressed", modelLayerRevealed ? "true" : "false");
        modelLayerReveal.setAttribute("aria-label", modelLayerRevealed ? "Blur this model" : "Show this model");
        const assetNsfw = Boolean(assetLayerItem && assetLayerItem.nsfw);
        const assetBlur = nsfwBlurInput.checked && assetNsfw && !assetLayerRevealed;
        assetLayerMedia.classList.toggle("is-blurred", assetBlur);
        assetLayerReveal.hidden = !(nsfwBlurInput.checked && assetNsfw);
        assetLayerReveal.setAttribute("aria-pressed", assetLayerRevealed ? "true" : "false");
        assetLayerReveal.setAttribute("aria-label", assetLayerRevealed ? "Blur this file" : "Show this file");
        if (assetBlur) {
            const video = assetLayerMedia.querySelector("video");
            if (video) {
                video.pause();
            }
        }
        blurCardFrames(cards, noun);
        blurCardFrames(batchCards, "file");
        blurCardFrames(place, noun);
        blurCardFrames(referencePickerCards, noun);
        applyReferenceBlur();
    }

    function blurCardFrames(root, noun) {
        if (!root) {
            return;
        }
        for (const frame of root.querySelectorAll(".thumb-frame")) {
            const image = frame.querySelector(".thumb");
            const eye = frame.querySelector(".reveal");
            const card = frame.closest(".card");
            const id = card ? card.dataset.id : frame.dataset.id;
            if (!image || !id) {
                continue;
            }
            const nsfw = image.dataset.nsfw === "true";
            const shown = revealedIds.has((card && card.dataset.reveal) || frame.dataset.reveal || revealKey(id));
            image.classList.toggle("is-blurred", nsfwBlurInput.checked && nsfw && !shown);
            if (!eye) {
                continue;
            }
            eye.hidden = !(nsfwBlurInput.checked && nsfw);
            eye.setAttribute("aria-pressed", shown ? "true" : "false");
            eye.setAttribute("aria-label", shown ? "Blur this " + noun : "Show this " + noun);
        }
    }

    function revealKey(id) {
        const prefix = mode === "loras" ? "lora:" : mode === "models" ? "model:" : "asset:";
        return prefix + id;
    }

    function setCardRevealed(item, shown) {
        const key = revealKey(item.id);
        if (shown) {
            revealedIds.add(key);
        } else {
            revealedIds.delete(key);
        }
    }

    function closeSidebar() {
        if (batchGhost) {
            closeBatchGhost();
            return true;
        }
        if (civitaiGhostOpen || civitaiGhost) {
            closeCivitai(false);
            return false;
        }
        if (addGhostOpen || addGhost) {
            closeAddGhost(false);
            return false;
        }
        if (contentRequest) {
            contentRequest.abort();
            contentRequest = null;
        }
        loadTicket += 1;
        releaseActive();
        for (const card of cards.querySelectorAll(".card")) {
            card.classList.remove("is-open");
        }
        for (const button of cards.querySelectorAll(".card .card-name")) {
            button.disabled = false;
        }
        return true;
    }

    function closeLightbox() {
        lightbox.hidden = true;
        lightbox.classList.remove("is-zoomable", "is-zoomed", "is-dragging");
        lightboxZoomed = false;
        lightboxDrag = null;
        lightboxIgnoreClick = false;
        lightboxImage.onload = null;
        lightboxImage.removeAttribute("src");
        lightboxImage.alt = "";
        lightboxImage.style.width = "";
        lightboxImage.style.height = "";
        lightboxImage.style.transform = "";
    }

    function openLightbox(url, alt) {
        lightboxZoomed = false;
        lightboxDrag = null;
        lightboxIgnoreClick = false;
        lightboxX = 0;
        lightboxY = 0;
        lightbox.classList.remove("is-zoomable", "is-zoomed", "is-dragging");
        lightboxImage.onload = () => {
            if (!lightbox.hidden) {
                layoutLightbox(false);
            }
        };
        lightboxImage.alt = alt || "";
        lightboxImage.src = url;
        lightbox.hidden = false;
        lightboxClose.focus();
        if (lightboxImage.complete && lightboxImage.naturalWidth) {
            layoutLightbox(false);
        }
    }

    function lightboxStageSize() {
        return {
            width: lightbox.clientWidth,
            height: lightbox.clientHeight
        };
    }

    function lightboxExceedsScreen() {
        const stage = lightboxStageSize();
        return lightboxImage.naturalWidth > stage.width || lightboxImage.naturalHeight > stage.height;
    }

    function lightboxShownSize() {
        return {
            width: parseFloat(lightboxImage.style.width) || 0,
            height: parseFloat(lightboxImage.style.height) || 0
        };
    }

    function clampLightboxPosition() {
        const stage = lightboxStageSize();
        const shown = lightboxShownSize();
        if (shown.width <= stage.width) {
            lightboxX = (stage.width - shown.width) / 2;
        } else {
            lightboxX = Math.min(0, Math.max(stage.width - shown.width, lightboxX));
        }
        if (shown.height <= stage.height) {
            lightboxY = (stage.height - shown.height) / 2;
        } else {
            lightboxY = Math.min(0, Math.max(stage.height - shown.height, lightboxY));
        }
    }

    function applyLightboxPosition() {
        lightboxImage.style.transform = "translate(" + lightboxX + "px, " + lightboxY + "px)";
    }

    function layoutLightbox(zoomed) {
        const naturalWidth = lightboxImage.naturalWidth;
        const naturalHeight = lightboxImage.naturalHeight;
        if (!naturalWidth || !naturalHeight) {
            return;
        }
        const stage = lightboxStageSize();
        const exceeds = naturalWidth > stage.width || naturalHeight > stage.height;
        const showFull = Boolean(zoomed) && exceeds;
        lightboxZoomed = showFull;
        lightbox.classList.toggle("is-zoomed", showFull);
        lightbox.classList.toggle("is-zoomable", exceeds && !showFull);
        if (showFull) {
            lightboxImage.style.width = naturalWidth + "px";
            lightboxImage.style.height = naturalHeight + "px";
        } else {
            const scale = Math.min(stage.width / naturalWidth, stage.height / naturalHeight, 1);
            lightboxImage.style.width = (naturalWidth * scale) + "px";
            lightboxImage.style.height = (naturalHeight * scale) + "px";
            lightboxX = 0;
            lightboxY = 0;
        }
        clampLightboxPosition();
        applyLightboxPosition();
    }

    function endLightboxDrag(event) {
        if (!lightboxDrag || event.pointerId !== lightboxDrag.pointerId) {
            return;
        }
        const moved = lightboxDrag.moved;
        lightboxDrag = null;
        lightbox.classList.remove("is-dragging");
        if (lightboxImage.hasPointerCapture(event.pointerId)) {
            lightboxImage.releasePointerCapture(event.pointerId);
        }
        if (moved) {
            lightboxIgnoreClick = true;
            window.setTimeout(() => {
                lightboxIgnoreClick = false;
            }, 0);
        }
    }

    function openUpload() {
        leaveBatchPick();
        closeBatchDialog();
        if (mode === "loras") {
            openLoraDialog();
            return;
        }
        if (mode === "models") {
            openModelDialog();
            return;
        }
        uploadForm.reset();
        clearEditorTags(uploadForm);
        uploadFileName.textContent = "No file chosen";
        setFormError(uploadError, uploadShow, "", 0);
        uploadSubmit.disabled = false;
        clearUploadPreview();
        uploadDialog.hidden = false;
        uploadBrowse.focus();
    }

    function closeUpload() {
        uploadLoadMark.hidden = true;
        uploadDialog.hidden = true;
        closeReferencePicker();
        closeTagPicker();
        uploadForm.reset();
        clearEditorTags(uploadForm);
        uploadFileName.textContent = "No file chosen";
        setFormError(uploadError, uploadShow, "", 0);
        clearUploadPreview();
    }

    function chosenFileIsVideo(file) {
        const type = (file.type || "").toLowerCase();
        if (type.startsWith("video/")) {
            return true;
        }
        if (type.startsWith("image/")) {
            return false;
        }
        return /\.(mp4|webm|mov|mkv|m4v|avi)$/i.test(file.name || "");
    }

    function clearUploadPreview() {
        const video = uploadPreviewMedia.querySelector("video");
        if (video) {
            video.pause();
            video.removeAttribute("src");
            video.load();
        }
        uploadPreviewMedia.replaceChildren();
        uploadPreviewMedia.classList.remove("is-blurred");
        uploadPreview.hidden = true;
        if (uploadPreviewUrl) {
            URL.revokeObjectURL(uploadPreviewUrl);
            uploadPreviewUrl = null;
        }
        uploadPreviewShown = false;
        uploadReveal.hidden = true;
        uploadReveal.setAttribute("aria-pressed", "false");
        uploadReveal.setAttribute("aria-label", "Show this file");
        syncUploadMode();
    }

    function showUploadPreview(file) {
        const playing = uploadPreviewMedia.querySelector("video");
        if (playing) {
            playing.pause();
            playing.removeAttribute("src");
            playing.load();
        }
        uploadPreviewMedia.replaceChildren();
        if (uploadPreviewUrl) {
            URL.revokeObjectURL(uploadPreviewUrl);
            uploadPreviewUrl = null;
        }
        if (!file) {
            clearUploadPreview();
            return;
        }
        const url = URL.createObjectURL(file);
        uploadPreviewUrl = url;
        if (chosenFileIsVideo(file)) {
            const video = document.createElement("video");
            video.controls = true;
            video.playsInline = true;
            video.src = url;
            uploadPreviewMedia.append(video);
        } else {
            const image = document.createElement("img");
            image.alt = "";
            image.src = url;
            uploadPreviewMedia.append(image);
        }
        uploadPreview.hidden = false;
        uploadPreviewShown = false;
        applyUploadPreviewBlur();
        syncUploadMode();
    }

    function applyUploadPreviewBlur() {
        const censor = !uploadPreview.hidden && uploadNsfw.checked;
        const blurred = censor && !uploadPreviewShown;
        uploadPreviewMedia.classList.toggle("is-blurred", blurred);
        uploadReveal.hidden = !censor;
        uploadReveal.setAttribute("aria-pressed", uploadPreviewShown ? "true" : "false");
        uploadReveal.setAttribute("aria-label", uploadPreviewShown ? "Blur this file" : "Show this file");
        if (blurred) {
            const video = uploadPreviewMedia.querySelector("video");
            if (video) {
                video.pause();
            }
        }
        applyReferenceBlur();
    }

    function syncUploadMode() {
        const file = uploadFile.files && uploadFile.files[0];
        const video = Boolean(file) && chosenFileIsVideo(file);
        uploadReferences.hidden = !video;
        uploadSubmit.textContent = video ? "Upload Video" : "Add";
        if (!video) {
            clearReferenceRows(uploadReferenceHost);
        }
    }

    function clearReferenceRows(host) {
        if (referencePickerHost === host) {
            closeReferencePicker();
        }
        for (const row of host.rows) {
            revokeReferenceUrl(row);
            row.element.remove();
        }
        host.rows = [];
    }

    function revokeReferenceUrl(row) {
        if (typeof row.url === "string" && row.url.indexOf("blob:") === 0) {
            URL.revokeObjectURL(row.url);
        }
        row.url = null;
    }

    function fileLooksLikeImage(file) {
        const type = (file.type || "").toLowerCase();
        if (type.indexOf("video/") === 0) {
            return false;
        }
        if (type.indexOf("image/") === 0) {
            return true;
        }
        return /\.(png|jpe?g|gif|bmp|webp|tiff?)$/i.test(file.name || "");
    }

    function imageMime(name) {
        const lower = String(name || "").toLowerCase();
        if (lower.endsWith(".png")) {
            return "image/png";
        }
        if (lower.endsWith(".jpg") || lower.endsWith(".jpeg")) {
            return "image/jpeg";
        }
        if (lower.endsWith(".gif")) {
            return "image/gif";
        }
        if (lower.endsWith(".bmp")) {
            return "image/bmp";
        }
        if (lower.endsWith(".webp")) {
            return "image/webp";
        }
        if (lower.endsWith(".tif") || lower.endsWith(".tiff")) {
            return "image/tiff";
        }
        return "application/octet-stream";
    }

    function videoMime(name) {
        const lower = String(name || "").toLowerCase();
        if (lower.endsWith(".mp4") || lower.endsWith(".m4v")) {
            return "video/mp4";
        }
        if (lower.endsWith(".webm")) {
            return "video/webm";
        }
        if (lower.endsWith(".mov")) {
            return "video/quicktime";
        }
        if (lower.endsWith(".mkv")) {
            return "video/x-matroska";
        }
        if (lower.endsWith(".avi")) {
            return "video/x-msvideo";
        }
        return "application/octet-stream";
    }

    function referenceUploadFile(file) {
        const type = (file.type || "").toLowerCase();
        if (type.indexOf("image/") === 0) {
            return file;
        }
        return new File([file], file.name, { type: imageMime(file.name) });
    }

    function addReferenceRow(host) {
        const row = createReferenceRow(host, "0");
        paintReferenceRow(row);
        const choose = row.element.querySelector(".reference-upload");
        if (choose) {
            choose.focus();
        }
    }

    function createReferenceRow(host, role) {
        const row = {
            id: ++referenceRowId,
            host: host,
            kind: "",
            file: null,
            item: null,
            role: role || "0",
            url: null,
            shown: false,
            previewToken: 0,
            element: document.createElement("div")
        };
        row.element.className = "reference-row";
        host.rows.push(row);
        host.container.append(row.element);
        return row;
    }

    function seedEditReferences(item) {
        clearReferenceRows(editReferenceHost);
        const references = Array.isArray(item.references) ? item.references : [];
        for (const reference of references) {
            const row = createReferenceRow(editReferenceHost, String(reference.role ?? 0));
            row.kind = "asset";
            row.item = {
                id: reference.imageId,
                fileName: reference.fileName || "Image",
                nsfw: Boolean(reference.nsfw),
                thumbnail: reference.thumbnail || ""
            };
            row.url = row.item.thumbnail;
            row.previewToken = 1;
            paintReferenceRow(row);
            if (!row.url) {
                loadReferencePreview(row, row.item, row.previewToken);
            }
        }
    }

    function removeReferenceRow(row) {
        const host = row.host;
        if (referencePickerRow === row) {
            closeReferencePicker();
        }
        revokeReferenceUrl(row);
        row.element.remove();
        host.rows = host.rows.filter((item) => item !== row);
    }

    function changeReferenceImage(row) {
        if (referencePickerRow === row) {
            closeReferencePicker();
        }
        revokeReferenceUrl(row);
        row.kind = "";
        row.file = null;
        row.item = null;
        row.shown = false;
        row.previewToken = (row.previewToken || 0) + 1;
        paintReferenceRow(row);
        const choose = row.element.querySelector(".reference-upload");
        if (choose) {
            choose.focus();
        }
    }

    function paintReferenceRow(row) {
        row.element.replaceChildren();
        row.element.append(referenceBar(row));
        if (row.kind !== "file" && row.kind !== "asset") {
            row.element.append(referenceChoice(row));
            return;
        }
        row.element.append(referenceChosen(row));
        applyReferenceBlur();
    }

    function referenceBar(row) {
        const bar = document.createElement("div");
        bar.className = "reference-row-bar";
        const label = document.createElement("span");
        label.className = "reference-row-label";
        label.textContent = "Reference";
        bar.append(label, referenceRemoveButton(row));
        return bar;
    }

    function referenceChoice(row) {
        const choice = document.createElement("div");
        choice.className = "reference-choice";
        const input = document.createElement("input");
        input.type = "file";
        input.accept = "image/*";
        input.addEventListener("change", () => {
            const file = input.files && input.files[0];
            if (!file) {
                return;
            }
            acceptReferenceFile(row, file);
        });
        const uploadButton = document.createElement("button");
        uploadButton.type = "button";
        uploadButton.className = "reference-upload";
        uploadButton.textContent = "Upload image";
        uploadButton.addEventListener("click", () => input.click());
        const or = document.createElement("span");
        or.className = "reference-or";
        or.textContent = "or";
        const selectButton = document.createElement("button");
        selectButton.type = "button";
        selectButton.className = "reference-select";
        selectButton.textContent = "Select from library";
        selectButton.addEventListener("click", () => openReferencePicker(row.host, row));
        choice.append(input, uploadButton, or, selectButton);
        return choice;
    }

    function referenceChosen(row) {
        const chosen = document.createElement("div");
        chosen.className = "reference-chosen";
        const preview = document.createElement("div");
        preview.className = "add-preview reference-thumb";
        const media = document.createElement("div");
        media.className = "add-preview-media";
        if (row.url) {
            const image = document.createElement("img");
            image.alt = "";
            image.src = row.url;
            media.append(image);
        }
        const eye = document.createElement("button");
        eye.type = "button";
        eye.className = "reveal";
        eye.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" fill="none" stroke="currentColor" stroke-width="2" /><circle cx="12" cy="12" r="3" fill="currentColor" /><path class="reveal-slash" d="M4 20 L20 4" fill="none" stroke="currentColor" stroke-width="2" /></svg>';
        eye.addEventListener("click", () => {
            row.shown = !row.shown;
            applyReferenceBlur();
        });
        preview.append(media, eye);
        const meta = document.createElement("div");
        meta.className = "reference-meta";
        const name = document.createElement("span");
        name.className = "reference-name";
        name.textContent = referenceRowName(row);
        name.title = referenceRowName(row);
        const roleLabel = document.createElement("label");
        roleLabel.className = "reference-role";
        roleLabel.append(document.createTextNode("Role"));
        const role = document.createElement("select");
        role.innerHTML = '<option value="0">First frame</option><option value="1">Last frame</option><option value="2">Other reference</option>';
        role.value = row.role || "0";
        role.addEventListener("change", () => {
            row.role = role.value;
        });
        roleLabel.append(role);
        const change = document.createElement("button");
        change.type = "button";
        change.className = "reference-change";
        change.textContent = "Change image";
        change.addEventListener("click", () => changeReferenceImage(row));
        meta.append(name, roleLabel, change);
        chosen.append(preview, meta);
        return chosen;
    }

    function referenceRemoveButton(row) {
        const remove = document.createElement("button");
        remove.type = "button";
        remove.className = "reference-remove";
        remove.setAttribute("aria-label", "Remove reference");
        remove.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6 L18 18 M18 6 L6 18" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" /></svg>';
        remove.addEventListener("click", () => removeReferenceRow(row));
        return remove;
    }

    function referenceRowName(row) {
        if (row.file && row.file.name) {
            return row.file.name;
        }
        if (row.item && row.item.fileName) {
            return row.item.fileName;
        }
        return "Image";
    }

    function acceptReferenceFile(row, file) {
        const errorEl = row.host.errorEl;
        if (!fileLooksLikeImage(file)) {
            errorEl.textContent = "Reference files must be images.";
            return;
        }
        errorEl.textContent = "";
        revokeReferenceUrl(row);
        row.kind = "file";
        row.file = file;
        row.item = null;
        row.shown = false;
        row.url = URL.createObjectURL(file);
        row.previewToken = (row.previewToken || 0) + 1;
        paintReferenceRow(row);
    }

    function acceptReferenceAsset(row, item) {
        row.host.errorEl.textContent = "";
        revokeReferenceUrl(row);
        row.kind = "asset";
        row.file = null;
        row.item = item;
        row.shown = false;
        row.url = item.thumbnail || "";
        row.previewToken = (row.previewToken || 0) + 1;
        const token = row.previewToken;
        paintReferenceRow(row);
        if (!row.url) {
            loadReferencePreview(row, item, token);
        }
    }

    async function loadReferencePreview(row, item, token) {
        try {
            const response = await fetch(withHide("/api/files/" + item.id + "/content"));
            if (!response.ok || row.previewToken !== token) {
                return;
            }
            const blob = await response.blob();
            if (row.previewToken !== token) {
                return;
            }
            row.url = URL.createObjectURL(blob);
            paintReferenceRow(row);
        } catch (error) {
            return;
        }
    }

    function referenceCensor(row) {
        if (row.kind === "file") {
            return row.host.nsfwChecked();
        }
        if (row.kind === "asset") {
            return Boolean(row.item && row.item.nsfw) && nsfwBlurInput.checked;
        }
        return false;
    }

    function applyReferenceBlur() {
        for (const host of [uploadReferenceHost, editReferenceHost]) {
            for (const row of host.rows) {
                const media = row.element.querySelector(".add-preview-media");
                const eye = row.element.querySelector(".reveal");
                if (!media) {
                    continue;
                }
                const censor = referenceCensor(row);
                media.classList.toggle("is-blurred", censor && !row.shown);
                if (!eye) {
                    continue;
                }
                eye.hidden = !censor;
                eye.setAttribute("aria-pressed", row.shown ? "true" : "false");
                eye.setAttribute("aria-label", row.shown ? "Blur this file" : "Show this file");
            }
        }
    }

    function packReferences(host) {
        const references = [];
        const files = [];
        for (const row of host.rows) {
            const role = Number(row.role);
            if (row.kind === "file") {
                if (!row.file || !fileLooksLikeImage(row.file)) {
                    return { references: references, files: files, error: "Reference files must be images." };
                }
                references.push({ source: "file", role: role });
                files.push(referenceUploadFile(row.file));
            } else if (row.kind === "asset" && row.item && row.item.id) {
                references.push({ source: "asset", imageId: row.item.id, role: role });
            } else {
                return { references: references, files: files, error: "Finish each reference or remove it." };
            }
        }
        return { references: references, files: files, error: "" };
    }

    async function loadFullReferences(id) {
        try {
            const response = await fetch("/api/files/" + id);
            if (!response.ok) {
                return null;
            }
            const item = await response.json();
            return Array.isArray(item.references) ? item.references : [];
        } catch (error) {
            return null;
        }
    }

    function copySelectOptions(from, to, keepValue) {
        const selected = keepValue ? to.value : "";
        to.replaceChildren();
        for (const option of from.options) {
            to.append(option.cloneNode(true));
        }
        const match = selected && [...to.options].some((option) => option.value === selected);
        to.value = match ? selected : "";
    }

    function openReferencePicker(host, row) {
        referencePickerHost = host;
        referencePickerRow = row;
        copySelectOptions(loraFilter, referenceLora, false);
        copySelectOptions(modelFilter, referenceModel, false);
        referenceSearch.value = "";
        appliedReferenceSearch = "";
        referencePage = 1;
        markQuery(referenceSearch, "", true);
        referenceType.value = "image";
        referenceType.disabled = true;
        referenceLora.value = "";
        referenceModel.value = "";
        referenceWidth.value = "";
        referenceHeight.value = "";
        referencePickerCards.replaceChildren();
        referenceStatus.textContent = "";
        referencePicker.hidden = false;
        referenceSearch.focus();
        refreshReferencePicker();
    }

    function closeReferencePicker() {
        referenceLoadMark.hidden = true;
        referenceStatus.classList.remove("is-quiet");
        referencePicker.hidden = true;
        referencePickerRow = null;
        referencePickerHost = null;
        window.clearTimeout(referencePickerTimer);
        if (referencePickerRequest) {
            referencePickerRequest.abort();
            referencePickerRequest = null;
        }
        referencePickerCards.replaceChildren();
        referenceStatus.textContent = "";
        if (assetLayer.classList.contains("is-picker")) {
            closeAssetLayer();
        }
    }

    function clearReferenceFilters() {
        window.clearTimeout(referencePickerTimer);
        referenceType.value = "image";
        referenceType.disabled = true;
        referenceLora.value = "";
        referenceModel.value = "";
        referenceWidth.value = "";
        referenceHeight.value = "";
        referencePage = 1;
        refreshReferencePicker();
    }

    function commitReferenceSearch() {
        if (referenceSearchLock) {
            return;
        }
        referenceSearchLock = true;
        queueMicrotask(() => {
            referenceSearchLock = false;
        });
        appliedReferenceSearch = referenceSearch.value.trim();
        referencePage = 1;
        window.clearTimeout(referencePickerTimer);
        refreshReferencePicker();
    }

    function refreshReferenceFilters() {
        referencePage = 1;
        window.clearTimeout(referencePickerTimer);
        refreshReferencePicker();
    }

    function scheduleReferenceRefresh() {
        window.clearTimeout(referencePickerTimer);
        referencePickerTimer = window.setTimeout(() => {
            referencePage = 1;
            refreshReferencePicker();
        }, 250);
    }

    function referenceQuery(width, height) {
        const params = new URLSearchParams();
        if (appliedReferenceSearch) {
            params.set("search", appliedReferenceSearch);
        }
        params.set("page", String(referencePage));
        params.set("type", "image");
        if (width) {
            params.set("width", width);
        }
        if (height) {
            params.set("height", height);
        }
        if (referenceLora.value) {
            params.set("lora", referenceLora.value);
        }
        if (referenceModel.value) {
            params.set("model", referenceModel.value);
        }
        if (nsfwHideInput.checked) {
            params.set("hideNsfw", "true");
        }
        return "?" + params.toString();
    }

    async function refreshReferencePicker() {
        if (referencePicker.hidden) {
            return;
        }
        const width = wholeNumber(referenceWidth.value);
        const height = wholeNumber(referenceHeight.value);
        if (width === false || height === false) {
            endListLoad(referenceStatus, referenceLoadMark, "Width and height must be positive whole numbers.");
            return;
        }

        const ticket = ++referencePickerTicket;
        if (referencePickerRequest) {
            referencePickerRequest.abort();
        }
        referencePickerCards.replaceChildren();
        referencePickerRequest = new AbortController();
        beginListLoad(referenceStatus, referenceLoadMark);
        try {
            const response = await fetch("/api/files" + referenceQuery(width, height), {
                signal: referencePickerRequest.signal
            });
            if (ticket !== referencePickerTicket || referencePicker.hidden) {
                return;
            }
            if (!response.ok) {
                endListLoad(referenceStatus, referenceLoadMark, "The list could not be loaded.");
                showPager(referencePagePrev, referencePageNext, referencePageLabel, 1, 0, 50);
                markQuery(referenceSearch, appliedReferenceSearch, true);
                return;
            }
            const body = await response.json();
            if (ticket !== referencePickerTicket || referencePicker.hidden) {
                return;
            }
            const items = body.items || [];
            referencePage = showPager(referencePagePrev, referencePageNext, referencePageLabel, body.page || referencePage, body.total, body.pageSize);
            endListLoad(referenceStatus, referenceLoadMark, "");
            markQuery(referenceSearch, appliedReferenceSearch, items.length > 0);
            for (const item of items) {
                if (item.type === "video") {
                    continue;
                }
                referencePickerCards.append(renderReferenceCard(item));
            }
            requestAnimationFrame(() => layoutTagRows(referencePickerCards));
            if (assetLayer.classList.contains("is-picker") && assetLayerItem) {
                const openCard = referencePickerCards.querySelector('.card[data-id="' + assetLayerItem.id + '"]');
                if (openCard) {
                    openCard.classList.add("is-open");
                }
            }
            applyBlur();
        } catch (error) {
            if (error.name === "AbortError" || ticket !== referencePickerTicket) {
                return;
            }
            endListLoad(referenceStatus, referenceLoadMark, "The list could not be loaded.");
            showPager(referencePagePrev, referencePageNext, referencePageLabel, 1, 0, 50);
            markQuery(referenceSearch, appliedReferenceSearch, true);
        }
    }

    function renderReferenceCard(item) {
        const card = document.createElement("article");
        card.className = "card";
        card.dataset.id = String(item.id);
        const name = document.createElement("button");
        name.type = "button";
        name.className = "card-name";
        const label = cardLabel(item.fileName, "File");
        name.textContent = label;
        name.title = label;
        const open = () => openPickerPreview(item, card);
        name.addEventListener("click", (event) => {
            event.stopPropagation();
            open();
        });
        const preview = thumbnail(item, open, true, true);
        const select = document.createElement("button");
        select.type = "button";
        select.className = "card-select";
        select.textContent = "Select";
        select.addEventListener("click", (event) => {
            event.stopPropagation();
            chooseReference(item);
        });
        card.addEventListener("click", (event) => {
            if (event.target.closest(".card-select, .card-name, .thumb-frame, .reveal, .tag-more")) {
                return;
            }
            open();
        });
        if (preview) {
            card.append(preview);
        }
        card.append(name, select);
        return card;
    }

    async function openPickerPreview(item, card) {
        if (!item || !item.id) {
            return;
        }
        for (const other of referencePickerCards.querySelectorAll(".card")) {
            other.classList.toggle("is-open", other === card);
        }
        if (assetLayer.classList.contains("is-picker") && assetLayerItem && String(assetLayerItem.id) === String(item.id) && !assetLayer.hidden) {
            assetLayerClose.focus();
            return;
        }
        const ticket = ++assetLayerTicket;
        if (assetLayerRequest) {
            assetLayerRequest.abort();
        }
        assetLayerRequest = new AbortController();
        const signal = assetLayerRequest.signal;
        try {
            const detailResponse = await fetch(withHide("/api/files/" + item.id), { signal: signal });
            if (ticket !== assetLayerTicket) {
                return;
            }
            if (!detailResponse.ok) {
                status.textContent = "The file could not be loaded.";
                return;
            }
            const detail = await detailResponse.json();
            if (ticket !== assetLayerTicket) {
                return;
            }
            const contentResponse = await fetch(withHide("/api/files/" + item.id + "/content"), { signal: signal });
            if (ticket !== assetLayerTicket) {
                return;
            }
            if (!contentResponse.ok) {
                status.textContent = "The file could not be loaded.";
                return;
            }
            const blob = await contentResponse.blob();
            if (ticket !== assetLayerTicket) {
                return;
            }
            presentAssetLayer(detail, blob, contentResponse.headers.get("content-type") || blob.type || "", { picker: true });
        } catch (error) {
            if (error.name === "AbortError" || ticket !== assetLayerTicket) {
                return;
            }
            status.textContent = "The file could not be loaded.";
        } finally {
            if (ticket === assetLayerTicket) {
                assetLayerRequest = null;
            }
        }
    }

    function chooseReference(item) {
        const row = referencePickerRow;
        const host = referencePickerHost;
        if (!row || !host || !item || item.type === "video") {
            return;
        }
        if (host === editReferenceHost && activeItem && item.id === activeItem.id) {
            return;
        }
        closeReferencePicker();
        acceptReferenceAsset(row, item);
    }

    function openLoraDialog() {
        loraForm.reset();
        loraFileName.textContent = "No thumbnail chosen";
        loraError.textContent = "";
        loraSubmit.disabled = false;
        loraDialog.hidden = false;
        loraDisplay.focus();
    }

    function closeLoraDialog() {
        loraLoadMark.hidden = true;
        loraDialog.hidden = true;
        closeTagPicker();
    }

    function openModelDialog() {
        modelForm.reset();
        modelFileName.textContent = "No thumbnail chosen";
        modelResolutions.replaceChildren();
        modelError.textContent = "";
        modelSubmit.disabled = false;
        modelDialog.hidden = false;
        modelDisplay.focus();
    }

    function closeModelDialog() {
        modelLoadMark.hidden = true;
        modelDialog.hidden = true;
        closeTagPicker();
    }

    function showConfirm(kind, title, text, action) {
        removalKind = kind;
        confirmTitle.textContent = title;
        confirmText.textContent = text;
        confirmDelete.textContent = action;
        confirmDelete.disabled = false;
        confirmDialog.classList.toggle("is-tag", kind === "tag");
        confirmDialog.hidden = false;
        confirmCancel.focus();
    }

    function openConfirm() {
        if (batchSaving) {
            return;
        }
        if (batchGhost) {
            if (!activeItem) {
                return;
            }
            showConfirm("batch", "Remove this file from the batch?", "This file will not be saved.", "Delete");
            return;
        }
        if (!activeItem) {
            return;
        }
        if (mode === "loras") {
            const copy = entityRemovalCopy("lora", activeItem);
            showConfirm("library", copy[0], copy[1], "Delete");
        } else if (mode === "models") {
            const copy = entityRemovalCopy("model", activeItem);
            showConfirm("library", copy[0], copy[1], "Delete");
        } else {
            showConfirm("library", "Delete this file?", "This file will be removed.", "Delete");
        }
    }

    function closeConfirm() {
        if (removalKind === "add-ghost") {
            addLeaveAfter = null;
        }
        if (removalKind === "civitai") {
            civitaiLeaveAfter = null;
        }
        confirmDialog.hidden = true;
        confirmDialog.classList.remove("is-tag");
    }

    const infoNames = {
        assets: "Assets",
        loras: "LoRAs",
        models: "Models"
    };

    function closeInfo() {
        infoTicket += 1;
        infoKind = "";
        infoLoadMark.hidden = true;
        infoDialog.hidden = true;
        infoDialog.classList.remove("is-assets", "is-loras", "is-models");
    }

    function loadLibrary() {
        if (infoKind && !infoDialog.hidden) {
            openInfo(infoKind);
        }
    }

    function formatCountNumber(value) {
        const number = Number(value);
        return Number.isFinite(number) ? String(number) : "0";
    }

    async function openInfo(kind) {
        leaveBatchPick();
        const ticket = ++infoTicket;
        infoKind = kind;
        const tone = kind === "loras" ? "is-loras" : kind === "models" ? "is-models" : "is-assets";
        infoDialog.classList.remove("is-assets", "is-loras", "is-models");
        infoDialog.classList.add(tone);
        infoTitle.textContent = infoNames[kind] || "Assets";
        showInfoNote("Loading…");
        const infoNote = infoBody.querySelector(".info-note");
        if (infoNote) {
            infoNote.classList.add("is-quiet");
            infoNote.setAttribute("role", "status");
        }
        infoLoadMark.hidden = false;
        infoDialog.hidden = false;
        try {
            const libraryParams = new URLSearchParams();
            if (kind === "assets") {
                libraryParams.set("comfy", "true");
            }
            if (nsfwHideInput.checked) {
                libraryParams.set("hideNsfw", "true");
            }
            const libraryQuery = libraryParams.toString();
            const response = await fetch("/api/library" + (libraryQuery ? "?" + libraryQuery : ""));
            if (ticket !== infoTicket || infoDialog.hidden) {
                return;
            }
            if (!response.ok) {
                showInfoNote("The library info could not be loaded.");
                return;
            }
            const body = await response.json();
            if (ticket !== infoTicket || infoDialog.hidden) {
                return;
            }
            renderInfo(kind, body);
            infoLoadMark.hidden = true;
        } catch (error) {
            if (ticket !== infoTicket || infoDialog.hidden) {
                return;
            }
            showInfoNote("The library info could not be loaded.");
        }
    }

    function showInfoNote(message) {
        infoLoadMark.hidden = true;
        infoBody.replaceChildren();
        const note = document.createElement("p");
        note.className = "info-note";
        note.textContent = message;
        infoBody.append(note);
    }

    function renderInfo(kind, body) {
        const stats = (body && body[kind]) || {};
        const rows = [];
        if (kind === "assets") {
            rows.push(
                ["Records", formatCountNumber(stats.records)],
                ["NSFW", formatCountNumber(stats.nsfw)],
                ["Videos", formatCountNumber(stats.videos)],
                ["Images", formatCountNumber(stats.images)],
                ["Space", formatSize(stats.bytes)],
                ["ComfyUI metadata", formatCountNumber(stats.comfy)]
            );
        } else if (kind === "loras") {
            rows.push(
                ["LoRAs", formatCountNumber(stats.records)],
                ["NSFW", formatCountNumber(stats.nsfw)],
                ["Space", formatSize(stats.bytes)]
            );
        } else {
            rows.push(
                ["Models", formatCountNumber(stats.records)],
                ["NSFW", formatCountNumber(stats.nsfw)],
                ["Space", formatSize(stats.bytes)]
            );
        }
        const card = document.createElement("div");
        card.className = "info-card";
        const list = document.createElement("ul");
        list.className = "recipe-grid";
        for (const [label, value] of rows) {
            const item = document.createElement("li");
            const key = document.createElement("span");
            key.className = "recipe-key";
            key.textContent = label;
            const pill = document.createElement("span");
            pill.className = "recipe-value";
            pill.textContent = value;
            item.append(key, pill);
            list.append(item);
        }
        card.append(list);
        infoBody.replaceChildren(card);
    }

    function beginListLoad(statusEl, mark) {
        statusEl.textContent = "Loading records…";
        statusEl.classList.add("is-quiet");
        mark.hidden = false;
    }

    function endListLoad(statusEl, mark, message) {
        statusEl.classList.remove("is-quiet");
        mark.hidden = true;
        statusEl.textContent = message;
    }

    async function refresh(options) {
        if (mode === "loras") {
            return refreshLoras(options);
        }
        if (mode === "models") {
            return refreshModels(options);
        }
        if (!(options && options.keepPick)) {
            leaveBatchPick();
        }
        const keepId = options && options.keepId;
        const keepOpen = Boolean(options && options.keepOpen);
        const width = wholeNumber(widthInput.value);
        const height = wholeNumber(heightInput.value);
        if (width === false || height === false) {
            endListLoad(status, loadMark, "Width and height must be positive whole numbers.");
            return;
        }

        const ticket = ++listTicket;
        if (listRequest) {
            listRequest.abort();
        }
        if (!keepId && !keepOpen) {
            if (addGhostOpen || addGhost) {
                askLeaveAddGhost(() => refresh(options));
                return;
            }
            if (civitaiGhostOpen || civitaiGhost) {
                askLeaveCivitai(() => refresh(options));
                return;
            }
            closeSidebar();
        }
        cards.replaceChildren();
        listRequest = new AbortController();
        beginListLoad(status, loadMark);

        try {
            const response = await fetch("/api/files" + queryString(width, height), {
                signal: listRequest.signal
            });
            if (ticket !== listTicket) {
                return;
            }
            if (!response.ok) {
                endListLoad(status, loadMark, "The list could not be loaded.");
                showLibraryPage(1, 0, 50);
                markQuery(searchInput, appliedSearch, true);
                return;
            }

            const body = await response.json();
            if (ticket !== listTicket) {
                return;
            }

            const items = body.items || [];
            assetPage = showLibraryPage(body.page || assetPage, body.total, body.pageSize);
            endListLoad(status, loadMark, "");
            markQuery(searchInput, appliedSearch, items.length > 0);
            for (const item of items) {
                cards.append(renderCard(item));
            }
            settleBatchPick();
            requestAnimationFrame(() => layoutTagRows(cards));
            if (keepOpen && keepId) {
                markOpenCard(keepId);
            } else if (keepId) {
                const match = items.find((item) => item.id === keepId);
                const card = [...cards.querySelectorAll(".card")].find((entry) => entry.dataset.id === String(keepId));
                if (!match || !card) {
                    closeSidebar();
                } else {
                    carryLoraPrompts(match);
                    activeItem = match;
                    fillPayload(match);
                    const image = sidebarMedia.querySelector("img");
                    if (image) {
                        image.alt = mode === "loras" ? (match.displayName || "LoRA") : "Saved image";
                    }
                    applyBlur();
                    card.classList.add("is-open");
                }
            }
            if (!sidebar.hidden && activeItem && !addGhostOpen && !civitaiGhostOpen) {
                loadPlace();
            }
        } catch (error) {
            if (error.name === "AbortError" || ticket !== listTicket) {
                return;
            }
            endListLoad(status, loadMark, "The list could not be loaded.");
            showLibraryPage(1, 0, 50);
            markQuery(searchInput, appliedSearch, true);
        }
    }

    async function saveEdit() {
        if (!activeItem || !editing) {
            return;
        }
        if (civitaiGhostOpen) {
            saveCivitaiEdit();
            return;
        }
        if (ghostSidebar()) {
            saveBatchGhost();
            return;
        }
        if (mode === "loras") {
            return saveLora();
        }
        if (mode === "models") {
            return saveModel();
        }
        const video = activeItem.type === "video";
        const packed = video ? packReferences(editReferenceHost) : { references: null, files: [], error: "" };
        if (packed.error) {
            setFormError(editError, editShow, packed.error, 0);
            return;
        }
        const comment = readComment(editComment.value);
        if (comment.error) {
            setFormError(editError, editShow, comment.error, 0);
            return;
        }
        setFormError(editError, editShow, "", 0);
        saveButton.disabled = true;
        sidebarLoadMark.hidden = false;
        try {
            let response;
            if (video && packed.files.length > 0) {
                const data = new FormData();
                data.append("payload", JSON.stringify({ nsfw: editNsfw.checked, comment: comment.comment, tags: tagsOf(editForm), references: packed.references }));
                for (const referenceFile of packed.files) {
                    data.append("reference", referenceFile);
                }
                response = await fetch("/api/files/" + activeItem.id, { method: "PUT", body: data });
            } else {
                const body = { nsfw: editNsfw.checked, comment: comment.comment, tags: tagsOf(editForm) };
                if (video) {
                    body.references = packed.references;
                }
                response = await fetch("/api/files/" + activeItem.id, {
                    method: "PUT",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(body)
                });
            }
            if (!response.ok) {
                const failure = await readFailure(response, "The file could not be saved.");
                setFormError(editError, editShow, failure.error, failure.fileId);
                return;
            }
            const id = activeItem.id;
            exitEdit();
            loadTagCatalog();
            refresh({ keepId: id });
        } catch (error) {
            setFormError(editError, editShow, "The file could not be saved.", 0);
        } finally {
            saveButton.disabled = false;
            sidebarLoadMark.hidden = true;
        }
    }

    async function readRemovalFollow() {
        let place = placeBody;
        const currentId = activeItem && activeItem.id;
        if (!place || place.index == null || !currentId) {
            const query = placeQuery();
            if (query == null || !currentId) {
                return null;
            }
            const root = mode === "loras" ? "/api/loras/" : mode === "models" ? "/api/models/" : "/api/files/";
            const response = await fetch(root + currentId + "/place" + query);
            if (!response.ok) {
                return null;
            }
            place = await response.json();
        }
        if (!place || place.index == null) {
            return null;
        }
        const index = Number(place.index);
        if (!Number.isFinite(index) || index < 1) {
            return null;
        }
        if (place.next && place.next.id && String(place.next.id) !== String(currentId)) {
            return { item: place.next, index: index };
        }
        if (place.previous && place.previous.id && index > 1 && String(place.previous.id) !== String(currentId)) {
            return { item: place.previous, index: index - 1 };
        }
        return null;
    }

    async function openRemovedNeighbor(follow, removedId) {
        const index = Number(follow.index);
        setPageOfMode(Math.max(1, Math.ceil(index / 50)));
        await refresh({ keepOpen: true, keepId: follow.item.id });
        if (sidebar.hidden || (activeItem && String(activeItem.id) !== String(removedId))) {
            return;
        }
        const card = findGroupCard(follow.item.id, [follow.item]);
        if (card && card.dataset.id !== String(follow.item.id)) {
            await selectCardVersion(card, follow.item.id);
        }
        await loadFile(null, follow.item, card);
        if (sidebar.hidden) {
            return;
        }
        if (!activeItem || String(activeItem.id) === String(removedId)) {
            closeSidebar();
            return;
        }
        if (String(activeItem.id) !== String(follow.item.id)) {
            return;
        }
        loadPlace();
    }

    async function confirmRemoval() {
        if (removalKind === "add-ghost") {
            if (addUploading) {
                return;
            }
            const after = addLeaveAfter;
            addLeaveAfter = null;
            closeConfirm();
            closeAddGhost(true);
            if (typeof after === "function") {
                await after();
            }
            return;
        }
        if (removalKind === "civitai") {
            if (civitaiUploading) {
                return;
            }
            const after = civitaiLeaveAfter;
            civitaiLeaveAfter = null;
            closeConfirm();
            closeCivitai(true);
            if (typeof after === "function") {
                await after();
            }
            return;
        }
        if (removalKind === "batch") {
            const ghost = ghostByKey(activeItem && activeItem.id);
            closeConfirm();
            if (ghost) {
                removeGhost(ghost);
            }
            return;
        }
        if (removalKind === "batch-dialog") {
            closeConfirm();
            closeBatchDialog();
            return;
        }
        if (removalKind === "batch-stage") {
            closeConfirm();
            closeBatchStage();
            return;
        }
        if (removalKind === "batch-pick") {
            closeConfirm();
            runBatchDeletes();
            return;
        }
        if (removalKind === "tag") {
            const id = tagRemovalId;
            const removedName = tagRemovalName;
            confirmDelete.disabled = true;
            try {
                const response = await fetch("/api/tags/" + id, { method: "DELETE" });
                if (!response.ok) {
                    confirmText.textContent = await errorMessage(response, "The tag could not be deleted.");
                    return;
                }
                closeConfirm();
                if (removedName && tagFilter.value.trim().toLowerCase() === removedName.trim().toLowerCase()) {
                    tagFilter.value = "";
                }
                if (tagSheetEditing === id) {
                    tagSheetEditing = 0;
                    tagSheetDraft = "";
                    tagSheetRowError = "";
                }
                await loadTagCatalog();
                if (!tagSheet.hidden) {
                    await loadTagSheet();
                }
                refresh();
            } catch (error) {
                confirmText.textContent = "The tag could not be deleted.";
            } finally {
                confirmDelete.disabled = false;
            }
            return;
        }
        const removingLoraLayer = removalKind === "layer";
        const removingModelLayer = removalKind === "model-layer";
        const target = removingLoraLayer ? layerItem : removingModelLayer ? modelLayerItem : activeItem;
        if (!target) {
            return;
        }
        confirmDelete.disabled = true;
        const modelRemoval = removingModelLayer || (!removingLoraLayer && mode === "models");
        const loraRemoval = !modelRemoval && (removingLoraLayer || mode === "loras");
        const path = modelRemoval ? "/api/models/" : loraRemoval ? "/api/loras/" : "/api/files/";
        const failure = modelRemoval ? "The model could not be deleted." : loraRemoval ? "The LoRA could not be deleted." : "The file could not be deleted.";
        try {
            let follow = null;
            if (!removingLoraLayer && !removingModelLayer) {
                follow = await readRemovalFollow();
            }
            const response = await fetch(path + target.id, { method: "DELETE" });
            if (!response.ok) {
                confirmText.textContent = await errorMessage(response, failure);
                return;
            }
            closeConfirm();
            loadLibrary();
            if (removingModelLayer) {
                const removedId = target.id;
                closeModelLayer();
                unlinkOpenModel(removedId);
                loadModelFilterOptions();
                return;
            }
            if (removingLoraLayer) {
                const removedId = target.id;
                closeLayer();
                unlinkOpenAsset(removedId);
                return;
            }
            if (modelRemoval) {
                loadModelFilterOptions();
            }
            if (follow) {
                await openRemovedNeighbor(follow, target.id);
                return;
            }
            refresh();
        } catch (error) {
            confirmText.textContent = failure;
        } finally {
            confirmDelete.disabled = false;
        }
    }

    function submitUpload() {
        beginAddGhost();
    }

    function ghostSidebar() {
        return batchGhost || addGhostOpen || civitaiGhostOpen;
    }

    function syncAddGhostActions() {
        const adding = addGhostOpen || civitaiGhostOpen;
        sidebarUpload.hidden = !adding || editing;
        sidebarAddCancel.hidden = !adding || editing;
        sidebarUpload.disabled = addUploading || civitaiUploading || Boolean(addPreviewAbort);
        sidebarAddCancel.disabled = addUploading || civitaiUploading;
        if (!editing) {
            deleteButton.hidden = adding;
        }
    }

    function showAddGhostNote(ghost) {
        const message = ghost && addGhostOpen ? (ghost.error || "") : "";
        sidebarGhostError.textContent = message;
        sidebarGhostNote.hidden = !message;
        if (message && ghost.duplicateId > 0) {
            sidebarGhostShow.dataset.fileId = String(ghost.duplicateId);
            sidebarGhostShow.hidden = false;
            return;
        }
        sidebarGhostShow.hidden = true;
        delete sidebarGhostShow.dataset.fileId;
    }

    function stopAddPreview() {
        if (addPreviewAbort) {
            addPreviewAbort.abort();
            addPreviewAbort = null;
        }
    }

    function beginAddGhost() {
        const selected = uploadFile.files ? uploadFile.files.length : 0;
        if (selected > 1) {
            beginAddBatch();
            return;
        }
        const file = uploadFile.files && uploadFile.files[0];
        if (!file) {
            setFormError(uploadError, uploadShow, "Choose a file.", 0);
            return;
        }
        const problem = batchFileError(file);
        if (problem) {
            setFormError(uploadError, uploadShow, problem, 0);
            uploadFile.value = "";
            uploadFileName.textContent = "No file chosen";
            return;
        }
        const comment = readComment(uploadComment.value);
        if (comment.error) {
            setFormError(uploadError, uploadShow, comment.error, 0);
            return;
        }
        if (batchSaving || !batchStage.hidden) {
            setFormError(uploadError, uploadShow, "Finish the open batch before adding a file.", 0);
            return;
        }
        const type = batchFileKind(file);
        const ghost = {
            key: "add-" + (++batchSerial),
            file: file,
            type: type,
            nsfw: uploadNsfw.checked,
            comment: comment.comment,
            tags: tagsOf(uploadForm).map((tag) => ({ name: tag.name, color: tag.color })),
            references: [],
            contentType: ghostContentType(file, type),
            thumbUrl: type === "image" ? URL.createObjectURL(file) : "",
            error: "",
            duplicateId: 0
        };
        closeUpload();
        if (batchGhost) {
            closeBatchGhost();
        }
        if (addGhostOpen || addGhost) {
            addUploading = false;
            closeAddGhost(true);
        }
        addGhost = ghost;
        openAddGhost(ghost);
        readAddGhost(ghost);
    }

    function beginAddBatch() {
        const files = [...(uploadFile.files || [])];
        if (files.length === 0) {
            setFormError(uploadError, uploadShow, "Choose a file.", 0);
            return;
        }
        for (const file of files) {
            const problem = batchFileError(file);
            if (problem) {
                setFormError(uploadError, uploadShow, problem, 0);
                uploadFile.value = "";
                uploadFileName.textContent = "No file chosen";
                return;
            }
        }
        const comment = readComment(uploadComment.value);
        if (comment.error) {
            setFormError(uploadError, uploadShow, comment.error, 0);
            return;
        }
        if (batchSaving || !batchStage.hidden) {
            setFormError(uploadError, uploadShow, "Finish the open batch before adding a file.", 0);
            return;
        }
        const tags = tagsOf(uploadForm).map((tag) => ({ name: tag.name, color: tag.color }));
        startBatch(files, uploadNsfw.checked, comment.comment, tags);
    }

    async function readAddGhost(ghost) {
        stopAddPreview();
        const abort = new AbortController();
        addPreviewAbort = abort;
        syncAddGhostActions();
        sidebarLoadMark.hidden = false;
        try {
            await previewGhost(ghost, abort.signal);
        } finally {
            if (addPreviewAbort === abort) {
                addPreviewAbort = null;
            }
            if (addGhost !== ghost) {
                return;
            }
            sidebarLoadMark.hidden = true;
            refreshOpenGhost(ghost);
            showAddGhostNote(ghost);
            syncAddGhostActions();
        }
    }

    function openAddGhost(ghost) {
        const item = ghostItem(ghost);
        if (activeUrl) {
            URL.revokeObjectURL(activeUrl);
            activeUrl = null;
        }
        closeLightbox();
        addGhostOpen = true;
        activeItem = item;
        presentGhostMedia(ghost);
        revealed = revealedIds.has(revealKey(ghost.key));
        applyBlur();
        sidebarFind.value = "";
        markSearch(sidebarFind, true);
        fillPayload(item);
        showAddGhostNote(ghost);
        setSidebarOpen(true);
    }

    function cancelAddGhost() {
        closeAddGhost(false);
    }

    function askLeaveAddGhost(after) {
        if (addUploading || (!addGhostOpen && !addGhost)) {
            return;
        }
        if (!confirmDialog.hidden) {
            if (removalKind === "add-ghost" && typeof after === "function") {
                addLeaveAfter = after;
            }
            return;
        }
        addLeaveAfter = typeof after === "function" ? after : null;
        showConfirm("add-ghost", "Leave this upload?", "This file will not be saved.", "Discard");
    }

    function closeAddGhost(force) {
        if (!addGhostOpen && !addGhost) {
            return;
        }
        if (addUploading && !force) {
            return;
        }
        if (!force) {
            askLeaveAddGhost();
            return;
        }
        addLeaveAfter = null;
        stopAddPreview();
        const ghost = addGhost;
        addGhost = null;
        addGhostOpen = false;
        if (ghost) {
            revokeGhostThumb(ghost);
        }
        closeLayer();
        closeModelLayer();
        closeAssetLayer();
        closeLightbox();
        exitEdit();
        if (activeUrl) {
            URL.revokeObjectURL(activeUrl);
            activeUrl = null;
        }
        activeItem = null;
        revealed = false;
        sidebarMedia.replaceChildren();
        delete sidebarMedia.dataset.placeholder;
        sidebarPayload.replaceChildren();
        clearSidebarTitle(sidebarTitle);
        sidebarFind.value = "";
        markSearch(sidebarFind, true);
        sidebarLoadMark.hidden = true;
        showAddGhostNote(null);
        applyBlur();
        setSidebarOpen(false);
    }

    async function uploadAddGhost() {
        if (!addGhostOpen || !addGhost || editing || addUploading || addPreviewAbort) {
            return;
        }
        if (!confirmDialog.hidden && removalKind === "add-ghost") {
            closeConfirm();
        }
        const ghost = addGhost;
        addUploading = true;
        syncAddGhostActions();
        sidebarLoadMark.hidden = false;
        showAddGhostNote(null);
        try {
            const ok = await postGhost(ghost);
            if (!ok && addGhost === ghost) {
                showAddGhostNote(ghost);
                return;
            }
            if (ok) {
                loadLibrary();
                loadTagCatalog();
                assetPage = 1;
                await refresh();
            }
        } finally {
            addUploading = false;
            sidebarLoadMark.hidden = true;
            syncAddGhostActions();
        }
    }

    function openCivitaiDialog() {
        leaveBatchPick();
        closeInfo();
        closeUpload();
        closeLoraDialog();
        closeModelDialog();
        closeTagSheet();
        closeConfirm();
        civitaiKey.value = readCivitaiKey();
        civitaiUrl.value = "";
        civitaiKeyNote.textContent = "";
        civitaiError.textContent = "";
        civitaiLoad.disabled = false;
        civitaiLoadMark.hidden = true;
        civitaiDialog.hidden = false;
        civitaiUrl.focus();
    }

    function closeCivitaiDialog() {
        civitaiTicket += 1;
        civitaiLoading = false;
        civitaiLoad.disabled = false;
        civitaiLoadMark.hidden = true;
        civitaiDialog.hidden = true;
    }

    const civitaiKeyStore = "scribe.civitaiToken";

    function readCivitaiKey() {
        try {
            return sessionStorage.getItem(civitaiKeyStore) || "";
        } catch (error) {
            return "";
        }
    }

    function saveCivitaiKey() {
        const value = civitaiKey.value.trim();
        if (value.length > 500 || /[\s"]/.test(value) || /[\u0000-\u001f]/.test(value)) {
            civitaiKeyNote.textContent = "";
            civitaiError.textContent = "API key is not valid.";
            return;
        }
        try {
            if (value) {
                sessionStorage.setItem(civitaiKeyStore, value);
            } else {
                sessionStorage.removeItem(civitaiKeyStore);
            }
        } catch (error) {
            civitaiKeyNote.textContent = "";
            civitaiError.textContent = "The API key could not be saved.";
            return;
        }
        civitaiKey.value = value;
        civitaiError.textContent = "";
        civitaiKeyNote.textContent = value ? "API key saved." : "API key removed.";
    }

    async function loadCivitai() {
        if (civitaiLoading) {
            return;
        }
        civitaiError.textContent = "";
        if (batchSaving || !batchStage.hidden) {
            civitaiError.textContent = "Finish the open batch before loading a link.";
            return;
        }
        if (addUploading || civitaiUploading) {
            civitaiError.textContent = "Finish the open upload before loading a link.";
            return;
        }
        const ticket = ++civitaiTicket;
        civitaiLoading = true;
        civitaiLoad.disabled = true;
        civitaiLoadMark.hidden = false;
        try {
            const body = { url: civitaiUrl.value.trim() };
            const token = readCivitaiKey();
            if (token) {
                body.token = token;
            }
            const response = await fetch("/api/civitai/preview", {
                method: "POST",
                cache: "no-store",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (ticket !== civitaiTicket || civitaiDialog.hidden) {
                return;
            }
            if (!response.ok) {
                civitaiError.textContent = await errorMessage(response, "CivitAI could not be reached.");
                return;
            }
            const preview = await response.json();
            if (ticket !== civitaiTicket || civitaiDialog.hidden) {
                return;
            }
            const open = () => openPreparedCivitai(preview);
            if (addGhostOpen || addGhost) {
                askLeaveAddGhost(open);
                return;
            }
            if (civitaiGhostOpen || civitaiGhost) {
                askLeaveCivitai(open);
                return;
            }
            await open();
        } catch (error) {
            if (ticket === civitaiTicket && !civitaiDialog.hidden) {
                civitaiError.textContent = "CivitAI could not be reached.";
            }
        } finally {
            if (ticket === civitaiTicket) {
                civitaiLoading = false;
                civitaiLoad.disabled = false;
                civitaiLoadMark.hidden = true;
            }
        }
    }

    async function openPreparedCivitai(preview) {
        if (!preview || (preview.kind !== "lora" && preview.kind !== "model")) {
            civitaiError.textContent = "Only LoRA and Model links are accepted.";
            return;
        }
        if (batchSaving || !batchStage.hidden) {
            civitaiError.textContent = "Finish the open batch before loading a link.";
            return;
        }
        const target = preview.kind === "model" ? "models" : "loras";
        if (batchGhost) {
            closeBatchGhost();
        }
        if (addGhostOpen || addGhost) {
            closeAddGhost(true);
        }
        if (civitaiGhostOpen || civitaiGhost) {
            closeCivitai(true);
        }
        if (!sidebar.hidden) {
            closeSidebar();
        }
        const versions = (preview.versions || []).map((version) => ({
            versionId: version.versionId,
            versionName: version.versionName || "Version",
            displayName: preview.displayName || "",
            filename: version.filename || "",
            prompt: preview.kind === "lora" ? (version.prompt || "") : "",
            baseModel: version.baseModel || "",
            downloadUrl: version.downloadUrl || "",
            comment: version.comment || "",
            imageUrl: version.imageUrl || "",
            nsfw: Boolean(version.nsfw),
            resolutions: [],
            file: null,
            previewUrl: ""
        }));
        if (versions.length === 0) {
            civitaiError.textContent = "That version has no model file.";
            return;
        }
        civitaiGhost = {
            kind: preview.kind,
            modelId: preview.modelId,
            displayName: preview.displayName || "",
            index: 0,
            versions: versions,
            error: ""
        };
        civitaiGhostOpen = true;
        closeCivitaiDialog();
        if (mode !== target) {
            await setMode(target, { keepSidebar: true });
        }
        if (!civitaiGhostOpen || !civitaiGhost) {
            return;
        }
        presentCivitaiGhost();
    }

    function currentGhostVersion(ghost) {
        const versions = ghost && ghost.versions || [];
        const index = ghost && Number.isInteger(ghost.index) ? ghost.index : 0;
        return versions[index] || versions[0] || null;
    }

    function civitaiItem(ghost) {
        const version = currentGhostVersion(ghost) || {};
        const model = ghost.kind === "model";
        return {
            id: "civitai",
            displayName: version.displayName || ghost.displayName || "",
            filename: version.filename || "",
            prompt: model ? "" : (version.prompt || ""),
            comment: version.comment || "",
            baseModel: version.baseModel || "",
            downloadUrl: version.downloadUrl || "",
            nsfw: Boolean(version.nsfw),
            entityNsfw: (ghost.versions || []).some((entry) => entry.nsfw),
            civitaiModelId: ghost.modelId,
            civitaiVersionId: version.versionId,
            versionName: version.versionName || "Version",
            groupId: "civitai",
            versions: (ghost.versions || []).map((entry, index) => ({
                id: index,
                name: entry.versionName || "Version",
                nsfw: Boolean(entry.nsfw)
            })),
            resolutions: model ? (version.resolutions || []) : [],
            usedBy: 0,
            thumbnail: version.file || version.imageUrl ? "remote" : ""
        };
    }

    function showCivitaiMedia(ghost) {
        const version = currentGhostVersion(ghost) || {};
        let next = version.imageUrl || "";
        if (version.file) {
            if (!version.previewUrl) {
                version.previewUrl = URL.createObjectURL(version.file);
            }
            next = version.previewUrl;
        }
        if (activeUrl && String(activeUrl).indexOf("blob:") === 0 && activeUrl !== next) {
            const owned = (ghost.versions || []).some((entry) => entry.previewUrl === activeUrl);
            if (!owned) {
                URL.revokeObjectURL(activeUrl);
            }
        }
        activeUrl = next || null;
        const kind = ghost.kind === "model" ? "model" : "lora";
        showStill(sidebarMedia, activeUrl, version.displayName || ghost.displayName || (kind === "model" ? "Model" : "LoRA"), activeUrl ? "" : kind);
    }

    function presentCivitaiGhost() {
        if (!civitaiGhost) {
            return;
        }
        closeLayer();
        closeModelLayer();
        closeAssetLayer();
        closeLightbox();
        if (editing) {
            exitEdit();
        }
        // Models mode hides the image column until a model is open. The ghost is that open model.
        if (civitaiGhost.kind === "model") {
            sidebar.classList.remove("is-model-detail");
        }
        const item = civitaiItem(civitaiGhost);
        activeItem = item;
        showCivitaiMedia(civitaiGhost);
        revealed = false;
        sidebarFind.value = "";
        markSearch(sidebarFind, true);
        fillPayload(item);
        showCivitaiNote(civitaiGhost);
        applyBlur();
        setSidebarOpen(true);
        for (const card of cards.querySelectorAll(".card")) {
            card.classList.remove("is-open");
        }
    }

    function showCivitaiNote(ghost) {
        const message = ghost && civitaiGhostOpen ? (ghost.error || "") : "";
        showSidebarGhostNote(message);
    }

    function showSidebarGhostNote(message) {
        sidebarGhostError.textContent = message || "";
        sidebarGhostNote.hidden = !message;
        sidebarGhostShow.hidden = true;
        delete sidebarGhostShow.dataset.fileId;
    }

    function askLeaveCivitai(after) {
        if (civitaiUploading || (!civitaiGhostOpen && !civitaiGhost)) {
            return;
        }
        if (!confirmDialog.hidden) {
            if (removalKind === "civitai" && typeof after === "function") {
                civitaiLeaveAfter = after;
            }
            return;
        }
        civitaiLeaveAfter = typeof after === "function" ? after : null;
        const model = civitaiGhost && civitaiGhost.kind === "model";
        showConfirm("civitai", "Leave this upload?", model ? "This model will not be saved." : "This LoRA will not be saved.", "Discard");
    }

    function closeCivitai(force) {
        if (!civitaiGhostOpen && !civitaiGhost) {
            return;
        }
        if (civitaiUploading && !force) {
            return;
        }
        if (!force) {
            askLeaveCivitai();
            return;
        }
        civitaiLeaveAfter = null;
        const ghost = civitaiGhost;
        civitaiGhost = null;
        civitaiGhostOpen = false;
        if (ghost && Array.isArray(ghost.versions)) {
            for (const version of ghost.versions) {
                if (version.previewUrl) {
                    URL.revokeObjectURL(version.previewUrl);
                    version.previewUrl = "";
                }
            }
        }
        closeLayer();
        closeModelLayer();
        closeAssetLayer();
        closeLightbox();
        exitEdit();
        if (activeUrl && String(activeUrl).indexOf("blob:") === 0) {
            URL.revokeObjectURL(activeUrl);
        }
        activeUrl = null;
        activeItem = null;
        revealed = false;
        sidebarMedia.replaceChildren();
        delete sidebarMedia.dataset.placeholder;
        sidebarPayload.replaceChildren();
        clearSidebarTitle(sidebarTitle);
        sidebarFind.value = "";
        markSearch(sidebarFind, true);
        sidebarLoadMark.hidden = true;
        showCivitaiNote(null);
        applyBlur();
        if (mode === "models") {
            sidebar.classList.add("is-model-detail");
        }
        setSidebarOpen(false);
    }

    function selectGhostVersion(index) {
        const ghost = civitaiGhost;
        if (!ghost || !Array.isArray(ghost.versions) || index < 0 || index >= ghost.versions.length) {
            return;
        }
        if (index === ghost.index) {
            return;
        }
        if (editing && !captureGhostEdit()) {
            return;
        }
        ghost.index = index;
        const item = civitaiItem(ghost);
        activeItem = item;
        showCivitaiMedia(ghost);
        showCivitaiLink(sidebarPayload, item);
        if (editing) {
            if (ghost.kind === "model") {
                enterModelEdit();
            } else {
                enterLoraEdit();
            }
            mountVersionLine(sidebarPayload, item);
        } else {
            fillPayload(item);
            revealed = false;
            applyBlur();
        }
        showCivitaiNote(ghost);
    }

    function captureGhostEdit() {
        const ghost = civitaiGhost;
        const version = currentGhostVersion(ghost);
        if (!ghost || !version) {
            return false;
        }
        if (ghost.kind === "model") {
            const parsed = readModelForm(modelEditDisplay, modelEditUnique, modelEditBase, modelEditResolutions, modelEditDownload);
            if (parsed.error) {
                modelEditError.textContent = parsed.error;
                return false;
            }
            const comment = readComment(modelEditComment.value);
            if (comment.error) {
                modelEditError.textContent = comment.error;
                return false;
            }
            version.displayName = parsed.body.displayName;
            version.filename = parsed.body.filename;
            version.baseModel = parsed.body.baseModel;
            version.downloadUrl = parsed.body.downloadUrl;
            version.comment = comment.comment;
            version.resolutions = parsed.body.resolutions;
            version.nsfw = modelEditNsfw.checked;
            version.versionName = modelEditVersion.value.trim() || "Version";
            const chosen = modelEditFile.files && modelEditFile.files[0];
            if (chosen) {
                if (version.previewUrl) {
                    URL.revokeObjectURL(version.previewUrl);
                    version.previewUrl = "";
                }
                version.file = chosen;
            }
            modelEditError.textContent = "";
        } else {
            const displayName = loraEditDisplay.value.trim();
            const filename = loraEditUnique.value.trim();
            const prompt = loraEditPrompt.value.trim();
            const baseModel = loraEditBase.value.trim();
            if (!displayName) {
                loraEditError.textContent = "Display name is required.";
                return false;
            }
            if (!filename) {
                loraEditError.textContent = "Filename is required.";
                return false;
            }
            if (displayName.length > 500 || filename.length > 500) {
                loraEditError.textContent = "Display name and filename must be 500 characters or fewer.";
                return false;
            }
            if (baseModel.length > 200) {
                loraEditError.textContent = "Base model must be 200 characters or fewer.";
                return false;
            }
            if (prompt.length > 20000) {
                loraEditError.textContent = "Prompt must be 20000 characters or fewer.";
                return false;
            }
            const download = readDownloadUrl(loraEditDownload.value);
            if (download.error) {
                loraEditError.textContent = download.error;
                return false;
            }
            const comment = readComment(loraEditComment.value);
            if (comment.error) {
                loraEditError.textContent = comment.error;
                return false;
            }
            version.displayName = displayName;
            version.filename = filename;
            version.prompt = prompt;
            version.baseModel = baseModel;
            version.downloadUrl = download.url;
            version.comment = comment.comment;
            version.nsfw = loraEditNsfw.checked;
            version.versionName = loraEditVersion.value.trim() || "Version";
            const chosen = loraEditFile.files && loraEditFile.files[0];
            if (chosen) {
                if (version.previewUrl) {
                    URL.revokeObjectURL(version.previewUrl);
                    version.previewUrl = "";
                }
                version.file = chosen;
            }
            loraEditError.textContent = "";
        }
        ghost.error = "";
        return true;
    }

    function saveCivitaiEdit() {
        const ghost = civitaiGhost;
        if (!ghost || !editing) {
            return;
        }
        if (!captureGhostEdit()) {
            return;
        }
        const item = civitaiItem(ghost);
        activeItem = item;
        exitEdit();
        showCivitaiMedia(ghost);
        fillPayload(item);
        revealed = false;
        applyBlur();
        showCivitaiNote(ghost);
    }

    async function uploadCivitaiGhost() {
        if (!civitaiGhostOpen || !civitaiGhost || editing || civitaiUploading) {
            return;
        }
        if (!confirmDialog.hidden && removalKind === "civitai") {
            closeConfirm();
        }
        const ghost = civitaiGhost;
        const model = ghost.kind === "model";
        const versions = ghost.versions || [];
        const names = new Set();
        for (const version of versions) {
            const key = String(version.filename || "").trim().toLowerCase();
            if (!key) {
                ghost.error = "Filename is required.";
                showCivitaiNote(ghost);
                return;
            }
            if (names.has(key)) {
                ghost.error = "Two versions use the same filename.";
                showCivitaiNote(ghost);
                return;
            }
            names.add(key);
        }
        const payload = {
            civitaiModelId: ghost.modelId,
            versions: versions.map((version) => ({
                displayName: version.displayName || ghost.displayName || "",
                filename: version.filename || "",
                prompt: model ? "" : (version.prompt || ""),
                comment: version.comment || "",
                baseModel: version.baseModel || "",
                downloadUrl: version.downloadUrl || "",
                imageUrl: version.file ? "" : (version.imageUrl || ""),
                versionName: version.versionName || "Version",
                civitaiVersionId: version.versionId,
                nsfw: Boolean(version.nsfw),
                resolutions: model ? (version.resolutions || []) : []
            }))
        };
        const attached = versions.some((version) => version.file);
        civitaiUploading = true;
        syncAddGhostActions();
        sidebarLoadMark.hidden = false;
        showCivitaiNote(null);
        try {
            const root = model ? "/api/models/batch" : "/api/loras/batch";
            let response;
            if (attached) {
                const data = new FormData();
                data.append("payload", JSON.stringify(payload));
                versions.forEach((version, index) => {
                    if (version.file) {
                        data.append("file" + index, version.file);
                    }
                });
                response = await fetch(root, { method: "POST", body: data });
            } else {
                response = await fetch(root, {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(payload)
                });
            }
            if (!response.ok) {
                if (civitaiGhost === ghost) {
                    ghost.error = await errorMessage(response, model ? "The model could not be added." : "The LoRA could not be added.");
                    showCivitaiNote(ghost);
                }
                return;
            }
            const body = await response.json();
            const savedId = body && Array.isArray(body.ids) ? body.ids[0] : body && body.id;
            const imageSaved = !body || !Array.isArray(body.imageSaved) || body.imageSaved.every((saved) => saved !== false);
            closeCivitai(true);
            loadLibrary();
            loadTagCatalog();
            if (model) {
                modelPage = 1;
                loadModelFilterOptions();
            } else {
                loraPage = 1;
            }
            await refresh();
            if (savedId) {
                await openSavedCivitai(savedId);
            }
            if (!imageSaved) {
                showSidebarGhostNote("The preview image was not saved.");
            }
        } catch (error) {
            if (civitaiGhost === ghost) {
                ghost.error = model ? "The model could not be added." : "The LoRA could not be added.";
                showCivitaiNote(ghost);
            }
        } finally {
            civitaiUploading = false;
            sidebarLoadMark.hidden = true;
            syncAddGhostActions();
        }
    }

    async function openSavedCivitai(id) {
        const root = mode === "models" ? "/api/models/" : "/api/loras/";
        try {
            const response = await fetch(withHide(root + id));
            if (!response.ok) {
                return;
            }
            const item = await response.json();
            const card = [...cards.querySelectorAll(".card")].find((entry) => entry.dataset.id === String(id)) || null;
            await loadFile(null, item, card);
        } catch (error) {
            status.textContent = mode === "models" ? "The model could not be loaded." : "The LoRA could not be loaded.";
        }
    }

    function wholeNumber(value) {
        const text = value.trim();
        if (!text) {
            return "";
        }
        if (!/^[1-9]\d*$/.test(text) || Number(text) > 2147483647) {
            return false;
        }
        return text;
    }

    function queryString(width, height) {
        const params = new URLSearchParams();
        if (appliedSearch) {
            params.set("search", appliedSearch);
        }
        params.set("page", String(assetPage));
        if (typeInput.value) {
            params.set("type", typeInput.value);
        }
        if (width) {
            params.set("width", width);
        }
        if (height) {
            params.set("height", height);
        }
        if (loraFilter.value) {
            params.set("lora", loraFilter.value);
        }
        if (modelFilter.value) {
            params.set("model", modelFilter.value);
        }
        if (tagFilter.value) {
            params.set("tag", tagFilter.value);
        }
        if (nsfwHideInput.checked) {
            params.set("hideNsfw", "true");
        }

        const text = params.toString();
        return text ? "?" + text : "";
    }

    function withHide(url) {
        if (!nsfwHideInput.checked) {
            return url;
        }
        return url + (url.indexOf("?") === -1 ? "?" : "&") + "hideNsfw=true";
    }

    function recipeDetailUrl(root, id) {
        const url = withHide(root + id);
        if ((mode !== "loras" && mode !== "models") || !appliedSearch) {
            return url;
        }
        return url + (url.indexOf("?") === -1 ? "?" : "&") + "search=" + encodeURIComponent(appliedSearch);
    }

    let loraOptionsTicket = 0;

    async function loadLoraFilterOptions(options) {
        const ticket = ++loraOptionsTicket;
        try {
            const response = await fetch(withHide("/api/loras/names"));
            if (ticket !== loraOptionsTicket || !response.ok) {
                return;
            }
            const body = await response.json();
            if (ticket !== loraOptionsTicket) {
                return;
            }
            const selected = loraFilter.value;
            const names = [];
            const seen = new Set();
            for (const item of body.names || []) {
                const name = String(item || "").trim();
                const key = name.toLowerCase();
                if (!name || seen.has(key)) {
                    continue;
                }
                seen.add(key);
                names.push(name);
            }
            names.sort((left, right) => left.localeCompare(right, undefined, { sensitivity: "base" }));
            loraFilter.replaceChildren();
            const all = document.createElement("option");
            all.value = "";
            all.textContent = "All";
            loraFilter.append(all);
            for (const name of names) {
                const option = document.createElement("option");
                option.value = name;
                option.textContent = name;
                loraFilter.append(option);
            }
            if (!selected) {
                return;
            }
            const restored = [...loraFilter.options].some((option) => option.value.toLowerCase() === selected.toLowerCase());
            if (restored) {
                ensureLoraOption(selected);
                return;
            }
            loraFilter.value = "";
            if (mode === "assets" && !(options && options.skipRefresh)) {
                assetPage = 1;
                refresh();
            }
        } catch (error) {
            if (ticket !== loraOptionsTicket) {
                return;
            }
        }
    }

    function ensureLoraOption(uniqueName) {
        const name = String(uniqueName || "").trim();
        if (!name) {
            loraFilter.value = "";
            return;
        }
        const lower = name.toLowerCase();
        for (const option of loraFilter.options) {
            if (option.value.toLowerCase() === lower) {
                loraFilter.value = option.value;
                return;
            }
        }
        const option = document.createElement("option");
        option.value = name;
        option.textContent = name;
        loraFilter.append(option);
        loraFilter.value = name;
    }

    let modelOptionsTicket = 0;

    async function loadModelFilterOptions() {
        const ticket = ++modelOptionsTicket;
        try {
            const response = await fetch(withHide("/api/models/names"));
            if (ticket !== modelOptionsTicket || !response.ok) {
                return;
            }
            const body = await response.json();
            if (ticket !== modelOptionsTicket) {
                return;
            }
            const selected = modelFilter.value;
            const names = [];
            const seen = new Set();
            for (const item of body.names || []) {
                const name = String(item || "").trim();
                const key = name.toLowerCase();
                if (!name || seen.has(key)) {
                    continue;
                }
                seen.add(key);
                names.push(name);
            }
            names.sort((left, right) => left.localeCompare(right, undefined, { sensitivity: "base" }));
            modelFilter.replaceChildren();
            const all = document.createElement("option");
            all.value = "";
            all.textContent = "All";
            modelFilter.append(all);
            for (const name of names) {
                const option = document.createElement("option");
                option.value = name;
                option.textContent = name;
                modelFilter.append(option);
            }
            if (!selected) {
                return;
            }
            const restored = [...modelFilter.options].some((option) => option.value.toLowerCase() === selected.toLowerCase());
            if (restored) {
                ensureModelOption(selected);
                return;
            }
            modelFilter.value = "";
            if (mode === "assets") {
                assetPage = 1;
                refresh();
            }
        } catch (error) {
            if (ticket !== modelOptionsTicket) {
                return;
            }
        }
    }

    function ensureModelOption(uniqueName) {
        const name = String(uniqueName || "").trim();
        if (!name) {
            modelFilter.value = "";
            return;
        }
        const lower = name.toLowerCase();
        for (const option of modelFilter.options) {
            if (option.value.toLowerCase() === lower) {
                modelFilter.value = option.value;
                return;
            }
        }
        const option = document.createElement("option");
        option.value = name;
        option.textContent = name;
        modelFilter.append(option);
        modelFilter.value = name;
    }

    async function refreshLoras(options) {
        if (!(options && options.keepPick)) {
            leaveBatchPick();
        }
        const keepId = options && options.keepId;
        const keepOpen = Boolean(options && options.keepOpen);
        const ticket = ++listTicket;
        if (listRequest) {
            listRequest.abort();
        }
        if (!keepId && !keepOpen) {
            if (addGhostOpen || addGhost) {
                askLeaveAddGhost(() => refreshLoras(options));
                return;
            }
            if (civitaiGhostOpen || civitaiGhost) {
                askLeaveCivitai(() => refreshLoras(options));
                return;
            }
            closeSidebar();
        }
        releaseCardThumbs();
        cards.replaceChildren();
        listRequest = new AbortController();
        beginListLoad(status, loadMark);
        const params = new URLSearchParams();
        if (appliedSearch) {
            params.set("search", appliedSearch);
        }
        params.set("page", String(loraPage));
        if (nsfwHideInput.checked) {
            params.set("hideNsfw", "true");
        }
        const query = params.toString();

        try {
            const response = await fetch("/api/loras" + (query ? "?" + query : ""), {
                signal: listRequest.signal
            });
            if (ticket !== listTicket) {
                return;
            }
            if (!response.ok) {
                endListLoad(status, loadMark, "The list could not be loaded.");
                showLibraryPage(1, 0, 50);
                markQuery(searchInput, appliedSearch, true);
                return;
            }
            const body = await response.json();
            if (ticket !== listTicket) {
                return;
            }
            const items = body.items || [];
            loraPage = showLibraryPage(body.page || loraPage, body.total, body.pageSize);
            endListLoad(status, loadMark, "");
            markQuery(searchInput, appliedSearch, items.length > 0);
            for (const item of items) {
                cards.append(renderCard(item));
            }
            settleBatchPick();
            requestAnimationFrame(() => layoutTagRows(cards));
            if (keepOpen && keepId) {
                markOpenCard(keepId);
            } else if (keepId) {
                const card = findGroupCard(keepId, items);
                const match = items.find((item) => item.id === keepId);
                if (!card) {
                    closeSidebar();
                } else if (!match) {
                    await selectCardVersion(card, keepId);
                    if (!activeItem || String(activeItem.id) !== String(keepId)) {
                        await loadFile(null, { id: keepId }, card);
                    }
                } else {
                    activeItem = match;
                    fillPayload(match);
                    const image = sidebarMedia.querySelector("img");
                    if (image) {
                        image.alt = match.displayName || "LoRA";
                    }
                    applyBlur();
                    card.classList.add("is-open");
                }
            }
            if (!sidebar.hidden && activeItem && !addGhostOpen && !civitaiGhostOpen) {
                loadPlace();
            }
        } catch (error) {
            if (error.name === "AbortError" || ticket !== listTicket) {
                return;
            }
            endListLoad(status, loadMark, "The list could not be loaded.");
            showLibraryPage(1, 0, 50);
            markQuery(searchInput, appliedSearch, true);
        }
    }

    async function refreshModels(options) {
        if (!(options && options.keepPick)) {
            leaveBatchPick();
        }
        const keepId = options && options.keepId;
        const keepOpen = Boolean(options && options.keepOpen);
        const ticket = ++listTicket;
        if (listRequest) {
            listRequest.abort();
        }
        if (!keepId && !keepOpen) {
            if (addGhostOpen || addGhost) {
                askLeaveAddGhost(() => refreshModels(options));
                return;
            }
            if (civitaiGhostOpen || civitaiGhost) {
                askLeaveCivitai(() => refreshModels(options));
                return;
            }
            closeSidebar();
        }
        releaseCardThumbs();
        cards.replaceChildren();
        listRequest = new AbortController();
        beginListLoad(status, loadMark);
        const params = new URLSearchParams();
        if (appliedSearch) {
            params.set("search", appliedSearch);
        }
        params.set("page", String(modelPage));
        if (nsfwHideInput.checked) {
            params.set("hideNsfw", "true");
        }
        const query = params.toString();

        try {
            const response = await fetch("/api/models" + (query ? "?" + query : ""), {
                signal: listRequest.signal
            });
            if (ticket !== listTicket) {
                return;
            }
            if (!response.ok) {
                endListLoad(status, loadMark, "The list could not be loaded.");
                showLibraryPage(1, 0, 50);
                markQuery(searchInput, appliedSearch, true);
                return;
            }
            const body = await response.json();
            if (ticket !== listTicket) {
                return;
            }
            const items = body.items || [];
            modelPage = showLibraryPage(body.page || modelPage, body.total, body.pageSize);
            endListLoad(status, loadMark, "");
            markQuery(searchInput, appliedSearch, items.length > 0);
            for (const item of items) {
                cards.append(renderCard(item));
            }
            settleBatchPick();
            requestAnimationFrame(() => layoutTagRows(cards));
            if (keepOpen && keepId) {
                markOpenCard(keepId);
                if (!sidebar.hidden && activeItem && !addGhostOpen && !civitaiGhostOpen) {
                    loadPlace();
                }
                return;
            }
            if (!keepId) {
                return;
            }
            const card = findGroupCard(keepId, items);
            if (!card) {
                closeSidebar();
                return;
            }
            if (card.dataset.id !== String(keepId)) {
                await selectCardVersion(card, keepId);
                if (!activeItem || String(activeItem.id) !== String(keepId)) {
                    await loadFile(null, { id: keepId }, card);
                }
                if (!sidebar.hidden && activeItem && !addGhostOpen && !civitaiGhostOpen) {
                    loadPlace();
                }
                return;
            }
            const detailResponse = await fetch(recipeDetailUrl("/api/models/", keepId));
            if (ticket !== listTicket) {
                return;
            }
            if (!detailResponse.ok) {
                closeSidebar();
                return;
            }
            const detail = await detailResponse.json();
            if (ticket !== listTicket) {
                return;
            }
            activeItem = detail;
            fillPayload(detail);
            applyBlur();
            card.classList.add("is-open");
            if (!sidebar.hidden && activeItem && !addGhostOpen && !civitaiGhostOpen) {
                loadPlace();
            }
        } catch (error) {
            if (error.name === "AbortError" || ticket !== listTicket) {
                return;
            }
            endListLoad(status, loadMark, "The list could not be loaded.");
            showLibraryPage(1, 0, 50);
            markQuery(searchInput, appliedSearch, true);
        }
    }

    async function submitLora() {
        loraError.textContent = "";
        const displayName = loraDisplay.value.trim();
        const uniqueName = loraUnique.value.trim();
        if (!displayName) {
            loraError.textContent = "Display name is required.";
            return;
        }
        if (!uniqueName) {
            loraError.textContent = "Filename is required.";
            return;
        }
        const download = readDownloadUrl(loraDownload.value);
        if (download.error) {
            loraError.textContent = download.error;
            return;
        }
        const comment = readComment(loraComment.value);
        if (comment.error) {
            loraError.textContent = comment.error;
            return;
        }
        const file = loraFile.files && loraFile.files[0];
        const payload = {
            displayName: displayName,
            filename: uniqueName,
            prompt: loraPrompt.value.trim(),
            comment: comment.comment,
            baseModel: loraBase.value.trim(),
            downloadUrl: download.url,
            nsfw: loraNsfw.checked
        };
        loraSubmit.disabled = true;
        loraLoadMark.hidden = false;
        try {
            let response;
            if (file) {
                const data = new FormData();
                data.append("file", file);
                data.append("payload", JSON.stringify(payload));
                response = await fetch("/api/loras", { method: "POST", body: data });
            } else {
                response = await fetch("/api/loras", {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(payload)
                });
            }
            if (!response.ok) {
                loraError.textContent = await errorMessage(response, "The LoRA could not be added.");
                return;
            }
            closeLoraDialog();
            loadLibrary();
            loadTagCatalog();
            loraPage = 1;
            refresh();
        } catch (error) {
            loraError.textContent = "The LoRA could not be added.";
        } finally {
            loraSubmit.disabled = false;
            loraLoadMark.hidden = true;
        }
    }

    async function saveLora() {
        const displayName = loraEditDisplay.value.trim();
        const uniqueName = loraEditUnique.value.trim();
        if (!displayName) {
            loraEditError.textContent = "Display name is required.";
            return;
        }
        if (!uniqueName) {
            loraEditError.textContent = "Filename is required.";
            return;
        }
        const download = readDownloadUrl(loraEditDownload.value);
        if (download.error) {
            loraEditError.textContent = download.error;
            return;
        }
        const comment = readComment(loraEditComment.value);
        if (comment.error) {
            loraEditError.textContent = comment.error;
            return;
        }
        const file = loraEditFile.files && loraEditFile.files[0];
        loraEditError.textContent = "";
        saveButton.disabled = true;
        sidebarLoadMark.hidden = false;
        try {
            const payload = {
                displayName: displayName,
                filename: uniqueName,
                prompt: loraEditPrompt.value.trim(),
                comment: comment.comment,
                baseModel: loraEditBase.value.trim(),
                downloadUrl: download.url,
                nsfw: loraEditNsfw.checked,
                versionName: loraEditVersion.value.trim()
            };
            let added = null;
            if (!loraEditNewVersion.hidden) {
                added = readNewVersion(loraEditNewName, loraEditNewFilename, "Display name and filename must be 500 characters or fewer.");
                if (added.error) {
                    loraEditError.textContent = added.error;
                    return;
                }
            }
            let response;
            if (file) {
                const data = new FormData();
                data.append("file", file);
                data.append("payload", JSON.stringify(payload));
                response = await fetch("/api/loras/" + activeItem.id, { method: "PUT", body: data });
            } else {
                response = await fetch("/api/loras/" + activeItem.id, {
                    method: "PUT",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(payload)
                });
            }
            if (!response.ok) {
                loraEditError.textContent = await errorMessage(response, "The LoRA could not be saved.");
                return;
            }
            if (added) {
                const created = await postRecipeVersion("/api/loras/", activeItem.id, {
                    displayName: displayName,
                    filename: added.filename,
                    prompt: loraEditPrompt.value.trim(),
                    comment: comment.comment,
                    baseModel: loraEditBase.value.trim(),
                    downloadUrl: download.url,
                    nsfw: loraEditNewNsfw.checked,
                    versionName: added.versionName
                });
                if (!created.ok) {
                    loraEditError.textContent = await errorMessage(created, "The LoRA could not be saved.");
                    return;
                }
            }
            const id = activeItem.id;
            exitEdit();
            loadTagCatalog();
            await refresh({ keepId: id });
            if (file) {
                const card = [...cards.querySelectorAll(".card")].find((entry) => entry.dataset.id === String(id));
                const button = card && card.querySelector(".card-name");
                if (card && button && activeItem) {
                    loadFile(button, activeItem, card);
                }
            }
        } catch (error) {
            loraEditError.textContent = "The LoRA could not be saved.";
        } finally {
            saveButton.disabled = false;
            sidebarLoadMark.hidden = true;
        }
    }

    async function submitModel() {
        modelError.textContent = "";
        const parsed = readModelForm(modelDisplay, modelUnique, modelBase, modelResolutions, modelDownload);
        if (parsed.error) {
            modelError.textContent = parsed.error;
            return;
        }
        const comment = readComment(modelComment.value);
        if (comment.error) {
            modelError.textContent = comment.error;
            return;
        }
        parsed.body.comment = comment.comment;
        parsed.body.nsfw = modelNsfw.checked;
        const file = modelFile.files && modelFile.files[0];
        modelSubmit.disabled = true;
        modelLoadMark.hidden = false;
        try {
            const response = await sendModel("/api/models", "POST", parsed.body, file);
            if (!response.ok) {
                modelError.textContent = await errorMessage(response, "The model could not be added.");
                return;
            }
            closeModelDialog();
            loadLibrary();
            loadModelFilterOptions();
            loadTagCatalog();
            modelPage = 1;
            refresh();
        } catch (error) {
            modelError.textContent = "The model could not be added.";
        } finally {
            modelSubmit.disabled = false;
            modelLoadMark.hidden = true;
        }
    }

    async function saveModel() {
        const parsed = readModelForm(modelEditDisplay, modelEditUnique, modelEditBase, modelEditResolutions, modelEditDownload);
        if (parsed.error) {
            modelEditError.textContent = parsed.error;
            return;
        }
        const comment = readComment(modelEditComment.value);
        if (comment.error) {
            modelEditError.textContent = comment.error;
            return;
        }
        parsed.body.comment = comment.comment;
        parsed.body.nsfw = modelEditNsfw.checked;
        parsed.body.versionName = modelEditVersion.value.trim();
        let added = null;
        if (!modelEditNewVersion.hidden) {
            added = readNewVersion(modelEditNewName, modelEditNewFilename, "Display name and filename must be 500 characters or less.");
            if (added.error) {
                modelEditError.textContent = added.error;
                return;
            }
        }
        const file = modelEditFile.files && modelEditFile.files[0];
        modelEditError.textContent = "";
        saveButton.disabled = true;
        sidebarLoadMark.hidden = false;
        try {
            const response = await sendModel("/api/models/" + activeItem.id, "PUT", parsed.body, file);
            if (!response.ok) {
                modelEditError.textContent = await errorMessage(response, "The model could not be saved.");
                return;
            }
            if (added) {
                const created = await postRecipeVersion("/api/models/", activeItem.id, {
                    displayName: parsed.body.displayName,
                    filename: added.filename,
                    baseModel: parsed.body.baseModel,
                    downloadUrl: parsed.body.downloadUrl,
                    comment: parsed.body.comment,
                    nsfw: modelEditNewNsfw.checked,
                    versionName: added.versionName
                });
                if (!created.ok) {
                    modelEditError.textContent = await errorMessage(created, "The model could not be saved.");
                    return;
                }
            }
            const id = activeItem.id;
            exitEdit();
            loadTagCatalog();
            await refresh({ keepId: id });
            loadModelFilterOptions();
            if (file) {
                const card = [...cards.querySelectorAll(".card")].find((entry) => entry.dataset.id === String(id));
                const button = card && card.querySelector(".card-name");
                if (card && button && activeItem) {
                    loadFile(button, activeItem, card);
                }
            }
        } catch (error) {
            modelEditError.textContent = "The model could not be saved.";
        } finally {
            saveButton.disabled = false;
            sidebarLoadMark.hidden = true;
        }
    }

    function keptThumbnailLabel(item) {
        return item && item.thumbnail ? "Current thumbnail" : "No thumbnail chosen";
    }

    function ghostFileLabel(item) {
        const version = civitaiGhostOpen ? currentGhostVersion(civitaiGhost) : null;
        if (version && version.file) {
            return version.file.name;
        }
        return keptThumbnailLabel(item);
    }

    function sendModel(url, method, body, file) {
        if (file) {
            const data = new FormData();
            data.append("file", file);
            data.append("payload", JSON.stringify(body));
            return fetch(url, { method: method, body: data });
        }
        return fetch(url, {
            method: method,
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(body)
        });
    }

    function readComment(value) {
        const comment = String(value || "").trim();
        if (comment.length > 20000) {
            return { error: "Comment must be 20000 characters or fewer." };
        }
        return { comment: comment };
    }

    function readDownloadUrl(value) {
        const url = String(value || "").trim();
        if (!url) {
            return { url: "" };
        }
        if (url.length > 2000) {
            return { error: "Download URL must be 2000 characters or fewer." };
        }
        let parsed;
        try {
            parsed = new URL(url);
        } catch (error) {
            return { error: "Download URL must be an http or https link." };
        }
        if ((parsed.protocol !== "http:" && parsed.protocol !== "https:") || !parsed.hostname) {
            return { error: "Download URL must be an http or https link." };
        }
        return { url: url };
    }

    function readModelForm(displayInput, uniqueInput, baseInput, resolutionRoot, downloadInput) {
        const displayName = displayInput.value.trim();
        const uniqueName = uniqueInput.value.trim();
        const baseModel = baseInput.value.trim();
        const download = readDownloadUrl(downloadInput.value);
        if (!displayName) {
            return { error: "Display name is required." };
        }
        if (!uniqueName) {
            return { error: "Filename is required." };
        }
        if (displayName.length > 500 || uniqueName.length > 500) {
            return { error: "Display name and filename must be 500 characters or less." };
        }
        if (baseModel.length > 200) {
            return { error: "Base model must be 200 characters or less." };
        }
        if (download.error) {
            return { error: download.error };
        }
        const resolutions = [];
        for (const row of resolutionRoot.querySelectorAll(".resolution-row")) {
            const widthText = row.querySelector(".resolution-width").value.trim();
            const heightText = row.querySelector(".resolution-height").value.trim();
            if (!widthText && !heightText) {
                continue;
            }
            if (!/^[1-9]\d*$/.test(widthText) || !/^[1-9]\d*$/.test(heightText)) {
                return { error: "Each preferred resolution needs both a width and a height." };
            }
            const width = Number(widthText);
            const height = Number(heightText);
            if (width > 16384 || height > 16384) {
                return { error: "Width and height must be 16384 or less." };
            }
            resolutions.push({ width: width, height: height });
        }
        if (resolutions.length > 24) {
            return { error: "A model can have at most 24 preferred resolutions." };
        }
        return {
            body: {
                displayName: displayName,
                filename: uniqueName,
                baseModel: baseModel,
                downloadUrl: download.url,
                resolutions: resolutions
            }
        };
    }

    function resolutionRow(width, height) {
        const row = document.createElement("div");
        row.className = "resolution-row";
        const widthLabel = document.createElement("label");
        widthLabel.append(document.createTextNode("Width"));
        const widthField = document.createElement("input");
        widthField.type = "text";
        widthField.inputMode = "numeric";
        widthField.className = "resolution-width";
        widthField.autocomplete = "off";
        widthField.spellcheck = false;
        widthField.lang = "en";
        if (width) {
            widthField.value = String(width);
        }
        widthLabel.append(widthField);
        const heightLabel = document.createElement("label");
        heightLabel.append(document.createTextNode("Height"));
        const heightField = document.createElement("input");
        heightField.type = "text";
        heightField.inputMode = "numeric";
        heightField.className = "resolution-height";
        heightField.autocomplete = "off";
        heightField.spellcheck = false;
        heightField.lang = "en";
        if (height) {
            heightField.value = String(height);
        }
        heightLabel.append(heightField);
        const remove = document.createElement("button");
        remove.type = "button";
        remove.className = "resolution-remove";
        remove.textContent = "Remove";
        remove.addEventListener("click", () => row.remove());
        row.append(widthLabel, heightLabel, remove);
        return row;
    }

    function fillResolutions(container, pairs) {
        container.replaceChildren();
        const list = Array.isArray(pairs) ? pairs : [];
        if (list.length === 0) {
            container.append(resolutionRow("", ""));
            return;
        }
        for (const pair of list) {
            container.append(resolutionRow(pair.width, pair.height));
        }
    }

    function cardLabel(value, fallback) {
        const text = String(value || "").trim();
        return text || fallback;
    }

    function leaveBatchPick() {
        if (batchPickBusy && batchPick === "delete") {
            return;
        }
        batchPickToken += 1;
        if (batchPickAbort) {
            const abort = batchPickAbort;
            batchPickAbort = null;
            abort.abort();
        }
        batchPick = "";
        batchPicked.clear();
        batchPickBusy = false;
        viewer.classList.remove("is-picking");
        for (const card of cards.querySelectorAll(".card")) {
            card.classList.remove("is-picked", "is-pick-failed");
            syncPickButton(card);
        }
        batchDownload.setAttribute("aria-pressed", "false");
        batchPublish.setAttribute("aria-pressed", "false");
        batchDelete.setAttribute("aria-pressed", "false");
        batchPickBar.hidden = true;
    }

    function syncBatchPickUi() {
        const active = batchPick === "download" || batchPick === "publish" || batchPick === "delete";
        viewer.classList.toggle("is-picking", active);
        batchPickBar.hidden = !active;
        batchDownload.setAttribute("aria-pressed", batchPick === "download" ? "true" : "false");
        batchPublish.setAttribute("aria-pressed", batchPick === "publish" ? "true" : "false");
        batchDelete.setAttribute("aria-pressed", batchPick === "delete" ? "true" : "false");
        if (!active) {
            return;
        }
        const count = batchPicked.size;
        batchPickCount.textContent = count + " selected";
        batchPickGo.textContent = batchPick === "publish" ? "Publish" : batchPick === "delete" ? "Delete" : "Download";
        batchPickGo.classList.toggle("is-publish", batchPick === "publish");
        batchPickGo.classList.toggle("is-delete", batchPick === "delete");
        batchPickGo.disabled = batchPickBusy || count === 0;
        batchPickAll.disabled = batchPickBusy || cards.querySelector(".card") === null;
        batchPickCancel.disabled = batchPickBusy && batchPick === "delete";
        for (const button of cards.querySelectorAll(".card-select")) {
            button.disabled = batchPickBusy;
        }
    }

    function syncPickButton(card) {
        const button = card.querySelector(".card-select");
        if (!button) {
            return;
        }
        button.setAttribute("aria-pressed", card.classList.contains("is-picked") ? "true" : "false");
        button.disabled = batchPickBusy;
    }

    function pickButton(card) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "card-select";
        button.textContent = "Select";
        button.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            if (!batchPick || batchPickBusy) {
                return;
            }
            toggleBatchPick(card);
        });
        return button;
    }

    function settleBatchPick() {
        if (!batchPick) {
            return;
        }
        const visible = new Set();
        for (const card of cards.querySelectorAll(".card")) {
            visible.add(card.dataset.id);
        }
        for (const id of [...batchPicked]) {
            if (!visible.has(id)) {
                batchPicked.delete(id);
            }
        }
        for (const card of cards.querySelectorAll(".card")) {
            card.classList.toggle("is-picked", batchPicked.has(card.dataset.id));
            syncPickButton(card);
        }
        syncBatchPickUi();
    }

    function toggleBatchPick(card) {
        const id = card.dataset.id;
        if (!id) {
            return;
        }
        if (batchPicked.has(id)) {
            batchPicked.delete(id);
            card.classList.remove("is-picked", "is-pick-failed");
        } else {
            batchPicked.add(id);
            card.classList.add("is-picked");
            card.classList.remove("is-pick-failed");
        }
        syncPickButton(card);
        syncBatchPickUi();
    }

    function beginBatchPick(action) {
        if (!batchStage.hidden || batchSaving) {
            return;
        }
        if (batchPick === action) {
            leaveBatchPick();
            return;
        }
        if (batchPickBusy) {
            return;
        }
        batchPick = action;
        syncBatchPickUi();
        settleBatchPick();
    }

    function toggleBatchAll() {
        if (!batchPick || batchPickBusy) {
            return;
        }
        const pageCards = [...cards.querySelectorAll(".card")];
        const all = pageCards.length > 0 && pageCards.every((card) => batchPicked.has(card.dataset.id));
        for (const card of pageCards) {
            if (all) {
                batchPicked.delete(card.dataset.id);
                card.classList.remove("is-picked", "is-pick-failed");
            } else {
                batchPicked.add(card.dataset.id);
                card.classList.add("is-picked");
                card.classList.remove("is-pick-failed");
            }
            syncPickButton(card);
        }
        syncBatchPickUi();
    }

    function cancelBatchPick() {
        if (batchPickBusy && batchPick === "delete") {
            return;
        }
        if (batchPickAbort) {
            const abort = batchPickAbort;
            batchPickAbort = null;
            abort.abort();
            batchPickBusy = false;
            loadMark.hidden = true;
            syncBatchPickUi();
            return;
        }
        leaveBatchPick();
    }

    function pickedIds() {
        const ids = [];
        for (const card of cards.querySelectorAll(".card")) {
            if (batchPicked.has(card.dataset.id)) {
                ids.push(Number(card.dataset.id));
            }
        }
        return ids;
    }

    function markPickFailed(fileId) {
        if (!fileId) {
            return;
        }
        const card = [...cards.querySelectorAll(".card")].find((entry) => entry.dataset.id === String(fileId));
        if (card) {
            card.classList.add("is-pick-failed");
        }
    }

    function pickedSpansVersions() {
        for (const card of cards.querySelectorAll(".card")) {
            if (batchPicked.has(card.dataset.id) && (card._versionIds || []).length > 1) {
                return true;
            }
        }
        return false;
    }

    function batchDeleteCopy(count) {
        const spans = pickedSpansVersions();
        if (mode === "loras") {
            if (count === 1) {
                return ["Delete this LoRA?", spans ? "Every version of this LoRA will be removed." : "This LoRA will be removed."];
            }
            return ["Delete these " + count + " LoRAs?", spans ? "Every version of each selected LoRA will be removed." : "These LoRAs will be removed."];
        }
        if (mode === "models") {
            if (count === 1) {
                return ["Delete this model?", spans ? "Every version of this model will be removed." : "This model will be removed."];
            }
            return ["Delete these " + count + " models?", spans ? "Every version of each selected model will be removed." : "These models will be removed."];
        }
        if (count === 1) {
            return ["Delete this file?", "This file will be removed."];
        }
        return ["Delete these " + count + " files?", "These files will be removed."];
    }

    function runBatchPick() {
        if (!batchPick || batchPickBusy) {
            return;
        }
        const ids = pickedIds();
        if (ids.length === 0) {
            return;
        }
        if (batchPick === "delete") {
            const copy = batchDeleteCopy(ids.length);
            showConfirm("batch-pick", copy[0], copy[1], "Delete");
            return;
        }
        runBatchZip(ids);
    }

    function saveDownload(blob, name) {
        const url = URL.createObjectURL(blob);
        const link = document.createElement("a");
        link.href = url;
        link.download = name || "file";
        document.body.appendChild(link);
        link.click();
        link.remove();
        URL.revokeObjectURL(url);
    }

    async function runBatchZip(ids) {
        const action = batchPick;
        const token = ++batchPickToken;
        const publish = action === "publish";
        batchPickBusy = true;
        syncBatchPickUi();
        loadMark.hidden = false;
        const abort = new AbortController();
        batchPickAbort = abort;
        try {
            const response = await fetch(publish ? "/api/files/batch/publish" : "/api/files/batch/download", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ ids: ids }),
                signal: abort.signal
            });
            if (token !== batchPickToken || batchPick !== action) {
                return;
            }
            if (!response.ok) {
                const failure = await readFailure(response, publish ? "The asset could not be published." : "The asset could not be downloaded.");
                status.textContent = failure.error;
                markPickFailed(failure.fileId);
                return;
            }
            const blob = await response.blob();
            if (token !== batchPickToken || batchPick !== action) {
                return;
            }
            const fallback = publish ? "scribe-publish.zip" : "scribe-download.zip";
            const name = fileNameFromDisposition(response.headers.get("Content-Disposition")) || fallback;
            saveDownload(blob, name);
            batchPickBusy = false;
            batchPickAbort = null;
            leaveBatchPick();
            await refresh();
            status.textContent = publish ? "Published." : "Downloaded.";
        } catch (error) {
            if (error && error.name === "AbortError") {
                if (batchPick === action) {
                    batchPickBusy = false;
                    batchPickAbort = null;
                    loadMark.hidden = true;
                    syncBatchPickUi();
                }
                return;
            }
            if (token !== batchPickToken || batchPick !== action) {
                return;
            }
            status.textContent = publish ? "The asset could not be published." : "The asset could not be downloaded.";
        } finally {
            if (batchPickAbort === abort) {
                batchPickAbort = null;
            }
            if (batchPick === action) {
                batchPickBusy = false;
                loadMark.hidden = true;
                syncBatchPickUi();
            }
        }
    }

    async function runBatchDeletes() {
        const token = ++batchPickToken;
        const ids = pickedIds();
        const modelRemoval = mode === "models";
        const loraRemoval = mode === "loras";
        const path = modelRemoval ? "/api/models/" : loraRemoval ? "/api/loras/" : "/api/files/";
        const failure = modelRemoval ? "The model could not be deleted." : loraRemoval ? "The LoRA could not be deleted." : "The file could not be deleted.";
        batchPickBusy = true;
        syncBatchPickUi();
        loadMark.hidden = false;
        try {
            for (const id of ids) {
                if (token !== batchPickToken) {
                    return;
                }
                const response = await fetch(path + id, { method: "DELETE" });
                if (token !== batchPickToken) {
                    return;
                }
                if (!response.ok) {
                    if (modelRemoval) {
                        loadModelFilterOptions();
                    }
                    await refresh({ keepPick: true });
                    status.textContent = await errorMessage(response, failure);
                    markPickFailed(id);
                    return;
                }
                batchPicked.delete(String(id));
            }
            batchPickBusy = false;
            leaveBatchPick();
            if (modelRemoval) {
                loadModelFilterOptions();
            }
            await refresh();
            loadLibrary();
        } catch (error) {
            if (token !== batchPickToken) {
                return;
            }
            await refresh({ keepPick: true });
            status.textContent = failure;
        } finally {
            if (batchPick === "delete") {
                batchPickBusy = false;
                loadMark.hidden = true;
                syncBatchPickUi();
            }
        }
    }

    function cardName(text, tone) {
        const name = document.createElement("div");
        name.className = tone ? "card-name " + tone : "card-name";
        name.textContent = text;
        name.title = text;
        return name;
    }

    function versionLine(versions, selectedId, onPick) {
        const line = document.createElement("div");
        line.className = "version-line";
        for (const version of versions) {
            const chip = document.createElement("button");
            chip.type = "button";
            chip.className = "version-chip";
            chip.dataset.id = String(version.id);
            if (version.matched) {
                chip.classList.add("is-match");
            }
            if (String(version.id) === String(selectedId)) {
                chip.classList.add("is-selected");
            }
            chip.textContent = String(version.name || "").trim() || "Version";
            chip.addEventListener("click", (event) => {
                event.preventDefault();
                event.stopPropagation();
                onPick(version);
            });
            line.append(chip);
        }
        return line;
    }

    function renderRecipeCard(item, tone, fallback) {
        const card = document.createElement("article");
        card.className = "card";
        card.dataset.id = String(item.id);
        card.dataset.groupId = String(item.groupId || item.id);
        const versions = Array.isArray(item.versions) ? item.versions : [];
        card._versionIds = versions.map((version) => String(version.id));
        const name = cardName(cardLabel(item.displayName, fallback), tone);
        const preview = thumbnail(Object.assign({}, item, { nsfw: Boolean(item.entityNsfw) }), () => {
            if (batchPickBusy) {
                return;
            }
            loadFile(null, { id: Number(card.dataset.id) }, card);
        });
        if (preview) {
            card.append(preview);
        }
        card.append(name);
        card.append(pickButton(card));
        return card;
    }

    async function selectCardVersion(card, id) {
        if (!card || String(card.dataset.id) === String(id) || card.dataset.loading === "1") {
            return;
        }
        const root = mode === "models" ? "/api/models/" : "/api/loras/";
        card.dataset.loading = "1";
        try {
            const detailResponse = await fetch(recipeDetailUrl(root, id));
            if (!detailResponse.ok) {
                return;
            }
            const detail = await detailResponse.json();
            const previous = card.dataset.id;
            card.dataset.id = String(detail.id);
            card.dataset.groupId = String(detail.groupId || detail.id);
            const name = card.querySelector(".card-name");
            const label = cardLabel(detail.displayName, mode === "models" ? "Model" : "LoRA");
            if (name) {
                name.textContent = label;
                name.title = label;
            }
            for (const chip of card.querySelectorAll(".version-chip")) {
                chip.classList.toggle("is-selected", chip.dataset.id === String(detail.id));
            }
            const thumbResponse = await fetch(withHide(root + id + "/thumbnail"));
            let blobUrl = "";
            if (thumbResponse.ok) {
                blobUrl = URL.createObjectURL(await thumbResponse.blob());
            }
            if (card._thumbUrl) {
                URL.revokeObjectURL(card._thumbUrl);
            }
            card._thumbUrl = blobUrl;
            const frame = thumbnail(Object.assign({}, detail, {
                nsfw: Boolean(detail.entityNsfw),
                thumbnail: blobUrl
            }), () => {
                if (batchPickBusy) {
                    return;
                }
                loadFile(null, { id: Number(card.dataset.id) }, card);
            });
            const oldFrame = card.querySelector(".thumb-frame");
            if (oldFrame && frame) {
                oldFrame.replaceWith(frame);
            } else if (frame) {
                card.prepend(frame);
            } else if (oldFrame) {
                oldFrame.remove();
            }
            if (batchPicked.has(previous)) {
                batchPicked.delete(previous);
                batchPicked.add(String(detail.id));
            }
            const sidebarOpen = activeItem && !sidebar.hidden && String(activeItem.groupId || activeItem.id) === String(detail.groupId || detail.id);
            if (sidebarOpen) {
                await loadFile(null, detail, card);
            }
        } finally {
            delete card.dataset.loading;
        }
    }

    function renderLoraCard(item) {
        return renderRecipeCard(item, "recipe-lora", "LoRA");
    }

    function renderModelCard(item) {
        return renderRecipeCard(item, "recipe-model", "Model");
    }

    function renderCard(item) {
        if (mode === "loras") {
            return renderLoraCard(item);
        }
        if (mode === "models") {
            return renderModelCard(item);
        }
        const card = document.createElement("article");
        card.className = "card";
        card.dataset.id = String(item.id);

        const open = () => {
            if (batchPickBusy) {
                return;
            }
            loadFile(null, item, card);
        };
        const preview = thumbnail(item, open, false, true);
        if (preview) {
            card.append(preview);
        }
        card.append(pickButton(card));
        return card;
    }

    function placeholderFor(kind) {
        return kind === "model" ? "/images/model-placeholder.png" : "/images/lora-placeholder.png";
    }

    function showStill(container, source, alt, placeholderKind) {
        container.replaceChildren();
        const placeholder = !source && Boolean(placeholderKind);
        if (placeholder) {
            container.dataset.placeholder = "true";
        } else {
            delete container.dataset.placeholder;
        }
        const src = source || (placeholder ? placeholderFor(placeholderKind) : "");
        if (!src) {
            return;
        }
        const image = document.createElement("img");
        image.alt = alt;
        image.src = src;
        if (placeholder) {
            image.dataset.placeholder = "true";
        }
        image.addEventListener("click", () => openLightbox(src, image.alt));
        container.append(image);
    }

    function thumbnail(item, onOpen, assetCard, showInfo) {
        const kind = assetCard ? "" : mode === "models" ? "model" : mode === "loras" ? "lora" : "";
        const placeholder = !item.thumbnail && Boolean(kind);
        const src = item.thumbnail || (placeholder ? placeholderFor(kind) : "");
        if (!src) {
            return null;
        }
        const censor = Boolean(item.nsfw) && !placeholder;
        const frame = document.createElement("div");
        frame.className = "thumb-frame";
        const image = document.createElement("img");
        image.className = "thumb";
        image.alt = "";
        image.dataset.nsfw = censor ? "true" : "false";
        if (placeholder) {
            image.dataset.placeholder = "true";
        }
        const reveal = assetCard ? "asset:" + item.id : revealKey(item.id);
        const shown = censor && revealedIds.has(reveal);
        if (censor && nsfwBlurInput.checked && !shown) {
            image.classList.add("is-blurred");
        }
        image.addEventListener("error", () => frame.remove());
        image.src = src;
        frame.append(image);
        if (showInfo) {
            frame.append(cardInfoLine(item));
        }
        if (censor) {
            const eye = document.createElement("button");
            eye.type = "button";
            eye.className = "reveal";
            eye.hidden = !nsfwBlurInput.checked;
            eye.setAttribute("aria-pressed", shown ? "true" : "false");
            const noun = assetCard ? "file" : mode === "loras" ? "LoRA" : mode === "models" ? "model" : "file";
            eye.setAttribute("aria-label", shown ? "Blur this " + noun : "Show this " + noun);
            eye.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" fill="none" stroke="currentColor" stroke-width="2" /><circle cx="12" cy="12" r="3" fill="currentColor" /><path class="reveal-slash" d="M4 20 L20 4" fill="none" stroke="currentColor" stroke-width="2" /></svg>';
            eye.addEventListener("click", (event) => {
                event.preventDefault();
                event.stopPropagation();
                const next = !revealedIds.has(reveal);
                if (assetCard) {
                    if (next) {
                        revealedIds.add(reveal);
                    } else {
                        revealedIds.delete(reveal);
                    }
                } else {
                    setCardRevealed(item, next);
                }
                if (!assetCard && activeItem && String(activeItem.id) === String(item.id)) {
                    revealed = next;
                }
                if (assetCard && mode === "assets" && activeItem && String(activeItem.id) === String(item.id)) {
                    revealed = next;
                }
                if (assetLayerItem && String(assetLayerItem.id) === String(item.id) && (assetCard || mode === "assets")) {
                    assetLayerRevealed = next;
                }
                applyBlur();
            });
            frame.append(eye);
        }
        if (typeof onOpen === "function") {
            frame.classList.add("is-openable");
            frame.addEventListener("click", (event) => {
                if (event.target.closest(".reveal")) {
                    return;
                }
                onOpen();
            });
        }
        return frame;
    }

    function cardInfoLine(item) {
        const video = item.type === "video";
        const line = document.createElement("div");
        line.className = "card-info";
        const kind = document.createElement("span");
        kind.className = "card-info-kind" + (video ? " is-video" : "");
        kind.innerHTML = video
            ? '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="6" width="18" height="12" rx="2" fill="none" stroke="currentColor" stroke-width="1.75"/><path d="M10 9.2 L15 12 L10 14.8 Z" fill="currentColor"/></svg>'
            : '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3.5" y="5" width="17" height="14" rx="2" fill="none" stroke="currentColor" stroke-width="1.75"/><circle cx="8.5" cy="9.5" r="1.4" fill="currentColor"/><path d="M4 16.5 L9 12.2 L12.2 14.6 L15.2 11.2 L20 16.5" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linejoin="round"/></svg>';
        kind.append(document.createTextNode(video ? "Video" : "Image"));
        line.append(kind);
        if (item.nsfw) {
            const mark = document.createElement("span");
            mark.className = "card-info-nsfw";
            mark.textContent = "NSFW";
            line.append(mark);
        }
        return line;
    }

    function tag(text, kind) {
        const bubble = document.createElement("span");
        bubble.className = "tag tag-" + kind;
        bubble.textContent = text;
        return bubble;
    }

    function trimDescription(value) {
        const limit = 80;
        if (value.length <= limit) {
            return value;
        }
        const cut = value.slice(0, limit);
        const space = cut.lastIndexOf(" ");
        const base = space > 40 ? cut.slice(0, space) : cut;
        return base.trimEnd() + "...";
    }

    function addPromptField(list, label, value, collapsible, phrases, tone) {
        if (!value) {
            return;
        }
        const term = document.createElement("dt");
        const nodeTone = tone || "recipe-prompt";
        term.className = "recipe-heading " + nodeTone;
        const name = document.createElement("span");
        name.textContent = label;
        term.append(name, copyButton(value));
        const detail = document.createElement("dd");
        detail.className = "prompt-field recipe-card " + nodeTone;
        detail.promptValue = value;
        detail.promptPhrases = phrases || null;
        detail.promptQuery = "";
        detail.openedBySearch = false;
        const text = document.createElement("span");
        text.className = "prompt-text";
        detail.promptText = text;
        const preview = trimPrompt(value);
        const canCollapse = Boolean(collapsible) && preview !== value;
        let button = null;
        if (canCollapse) {
            button = document.createElement("button");
            button.type = "button";
            button.className = "text-expand";
            button.addEventListener("click", () => {
                const expanded = button.getAttribute("aria-expanded") === "true";
                detail.openedBySearch = false;
                paintPrompt(detail, !expanded, expanded ? "" : detail.promptQuery);
            });
            detail.append(text, button);
        } else {
            detail.append(text);
        }
        detail.promptButton = button;
        paintPrompt(detail, false, "");
        list.append(term, detail);
    }

    function paintPrompt(detail, expanded, query) {
        const value = detail.promptValue;
        const preview = trimPrompt(value);
        const full = expanded || preview === value;
        writePrompt(detail.promptText, full ? value : preview, detail.promptPhrases, full ? query : "");
        const button = detail.promptButton;
        if (!button) {
            return;
        }
        button.textContent = full ? "Collapse" : "Expand";
        button.setAttribute("aria-expanded", full ? "true" : "false");
    }

    function markQuery(input, query, matched) {
        if (!input) {
            return;
        }
        const empty = String(query || "").trim().length > 0 && !matched;
        input.classList.toggle("is-empty", empty);
        if (empty) {
            input.title = "No matches";
        } else {
            input.removeAttribute("title");
        }
    }

    function markSearch(input, matched) {
        if (!input) {
            return;
        }
        const empty = input.value.trim().length > 0 && !matched;
        input.classList.toggle("is-empty", empty);
        if (empty) {
            input.title = "No matches";
        } else {
            input.removeAttribute("title");
        }
        if (!input.value.trim() || input.hidden) {
            showFindCount(input, 0);
        }
    }

    function findCount(input) {
        const line = input && input.closest(".find-line");
        return line ? line.querySelector(".find-count") : null;
    }

    function showFindCount(input, count) {
        const badge = findCount(input);
        if (!badge) {
            return;
        }
        const query = String(input.value || "").trim();
        if (!query || input.hidden) {
            badge.hidden = true;
            badge.textContent = "";
            badge.classList.remove("is-zero");
            badge.removeAttribute("aria-label");
            return;
        }
        const total = Math.max(0, Number(count) || 0);
        badge.hidden = false;
        badge.textContent = String(total);
        badge.classList.toggle("is-zero", total === 0);
        badge.setAttribute("aria-label", total === 1 ? "1 match" : total + " matches");
    }

    function countSearchMatches(list) {
        const chrome = sidebarChrome(list);
        const scopes = [];
        if (list) {
            scopes.push(list);
        }
        if (chrome.title && (!list || !list.contains(chrome.title))) {
            scopes.push(chrome.title);
        }
        if (chrome.tags && (!list || !list.contains(chrome.tags))) {
            scopes.push(chrome.tags);
        }
        let total = 0;
        const civitaiLink = civitaiLinkFor(list);
        if (civitaiLink && civitaiLink.classList.contains("is-hit")) {
            total += 1;
        }
        for (const scope of scopes) {
            total += scope.querySelectorAll("mark.prompt-hit").length;
            for (const hit of scope.querySelectorAll(".is-hit")) {
                if (hit.classList.contains("tag-more")) {
                    continue;
                }
                if (hit.querySelector("mark.prompt-hit")) {
                    continue;
                }
                total += 1;
            }
        }
        return total;
    }

    function applyPromptSearch(list, query, input) {
        const needle = String(query || "").trim();
        const needleLower = needle.toLowerCase();
        for (const detail of list.querySelectorAll("dd.prompt-field")) {
            const value = detail.promptValue || "";
            const hit = needleLower.length > 0 && value.toLowerCase().includes(needleLower);
            if (hit) {
                if (!detail.promptButton || detail.promptButton.getAttribute("aria-expanded") !== "true") {
                    detail.openedBySearch = true;
                }
                detail.promptQuery = needle;
                paintPrompt(detail, true, needle);
            } else if (detail.openedBySearch) {
                detail.openedBySearch = false;
                detail.promptQuery = "";
                paintPrompt(detail, false, "");
            } else if (detail.promptQuery) {
                detail.promptQuery = "";
                const expanded = detail.promptButton && detail.promptButton.getAttribute("aria-expanded") === "true";
                paintPrompt(detail, Boolean(expanded), "");
            }
        }
        highlightTagRow(sidebarChrome(list).tags, needleLower);
        highlightTitle(list, needle);
        highlightNames(list, needleLower);
        highlightPlainFields(list, needle);
        highlightResolution(list, needle);
        highlightCivitaiLink(list, needleLower);
        const count = needle ? countSearchMatches(list) : 0;
        markSearch(input, count > 0);
        showFindCount(input, count);
        scrollPromptHit(list);
    }

    function highlightTitle(list, query) {
        const title = sidebarChrome(list).title;
        if (!title || title.hidden) {
            return false;
        }
        return paintSearchText(title, title.dataset.searchText || "", query);
    }

    function highlightNames(list, needleLower) {
        let matched = false;
        for (const element of list.querySelectorAll(".search-name")) {
            const full = element.dataset.searchText || element.dataset.fullName || "";
            const hit = needleLower.length > 0 && full.toLowerCase().includes(needleLower);
            element.classList.toggle("is-hit", hit);
            if (hit) {
                matched = true;
            }
        }
        return matched;
    }

    function highlightPlainFields(list, query) {
        let matched = false;
        for (const element of list.querySelectorAll(".search-text:not([data-dimension])")) {
            if (paintSearchText(element, element.dataset.searchText || "", query)) {
                matched = true;
            }
        }
        return matched;
    }

    function highlightResolution(list, query) {
        const needle = String(query || "").trim();
        const compactNeedle = compactSearch(needle);
        let matched = false;
        for (const element of list.querySelectorAll(".search-resolution")) {
            const value = element.dataset.searchText || "";
            const rawHit = needle.length > 0 && value.toLowerCase().includes(needle.toLowerCase());
            const compactHit = compactNeedle.length > 0 && compactSearch(value).includes(compactNeedle);
            element.classList.toggle("is-hit", compactHit && !rawHit);
            if (rawHit) {
                paintSearchText(element, value, needle);
            } else {
                paintSearchText(element, value, "");
            }
            if (rawHit || compactHit) {
                matched = true;
            }
        }
        const pair = list.dataset.resolution || "";
        const pairHit = compactNeedle.length > 0 && compactSearch(pair).includes(compactNeedle);
        for (const element of list.querySelectorAll("[data-dimension]")) {
            const value = element.dataset.searchText || "";
            const rawHit = needle.length > 0 && value.toLowerCase().includes(needle.toLowerCase());
            if (rawHit) {
                element.classList.remove("is-hit");
                paintSearchText(element, value, needle);
                matched = true;
            } else if (pairHit) {
                paintSearchText(element, value, "");
                element.classList.add("is-hit");
                matched = true;
            } else {
                paintSearchText(element, value, "");
                element.classList.remove("is-hit");
            }
        }
        return matched;
    }

    function compactSearch(value) {
        return String(value || "").toLowerCase().replace(/ /g, "").replace(/×/g, "x");
    }

    function paintSearchText(element, value, query) {
        const text = String(value || "");
        const ranges = matchRanges(text, query);
        element.replaceChildren();
        if (ranges.length === 0) {
            element.textContent = text;
            return false;
        }
        paintSlice(element, text, 0, ranges);
        return true;
    }

    function scrollPromptHit(list) {
        const first = list.querySelector(".prompt-hit, .is-hit");
        if (!first) {
            return;
        }
        const box = list.getBoundingClientRect();
        if (box.height === 0) {
            return;
        }
        const hit = first.getBoundingClientRect();
        if (hit.top < box.top) {
            list.scrollTop -= box.top - hit.top;
        } else if (hit.bottom > box.bottom) {
            list.scrollTop += hit.bottom - box.bottom;
        }
    }

    function matchRanges(value, query) {
        const ranges = [];
        const needle = String(query || "").trim();
        if (!needle) {
            return ranges;
        }
        const hay = value.toLowerCase();
        const lower = needle.toLowerCase();
        let from = 0;
        while (from <= hay.length - lower.length) {
            const at = hay.indexOf(lower, from);
            if (at < 0) {
                break;
            }
            ranges.push([at, at + lower.length]);
            from = at + lower.length;
        }
        return ranges;
    }

    function paintSlice(parent, text, start, ranges) {
        let local = 0;
        while (local < text.length) {
            const abs = start + local;
            let hitEnd = -1;
            let nextStart = text.length;
            for (const range of ranges) {
                if (abs >= range[0] && abs < range[1]) {
                    hitEnd = range[1] - start;
                    break;
                }
                if (range[0] > abs) {
                    nextStart = Math.min(nextStart, range[0] - start);
                }
            }
            if (hitEnd >= 0) {
                const end = Math.min(text.length, hitEnd);
                const mark = document.createElement("mark");
                mark.className = "prompt-hit";
                mark.textContent = text.slice(local, end);
                parent.append(mark);
                local = end;
            } else {
                const end = Math.min(text.length, nextStart);
                parent.append(document.createTextNode(text.slice(local, end)));
                local = end;
            }
        }
    }

    function writePrompt(parent, value, phrases, query) {
        hideLoraTip();
        parent.replaceChildren();
        const ranges = matchRanges(value, query);
        let cursor = 0;
        const appendText = (node, text) => {
            if (!text) {
                return;
            }
            paintSlice(node, text, cursor, ranges);
            cursor += text.length;
        };
        if (!phrases || phrases.size === 0) {
            appendText(parent, value);
            return;
        }
        const parts = value.split(",");
        parts.forEach((part, index) => {
            const leading = part.match(/^\s*/)[0];
            const trailing = part.match(/\s*$/)[0];
            const core = part.slice(leading.length, part.length - trailing.length);
            appendText(parent, leading);
            const names = core ? phrases.get(phraseKey(core)) : null;
            if (names && names.length) {
                const mark = document.createElement("span");
                mark.className = "prompt-lora-word";
                mark.tabIndex = 0;
                const label = names.join("\n");
                mark.addEventListener("mouseenter", () => showLoraTip(mark, label));
                mark.addEventListener("mouseleave", hideLoraTip);
                mark.addEventListener("focus", () => showLoraTip(mark, label));
                mark.addEventListener("blur", hideLoraTip);
                appendText(mark, core);
                parent.append(mark);
            } else {
                appendText(parent, core);
            }
            appendText(parent, part.slice(leading.length + core.length));
            if (index < parts.length - 1) {
                appendText(parent, ",");
            }
        });
    }

    function phraseKey(value) {
        return value.trim().replace(/\s+/g, " ").toLowerCase();
    }

    function carryLoraPrompts(match) {
        const previous = activeItem && activeItem.loraPromptById;
        if (!previous || !match) {
            return;
        }
        const allowed = new Set();
        if (Array.isArray(match.loras)) {
            for (const use of match.loras) {
                if (use.loraId) {
                    allowed.add(String(use.loraId));
                }
            }
        }
        const next = {};
        for (const id of Object.keys(previous)) {
            if (allowed.has(String(id))) {
                next[id] = previous[id];
            }
        }
        match.loraPromptById = next;
    }

    function loraPromptPhrases(item) {
        const phrases = new Map();
        const prompts = item && item.loraPromptById;
        if (!prompts || !Array.isArray(item.loras)) {
            return phrases;
        }
        const namesById = new Map();
        for (const use of item.loras) {
            if (!use.loraId || !use.name) {
                continue;
            }
            const key = String(use.loraId);
            if (!namesById.has(key)) {
                namesById.set(key, []);
            }
            const names = namesById.get(key);
            if (!names.includes(use.name)) {
                names.push(use.name);
            }
        }
        for (const [id, prompt] of Object.entries(prompts)) {
            const names = namesById.get(String(id));
            if (!prompt || !names || names.length === 0) {
                continue;
            }
            for (const piece of String(prompt).split(",")) {
                const key = phraseKey(piece);
                if (!key) {
                    continue;
                }
                if (!phrases.has(key)) {
                    phrases.set(key, []);
                }
                const list = phrases.get(key);
                for (const name of names) {
                    if (!list.includes(name)) {
                        list.push(name);
                    }
                }
            }
        }
        return phrases;
    }

    function showLoraTip(mark, label) {
        if (!loraTip) {
            loraTip = document.createElement("div");
            loraTip.className = "lora-tip";
            loraTip.setAttribute("role", "tooltip");
            document.body.append(loraTip);
        }
        loraTip.textContent = label;
        loraTip.hidden = false;
        const rect = mark.getBoundingClientRect();
        const tip = loraTip.getBoundingClientRect();
        let left = rect.left;
        let top = rect.top - tip.height - 6;
        if (top < 8) {
            top = rect.bottom + 6;
        }
        if (left + tip.width > window.innerWidth - 8) {
            left = window.innerWidth - tip.width - 8;
        }
        if (left < 8) {
            left = 8;
        }
        loraTip.style.left = left + "px";
        loraTip.style.top = top + "px";
    }

    function hideLoraTip() {
        if (loraTip) {
            loraTip.hidden = true;
        }
    }

    function copyButton(value) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "copy-prompt";
        button.title = "Copy to clipboard";
        button.setAttribute("aria-label", "Copy to clipboard");
        const icon = copyIcon();
        const state = document.createElement("span");
        state.className = "copy-state";
        button.append(icon, state);
        button.addEventListener("click", () => copyPrompt(button, state, value));
        return button;
    }

    function copyIcon() {
        const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
        svg.setAttribute("viewBox", "0 0 24 24");
        svg.setAttribute("aria-hidden", "true");
        const front = svgPath("M6 16H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1");
        const back = svgPath("M8 8h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V10a2 2 0 0 1 2-2z");
        svg.append(front, back);
        return svg;
    }

    function svgPath(d) {
        const path = document.createElementNS("http://www.w3.org/2000/svg", "path");
        path.setAttribute("d", d);
        path.setAttribute("fill", "none");
        path.setAttribute("stroke", "currentColor");
        path.setAttribute("stroke-width", "2");
        path.setAttribute("stroke-linecap", "round");
        path.setAttribute("stroke-linejoin", "round");
        return path;
    }

    function showCopyState(button, state, message, copied) {
        window.clearTimeout(button.copyTimer);
        state.textContent = message;
        button.classList.toggle("is-copied", copied);
        button.classList.toggle("is-failed", !copied);
        button.title = message;
        button.setAttribute("aria-label", message);
        button.copyTimer = window.setTimeout(() => {
            state.textContent = "";
            button.classList.remove("is-copied", "is-failed");
            button.title = "Copy to clipboard";
            button.setAttribute("aria-label", "Copy to clipboard");
        }, 1600);
    }

    async function copyPrompt(button, state, value) {
        button.classList.add("is-pressed");
        try {
            await writeClipboard(value);
            showCopyState(button, state, "Copied", true);
        } catch (error) {
            showCopyState(button, state, "Copy failed", false);
        } finally {
            window.setTimeout(() => button.classList.remove("is-pressed"), 140);
        }
    }

    async function writeClipboard(value) {
        if (navigator.clipboard && window.isSecureContext) {
            await navigator.clipboard.writeText(value);
            return;
        }
        const area = document.createElement("textarea");
        area.value = value;
        area.setAttribute("readonly", "");
        area.style.position = "fixed";
        area.style.left = "-9999px";
        document.body.append(area);
        area.select();
        const copied = document.execCommand("copy");
        area.remove();
        if (!copied) {
            throw new Error("copy failed");
        }
    }

    function trimPrompt(value) {
        const limit = 220;
        if (value.length <= limit) {
            return value;
        }
        const cut = value.slice(0, limit);
        const space = cut.lastIndexOf(" ");
        const base = space > 140 ? cut.slice(0, space) : cut;
        return base.trimEnd() + "...";
    }

    function fillPayload(item) {
        sidebarPayload.replaceChildren();
        if (mode === "loras") {
            fillLoraFields(sidebarPayload, item);
            syncSidebarFind(item);
            applyPromptSearch(sidebarPayload, sidebarFind.value, sidebarFind);
            return;
        }
        if (mode === "models") {
            fillModelFields(sidebarPayload, item);
            syncSidebarFind(item);
            applyPromptSearch(sidebarPayload, sidebarFind.hidden ? "" : sidebarFind.value, sidebarFind);
            return;
        }
        fillAssetFields(sidebarPayload, item, sidebarFind);
    }

    function fillAssetFields(list, item, find, allowLinks) {
        list.replaceChildren();
        showSidebarTitle(list, item.fileName, "asset");
        showCivitaiLink(list, null);
        showSidebarTags(list, item, "asset");
        syncAssetFind(find, item);
        const sharedPhrases = loraPromptPhrases(item);
        addPromptField(list, "Positive", item.positive || "", true, sharedPhrases);
        addPromptField(list, "Negative", item.negative || "", true, sharedPhrases);
        addPromptField(list, "Comment", item.comment || "", true);
        const linked = allowLinks !== false;
        addLoraUses(list, item.loras, linked);
        addLinkedUses(list, item.checkpoints, "Checkpoints", linked);
        addLinkedUses(list, item.diffusionModels, "Diffusion Models", linked);
        addRecipeGroup(list, item.clipLayers, "CLIPSetLastLayer", "recipe-clip", [
            { key: "stopAtClipLayer", label: "stop_at_clip_layer" }
        ]);
        addReferences(list, item, linked);
        addReferencedBy(list, item, linked);
        addRecipeGroup(list, item.samplers, "KSampler", "recipe-sampler", [
            { key: "samplerName", label: "sampler_name" },
            { key: "scheduler", label: "scheduler" },
            { key: "cfg", label: "CFG" },
            { key: "seed", label: "seed" },
            { key: "steps", label: "steps" }
        ]);
        if (Number.isFinite(item.width) && item.width > 0 && Number.isFinite(item.height) && item.height > 0) {
            list.dataset.resolution = String(item.width) + "x" + String(item.height);
        } else {
            delete list.dataset.resolution;
        }
        const fileRows = [
            { label: "Width", value: formatDimension(item.width), dimension: Number.isFinite(item.width) && item.width > 0 },
            { label: "Height", value: formatDimension(item.height), dimension: Number.isFinite(item.height) && item.height > 0 }
        ];
        if (item.type === "video") {
            fileRows.push({ label: "Length", value: formatLength(item.lengthMs) });
        }
        fileRows.push(
            { label: "Size", value: formatSize(item.size) },
            { label: "NSFW", value: item.nsfw ? "Yes" : "No" },
            { label: "Megapixels", value: formatMeasure(item.megapixels) },
            { label: "FileType", value: item.fileType || "Unknown" }
        );
        if (item.type === "video") {
            fileRows.push({ label: "Duration", value: formatMeasure(item.durationSeconds) });
        }
        addNode(list, item.type === "video" ? "Video" : "Image", "recipe-file", fileRows);
        applyPromptSearch(list, find && !find.hidden ? find.value : "", find);
    }

    function syncAssetFind(find) {
        if (!find) {
            return;
        }
        find.hidden = false;
    }

    function clearSidebarTitle(title) {
        if (!title) {
            return;
        }
        title.textContent = "";
        delete title.dataset.searchText;
        title.hidden = true;
        title.classList.remove("is-lora", "is-model", "is-asset");
        const head = title.closest(".sidebar-head");
        if (!head) {
            return;
        }
        head.classList.remove("is-lora", "is-model", "is-asset");
        const top = head.closest(".sidebar-top");
        if (top) {
            top.classList.remove("is-lora", "is-model", "is-asset");
        }
        const tags = head.querySelector(".sidebar-tags");
        if (tags) {
            tags.replaceChildren();
        }
        clearVersionHost(head);
        const link = head.closest(".sidebar") && head.closest(".sidebar").querySelector(".civitai-link");
        if (link) {
            hideCivitaiLink(link);
        }
    }

    function sidebarChrome(list) {
        if (list === layerPayload) {
            return { title: layerTitle, head: layerHead, tags: layerTags, versions: layerVersions };
        }
        if (list === modelLayerPayload) {
            return { title: modelLayerTitle, head: modelLayerHead, tags: modelLayerTags, versions: modelLayerVersions };
        }
        if (list === assetLayerPayload) {
            return { title: assetLayerTitle, head: assetLayerHead, tags: assetLayerTags, versions: null };
        }
        return { title: sidebarTitle, head: sidebarHead, tags: sidebarTags, versions: sidebarVersions };
    }

    function showSidebarTitle(list, name, tone) {
        const chrome = sidebarChrome(list);
        const title = chrome.title;
        const head = chrome.head;
        const text = String(name || "").trim();
        const fallback = tone === "model" ? "Model" : tone === "asset" ? "Asset" : "LoRA";
        title.dataset.searchText = text || fallback;
        title.textContent = title.dataset.searchText;
        title.classList.toggle("is-lora", tone === "lora");
        title.classList.toggle("is-model", tone === "model");
        title.classList.toggle("is-asset", tone === "asset");
        title.hidden = false;
        if (head) {
            clearVersionHost(head);
            head.classList.toggle("is-lora", tone === "lora");
            head.classList.toggle("is-model", tone === "model");
            head.classList.toggle("is-asset", tone === "asset");
            const top = head.closest(".sidebar-top");
            if (top) {
                top.classList.toggle("is-lora", tone === "lora");
                top.classList.toggle("is-model", tone === "model");
                top.classList.toggle("is-asset", tone === "asset");
            }
        }
    }

    function showSidebarTags(list, item, tone) {
        const tags = sidebarChrome(list).tags;
        if (!tags) {
            return;
        }
        const entries = tone === "asset" ? assetTagEntries(item) : recipeTagEntries(item, tone);
        if (entries.length === 0) {
            tags._entries = [];
            tags._tagQuery = "";
            tags.replaceChildren();
            return;
        }
        fillTagRow(tags, entries, tone);
    }

    function syncSidebarFind(item) {
        if (mode === "loras") {
            sidebarFind.hidden = false;
            return;
        }
        sidebarFind.hidden = false;
    }

    function civitaiLinkFor(list) {
        if (list === layerPayload) {
            return layerCivitai;
        }
        if (list === modelLayerPayload) {
            return modelLayerCivitai;
        }
        if (list === sidebarPayload) {
            return sidebarCivitai;
        }
        return null;
    }

    function hideCivitaiLink(link) {
        if (!link) {
            return;
        }
        link.hidden = true;
        link.removeAttribute("href");
        delete link.dataset.searchText;
        link.classList.remove("is-hit");
    }

    function showCivitaiLink(list, item) {
        const link = civitaiLinkFor(list);
        if (!link) {
            return;
        }
        const url = String(item && item.downloadUrl || "").trim();
        if (!/^https?:\/\//i.test(url)) {
            hideCivitaiLink(link);
            return;
        }
        link.href = url;
        link.dataset.searchText = url;
        link.hidden = false;
        link.setAttribute("aria-label", "CivitAI, opens in a new tab");
    }

    function highlightCivitaiLink(list, needleLower) {
        const link = civitaiLinkFor(list);
        if (!link) {
            return false;
        }
        const url = String(link.dataset.searchText || "");
        const hit = !link.hidden && needleLower.length > 0 && url.toLowerCase().includes(needleLower);
        link.classList.toggle("is-hit", hit);
        return hit;
    }

    function versionSearchRow(item) {
        const versions = item && Array.isArray(item.versions) ? item.versions : [];
        const name = String(item && item.versionName || "").trim();
        if (versions.length < 2 && !name) {
            return null;
        }
        return { label: "Version", value: name || "Version", search: true };
    }

    function versionHost(head) {
        const top = head && head.closest(".sidebar-top");
        if (!top || !top.parentElement) {
            return null;
        }
        return top.parentElement.querySelector(":scope > .sidebar-versions");
    }

    function clearVersionHost(head) {
        const host = versionHost(head);
        if (!host) {
            return;
        }
        host.replaceChildren();
        host.hidden = true;
        host.classList.remove("is-lora", "is-model");
    }

    function mountVersionLine(list, item) {
        const chrome = sidebarChrome(list);
        const host = chrome.versions || versionHost(chrome.head);
        if (!host) {
            return;
        }
        host.replaceChildren();
        host.hidden = true;
        host.classList.remove("is-lora", "is-model");
        const versions = item && Array.isArray(item.versions) ? item.versions : [];
        if (versions.length < 2) {
            return;
        }
        const line = versionLine(versions, item.id, (chip) => {
            if (civitaiGhostOpen && list === sidebarPayload) {
                selectGhostVersion(Number(chip.id));
                return;
            }
            followVersion(list, chip.id);
        });
        host.classList.add(chrome.head && chrome.head.classList.contains("is-model") ? "is-model" : "is-lora");
        host.append(line);
        host.hidden = false;
    }

    async function followVersion(list, id) {
        if (list === layerPayload) {
            await openLoraLayer(id);
            return;
        }
        if (list === modelLayerPayload) {
            await openModelLayer(id);
            return;
        }
        const groupId = activeItem && (activeItem.groupId || activeItem.id);
        const card = [...cards.querySelectorAll(".card")].find((entry) => entry.dataset.groupId === String(groupId));
        if (card) {
            await selectCardVersion(card, id);
            return;
        }
        await loadFile(null, { id: id }, null);
    }

    function fillLoraFields(list, item) {
        showSidebarTitle(list, item.displayName, "lora");
        mountVersionLine(list, item);
        showSidebarTags(list, item, "lora");
        showCivitaiLink(list, item);
        delete list.dataset.resolution;
        const rows = [
            versionSearchRow(item),
            { label: "Filename", value: item.filename || "", search: true },
            { label: "Used by", value: formatCount(item.usedBy), explore: item.filename || "" },
            { label: "Base model", value: item.baseModel || "", search: true },
            { label: "NSFW", value: item.nsfw ? "Yes" : "No" }
        ].filter(Boolean);
        if (!item.prompt) {
            rows.push({ label: "Prompt", value: "" });
        }
        addNode(list, "LoRA", "recipe-lora", rows);
        if (item.prompt) {
            addPromptField(list, "Prompt", item.prompt, true, null, "recipe-lora");
        }
        addPromptField(list, "Comment", item.comment || "", true, null, "recipe-lora");
    }

    function referenceRoleLabel(role) {
        const value = Number(role);
        if (value === 1) {
            return "Last frame";
        }
        if (value === 2) {
            return "Other reference";
        }
        return "First frame";
    }

    function addReferences(list, item, allowLinks) {
        const references = Array.isArray(item.references) ? item.references : [];
        if (item.type !== "video" || references.length === 0) {
            return;
        }
        addAssetLinks(list, "References", references.map((reference) => ({
            id: reference.imageId,
            fileName: reference.fileName,
            role: reference.role,
            kind: "image"
        })), allowLinks);
    }

    function addReferencedBy(list, item, allowLinks) {
        const links = Array.isArray(item.referencedBy) ? item.referencedBy : [];
        if (links.length === 0) {
            return;
        }
        addAssetLinks(list, "Referenced By", links.map((link) => ({
            id: link.assetId,
            fileName: link.fileName,
            role: link.role,
            kind: link.type === "image" ? "image" : "video"
        })), allowLinks);
    }

    function addAssetLinks(list, title, links, allowLinks) {
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-file";
        term.textContent = title;
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-file";
        for (const link of links) {
            const row = document.createElement("div");
            row.className = "lora-use";
            const name = link.fileName || (link.kind === "video" ? "Video" : "Image");
            const linked = allowLinks !== false && link.id;
            const label = linked ? document.createElement("a") : document.createElement("span");
            label.className = link.id ? "reference-link tag tag-" + link.kind : "lora-name";
            label.dataset.fullName = name;
            label.textContent = name;
            label.addEventListener("mouseenter", () => showTrimmedLoraTip(label));
            label.addEventListener("mouseleave", hideLoraTip);
            label.addEventListener("focus", () => showTrimmedLoraTip(label));
            label.addEventListener("blur", hideLoraTip);
            if (linked) {
                label.href = "#";
                label.addEventListener("click", (event) => {
                    event.preventDefault();
                    openReference(link.id);
                });
            }
            const role = document.createElement("span");
            role.className = "recipe-value reference-role-label";
            role.textContent = referenceRoleLabel(link.role);
            row.append(label, role);
            detail.append(row);
        }
        list.append(term, detail);
        requestAnimationFrame(() => fitLoraNames(list));
    }

    async function openReference(assetId, options) {
        if (!assetId) {
            return;
        }
        if (assetLayerItem && String(assetLayerItem.id) === String(assetId)) {
            assetLayerClose.focus();
            return;
        }
        const ticket = ++assetLayerTicket;
        if (assetLayerRequest) {
            assetLayerRequest.abort();
        }
        assetLayerRequest = new AbortController();
        const signal = assetLayerRequest.signal;
        const ignoreHide = Boolean(options && options.ignoreHide);
        const detailPath = ignoreHide ? "/api/files/" + assetId : withHide("/api/files/" + assetId);
        const contentPath = ignoreHide ? "/api/files/" + assetId + "/content" : withHide("/api/files/" + assetId + "/content");
        try {
            const detailResponse = await fetch(detailPath, { signal: signal });
            if (ticket !== assetLayerTicket) {
                return;
            }
            if (!detailResponse.ok) {
                status.textContent = "The file could not be loaded.";
                return;
            }
            const item = await detailResponse.json();
            if (ticket !== assetLayerTicket) {
                return;
            }
            const contentResponse = await fetch(contentPath, { signal: signal });
            if (ticket !== assetLayerTicket) {
                return;
            }
            if (!contentResponse.ok) {
                status.textContent = "The file could not be loaded.";
                return;
            }
            const blob = await contentResponse.blob();
            if (ticket !== assetLayerTicket) {
                return;
            }
            presentAssetLayer(item, blob, contentResponse.headers.get("content-type") || blob.type || "");
        } catch (error) {
            if (error.name === "AbortError" || ticket !== assetLayerTicket) {
                return;
            }
            status.textContent = "The file could not be loaded.";
        } finally {
            if (ticket === assetLayerTicket) {
                assetLayerRequest = null;
            }
        }
    }

    function presentAssetLayer(item, blob, mediaType, options) {
        if (!lightbox.hidden && assetLayerUrl && lightboxImage.src === assetLayerUrl) {
            closeLightbox();
        }
        if (assetLayerUrl) {
            URL.revokeObjectURL(assetLayerUrl);
            assetLayerUrl = null;
        }
        assetLayerItem = item;
        assetLayerRevealed = revealedIds.has(revealKey(item.id));
        assetLayerUrl = URL.createObjectURL(blob);
        const playing = assetLayerMedia.querySelector("video");
        if (playing) {
            playing.pause();
            playing.removeAttribute("src");
            playing.load();
        }
        assetLayerMedia.replaceChildren();
        delete assetLayerMedia.dataset.placeholder;
        const type = String(mediaType || "").toLowerCase();
        if (type.startsWith("video/") || item.type === "video") {
            const video = document.createElement("video");
            video.controls = true;
            video.playsInline = true;
            video.src = assetLayerUrl;
            assetLayerMedia.append(video);
        } else {
            const image = document.createElement("img");
            image.alt = item.fileName || "Saved image";
            image.src = assetLayerUrl;
            image.addEventListener("click", () => openLightbox(assetLayerUrl, image.alt));
            assetLayerMedia.append(image);
        }
        assetLayerFind.value = "";
        markSearch(assetLayerFind, true);
        const picker = Boolean(options && options.picker);
        assetLayer.classList.toggle("is-picker", picker);
        fillAssetFields(assetLayerPayload, item, assetLayerFind, !picker);
        assetLayer.hidden = false;
        applyBlur();
        scrollPromptHit(assetLayerPayload);
        assetLayerClose.focus();
    }

    function closeAssetLayer() {
        assetLayerTicket += 1;
        if (assetLayerRequest) {
            assetLayerRequest.abort();
            assetLayerRequest = null;
        }
        if (!lightbox.hidden && assetLayerUrl && lightboxImage.src === assetLayerUrl) {
            closeLightbox();
        }
        const playing = assetLayerMedia.querySelector("video");
        if (playing) {
            playing.pause();
            playing.removeAttribute("src");
            playing.load();
        }
        if (assetLayerUrl) {
            URL.revokeObjectURL(assetLayerUrl);
            assetLayerUrl = null;
        }
        assetLayerItem = null;
        assetLayer.classList.remove("is-picker");
        assetLayerRevealed = false;
        for (const other of referencePickerCards.querySelectorAll(".card.is-open")) {
            other.classList.remove("is-open");
        }
        assetLayerMedia.replaceChildren();
        delete assetLayerMedia.dataset.placeholder;
        assetLayerMedia.classList.remove("is-blurred");
        assetLayerPayload.replaceChildren();
        clearSidebarTitle(assetLayerTitle);
        assetLayerFind.value = "";
        markSearch(assetLayerFind, true);
        assetLayerFind.hidden = true;
        assetLayer.hidden = true;
        applyBlur();
    }

    function addLoraUses(list, loras, allowLinks) {
        if (!Array.isArray(loras) || loras.length === 0) {
            return;
        }
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-lora";
        term.textContent = "LoRAs";
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-lora";
        for (const use of loras) {
            const row = document.createElement("div");
            row.className = "lora-use";
            const name = use.name || "";
            const linked = allowLinks !== false && use.loraId;
            const label = linked ? document.createElement("a") : document.createElement("span");
            label.className = use.loraId ? "lora-link tag tag-lora lora-name search-name" : "lora-name search-name";
            label.dataset.fullName = name;
            label.dataset.searchText = name;
            label.textContent = name;
            label.addEventListener("mouseenter", () => showTrimmedLoraTip(label));
            label.addEventListener("mouseleave", hideLoraTip);
            label.addEventListener("focus", () => showTrimmedLoraTip(label));
            label.addEventListener("blur", hideLoraTip);
            if (linked) {
                label.href = "#";
                label.addEventListener("click", (event) => {
                    event.preventDefault();
                    openLoraLayer(use.loraId);
                });
            }
            row.append(label);
            if (use.strength !== null && use.strength !== undefined && use.strength !== "") {
                const strength = document.createElement("p");
                strength.className = "lora-strength";
                const key = document.createElement("span");
                key.className = "recipe-key";
                key.textContent = "STR";
                const value = document.createElement("span");
                value.className = "recipe-value";
                value.textContent = formatStrength(use.strength);
                strength.append(key, value);
                row.append(strength);
            }
            detail.append(row);
        }
        list.append(term, detail);
        requestAnimationFrame(() => fitLoraNames(list));
    }

    function showTrimmedLoraTip(element) {
        const full = element.dataset.fullName || "";
        if (!full || element.textContent === full) {
            return;
        }
        showLoraTip(element, full);
    }

    function fitLoraNames(root) {
        if (!root) {
            return;
        }
        for (const element of root.querySelectorAll("[data-full-name]")) {
            fitLoraName(element);
        }
    }

    function fitLoraName(element) {
        const full = element.dataset.fullName || "";
        element.textContent = full;
        element.classList.remove("is-trimmed");
        if (!full || element.clientWidth === 0) {
            return;
        }
        if (element.scrollWidth <= element.clientWidth + 1) {
            return;
        }
        let low = 0;
        let high = full.length;
        let best = ":";
        while (low <= high) {
            const mid = Math.floor((low + high) / 2);
            element.textContent = full.slice(0, mid) + ":";
            if (element.scrollWidth <= element.clientWidth + 1) {
                best = element.textContent;
                low = mid + 1;
            } else {
                high = mid - 1;
            }
        }
        element.textContent = best;
        element.classList.add("is-trimmed");
    }

    function fillModelFields(list, item) {
        showSidebarTitle(list, item.displayName, "model");
        mountVersionLine(list, item);
        showSidebarTags(list, item, "model");
        showCivitaiLink(list, item);
        delete list.dataset.resolution;
        addNode(list, "Model", "recipe-model", [
            versionSearchRow(item),
            { label: "Filename", value: item.filename || "", search: true },
            { label: "Base model", value: item.baseModel || "", search: true },
            { label: "NSFW", value: item.nsfw ? "Yes" : "No" },
            { label: "Used by", value: formatCount(item.usedBy), explore: item.filename || "", exploreTone: "model" }
        ].filter(Boolean));
        addPromptField(list, "Comment", item.comment || "", true, null, "recipe-model");
        addResolutions(list, item.resolutions);
    }

    function addResolutions(list, resolutions) {
        if (!Array.isArray(resolutions) || resolutions.length === 0) {
            return;
        }
        const pairs = [];
        for (const pair of resolutions) {
            if (!pair || pair.width === undefined || pair.width === null || pair.height === undefined || pair.height === null) {
                continue;
            }
            pairs.push(String(pair.width) + "x" + String(pair.height));
        }
        if (pairs.length === 0) {
            return;
        }
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-model";
        term.textContent = "Preferred resolutions";
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-model";
        const grid = document.createElement("ul");
        grid.className = "recipe-grid";
        const line = document.createElement("li");
        for (const pair of pairs) {
            const value = document.createElement("span");
            value.className = "recipe-value search-resolution";
            value.dataset.searchText = pair;
            value.textContent = pair;
            line.append(value);
        }
        grid.append(line);
        detail.append(grid);
        list.append(term, detail);
    }

    function addLinkedUses(list, uses, title, allowLinks) {
        if (!Array.isArray(uses) || uses.length === 0) {
            return;
        }
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-model";
        term.textContent = title;
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-model";
        for (const use of uses) {
            const row = document.createElement("div");
            row.className = "lora-use";
            const name = use.name || "";
            if (use.modelId && allowLinks !== false) {
                const link = document.createElement("a");
                link.className = "model-link tag tag-model search-name";
                link.href = "#";
                link.dataset.searchText = name;
                link.textContent = name;
                link.addEventListener("click", (event) => {
                    event.preventDefault();
                    openModelLayer(use.modelId);
                });
                row.append(link);
            } else if (use.modelId) {
                const plain = document.createElement("span");
                plain.className = "model-link tag tag-model search-name";
                plain.dataset.searchText = name;
                plain.textContent = name;
                row.append(plain);
            } else {
                const plain = document.createElement("span");
                plain.className = "lora-name search-name";
                plain.dataset.searchText = name;
                plain.textContent = name;
                row.append(plain);
            }
            detail.append(row);
        }
        list.append(term, detail);
    }

    function recipeList(rows) {
        const grid = document.createElement("ul");
        grid.className = "recipe-grid";
        for (const row of rows) {
            const line = document.createElement("li");
            const key = document.createElement("span");
            key.className = "recipe-key";
            key.textContent = row.label;
            const value = row.href ? document.createElement("a") : document.createElement("span");
            value.className = row.href ? "recipe-value download-link" : "recipe-value";
            if (row.search) {
                value.classList.add("search-text");
                value.dataset.searchText = row.value;
            }
            if (row.dimension) {
                value.dataset.dimension = "1";
                value.dataset.searchText = row.value;
            }
            value.textContent = row.value;
            if (row.href) {
                value.href = row.href;
                value.target = "_blank";
                value.rel = "noopener noreferrer";
            }
            line.append(key, value);
            if (row.explore) {
                const explore = document.createElement("button");
                explore.type = "button";
                explore.className = "explore-pill" + (row.exploreTone === "model" ? " explore-model" : "");
                explore.textContent = "Explore";
                explore.addEventListener("click", (event) => {
                    event.preventDefault();
                    if (row.exploreTone === "model") {
                        exploreModel(row.explore);
                    } else {
                        exploreLora(row.explore);
                    }
                });
                line.append(explore);
            }
            grid.append(line);
        }
        return grid;
    }

    function addNode(list, title, tone, rows, options) {
        const term = document.createElement("dt");
        term.className = "recipe-heading " + tone;
        if (options && options.plainTitle) {
            term.classList.add("recipe-title");
        }
        term.textContent = title;
        if (options && options.titleText) {
            term.title = options.titleText;
        }
        const detail = document.createElement("dd");
        detail.className = "recipe-card " + tone;
        detail.append(recipeList(rows));
        list.append(term, detail);
    }

    function addRecipeGroup(list, items, title, tone, fields) {
        if (!Array.isArray(items) || items.length === 0) {
            return;
        }
        const cards = [];
        for (const item of items) {
            const rows = [];
            for (const field of fields) {
                const value = item[field.key];
                if (value === null || value === undefined || value === "") {
                    continue;
                }
                rows.push({ label: field.label, value: String(value) });
            }
            if (rows.length > 0) {
                cards.push(rows);
            }
        }
        for (let index = 0; index < cards.length; index += 1) {
            const term = document.createElement("dt");
            term.className = "recipe-heading " + tone;
            term.textContent = cards.length > 1 ? title + " " + (index + 1) : title;
            const detail = document.createElement("dd");
            detail.className = "recipe-card " + tone;
            detail.append(recipeList(cards[index]));
            list.append(term, detail);
        }
    }

    function formatStrength(value) {
        const number = Number(value);
        if (!Number.isFinite(number)) {
            return "";
        }
        return String(Math.round(number * 1000) / 1000);
    }

    function formatCount(value) {
        const number = Number(value);
        if (!Number.isFinite(number) || number < 0) {
            return "0";
        }
        return String(Math.floor(number));
    }

    async function openLoraLayer(id) {
        closeModelLayer();
        const ticket = ++layerTicket;
        try {
            const pair = await Promise.all([
                fetch(recipeDetailUrl("/api/loras/", id)),
                fetch(withHide("/api/loras/" + id + "/thumbnail"))
            ]);
            if (ticket !== layerTicket) {
                return;
            }
            const detailResponse = pair[0];
            const thumbResponse = pair[1];
            if (!detailResponse.ok) {
                status.textContent = "The LoRA could not be loaded.";
                return;
            }
            const item = await detailResponse.json();
            if (ticket !== layerTicket) {
                return;
            }
            const blob = thumbResponse.ok ? await thumbResponse.blob() : null;
            if (ticket !== layerTicket) {
                return;
            }
            presentLayer(item, blob);
        } catch (error) {
            if (ticket !== layerTicket) {
                return;
            }
            status.textContent = "The LoRA could not be loaded.";
        }
    }

    function presentLayer(item, blob) {
        exitLayerEdit();
        if (layerUrl) {
            URL.revokeObjectURL(layerUrl);
            layerUrl = null;
        }
        layerItem = item;
        layerRevealed = false;
        let source = null;
        if (blob) {
            source = URL.createObjectURL(blob);
            layerUrl = source;
        }
        showStill(layerMedia, source, item.displayName || "LoRA", source ? "" : "lora");
        layerPayload.replaceChildren();
        fillLoraFields(layerPayload, item);
        applyPromptSearch(layerPayload, layerFind.value, layerFind);
        loraLayer.hidden = false;
        scrollPromptHit(layerPayload);
        applyBlur();
        layerClose.focus();
    }

    function closeLayer() {
        layerTicket += 1;
        exitLayerEdit();
        if (layerUrl) {
            URL.revokeObjectURL(layerUrl);
            layerUrl = null;
        }
        layerItem = null;
        layerRevealed = false;
        layerMedia.replaceChildren();
        delete layerMedia.dataset.placeholder;
        layerPayload.replaceChildren();
        clearSidebarTitle(layerTitle);
        layerFind.value = "";
        markSearch(layerFind, true);
        loraLayer.hidden = true;
        applyBlur();
    }

    function enterLayerEdit() {
        if (!layerItem) {
            return;
        }
        layerEditing = true;
        layerDisplay.value = layerItem.displayName || "";
        layerUnique.value = layerItem.filename || "";
        layerPrompt.value = layerItem.prompt || "";
        layerComment.value = layerItem.comment || "";
        layerBase.value = layerItem.baseModel || "";
        layerDownload.value = layerItem.downloadUrl || "";
        layerNsfw.checked = Boolean(layerItem.nsfw);
        resetVersionEditor(null, layerVersion, layerNewVersion, layerNewName, layerNewFilename, layerNewNsfw, layerItem);
        layerFile.value = "";
        layerFileName.textContent = keptThumbnailLabel(layerItem);
        layerError.textContent = "";
        bindRecipeEdit(layerForm, document.querySelector("#lora-layer-version-section"), layerItem);
        setToolEditing(loraLayer, true);
        layerPayload.hidden = true;
        layerForm.hidden = false;
        applyBlur();
        layerDisplay.focus();
    }

    function exitLayerEdit() {
        closeTagPicker();
        layerEditing = false;
        setToolEditing(loraLayer, false);
        layerForm.hidden = true;
        layerPayload.hidden = false;
        layerError.textContent = "";
        layerSave.disabled = false;
        releasePreview("layer");
        applyBlur();
    }

    function openLayerConfirm() {
        if (!layerItem) {
            return;
        }
        const copy = entityRemovalCopy("lora", layerItem);
        showConfirm("layer", copy[0], copy[1], "Delete");
    }

    async function saveLayer() {
        if (!layerItem || !layerEditing) {
            return;
        }
        const displayName = layerDisplay.value.trim();
        const uniqueName = layerUnique.value.trim();
        if (!displayName) {
            layerError.textContent = "Display name is required.";
            return;
        }
        if (!uniqueName) {
            layerError.textContent = "Filename is required.";
            return;
        }
        const download = readDownloadUrl(layerDownload.value);
        if (download.error) {
            layerError.textContent = download.error;
            return;
        }
        const comment = readComment(layerComment.value);
        if (comment.error) {
            layerError.textContent = comment.error;
            return;
        }
        const file = layerFile.files && layerFile.files[0];
        const payload = {
            displayName: displayName,
            filename: uniqueName,
            prompt: layerPrompt.value.trim(),
            comment: comment.comment,
            baseModel: layerBase.value.trim(),
            downloadUrl: download.url,
            nsfw: layerNsfw.checked,
            versionName: layerVersion.value.trim()
        };
        let added = null;
        if (!layerNewVersion.hidden) {
            added = readNewVersion(layerNewName, layerNewFilename, "Display name and filename must be 500 characters or fewer.");
            if (added.error) {
                layerError.textContent = added.error;
                return;
            }
        }
        layerError.textContent = "";
        layerSave.disabled = true;
        loraLayerLoadMark.hidden = false;
        try {
            let response;
            if (file) {
                const data = new FormData();
                data.append("file", file);
                data.append("payload", JSON.stringify(payload));
                response = await fetch("/api/loras/" + layerItem.id, { method: "PUT", body: data });
            } else {
                response = await fetch("/api/loras/" + layerItem.id, {
                    method: "PUT",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(payload)
                });
            }
            if (!response.ok) {
                layerError.textContent = await errorMessage(response, "The LoRA could not be saved.");
                return;
            }
            if (added) {
                const created = await postRecipeVersion("/api/loras/", layerItem.id, {
                    displayName: displayName,
                    filename: added.filename,
                    prompt: layerPrompt.value.trim(),
                    comment: comment.comment,
                    baseModel: layerBase.value.trim(),
                    downloadUrl: download.url,
                    nsfw: layerNewNsfw.checked,
                    versionName: added.versionName
                });
                if (!created.ok) {
                    layerError.textContent = await errorMessage(created, "The LoRA could not be saved.");
                    return;
                }
            }
            const id = layerItem.id;
            const detailResponse = await fetch(recipeDetailUrl("/api/loras/", id));
            if (!detailResponse.ok) {
                exitLayerEdit();
                if (detailResponse.status === 404 && nsfwHideInput.checked) {
                    closeLayer();
                    unlinkOpenAsset(id);
                    loadLoraFilterOptions();
                }
                return;
            }
            const item = await detailResponse.json();
            const thumbResponse = await fetch(withHide("/api/loras/" + id + "/thumbnail"));
            const blob = thumbResponse.ok ? await thumbResponse.blob() : null;
            presentLayer(item, blob);
            loadTagCatalog();
            relinkOpenAsset(item);
        } catch (error) {
            layerError.textContent = "The LoRA could not be saved.";
        } finally {
            layerSave.disabled = false;
            loraLayerLoadMark.hidden = true;
        }
    }

    function relinkOpenAsset(lora) {
        if (!activeItem || mode === "loras" || !Array.isArray(activeItem.loras)) {
            return;
        }
        const unique = (lora.filename || "").trim().toLowerCase();
        for (const use of activeItem.loras) {
            const name = (use.name || "").trim().toLowerCase();
            if (use.loraId === lora.id && name !== unique) {
                use.loraId = null;
            } else if (name === unique) {
                use.loraId = lora.id;
            }
        }
        if (!activeItem.loraPromptById) {
            activeItem.loraPromptById = {};
        }
        const stillUsed = activeItem.loras.some((use) => use.loraId === lora.id);
        if (stillUsed) {
            activeItem.loraPromptById[lora.id] = lora.prompt || "";
        } else {
            delete activeItem.loraPromptById[lora.id];
        }
        fillPayload(activeItem);
    }

    function unlinkOpenAsset(id) {
        if (!activeItem || !Array.isArray(activeItem.loras)) {
            return;
        }
        let changed = false;
        for (const use of activeItem.loras) {
            if (use.loraId === id) {
                use.loraId = null;
                changed = true;
            }
        }
        if (activeItem.loraPromptById && Object.prototype.hasOwnProperty.call(activeItem.loraPromptById, id)) {
            delete activeItem.loraPromptById[id];
            changed = true;
        }
        if (changed) {
            fillPayload(activeItem);
        }
    }

    async function openModelLayer(id) {
        closeLayer();
        const ticket = ++modelLayerTicket;
        try {
            const pair = await Promise.all([
                fetch(recipeDetailUrl("/api/models/", id)),
                fetch(withHide("/api/models/" + id + "/thumbnail"))
            ]);
            if (ticket !== modelLayerTicket) {
                return;
            }
            if (!pair[0].ok) {
                status.textContent = "The model could not be loaded.";
                return;
            }
            const item = await pair[0].json();
            if (ticket !== modelLayerTicket) {
                return;
            }
            const blob = pair[1].ok ? await pair[1].blob() : null;
            if (ticket !== modelLayerTicket) {
                return;
            }
            presentModelLayer(item, blob);
        } catch (error) {
            if (ticket !== modelLayerTicket) {
                return;
            }
            status.textContent = "The model could not be loaded.";
        }
    }

    function presentModelLayer(item, blob) {
        exitModelLayerEdit();
        if (modelLayerUrl) {
            URL.revokeObjectURL(modelLayerUrl);
            modelLayerUrl = null;
        }
        modelLayerItem = item;
        modelLayerRevealed = false;
        modelLayer.classList.remove("is-model-detail");
        let source = null;
        if (blob) {
            source = URL.createObjectURL(blob);
            modelLayerUrl = source;
        }
        showStill(modelLayerMedia, source, item.displayName || "Model", source ? "" : "model");
        modelLayerPayload.replaceChildren();
        fillModelFields(modelLayerPayload, item);
        modelLayerFind.hidden = false;
        applyPromptSearch(modelLayerPayload, modelLayerFind.value, modelLayerFind);
        applyBlur();
        modelLayer.hidden = false;
        modelLayerClose.focus();
    }

    function closeModelLayer() {
        modelLayerTicket += 1;
        exitModelLayerEdit();
        if (modelLayerUrl) {
            URL.revokeObjectURL(modelLayerUrl);
            modelLayerUrl = null;
        }
        modelLayerItem = null;
        modelLayerRevealed = false;
        modelLayerMedia.replaceChildren();
        delete modelLayerMedia.dataset.placeholder;
        modelLayerPayload.replaceChildren();
        clearSidebarTitle(modelLayerTitle);
        modelLayerFind.value = "";
        markSearch(modelLayerFind, true);
        modelLayerFind.hidden = true;
        modelLayer.classList.add("is-model-detail");
        modelLayer.hidden = true;
    }

    function enterModelLayerEdit() {
        if (!modelLayerItem) {
            return;
        }
        modelLayerEditing = true;
        modelLayerDisplay.value = modelLayerItem.displayName || "";
        modelLayerUnique.value = modelLayerItem.filename || "";
        modelLayerBase.value = modelLayerItem.baseModel || "";
        modelLayerDownload.value = modelLayerItem.downloadUrl || "";
        modelLayerComment.value = modelLayerItem.comment || "";
        modelLayerNsfw.checked = Boolean(modelLayerItem.nsfw);
        fillResolutions(modelLayerResolutions, modelLayerItem.resolutions);
        resetVersionEditor(null, modelLayerVersion, modelLayerNewVersion, modelLayerNewName, modelLayerNewFilename, modelLayerNewNsfw, modelLayerItem);
        modelLayerFile.value = "";
        modelLayerFileName.textContent = keptThumbnailLabel(modelLayerItem);
        modelLayerError.textContent = "";
        bindRecipeEdit(modelLayerForm, document.querySelector("#model-layer-version-section"), modelLayerItem);
        setToolEditing(modelLayer, true);
        modelLayerPayload.hidden = true;
        modelLayerForm.hidden = false;
        applyBlur();
        modelLayerDisplay.focus();
    }

    function exitModelLayerEdit() {
        closeTagPicker();
        modelLayerEditing = false;
        setToolEditing(modelLayer, false);
        modelLayerForm.hidden = true;
        modelLayerPayload.hidden = false;
        modelLayerError.textContent = "";
        modelLayerSave.disabled = false;
        releasePreview("model");
        applyBlur();
    }

    function openModelLayerConfirm() {
        if (!modelLayerItem) {
            return;
        }
        const copy = entityRemovalCopy("model", modelLayerItem);
        showConfirm("model-layer", copy[0], copy[1], "Delete");
    }

    async function saveModelLayer() {
        if (!modelLayerItem || !modelLayerEditing) {
            return;
        }
        const parsed = readModelForm(modelLayerDisplay, modelLayerUnique, modelLayerBase, modelLayerResolutions, modelLayerDownload);
        if (parsed.error) {
            modelLayerError.textContent = parsed.error;
            return;
        }
        const comment = readComment(modelLayerComment.value);
        if (comment.error) {
            modelLayerError.textContent = comment.error;
            return;
        }
        parsed.body.comment = comment.comment;
        parsed.body.nsfw = modelLayerNsfw.checked;
        parsed.body.versionName = modelLayerVersion.value.trim();
        let added = null;
        if (!modelLayerNewVersion.hidden) {
            added = readNewVersion(modelLayerNewName, modelLayerNewFilename, "Display name and filename must be 500 characters or less.");
            if (added.error) {
                modelLayerError.textContent = added.error;
                return;
            }
        }
        const file = modelLayerFile.files && modelLayerFile.files[0];
        modelLayerError.textContent = "";
        modelLayerSave.disabled = true;
        modelLayerLoadMark.hidden = false;
        try {
            const response = await sendModel("/api/models/" + modelLayerItem.id, "PUT", parsed.body, file);
            if (!response.ok) {
                modelLayerError.textContent = await errorMessage(response, "The model could not be saved.");
                return;
            }
            if (added) {
                const created = await postRecipeVersion("/api/models/", modelLayerItem.id, {
                    displayName: parsed.body.displayName,
                    filename: added.filename,
                    baseModel: parsed.body.baseModel,
                    downloadUrl: parsed.body.downloadUrl,
                    comment: parsed.body.comment,
                    nsfw: modelLayerNewNsfw.checked,
                    versionName: added.versionName
                });
                if (!created.ok) {
                    modelLayerError.textContent = await errorMessage(created, "The model could not be saved.");
                    return;
                }
            }
            const id = modelLayerItem.id;
            const pair = await Promise.all([
                fetch(recipeDetailUrl("/api/models/", id)),
                fetch(withHide("/api/models/" + id + "/thumbnail"))
            ]);
            if (!pair[0].ok) {
                exitModelLayerEdit();
                return;
            }
            const item = await pair[0].json();
            const blob = pair[1].ok ? await pair[1].blob() : null;
            presentModelLayer(item, blob);
            loadTagCatalog();
            relinkOpenModel(item);
            loadModelFilterOptions();
        } catch (error) {
            modelLayerError.textContent = "The model could not be saved.";
        } finally {
            modelLayerSave.disabled = false;
            modelLayerLoadMark.hidden = true;
        }
    }

    function relinkOpenModel(model) {
        if (!activeItem || mode !== "assets") {
            return;
        }
        const changedCheckpoints = relinkModelUses(activeItem.checkpoints, model);
        const changedDiffusion = relinkModelUses(activeItem.diffusionModels, model);
        if (changedCheckpoints || changedDiffusion) {
            fillPayload(activeItem);
        }
    }

    function relinkModelUses(uses, model) {
        if (!Array.isArray(uses)) {
            return false;
        }
        const unique = (model.filename || "").trim().toLowerCase();
        let changed = false;
        for (const use of uses) {
            const name = (use.name || "").trim().toLowerCase();
            if (use.modelId === model.id && name !== unique) {
                use.modelId = null;
                changed = true;
            } else if (name === unique && use.modelId !== model.id) {
                use.modelId = model.id;
                changed = true;
            }
        }
        return changed;
    }

    function unlinkOpenModel(id) {
        if (!activeItem || mode !== "assets") {
            return;
        }
        const changedCheckpoints = clearModelId(activeItem.checkpoints, id);
        const changedDiffusion = clearModelId(activeItem.diffusionModels, id);
        if (changedCheckpoints || changedDiffusion) {
            fillPayload(activeItem);
        }
    }

    function clearModelId(uses, id) {
        if (!Array.isArray(uses)) {
            return false;
        }
        let changed = false;
        for (const use of uses) {
            if (use.modelId === id) {
                use.modelId = null;
                changed = true;
            }
        }
        return changed;
    }

    function formatMeasure(value) {
        const number = Number(value);
        if (!Number.isFinite(number) || number <= 0) {
            return "Unknown";
        }
        const rounded = Math.round(number * 1000) / 1000;
        return rounded > 0 ? String(rounded) : "<0.001";
    }

    function formatDimension(value) {
        return Number.isFinite(value) && value > 0 ? String(value) : "Unknown";
    }

    function formatLength(value) {
        const milliseconds = Number(value);
        if (!Number.isFinite(milliseconds) || milliseconds <= 0) {
            return "Unknown";
        }
        const totalSeconds = Math.max(1, Math.round(milliseconds / 1000));
        const seconds = totalSeconds % 60;
        const minutes = Math.floor(totalSeconds / 60) % 60;
        const hours = Math.floor(totalSeconds / 3600);
        const parts = [];
        if (hours > 0) {
            parts.push(String(hours) + "h");
        }
        if (minutes > 0) {
            parts.push(String(minutes) + "m");
        }
        if (seconds > 0 || parts.length === 0) {
            parts.push(String(seconds) + "s");
        }
        return parts.join(" ");
    }

    function formatSize(bytes) {
        const size = Number(bytes);
        if (!Number.isFinite(size) || size < 0) {
            return "Unknown";
        }
        if (size < 1024) {
            return size + " B";
        }
        const units = ["KB", "MB", "GB"];
        let amount = size / 1024;
        let unit = 0;
        while (amount >= 1024 && unit < units.length - 1) {
            amount /= 1024;
            unit += 1;
        }
        const digits = amount >= 10 ? 0 : 1;
        return amount.toFixed(digits) + " " + units[unit];
    }

    async function exportWorkflow(id, hasWorkflow) {
        if (!hasWorkflow) {
            status.textContent = "This asset has no workflow.";
            return;
        }
        if (typeof window.showSaveFilePicker !== "function") {
            status.textContent = "This browser cannot ask for a file name.";
            return;
        }
        const responsePromise = fetch("/api/files/" + id + "/workflow");
        let handle;
        try {
            handle = await window.showSaveFilePicker({
                suggestedName: "",
                excludeAcceptAllOption: true,
                types: [{
                    description: "JSON",
                    accept: { "application/json": [".json"] }
                }]
            });
        } catch (error) {
            responsePromise.catch(() => {});
            if (error && error.name === "AbortError") {
                return;
            }
            status.textContent = "The workflow could not be saved.";
            return;
        }
        try {
            const response = await responsePromise;
            if (response.status === 404) {
                await discardSavedFile(handle);
                status.textContent = "This asset has no workflow.";
                return;
            }
            if (!response.ok) {
                await discardSavedFile(handle);
                status.textContent = "The workflow could not be exported.";
                return;
            }
            const text = await response.text();
            const writable = await handle.createWritable();
            await writable.write(new Blob([text], { type: "application/json" }));
            await writable.close();
            status.textContent = "Workflow exported.";
        } catch (error) {
            status.textContent = "The workflow could not be exported.";
        }
    }

    function publishFileType(contentType) {
        const mime = String(contentType || "").split(";")[0].trim().toLowerCase();
        const extensions = {
            "image/jpeg": [".jpg", ".jpeg"],
            "image/png": [".png"],
            "image/webp": [".webp"],
            "image/gif": [".gif"],
            "image/bmp": [".bmp"],
            "image/tiff": [".tif", ".tiff"],
            "video/mp4": [".mp4"],
            "video/webm": [".webm"],
            "video/quicktime": [".mov"],
            "video/x-matroska": [".mkv"]
        }[mime];
        if (!extensions) {
            return null;
        }
        return {
            description: mime.indexOf("video/") === 0 ? "Video" : "Image",
            accept: { [mime]: extensions }
        };
    }

    async function publishAsset(item) {
        if (!item) {
            return;
        }
        if (typeof window.showSaveFilePicker !== "function") {
            status.textContent = "This browser cannot ask for a file name.";
            return;
        }
        sidebarPublish.disabled = true;
        sidebarLoadMark.hidden = false;
        const responsePromise = fetch("/api/files/" + item.id + "/publish");
        let handle;
        try {
            const options = { suggestedName: "" };
            const fileType = publishFileType(item.contentType);
            if (fileType) {
                options.excludeAcceptAllOption = true;
                options.types = [fileType];
            }
            try {
                handle = await window.showSaveFilePicker(options);
            } catch (error) {
                responsePromise.catch(() => {});
                if (error && error.name === "AbortError") {
                    return;
                }
                status.textContent = "The asset could not be published.";
                return;
            }
            const response = await responsePromise;
            if (!response.ok) {
                await discardSavedFile(handle);
                status.textContent = await errorMessage(response, "The asset could not be published.");
                return;
            }
            const blob = await response.blob();
            const writable = await handle.createWritable();
            await writable.write(blob);
            await writable.close();
            status.textContent = "Published.";
        } catch (error) {
            await discardSavedFile(handle);
            status.textContent = "The asset could not be published.";
        } finally {
            sidebarPublish.disabled = sidebar.classList.contains("is-editing");
            sidebarLoadMark.hidden = true;
        }
    }

    async function downloadAsset(item) {
        if (!item) {
            return;
        }
        sidebarDownload.disabled = true;
        sidebarLoadMark.hidden = false;
        try {
            const response = await fetch("/api/files/" + item.id + "/download");
            if (!response.ok) {
                status.textContent = "The asset could not be downloaded.";
                return;
            }
            const name = fileNameFromDisposition(response.headers.get("Content-Disposition"));
            const blob = await response.blob();
            saveDownload(blob, name || "file");
            status.textContent = "Downloaded.";
        } catch (error) {
            status.textContent = "The asset could not be downloaded.";
        } finally {
            sidebarDownload.disabled = sidebar.classList.contains("is-editing");
            sidebarLoadMark.hidden = true;
        }
    }

    function fileNameFromDisposition(header) {
        const value = header || "";
        const encoded = /filename\*=(?:UTF-8''|utf-8'')([^;]+)/i.exec(value);
        if (encoded) {
            try {
                return decodeURIComponent(encoded[1].trim());
            } catch (error) {
                return encoded[1].trim();
            }
        }
        const quoted = /filename="([^"]*)"/i.exec(value);
        if (quoted) {
            return quoted[1];
        }
        const plain = /filename=([^;]+)/i.exec(value);
        return plain ? plain[1].trim() : "";
    }

    async function discardSavedFile(handle) {
        if (!handle || typeof handle.remove !== "function") {
            return;
        }
        try {
            await handle.remove();
        } catch (error) {
            // The empty file could not be removed.
        }
    }

    async function errorMessage(response, fallback) {
        const failure = await readFailure(response, fallback);
        return failure.error;
    }

    async function readFailure(response, fallback) {
        try {
            const body = await response.json();
            const error = body && typeof body.error === "string" && body.error ? body.error : fallback;
            const fileId = body && typeof body.fileId === "number" && body.fileId > 0 ? body.fileId : 0;
            return { error: error, fileId: fileId };
        } catch (error) {
            return { error: fallback, fileId: 0 };
        }
    }

    function setFormError(errorEl, showEl, message, fileId) {
        errorEl.textContent = message;
        if (!showEl) {
            return;
        }
        if (fileId > 0) {
            showEl.dataset.fileId = String(fileId);
            showEl.hidden = false;
            return;
        }
        showEl.hidden = true;
        delete showEl.dataset.fileId;
    }

    async function showDuplicate(fileId, layer) {
        if (layer) {
            await openReference(fileId, { ignoreHide: true });
            return;
        }
        if (addGhostOpen || addGhost) {
            addUploading = false;
            closeAddGhost(true);
        }
        closeUpload();
        try {
            const detailResponse = await fetch("/api/files/" + fileId);
            if (!detailResponse.ok) {
                status.textContent = "The file could not be loaded.";
                return;
            }
            const item = await detailResponse.json();
            const card = [...cards.querySelectorAll(".card")].find((entry) => entry.dataset.id === String(fileId)) || null;
            await loadFile(null, item, card, { ignoreHide: true });
        } catch (error) {
            status.textContent = "The file could not be loaded.";
        }
    }

    function isTagName(name) {
        return name.length > 0
            && name.length <= 30
            && /[\p{L}\p{Nd}]/u.test(name)
            && /^[\p{L}\p{Nd} ]+$/u.test(name);
    }

    function isReservedTag(name) {
        const key = String(name || "").trim().toLowerCase();
        return key === "nsfw" || key === "comfyui";
    }

    function readTagName(raw) {
        const name = String(raw || "").trim();
        if (!name) {
            return { name: "", error: "Tag name is required." };
        }
        if (!isTagName(name)) {
            return { name: name, error: "Tag names can use letters, numbers, and spaces, up to 30 characters." };
        }
        if (isReservedTag(name)) {
            return { name: name, error: "NSFW and ComfyUI are built-in tags." };
        }
        return { name: name, error: "" };
    }

    function isTagColor(value) {
        return /^#[0-9a-fA-F]{6}$/.test(String(value || ""));
    }

    function randomTagColor() {
        const hue = Math.floor(Math.random() * 360);
        return hslToHex(hue, 0.64, 0.62);
    }

    function hslToHex(hue, saturation, lightness) {
        const channel = (offset) => {
            const k = (offset + hue / 30) % 12;
            const amount = saturation * Math.min(lightness, 1 - lightness);
            const value = lightness - amount * Math.max(-1, Math.min(k - 3, Math.min(9 - k, 1)));
            return Math.round(Math.min(255, Math.max(0, value * 255))).toString(16).padStart(2, "0");
        };
        return "#" + channel(0) + channel(8) + channel(4);
    }

    function assetTagEntries(item) {
        const video = item.type === "video";
        const entries = [{ text: video ? "Video" : "Image", kind: video ? "video" : "image" }];
        if (item.hasComfy) {
            entries.push({ text: "ComfyUI", kind: "comfy" });
        }
        if (item.nsfw) {
            entries.push({ text: "NSFW", kind: "nsfw" });
        }
        return entries.concat(customTagEntries(item));
    }

    function recipeTagEntries(item, tone) {
        const entries = [{
            text: item && item.civitaiModelId ? "CivitAI" : "Manual",
            kind: item && item.civitaiModelId ? "civitai" : "manual"
        }];
        const baseModel = String(item.baseModel || "").trim();
        if (baseModel) {
            entries.push({ text: baseModel, kind: "base" });
        }
        if (item.nsfw) {
            entries.push({ text: "NSFW", kind: "nsfw" });
        }
        return entries;
    }

    function customTagEntries(item) {
        const entries = [];
        for (const entry of item && item.tags || []) {
            const name = String(entry && entry.name || "").trim();
            if (!name) {
                continue;
            }
            entries.push({ text: name, kind: "custom", color: entry.color || "" });
        }
        return entries;
    }

    function customTag(name, color) {
        const bubble = tag(name, "custom");
        if (color) {
            bubble.style.setProperty("--tag-color", color);
        }
        return bubble;
    }

    function fillTagRow(row, entries, tone) {
        row.classList.add("tags", "is-fit");
        row._entries = entries.slice();
        row._tagTone = tone || "";
        row.replaceChildren();
        for (const entry of row._entries) {
            row.append(createTag(entry, row._tagTone));
        }
        const more = document.createElement("button");
        more.type = "button";
        more.className = "tag tag-more";
        more.textContent = "More";
        more.hidden = true;
        more.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            openTagList(row._entries || [], row._tagTone);
        });
        row.append(more);
        layoutTagRow(row);
    }

    function layoutTagRows(root) {
        if (!root) {
            return;
        }
        for (const row of root.querySelectorAll(".tags.is-fit")) {
            layoutTagRow(row);
        }
    }

    function layoutTagRow(row, retry) {
        if (!row || !row._entries) {
            return;
        }
        const more = row.querySelector(".tag-more");
        const pills = [...row.querySelectorAll(".tag:not(.tag-more)")];
        if (!more) {
            return;
        }
        for (const pill of pills) {
            pill.hidden = false;
        }
        more.hidden = true;
        if (row.clientWidth === 0) {
            if (!retry) {
                requestAnimationFrame(() => layoutTagRow(row, true));
            }
            return;
        }
        if (tagRowWidth(row) > row.clientWidth + 1) {
            more.hidden = false;
            for (let index = pills.length - 1; index >= 0; index -= 1) {
                if (tagRowWidth(row) <= row.clientWidth + 1) {
                    break;
                }
                pills[index].hidden = true;
            }
        }
        paintTagHits(row);
    }

    function tagPieceWidth(node) {
        const probe = node.cloneNode(true);
        probe.hidden = false;
        probe.style.position = "absolute";
        probe.style.left = "0";
        probe.style.top = "0";
        probe.style.visibility = "hidden";
        probe.style.maxWidth = "none";
        probe.style.width = "max-content";
        probe.style.flex = "none";
        document.body.append(probe);
        const width = probe.getBoundingClientRect().width;
        probe.remove();
        return width;
    }

    function tagRowWidth(row) {
        const children = [...row.children].filter((child) => !child.hidden);
        if (children.length === 0) {
            return 0;
        }
        const gap = parseFloat(getComputedStyle(row).columnGap);
        const spacing = Number.isFinite(gap) ? gap : 0;
        let total = spacing * (children.length - 1);
        for (const child of children) {
            total += tagPieceWidth(child);
        }
        return total;
    }

    function highlightTagRow(row, needle) {
        if (!row) {
            return false;
        }
        row._tagQuery = needle || "";
        return paintTagHits(row);
    }

    function paintTagHits(row) {
        const needle = String(row._tagQuery || "");
        let matched = false;
        let hiddenHit = false;
        for (const pill of row.querySelectorAll(".tag:not(.tag-more)")) {
            if (pill.classList.contains("tag-civitai") || pill.classList.contains("tag-manual")) {
                pill.classList.remove("is-hit");
                continue;
            }
            const hit = needle.length > 0 && pill.textContent.toLowerCase().includes(needle);
            pill.classList.toggle("is-hit", hit);
            if (hit) {
                matched = true;
                if (pill.hidden) {
                    hiddenHit = true;
                }
            }
        }
        const more = row.querySelector(".tag-more");
        if (more) {
            more.classList.toggle("is-hit", hiddenHit);
        }
        return matched;
    }

    function openTagList(entries, tone) {
        tagListPills.replaceChildren();
        for (const entry of entries) {
            tagListPills.append(createTag(entry, tone || ""));
        }
        tagList.hidden = false;
        tagListClose.focus();
    }

    function closeTagList() {
        tagList.hidden = true;
        tagListPills.replaceChildren();
    }

    function setPickerNote(message) {
        tagPickerNote.textContent = message || "";
        tagPickerNote.hidden = !message;
    }

    function closeTagPicker() {
        tagPicker.hidden = true;
        tagPickerEditor = null;
        tagPickerSelected.clear();
        setPickerNote("");
        tagPickerList.replaceChildren();
    }

    async function openTagPicker(editor) {
        tagPickerEditor = editor;
        tagPickerSelected.clear();
        setPickerNote("");
        tagPickerSearch.value = "";
        tagPickerList.replaceChildren();
        await loadTagCatalog();
        if (tagPickerEditor !== editor) {
            return;
        }
        renderTagPicker();
        tagPicker.hidden = false;
        tagPickerSearch.focus();
    }

    function renderTagPicker() {
        const needle = tagPickerSearch.value.trim().toLowerCase();
        tagPickerList.replaceChildren();
        const items = tagCatalog.filter((entry) => {
            const name = String(entry && entry.name || "");
            return !needle || name.toLowerCase().includes(needle);
        });
        if (items.length === 0) {
            const empty = document.createElement("p");
            empty.className = "tag-picker-empty";
            empty.textContent = "No tags";
            tagPickerList.append(empty);
            return;
        }
        for (const entry of items) {
            const name = String(entry.name || "");
            const key = name.toLowerCase();
            const button = document.createElement("button");
            button.type = "button";
            button.className = "tag-picker-option";
            if (tagPickerSelected.has(key)) {
                button.classList.add("is-selected");
            }
            button.append(customTag(name, entry.color));
            button.addEventListener("click", () => {
                if (tagPickerSelected.has(key)) {
                    tagPickerSelected.delete(key);
                    button.classList.remove("is-selected");
                } else {
                    tagPickerSelected.add(key);
                    button.classList.add("is-selected");
                }
            });
            tagPickerList.append(button);
        }
    }

    function applyTagPicker() {
        const editor = tagPickerEditor;
        if (!editor) {
            closeTagPicker();
            return;
        }
        const selected = [];
        for (const entry of tagCatalog) {
            const name = String(entry && entry.name || "");
            if (tagPickerSelected.has(name.toLowerCase())) {
                selected.push({ name: name, color: entry.color || "" });
            }
        }
        if (selected.length === 0) {
            closeTagPicker();
            return;
        }
        const result = editor.accept(selected);
        if (result.added === 0) {
            setPickerNote(result.capped ? "An item can have at most 50 tags." : "This tag already exists.");
            return;
        }
        closeTagPicker();
    }

    function tagsOf(form) {
        const editor = tagEditors.get(form);
        return editor ? editor.value() : [];
    }

    function loadEditorTags(form, item) {
        const editor = tagEditors.get(form);
        if (editor) {
            editor.load(item && item.tags);
        }
    }

    function clearEditorTags(form) {
        const editor = tagEditors.get(form);
        if (editor) {
            editor.clear();
        }
    }

    function mountTagEditors() {
        mountTagEditor(uploadForm);
        mountTagEditor(editForm);
        mountTagEditor(loraForm);
        mountTagEditor(loraEditForm);
        mountTagEditor(layerForm);
        mountTagEditor(modelForm);
        mountTagEditor(modelEditForm);
        mountTagEditor(modelLayerForm);
        mountTagEditor(batchForm);
    }

    function mountTagEditor(form) {
        const host = form && form.querySelector(".tag-editor-host");
        if (!host || tagEditors.has(form)) {
            return;
        }
        const tone = host.dataset.tone || "asset";
        const section = document.createElement("section");
        section.className = "tag-editor tone-" + tone;
        const pills = document.createElement("div");
        pills.className = "tag-editor-pills";
        const row = document.createElement("div");
        row.className = "tag-editor-add";
        const nameLabel = document.createElement("label");
        nameLabel.append(document.createTextNode("Name"));
        const input = document.createElement("input");
        input.type = "text";
        input.maxLength = 30;
        input.autocomplete = "off";
        input.spellcheck = false;
        input.setAttribute("aria-label", "Tag name");
        nameLabel.append(input);
        const add = document.createElement("button");
        add.type = "button";
        add.className = "tag-add";
        add.textContent = "Add";
        row.append(nameLabel, add);
        const suggest = document.createElement("div");
        suggest.className = "tag-suggest";
        suggest.hidden = true;
        suggest.setAttribute("role", "listbox");
        suggest.setAttribute("aria-label", "Matching tags");
        const note = document.createElement("p");
        note.className = "tag-editor-note";
        if (!host.closest(".edit-section")) {
            const label = document.createElement("span");
            label.className = "tag-editor-label";
            label.textContent = host.dataset.label || "Tags";
            section.append(label);
        }
        section.append(pills, row, suggest, note);
        host.append(section);

        const state = [];
        const editor = {
            note(message) {
                note.textContent = message || "";
            },
            clear() {
                state.length = 0;
                input.value = "";
                hideSuggestions();
                editor.note("");
                editor.render();
            },
            load(tags) {
                state.length = 0;
                const seen = new Set();
                for (const entry of tags || []) {
                    const name = String(entry && entry.name || "").trim();
                    const key = name.toLowerCase();
                    if (!name || seen.has(key)) {
                        continue;
                    }
                    seen.add(key);
                    state.push({
                        name: name,
                        color: isTagColor(entry.color) ? String(entry.color).toLowerCase() : randomTagColor()
                    });
                }
                input.value = "";
                hideSuggestions();
                editor.note("");
                editor.render();
            },
            value() {
                return state.map((entry) => ({ name: entry.name, color: entry.color }));
            },
            has(name) {
                const key = String(name || "").toLowerCase();
                return state.some((entry) => entry.name.toLowerCase() === key);
            },
            accept(selected) {
                const fresh = [];
                let duplicates = 0;
                let capped = false;
                for (const entry of selected) {
                    const name = String(entry.name || "").trim();
                    if (!name || editor.has(name) || fresh.some((item) => item.name.toLowerCase() === name.toLowerCase())) {
                        duplicates += 1;
                        continue;
                    }
                    if (state.length + fresh.length >= 50) {
                        capped = true;
                        break;
                    }
                    fresh.push({
                        name: name,
                        color: isTagColor(entry.color) ? String(entry.color).toLowerCase() : randomTagColor()
                    });
                }
                for (let index = fresh.length - 1; index >= 0; index -= 1) {
                    state.unshift(fresh[index]);
                }
                if (capped) {
                    editor.note("An item can have at most 50 tags.");
                } else if (duplicates > 0) {
                    editor.note("This tag already exists.");
                } else {
                    editor.note("");
                }
                editor.render();
                return { added: fresh.length, duplicates: duplicates, capped: capped };
            },
            render() {
                pills.replaceChildren();
                for (const entry of state) {
                    const pill = customTag(entry.name, entry.color);
                    const remove = document.createElement("button");
                    remove.type = "button";
                    remove.className = "tag-remove";
                    remove.setAttribute("aria-label", "Remove " + entry.name);
                    remove.textContent = "×";
                    remove.addEventListener("click", () => {
                        const index = state.indexOf(entry);
                        if (index >= 0) {
                            state.splice(index, 1);
                        }
                        editor.note("");
                        editor.render();
                    });
                    pill.append(remove);
                    pills.append(pill);
                }
            }
        };

        function hideSuggestions() {
            suggest.hidden = true;
            suggest.replaceChildren();
        }

        function showSuggestions() {
            const needle = input.value.trim().toLowerCase();
            suggest.replaceChildren();
            if (!needle) {
                suggest.hidden = true;
                return;
            }
            const items = tagCatalog.filter((entry) => String(entry && entry.name || "").toLowerCase().includes(needle));
            if (items.length === 0) {
                suggest.hidden = true;
                return;
            }
            for (const entry of items) {
                const name = String(entry.name || "");
                const button = document.createElement("button");
                button.type = "button";
                button.className = "tag-picker-option";
                button.append(customTag(name, entry.color));
                button.addEventListener("mousedown", (event) => {
                    event.preventDefault();
                });
                button.addEventListener("click", () => {
                    const result = editor.accept([{ name: name, color: entry.color || "" }]);
                    if (result.added > 0) {
                        input.value = "";
                        hideSuggestions();
                    }
                    input.focus();
                });
                suggest.append(button);
            }
            suggest.hidden = false;
        }

        async function addTag() {
            const name = input.value.trim();
            if (!name) {
                editor.note("Tag name is required.");
                input.focus();
                return;
            }
            if (!isTagName(name)) {
                editor.note("Tag names can use letters, numbers, and spaces, up to 30 characters.");
                input.focus();
                return;
            }
            await loadTagCatalog();
            const known = tagCatalog.find((entry) => String(entry && entry.name || "").toLowerCase() === name.toLowerCase());
            if (known) {
                const result = editor.accept([{ name: String(known.name || name), color: known.color || "" }]);
                if (result.added > 0) {
                    input.value = "";
                    hideSuggestions();
                }
                input.focus();
                return;
            }
            if (editor.has(name)) {
                editor.note("This tag already exists.");
                input.focus();
                return;
            }
            if (state.length >= 50) {
                editor.note("An item can have at most 50 tags.");
                input.focus();
                return;
            }
            state.unshift({ name: name, color: randomTagColor() });
            input.value = "";
            editor.note("");
            editor.render();
            hideSuggestions();
            input.focus();
        }

        add.addEventListener("click", () => {
            addTag();
        });
        input.addEventListener("input", showSuggestions);
        input.addEventListener("focus", () => {
            loadTagCatalog().then(() => {
                if (document.activeElement === input) {
                    showSuggestions();
                }
            });
        });
        input.addEventListener("blur", () => {
            window.setTimeout(() => {
                if (!suggest.contains(document.activeElement)) {
                    suggest.hidden = true;
                }
            }, 0);
        });
        input.addEventListener("keydown", (event) => {
            if (event.key === "Enter") {
                event.preventDefault();
                addTag();
            }
        });
        tagEditors.set(form, editor);
    }

    function openTagSheet() {
        if (batchSaving || !batchStage.hidden) {
            return;
        }
        leaveBatchPick();
        tagSheet.classList.toggle("is-loras", mode === "loras");
        tagSheet.classList.toggle("is-models", mode === "models");
        tagSheetError.textContent = "";
        tagSheetSearch.value = "";
        tagSheetEditing = 0;
        tagSheetDraft = "";
        tagSheetRowError = "";
        tagSheetItems = [];
        tagSheetList.replaceChildren();
        tagSheetCount.hidden = true;
        tagSheet.hidden = false;
        tagSheetSearch.focus();
        loadTagSheet();
    }

    function closeTagSheet() {
        tagSheet.hidden = true;
        tagSheetEditing = 0;
        tagSheetDraft = "";
        tagSheetRowError = "";
        tagSheetItems = [];
        tagSheetTicket += 1;
        tagSheetBusy = false;
        tagSheetCreate.disabled = false;
        tagSheetList.replaceChildren();
        tagSheetCount.hidden = true;
        tagSheetError.textContent = "";
    }

    async function loadTagSheet() {
        const ticket = ++tagSheetTicket;
        try {
            const response = await fetch("/api/tags?usage=true");
            if (!response.ok || ticket !== tagSheetTicket) {
                if (ticket === tagSheetTicket && !tagSheet.hidden) {
                    tagSheetError.textContent = "The tags could not be loaded.";
                }
                return;
            }
            const body = await response.json();
            if (ticket !== tagSheetTicket || tagSheet.hidden) {
                return;
            }
            tagSheetItems = Array.isArray(body.items) ? body.items : [];
            if (tagSheetEditing && !tagSheetItems.some((entry) => Number(entry.id) === tagSheetEditing)) {
                tagSheetEditing = 0;
                tagSheetDraft = "";
                tagSheetRowError = "";
            }
            renderTagSheet();
        } catch (error) {
            if (ticket === tagSheetTicket && !tagSheet.hidden) {
                tagSheetError.textContent = "The tags could not be loaded.";
            }
        }
    }

    function renderTagSheet(options) {
        const focusEdit = Boolean(options && options.focusEdit);
        const needle = tagSheetSearch.value.trim().toLowerCase();
        const shown = tagSheetItems.filter((entry) => {
            const name = String(entry && entry.name || "");
            return !needle || name.toLowerCase().includes(needle);
        });
        shown.sort((left, right) => String(left.name || "").localeCompare(String(right.name || ""), undefined, { sensitivity: "base" }));
        const count = shown.length;
        tagSheetCount.hidden = false;
        tagSheetCount.textContent = String(count);
        tagSheetCount.classList.toggle("is-zero", count === 0);
        tagSheetCount.setAttribute("aria-label", count === 1 ? "1 tag" : count + " tags");
        tagSheetList.replaceChildren();
        if (shown.length === 0) {
            const empty = document.createElement("p");
            empty.className = "tag-sheet-empty";
            empty.textContent = "No tags";
            tagSheetList.append(empty);
            return;
        }
        for (const entry of shown) {
            tagSheetList.append(tagSheetItem(entry, focusEdit));
        }
    }

    function tagCountRow(label, value, tone, tagName) {
        const row = document.createElement("div");
        row.className = "tag-count tag-count-" + tone;
        const title = document.createElement("span");
        title.className = "tag-count-label";
        title.textContent = label;
        const count = Math.max(0, Number(value) || 0);
        const strong = document.createElement("b");
        strong.textContent = String(count);
        row.append(title);
        if (count > 0) {
            const explore = document.createElement("button");
            explore.type = "button";
            explore.className = "explore-pill explore-" + tone;
            explore.textContent = "Explore";
            explore.disabled = tagSheetBusy;
            explore.addEventListener("click", () => exploreTag(tagName));
            row.append(explore);
        }
        row.append(strong);
        return row;
    }

    function tagSheetItem(entry, focusEdit) {
        const id = Number(entry.id) || 0;
        const name = String(entry.name || "");
        const editing = id !== 0 && id === tagSheetEditing;
        const item = document.createElement("div");
        item.className = "tag-sheet-item";
        const row = document.createElement("div");
        row.className = "tag-sheet-row";
        row.dataset.id = String(id);
        if (editing) {
            const input = document.createElement("input");
            input.type = "text";
            input.className = "tag-sheet-rename";
            input.maxLength = 30;
            input.autocomplete = "off";
            input.spellcheck = false;
            input.setAttribute("aria-label", "Tag name");
            input.value = tagSheetDraft;
            input.addEventListener("input", () => {
                tagSheetDraft = input.value;
                if (tagSheetRowError) {
                    tagSheetRowError = "";
                    const error = item.querySelector(".tag-sheet-row-error");
                    if (error) {
                        error.remove();
                    }
                }
            });
            input.addEventListener("keydown", (event) => {
                if (event.key === "Enter") {
                    event.preventDefault();
                    saveTagRename(id);
                }
            });
            row.append(input);
            if (focusEdit) {
                queueMicrotask(() => {
                    if (tagSheetEditing !== id || tagSheet.hidden) {
                        return;
                    }
                    input.focus();
                    const end = input.value.length;
                    input.setSelectionRange(end, end);
                });
            }
        } else {
            row.append(customTag(name, entry.color));
        }

        const counts = document.createElement("div");
        counts.className = "tag-sheet-counts";
        counts.append(tagCountRow("Assets", entry.assets, "asset", name));
        row.append(counts);

        const actions = document.createElement("div");
        actions.className = "tag-sheet-actions";
        if (editing) {
            const save = document.createElement("button");
            save.type = "button";
            save.className = "tag-sheet-save";
            save.textContent = "Save";
            save.disabled = tagSheetBusy;
            save.addEventListener("click", () => saveTagRename(id));
            const cancel = document.createElement("button");
            cancel.type = "button";
            cancel.className = "tag-sheet-cancel";
            cancel.textContent = "Cancel";
            cancel.disabled = tagSheetBusy;
            cancel.addEventListener("click", () => {
                tagSheetEditing = 0;
                tagSheetDraft = "";
                tagSheetRowError = "";
                renderTagSheet();
            });
            actions.append(save, cancel);
        } else {
            const edit = document.createElement("button");
            edit.type = "button";
            edit.className = "tag-sheet-edit";
            edit.textContent = "Edit";
            edit.disabled = tagSheetBusy;
            edit.addEventListener("click", () => beginTagRename(id, name));
            const remove = document.createElement("button");
            remove.type = "button";
            remove.className = "tag-sheet-delete";
            remove.textContent = "Delete";
            remove.disabled = tagSheetBusy;
            remove.addEventListener("click", () => askDeleteTag(id));
            actions.append(edit, remove);
        }
        row.append(actions);
        item.append(row);
        if (editing && tagSheetRowError) {
            const error = document.createElement("p");
            error.className = "tag-sheet-row-error";
            error.textContent = tagSheetRowError;
            item.append(error);
        }
        return item;
    }

    function beginTagRename(id, name) {
        if (tagSheetBusy || !id) {
            return;
        }
        tagSheetEditing = id;
        tagSheetDraft = name;
        tagSheetRowError = "";
        renderTagSheet({ focusEdit: true });
    }

    function tagNameTaken(name, exceptId) {
        const key = name.toLowerCase();
        return tagSheetItems.some((entry) => Number(entry.id) !== exceptId && String(entry.name || "").toLowerCase() === key);
    }

    async function createCatalogTag() {
        if (tagSheetBusy || tagSheet.hidden) {
            return;
        }
        const read = readTagName(tagSheetSearch.value);
        if (read.error) {
            tagSheetError.textContent = read.error;
            tagSheetSearch.focus();
            return;
        }
        if (tagNameTaken(read.name, 0)) {
            tagSheetError.textContent = "This tag already exists.";
            tagSheetSearch.focus();
            return;
        }
        tagSheetBusy = true;
        tagSheetCreate.disabled = true;
        tagSheetError.textContent = "";
        const ticket = tagSheetTicket;
        try {
            const response = await fetch("/api/tags", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ name: read.name })
            });
            if (!response.ok) {
                tagSheetBusy = false;
                tagSheetCreate.disabled = false;
                if (ticket === tagSheetTicket && !tagSheet.hidden) {
                    tagSheetError.textContent = await errorMessage(response, "The tag could not be added.");
                    tagSheetSearch.focus();
                }
                return;
            }
            tagSheetSearch.value = "";
            tagSheetError.textContent = "";
            tagSheetBusy = false;
            tagSheetCreate.disabled = false;
            await loadTagCatalog();
            if (!tagSheet.hidden) {
                await loadTagSheet();
            }
        } catch (error) {
            tagSheetBusy = false;
            tagSheetCreate.disabled = false;
            if (ticket === tagSheetTicket && !tagSheet.hidden) {
                tagSheetError.textContent = "The tag could not be added.";
            }
        }
    }

    async function saveTagRename(id) {
        if (tagSheetBusy || id !== tagSheetEditing) {
            return;
        }
        const item = tagSheetItems.find((entry) => Number(entry.id) === id);
        if (!item) {
            return;
        }
        const current = String(item.name || "");
        const draft = String(tagSheetDraft || "").trim();
        if (draft === current) {
            tagSheetEditing = 0;
            tagSheetDraft = "";
            tagSheetRowError = "";
            renderTagSheet();
            return;
        }
        const read = readTagName(draft);
        if (read.error || tagNameTaken(read.name, id)) {
            tagSheetRowError = read.error || "This tag already exists.";
            renderTagSheet({ focusEdit: true });
            return;
        }
        tagSheetBusy = true;
        renderTagSheet({ focusEdit: true });
        const ticket = tagSheetTicket;
        try {
            const response = await fetch("/api/tags/" + id, {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ name: read.name })
            });
            if (!response.ok) {
                tagSheetBusy = false;
                if (ticket === tagSheetTicket && !tagSheet.hidden) {
                    tagSheetRowError = await errorMessage(response, "The tag could not be renamed.");
                    renderTagSheet({ focusEdit: true });
                }
                return;
            }
            const saved = await response.json();
            const newName = String(saved && saved.name || read.name);
            followFilterSelect(tagFilter, current, newName);
            tagSheetEditing = 0;
            tagSheetDraft = "";
            tagSheetRowError = "";
            tagSheetBusy = false;
            await loadTagCatalog();
            if (!tagSheet.hidden) {
                await loadTagSheet();
            }
            refresh();
        } catch (error) {
            tagSheetBusy = false;
            if (ticket === tagSheetTicket && !tagSheet.hidden) {
                tagSheetRowError = "The tag could not be renamed.";
                renderTagSheet({ focusEdit: true });
            }
        }
    }

    function askDeleteTag(id) {
        if (tagSheetBusy || !id) {
            return;
        }
        const item = tagSheetItems.find((entry) => Number(entry.id) === id);
        if (!item) {
            return;
        }
        tagRemovalId = id;
        tagRemovalName = String(item.name || "");
        showConfirm("tag", "Delete this tag?", "It will be removed from every asset that uses it.", "Delete");
    }

    function ensureSelectOption(select, name) {
        const wanted = String(name || "").trim();
        if (!wanted) {
            select.value = "";
            return;
        }
        const lower = wanted.toLowerCase();
        for (const option of select.options) {
            if (option.value.toLowerCase() === lower) {
                select.value = option.value;
                return;
            }
        }
        const option = document.createElement("option");
        option.value = wanted;
        option.textContent = wanted;
        select.append(option);
        select.value = wanted;
    }

    function followFilterSelect(select, previous, next) {
        const key = String(previous || "").trim().toLowerCase();
        const nextName = String(next || "").trim();
        if (!key || !nextName || select.value.trim().toLowerCase() !== key) {
            return;
        }
        const option = [...select.options].find((entry) => entry.value.toLowerCase() === key);
        if (option) {
            option.value = nextName;
            option.textContent = nextName;
            select.value = nextName;
            return;
        }
        ensureSelectOption(select, nextName);
    }

    function sidebarTagAction(entry, tone) {
        const destination = tone === "lora" ? "loras" : tone === "model" ? "models" : "assets";
        const kind = entry && entry.kind || "";
        if (kind === "image" || kind === "video") {
            return destination === "assets" ? () => exploreAssetType(kind) : null;
        }
        if (kind === "custom") {
            return destination === "assets" ? () => exploreTag(entry.text) : null;
        }
        if ((kind === "comfy" || kind === "nsfw") && destination === "assets") {
            return () => exploreTag(entry.text);
        }
        return null;
    }

    function activateSidebarTag(entry, tone) {
        const action = sidebarTagAction(entry, tone);
        if (!action) {
            return;
        }
        closeTagList();
        closeModelLayer();
        closeLayer();
        closeAssetLayer();
        if (addGhostOpen || addGhost) {
            askLeaveAddGhost(action);
            return;
        }
        if (civitaiGhostOpen || civitaiGhost) {
            askLeaveCivitai(action);
            return;
        }
        if (!closeSidebar()) {
            return;
        }
        action();
    }

    function createTag(entry, tone) {
        const actionable = Boolean(tone) && sidebarTagAction(entry, tone);
        const bubble = actionable ? document.createElement("button") : document.createElement("span");
        if (actionable) {
            bubble.type = "button";
            bubble.addEventListener("click", (event) => {
                event.preventDefault();
                event.stopPropagation();
                activateSidebarTag(entry, tone);
            });
        }
        if (entry.color) {
            bubble.style.setProperty("--tag-color", entry.color);
        }
        bubble.className = "tag tag-" + (entry.kind || "base");
        bubble.textContent = entry.text;
        return bubble;
    }

    function exploreAssetType(type) {
        closeTagSheet();
        typeInput.value = type === "video" ? "video" : "image";
        filterPanel.hidden = false;
        filtersToggle.setAttribute("aria-expanded", "true");
        filtersToggle.setAttribute("aria-controls", "filter-panel");
        setMode("assets", { keepFilters: true });
    }

    function exploreTag(name) {
        const wanted = String(name || "").trim();
        closeTagSheet();
        ensureSelectOption(tagFilter, wanted);
        filterPanel.hidden = false;
        filtersToggle.setAttribute("aria-expanded", "true");
        filtersToggle.setAttribute("aria-controls", "filter-panel");
        setMode("assets", { keepFilters: true });
    }

    async function loadTagCatalog() {
        const ticket = ++tagCatalogTicket;
        try {
            const response = await fetch("/api/tags");
            if (!response.ok || ticket !== tagCatalogTicket) {
                return;
            }
            const body = await response.json();
            if (ticket !== tagCatalogTicket) {
                return;
            }
            tagCatalog = Array.isArray(body.items) ? body.items : [];
            fillTagFilter();
            if (!tagPicker.hidden) {
                renderTagPicker();
            }
        } catch (error) {
            if (ticket !== tagCatalogTicket) {
                return;
            }
        }
    }

    function fillTagFilter() {
        const selected = tagFilter.value;
        tagFilter.replaceChildren();
        const all = document.createElement("option");
        all.value = "";
        all.textContent = "All";
        tagFilter.append(all);
        const seen = new Set();
        const names = [];
        const addName = (name) => {
            const trimmed = String(name || "").trim();
            const key = trimmed.toLowerCase();
            if (!trimmed || seen.has(key)) {
                return;
            }
            seen.add(key);
            names.push(trimmed);
        };
        addName("ComfyUI");
        addName("NSFW");
        for (const entry of tagCatalog) {
            addName(entry && entry.name);
        }
        names.sort((left, right) => left.localeCompare(right, undefined, { sensitivity: "base" }));
        for (const name of names) {
            const option = document.createElement("option");
            option.value = name;
            option.textContent = name;
            tagFilter.append(option);
        }
        if (!selected) {
            return;
        }
        const match = [...tagFilter.options].find((option) => option.value.toLowerCase() === selected.toLowerCase());
        if (match) {
            tagFilter.value = match.value;
            return;
        }
        tagFilter.value = "";
        if (mode === "assets") {
            assetPage = 1;
            refresh();
        }
    }

    async function loadModel(button, item, card) {
        const ticket = ++loadTicket;
        if (contentRequest) {
            contentRequest.abort();
        }
        exitEdit();
        for (const other of cards.querySelectorAll(".card .card-name")) {
            other.disabled = false;
        }
        if (button) {
            button.disabled = true;
        }
        closeLayer();
        closeModelLayer();
        contentRequest = new AbortController();
        try {
            const signal = contentRequest.signal;
            const pair = await Promise.all([
                fetch(recipeDetailUrl("/api/models/", item.id), { signal: signal }),
                fetch(withHide("/api/models/" + item.id + "/thumbnail"), { signal: signal })
            ]);
            if (ticket !== loadTicket) {
                return;
            }
            if (!pair[0].ok) {
                status.textContent = "The model could not be loaded.";
                return;
            }
            const detail = await pair[0].json();
            if (ticket !== loadTicket) {
                return;
            }
            const blob = pair[1].ok ? await pair[1].blob() : null;
            if (ticket !== loadTicket) {
                return;
            }
            if (activeUrl) {
                URL.revokeObjectURL(activeUrl);
                activeUrl = null;
            }
            closeLightbox();
            sidebar.classList.remove("is-model-detail");
            let source = null;
            if (blob) {
                source = URL.createObjectURL(blob);
                activeUrl = source;
            }
            showStill(sidebarMedia, source, detail.displayName || "Model", source ? "" : "model");
            activeItem = detail;
            revealed = false;
            applyBlur();
            fillPayload(detail);
            setSidebarOpen(true);
            for (const other of cards.querySelectorAll(".card")) {
                other.classList.toggle("is-open", other === card);
            }
        } catch (error) {
            if (error.name === "AbortError" || ticket !== loadTicket) {
                return;
            }
            status.textContent = "The model could not be loaded.";
        } finally {
            if (ticket === loadTicket) {
                contentRequest = null;
                if (button) {
                    button.disabled = false;
                }
            }
        }
    }

    async function loadFile(button, item, card, options) {
        if (mode === "models") {
            return loadModel(button, item, card);
        }
        const ticket = ++loadTicket;
        if (contentRequest) {
            contentRequest.abort();
        }
        exitEdit();
        for (const other of cards.querySelectorAll(".card .card-name")) {
            other.disabled = false;
        }
        if (button) {
            button.disabled = true;
        }
        closeLayer();
        closeModelLayer();
        contentRequest = new AbortController();

        try {
            const assetContent = "/api/files/" + item.id + "/content";
            const contentUrl = mode === "loras"
                ? withHide("/api/loras/" + item.id + "/thumbnail")
                : (options && options.ignoreHide ? assetContent : withHide(assetContent));
            const signal = contentRequest.signal;
            let response;
            let detailResponse = null;
            if (mode === "loras") {
                const pair = await Promise.all([
                    fetch(contentUrl, { signal: signal }),
                    fetch(recipeDetailUrl("/api/loras/", item.id), { signal: signal })
                ]);
                response = pair[0];
                detailResponse = pair[1];
            } else {
                const ids = [];
                const seen = new Set();
                if (Array.isArray(item.loras)) {
                    for (const use of item.loras) {
                        if (use.loraId && !seen.has(use.loraId)) {
                            seen.add(use.loraId);
                            ids.push(use.loraId);
                        }
                    }
                }
                const jobs = [fetch(contentUrl, { signal: signal })];
                for (const id of ids) {
                    jobs.push(fetch(withHide("/api/loras/" + id + "/prompt"), { signal: signal }));
                }
                const results = await Promise.all(jobs);
                response = results[0];
                const prompts = {};
                for (let index = 0; index < ids.length; index += 1) {
                    const promptResponse = results[index + 1];
                    if (!promptResponse.ok) {
                        continue;
                    }
                    const body = await promptResponse.json();
                    if (body && typeof body.prompt === "string") {
                        prompts[ids[index]] = body.prompt;
                    }
                }
                item.loraPromptById = prompts;
            }
            if (ticket !== loadTicket) {
                return;
            }
            const missingLoraImage = mode === "loras" && response.status === 404;
            if (!response.ok && !missingLoraImage) {
                status.textContent = mode === "loras" ? "The LoRA could not be loaded." : "The file could not be loaded.";
                return;
            }
            if (mode === "loras") {
                if (!detailResponse || !detailResponse.ok) {
                    status.textContent = "The LoRA could not be loaded.";
                    return;
                }
                const detail = await detailResponse.json();
                if (ticket !== loadTicket) {
                    return;
                }
                if (!detail || detail.id == null) {
                    status.textContent = "The LoRA could not be loaded.";
                    return;
                }
                item = detail;
            }

            const blob = missingLoraImage ? null : await response.blob();
            if (ticket !== loadTicket) {
                return;
            }

            if (activeUrl) {
                URL.revokeObjectURL(activeUrl);
                activeUrl = null;
            }
            closeLightbox();

            if (mode === "loras") {
                let source = null;
                if (blob) {
                    source = URL.createObjectURL(blob);
                    activeUrl = source;
                }
                showStill(sidebarMedia, source, item.displayName || "LoRA", source ? "" : "lora");
            } else {
                sidebarMedia.replaceChildren();
                delete sidebarMedia.dataset.placeholder;
                if (blob) {
                    const url = URL.createObjectURL(blob);
                    activeUrl = url;
                    const mediaType = (response.headers.get("content-type") || blob.type || "").toLowerCase();
                    if (mediaType.startsWith("video/")) {
                        const video = document.createElement("video");
                        video.controls = true;
                        video.playsInline = true;
                        video.src = url;
                        sidebarMedia.append(video);
                    } else {
                        const image = document.createElement("img");
                        image.alt = "Saved image";
                        image.src = url;
                        image.addEventListener("click", () => openLightbox(url, image.alt));
                        sidebarMedia.append(image);
                    }
                }
            }

            activeItem = item;
            revealed = revealedIds.has(revealKey(item.id));
            applyBlur();
            fillPayload(item);
            setSidebarOpen(true);
            scrollPromptHit(sidebarPayload);

            for (const other of cards.querySelectorAll(".card")) {
                other.classList.toggle("is-open", other === card);
            }
        } catch (error) {
            if (error.name === "AbortError" || ticket !== loadTicket) {
                return;
            }
            status.textContent = mode === "loras" ? "The LoRA could not be loaded." : "The file could not be loaded.";
        } finally {
            if (ticket === loadTicket) {
                contentRequest = null;
                if (button) {
                    button.disabled = false;
                }
            }
        }
    }

    function ghostByKey(key) {
        const id = String(key || "");
        if (addGhost && addGhost.key === id) {
            return addGhost;
        }
        return batchGhosts.find((ghost) => ghost.key === id) || null;
    }

    function ghostContentType(file, type) {
        const declared = (file.type || "").toLowerCase();
        if (type === "video" && declared.startsWith("video/")) {
            return declared;
        }
        if (type === "image" && declared.startsWith("image/")) {
            return declared;
        }
        return type === "video" ? videoMime(file.name) : imageMime(file.name);
    }

    function ghostUploadFile(ghost) {
        const file = ghost.file;
        const declared = (file.type || "").toLowerCase();
        if (ghost.type === "video") {
            if (declared.startsWith("video/")) {
                return file;
            }
            return new File([file], file.name, { type: videoMime(file.name) });
        }
        if (declared.startsWith("image/")) {
            return file;
        }
        return new File([file], file.name, { type: imageMime(file.name) });
    }

    function batchFileKind(file) {
        if (chosenFileIsVideo(file)) {
            return "video";
        }
        if (fileLooksLikeImage(file)) {
            return "image";
        }
        return "";
    }

    function batchFileError(file) {
        if (!file || file.size === 0) {
            return "The file is empty.";
        }
        if (file.size > batchMaxBytes) {
            return "The upload is too large.";
        }
        if (!batchFileKind(file)) {
            return "Only images and videos are accepted.";
        }
        return "";
    }

    function ghostItem(ghost) {
        const references = (ghost.references || []).map((reference) => ({
            imageId: reference.source === "asset" ? reference.imageId : 0,
            fileName: reference.fileName || "Image",
            role: reference.role,
            nsfw: Boolean(reference.nsfw),
            thumbnail: reference.thumbnail || ""
        }));
        const meta = ghost.meta || {};
        return {
            id: ghost.key,
            fileName: ghost.file.name,
            type: ghost.type,
            nsfw: Boolean(ghost.nsfw),
            comment: ghost.comment || "",
            tags: ghost.tags || [],
            references: references,
            positive: meta.positive || "",
            negative: meta.negative || "",
            width: meta.width,
            height: meta.height,
            megapixels: meta.megapixels,
            lengthMs: meta.lengthMs,
            durationSeconds: meta.durationSeconds,
            hasWorkflow: Boolean(meta.hasWorkflow),
            hasComfy: Boolean(meta.hasComfy),
            loras: meta.loras || [],
            samplers: meta.samplers || [],
            checkpoints: meta.checkpoints || [],
            diffusionModels: meta.diffusionModels || [],
            clipLayers: meta.clipLayers || [],
            loraPromptById: ghost.loraPromptById || {},
            size: ghost.file.size,
            fileType: meta.fileType || ghost.contentType || "Unknown",
            thumbnail: ghost.thumbUrl || ""
        };
    }

    function finiteOrNull(value) {
        if (value === null || value === undefined || value === "") {
            return null;
        }
        const number = Number(value);
        return Number.isFinite(number) ? number : null;
    }

    function stopBatchPreview() {
        batchPreviewToken += 1;
        if (batchPreviewAbort) {
            batchPreviewAbort.abort();
            batchPreviewAbort = null;
        }
    }

    function beginBatchPreview(ghosts) {
        stopBatchPreview();
        const token = batchPreviewToken;
        const abort = new AbortController();
        batchPreviewAbort = abort;
        previewBatchGhosts(ghosts, token, abort.signal);
    }

    async function previewBatchGhosts(ghosts, token, signal) {
        const total = ghosts.length;
        if (token !== batchPreviewToken) {
            return;
        }
        if (!batchSaving) {
            batchLoadMark.hidden = false;
        }
        let index = 0;
        try {
            for (const ghost of ghosts) {
                if (token !== batchPreviewToken || signal.aborted) {
                    return;
                }
                if (!ghostByKey(ghost.key)) {
                    continue;
                }
                index += 1;
                if (!batchSaving) {
                    batchStatus.textContent = "Reading " + index + " of " + total + "…";
                }
                await previewGhost(ghost, signal);
                if (token !== batchPreviewToken || signal.aborted) {
                    return;
                }
                if (!ghostByKey(ghost.key)) {
                    continue;
                }
                renderBatchCards();
                refreshOpenGhost(ghost);
            }
        } finally {
            if (token === batchPreviewToken && !batchSaving) {
                batchPreviewAbort = null;
                batchLoadMark.hidden = true;
                if (batchStatus.textContent.indexOf("Reading ") === 0) {
                    batchStatus.textContent = "";
                }
            }
        }
    }

    async function previewGhost(ghost, signal) {
        const data = new FormData();
        data.append("file", ghostUploadFile(ghost));
        try {
            const response = await fetch(withHide("/api/files/preview"), { method: "POST", body: data, signal: signal });
            if (signal.aborted || !ghostByKey(ghost.key)) {
                return;
            }
            if (!response.ok) {
                const failure = await readFailure(response, "The file could not be read.");
                if (signal.aborted || !ghostByKey(ghost.key)) {
                    return;
                }
                ghost.error = failure.error;
                ghost.duplicateId = 0;
                ghost.meta = null;
                ghost.loraPromptById = {};
                return;
            }
            const body = await response.json();
            if (signal.aborted || !ghostByKey(ghost.key)) {
                return;
            }
            applyGhostPreview(ghost, body);
            await loadGhostLoraPrompts(ghost, signal);
        } catch (error) {
            if (error && error.name === "AbortError") {
                return;
            }
            if (signal.aborted || !ghostByKey(ghost.key)) {
                return;
            }
            ghost.error = "The file could not be read.";
            ghost.duplicateId = 0;
        }
    }

    function applyGhostPreview(ghost, body) {
        ghost.meta = {
            positive: body.positive || "",
            negative: body.negative || "",
            width: finiteOrNull(body.width),
            height: finiteOrNull(body.height),
            megapixels: finiteOrNull(body.megapixels),
            lengthMs: finiteOrNull(body.lengthMs),
            durationSeconds: finiteOrNull(body.durationSeconds),
            fileType: body.fileType || "",
            hasWorkflow: Boolean(body.hasWorkflow),
            hasComfy: Boolean(body.hasComfy),
            loras: Array.isArray(body.loras) ? body.loras : [],
            samplers: Array.isArray(body.samplers) ? body.samplers : [],
            checkpoints: Array.isArray(body.checkpoints) ? body.checkpoints : [],
            diffusionModels: Array.isArray(body.diffusionModels) ? body.diffusionModels : [],
            clipLayers: Array.isArray(body.clipLayers) ? body.clipLayers : []
        };
        if (body.type === "image" || body.type === "video") {
            const previous = ghost.type;
            ghost.type = body.type;
            if (typeof body.contentType === "string" && body.contentType) {
                ghost.contentType = body.contentType;
            }
            if (ghost.type === "video" && previous !== "video" && !ghost.thumbUrl) {
                fillVideoThumb(ghost);
            }
        }
        ghost.error = "";
        ghost.duplicateId = 0;
    }

    async function loadGhostLoraPrompts(ghost, signal) {
        const ids = [];
        const seen = new Set();
        const loras = ghost.meta && Array.isArray(ghost.meta.loras) ? ghost.meta.loras : [];
        for (const use of loras) {
            if (use.loraId && !seen.has(use.loraId)) {
                seen.add(use.loraId);
                ids.push(use.loraId);
            }
        }
        const prompts = {};
        if (ids.length > 0) {
            const results = await Promise.all(ids.map((id) => fetch(withHide("/api/loras/" + id + "/prompt"), { signal: signal })));
            if (signal.aborted || !ghostByKey(ghost.key)) {
                return;
            }
            for (let index = 0; index < ids.length; index += 1) {
                const promptResponse = results[index];
                if (!promptResponse.ok) {
                    continue;
                }
                const body = await promptResponse.json();
                if (body && typeof body.prompt === "string") {
                    prompts[ids[index]] = body.prompt;
                }
            }
        }
        if (signal.aborted || !ghostByKey(ghost.key)) {
            return;
        }
        ghost.loraPromptById = prompts;
    }

    function refreshOpenGhost(ghost) {
        const openBatch = batchGhost && activeItem && String(activeItem.id) === ghost.key;
        const openAdd = addGhostOpen && addGhost && addGhost.key === ghost.key && activeItem && String(activeItem.id) === ghost.key;
        if (!openBatch && !openAdd) {
            return;
        }
        const item = ghostItem(ghost);
        const payloadHidden = sidebarPayload.hidden;
        activeItem = item;
        fillPayload(item);
        sidebarPayload.hidden = payloadHidden;
        if (!editing) {
            revealed = revealedIds.has(revealKey(ghost.key));
            applyBlur();
        }
        if (openAdd) {
            showAddGhostNote(ghost);
        }
    }

    function openBatchDialog() {
        if (mode !== "assets" || batchSaving || !batchStage.hidden || addGhostOpen) {
            return;
        }
        closeUpload();
        closeLoraDialog();
        closeModelDialog();
        closeInfo();
        closeConfirm();
        closeTagPicker();
        batchForm.reset();
        clearEditorTags(batchForm);
        batchError.textContent = "";
        batchDialog.hidden = false;
        batchBrowse.focus();
    }

    function confirmBatchDialogCancel() {
        if (batchSaving) {
            return;
        }
        if (batchGhosts.length === 0) {
            closeBatchDialog();
            return;
        }
        showConfirm("batch-dialog", "Cancel batch add?", "Nothing will be added.", "Discard");
    }

    function confirmBatchStageCancel() {
        if (batchSaving) {
            return;
        }
        showConfirm("batch-stage", "Cancel this batch?", "These files will not be saved.", "Discard");
    }

    function closeBatchDialog() {
        batchDialog.hidden = true;
        batchError.textContent = "";
        closeTagPicker();
        if (batchForm) {
            batchForm.reset();
            clearEditorTags(batchForm);
        }
    }

    function acceptBatchFiles() {
        const files = [...(batchFile.files || [])];
        if (files.length === 0) {
            return;
        }
        batchFile.value = "";
        for (const file of files) {
            const error = batchFileError(file);
            if (error) {
                batchError.textContent = error;
                return;
            }
        }
        const nsfw = batchNsfw.checked;
        const commonTags = tagsOf(batchForm).map((tag) => ({ name: tag.name, color: tag.color }));
        startBatch(files, nsfw, "", commonTags);
    }

    function startBatch(files, nsfw, comment, tags) {
        const ghosts = [];
        const sharedTags = (tags || []).map((tag) => ({ name: tag.name, color: tag.color }));
        for (const file of files) {
            const type = batchFileKind(file);
            ghosts.push({
                key: "batch-" + (++batchSerial),
                file: file,
                type: type,
                nsfw: Boolean(nsfw),
                comment: comment || "",
                tags: sharedTags.map((tag) => ({ name: tag.name, color: tag.color })),
                references: [],
                contentType: ghostContentType(file, type),
                thumbUrl: type === "image" ? URL.createObjectURL(file) : "",
                error: "",
                duplicateId: 0
            });
        }
        if (addGhostOpen || addGhost) {
            addUploading = false;
            closeAddGhost(true);
        }
        if (batchGhost) {
            closeBatchGhost();
        }
        if (!sidebar.hidden) {
            closeSidebar();
        }
        closeLightbox();
        closeUpload();
        closeLoraDialog();
        closeModelDialog();
        closeInfo();
        closeConfirm();
        closeBatchDialog();
        batchGhosts = ghosts;
        batchStatus.textContent = "";
        openBatchStage();
        for (const ghost of ghosts) {
            if (ghost.type === "video") {
                fillVideoThumb(ghost);
            }
        }
        beginBatchPreview(ghosts);
    }

    function placeBatchStage() {
        const toolbar = document.querySelector(".library-shell > .toolbar");
        const top = toolbar ? toolbar.getBoundingClientRect().bottom : 0;
        batchStage.style.top = Math.max(0, Math.round(top)) + "px";
    }

    function openBatchStage() {
        placeBatchStage();
        batchStage.hidden = false;
        renderBatchCards();
        updateBatchCount();
    }

    function closeBatchStage() {
        if (batchSaving) {
            return;
        }
        stopBatchPreview();
        if (batchGhost) {
            closeBatchGhost();
        }
        for (const ghost of batchGhosts) {
            revokeGhostThumb(ghost);
        }
        batchGhosts = [];
        batchCards.replaceChildren();
        batchStatus.textContent = "";
        batchLoadMark.hidden = true;
        batchStage.classList.remove("is-saving");
        batchStage.hidden = true;
        batchSave.disabled = false;
        batchClose.disabled = false;
    }

    function updateBatchCount() {
        const count = batchGhosts.length;
        batchCount.textContent = count === 1 ? "1 file" : count + " files";
        batchSave.disabled = batchSaving || count === 0;
    }

    function revokeGhostThumb(ghost) {
        if (ghost.thumbUrl && ghost.thumbUrl.indexOf("blob:") === 0) {
            URL.revokeObjectURL(ghost.thumbUrl);
        }
        ghost.thumbUrl = "";
    }

    function renderBatchCards() {
        const openKey = batchGhost && activeItem ? String(activeItem.id) : "";
        batchCards.replaceChildren();
        for (const ghost of batchGhosts) {
            batchCards.append(renderBatchCard(ghost));
        }
        if (openKey) {
            markBatchOpen(openKey);
        }
        if (batchGhost && !sidebar.hidden) {
            renderBatchPlace();
        }
        requestAnimationFrame(() => layoutTagRows(batchCards));
        applyBlur();
    }

    function markBatchOpen(key) {
        const id = String(key);
        for (const card of batchCards.querySelectorAll(".card")) {
            card.classList.toggle("is-open", card.dataset.id === id);
        }
    }

    function renderBatchCard(ghost) {
        const item = ghostItem(ghost);
        const card = document.createElement("article");
        card.className = "card";
        card.dataset.id = ghost.key;
        const open = () => openBatchGhost(ghost);
        const preview = thumbnail(item, open, false, true);
        if (preview) {
            card.append(preview);
        }
        if (ghost.error) {
            const note = document.createElement("div");
            note.className = "batch-card-note";
            const error = document.createElement("p");
            error.className = "form-error";
            error.textContent = ghost.error;
            note.append(error);
            if (ghost.duplicateId > 0) {
                const show = document.createElement("button");
                show.type = "button";
                show.className = "duplicate-show batch-show";
                show.textContent = "Show";
                show.dataset.fileId = String(ghost.duplicateId);
                note.append(show);
            }
            card.append(note);
        }
        return card;
    }

    async function fillVideoThumb(ghost) {
        const frame = await captureVideoFrame(ghost.file);
        if (!ghostByKey(ghost.key)) {
            return;
        }
        ghost.thumbUrl = frame || "";
        const card = [...batchCards.querySelectorAll(".card")].find((entry) => entry.dataset.id === ghost.key);
        if (!card || card.querySelector(".thumb-frame") || !ghost.thumbUrl) {
            return;
        }
        const preview = thumbnail(ghostItem(ghost), () => openBatchGhost(ghost), false, true);
        if (!preview) {
            return;
        }
        const note = card.querySelector(".batch-card-note");
        if (note) {
            card.insertBefore(preview, note);
        } else {
            card.append(preview);
        }
        if (batchGhost && !sidebar.hidden) {
            renderBatchPlace();
        }
        applyBlur();
    }

    function captureVideoFrame(file) {
        return new Promise((resolve) => {
            const url = URL.createObjectURL(file);
            const video = document.createElement("video");
            video.muted = true;
            video.playsInline = true;
            video.preload = "auto";
            let settled = false;
            const finish = (value) => {
                if (settled) {
                    return;
                }
                settled = true;
                video.pause();
                video.removeAttribute("src");
                video.load();
                URL.revokeObjectURL(url);
                resolve(value);
            };
            const draw = () => {
                const width = video.videoWidth;
                const height = video.videoHeight;
                if (!width || !height) {
                    finish(null);
                    return;
                }
                const canvas = document.createElement("canvas");
                const scale = Math.min(1, 480 / Math.max(width, height));
                canvas.width = Math.max(1, Math.round(width * scale));
                canvas.height = Math.max(1, Math.round(height * scale));
                const context = canvas.getContext("2d");
                if (!context) {
                    finish(null);
                    return;
                }
                try {
                    context.drawImage(video, 0, 0, canvas.width, canvas.height);
                    finish(canvas.toDataURL("image/jpeg", 0.82));
                } catch (error) {
                    finish(null);
                }
            };
            video.addEventListener("error", () => finish(null));
            video.addEventListener("loadeddata", () => {
                const duration = Number(video.duration);
                const target = Number.isFinite(duration) && duration > 0 ? Math.min(0.1, duration / 2) : 0;
                if (target > 0) {
                    const onSeeked = () => {
                        video.removeEventListener("seeked", onSeeked);
                        draw();
                    };
                    video.addEventListener("seeked", onSeeked);
                    try {
                        video.currentTime = target;
                    } catch (error) {
                        draw();
                    }
                    return;
                }
                draw();
            });
            window.setTimeout(() => finish(null), 4000);
            video.src = url;
        });
    }

    function openBatchGhost(ghost) {
        if (batchSaving || !ghost || !ghostByKey(ghost.key)) {
            return;
        }
        if (batchGhost && activeItem && String(activeItem.id) === ghost.key) {
            return;
        }
        closeLayer();
        closeModelLayer();
        closeAssetLayer();
        closeLightbox();
        exitEdit();
        if (activeUrl) {
            URL.revokeObjectURL(activeUrl);
            activeUrl = null;
        }
        const item = ghostItem(ghost);
        batchGhost = true;
        activeItem = item;
        presentGhostMedia(ghost);
        revealed = revealedIds.has(revealKey(ghost.key));
        applyBlur();
        sidebarFind.value = "";
        markSearch(sidebarFind, true);
        fillPayload(item);
        setSidebarOpen(true);
        markBatchOpen(ghost.key);
    }

    function presentGhostMedia(ghost) {
        sidebarMedia.replaceChildren();
        delete sidebarMedia.dataset.placeholder;
        const url = URL.createObjectURL(ghost.file);
        activeUrl = url;
        if (ghost.type === "video") {
            const video = document.createElement("video");
            video.controls = true;
            video.playsInline = true;
            video.src = url;
            sidebarMedia.append(video);
        } else {
            const image = document.createElement("img");
            image.alt = "Saved image";
            image.src = url;
            image.addEventListener("click", () => openLightbox(url, image.alt));
            sidebarMedia.append(image);
        }
    }

    function closeBatchGhost() {
        if (!batchGhost) {
            return;
        }
        closeLayer();
        closeModelLayer();
        closeAssetLayer();
        closeLightbox();
        exitEdit();
        if (activeUrl) {
            URL.revokeObjectURL(activeUrl);
            activeUrl = null;
        }
        activeItem = null;
        batchGhost = false;
        revealed = false;
        sidebarMedia.replaceChildren();
        delete sidebarMedia.dataset.placeholder;
        sidebarPayload.replaceChildren();
        clearSidebarTitle(sidebarTitle);
        sidebarFind.value = "";
        markSearch(sidebarFind, true);
        applyBlur();
        setSidebarOpen(false);
        for (const card of batchCards.querySelectorAll(".card")) {
            card.classList.remove("is-open");
        }
    }

    function snapshotReferences(host) {
        const references = [];
        for (const row of host.rows) {
            const role = Number(row.role);
            if (row.kind === "file" && row.file) {
                references.push({
                    source: "file",
                    role: role,
                    file: row.file,
                    fileName: row.file.name || "Image"
                });
            } else if (row.kind === "asset" && row.item && row.item.id) {
                references.push({
                    source: "asset",
                    role: role,
                    imageId: row.item.id,
                    fileName: row.item.fileName || "Image",
                    nsfw: Boolean(row.item.nsfw),
                    thumbnail: row.item.thumbnail || ""
                });
            }
        }
        return references;
    }

    function seedGhostReferences(ghost) {
        clearReferenceRows(editReferenceHost);
        const references = ghost && Array.isArray(ghost.references) ? ghost.references : [];
        for (const reference of references) {
            const row = createReferenceRow(editReferenceHost, String(reference.role ?? 0));
            if (reference.source === "file" && reference.file) {
                row.kind = "file";
                row.file = reference.file;
                row.item = null;
                row.url = URL.createObjectURL(reference.file);
                row.previewToken = 1;
                paintReferenceRow(row);
                continue;
            }
            if (reference.source === "asset" && reference.imageId) {
                row.kind = "asset";
                row.file = null;
                row.item = {
                    id: reference.imageId,
                    fileName: reference.fileName || "Image",
                    nsfw: Boolean(reference.nsfw),
                    thumbnail: reference.thumbnail || ""
                };
                row.url = row.item.thumbnail;
                row.previewToken = 1;
                paintReferenceRow(row);
                if (!row.url) {
                    loadReferencePreview(row, row.item, row.previewToken);
                }
            }
        }
    }

    function saveBatchGhost() {
        const ghost = ghostByKey(activeItem && activeItem.id);
        if (!ghost || !editing) {
            return false;
        }
        const video = ghost.type === "video";
        const packed = video ? packReferences(editReferenceHost) : { references: null, files: [], error: "" };
        if (packed.error) {
            setFormError(editError, editShow, packed.error, 0);
            return false;
        }
        const comment = readComment(editComment.value);
        if (comment.error) {
            setFormError(editError, editShow, comment.error, 0);
            return false;
        }
        ghost.nsfw = editNsfw.checked;
        ghost.comment = comment.comment;
        ghost.tags = tagsOf(editForm);
        ghost.references = video ? snapshotReferences(editReferenceHost) : [];
        ghost.error = "";
        ghost.duplicateId = 0;
        const item = ghostItem(ghost);
        activeItem = item;
        exitEdit();
        fillPayload(item);
        revealed = revealedIds.has(revealKey(ghost.key));
        applyBlur();
        if (addGhost && ghost === addGhost) {
            showAddGhostNote(ghost);
            return true;
        }
        renderBatchCards();
        markBatchOpen(ghost.key);
        return true;
    }

    function removeGhost(ghost) {
        const open = batchGhost && activeItem && String(activeItem.id) === ghost.key;
        if (open) {
            closeBatchGhost();
        }
        revokeGhostThumb(ghost);
        batchGhosts = batchGhosts.filter((item) => item !== ghost);
        if (batchGhosts.length === 0) {
            closeBatchStage();
            return;
        }
        renderBatchCards();
        updateBatchCount();
    }

    async function showBatchDuplicate(fileId) {
        if (batchSaving || !fileId) {
            return;
        }
        if (batchGhost) {
            closeBatchGhost();
        }
        await showDuplicate(fileId, false);
    }

    async function saveBatch() {
        if (batchSaving || batchGhosts.length === 0) {
            return;
        }
        if (batchGhost && editing && !saveBatchGhost()) {
            return;
        }
        batchSaving = true;
        stopBatchPreview();
        batchStage.classList.add("is-saving");
        batchSave.disabled = true;
        batchClose.disabled = true;
        batchLoadMark.hidden = false;
        const queue = batchGhosts.slice();
        const total = queue.length;
        let saved = 0;
        let index = 0;
        try {
            for (const ghost of queue) {
                if (!ghostByKey(ghost.key)) {
                    continue;
                }
                index += 1;
                batchStatus.textContent = "Saving " + index + " of " + total + "…";
                const ok = await postGhost(ghost);
                if (ok) {
                    saved += 1;
                } else if (batchGhost && activeItem && String(activeItem.id) === ghost.key) {
                    closeBatchGhost();
                }
                renderBatchCards();
                updateBatchCount();
            }
        } finally {
            batchSaving = false;
            batchStage.classList.remove("is-saving");
            batchLoadMark.hidden = true;
            batchClose.disabled = false;
            updateBatchCount();
        }
        if (batchGhosts.length === 0) {
            closeBatchStage();
            loadLibrary();
            loadTagCatalog();
            assetPage = 1;
            await refresh();
            return;
        }
        const left = batchGhosts.length;
        batchStatus.textContent = saved + " saved. " + left + (left === 1 ? " still needs attention." : " still need attention.");
        renderBatchCards();
    }

    async function postGhost(ghost) {
        const upload = ghostUploadFile(ghost);
        const payload = {
            nsfw: Boolean(ghost.nsfw),
            comment: ghost.comment || "",
            tags: ghost.tags || []
        };
        const referenceFiles = [];
        if (ghost.type === "video" && Array.isArray(ghost.references) && ghost.references.length > 0) {
            const references = [];
            for (const reference of ghost.references) {
                if (reference.source === "file" && reference.file) {
                    references.push({ source: "file", role: reference.role });
                    referenceFiles.push(referenceUploadFile(reference.file));
                } else if (reference.source === "asset" && reference.imageId) {
                    references.push({ source: "asset", imageId: reference.imageId, role: reference.role });
                }
            }
            if (references.length > 0) {
                payload.references = references;
            }
        }
        const data = new FormData();
        data.append("file", upload);
        for (const referenceFile of referenceFiles) {
            data.append("reference", referenceFile);
        }
        data.append("payload", JSON.stringify(payload));
        try {
            const response = await fetch("/api/files", { method: "POST", body: data });
            if (!response.ok) {
                const failure = await readFailure(response, "The file could not be uploaded.");
                ghost.error = failure.error;
                ghost.duplicateId = failure.fileId || 0;
                return false;
            }
            dropGhost(ghost);
            return true;
        } catch (error) {
            ghost.error = "The file could not be uploaded.";
            ghost.duplicateId = 0;
            return false;
        }
    }

    function dropGhost(ghost) {
        if (addGhost && ghost && addGhost.key === ghost.key) {
            addUploading = false;
            closeAddGhost(true);
            return;
        }
        const open = batchGhost && activeItem && String(activeItem.id) === ghost.key;
        if (open) {
            closeBatchGhost();
        }
        revokeGhostThumb(ghost);
        batchGhosts = batchGhosts.filter((item) => item !== ghost);
    }
})();
