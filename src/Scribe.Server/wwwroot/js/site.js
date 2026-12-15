(() => {
    const viewer = document.querySelector("#viewer");
    if (!viewer) {
        return;
    }

    const config = window.SCRIBE || {};
    const FILER_BASE = String(config.filerBase || "http://localhost:8888").replace(/\/$/, "");
    const PAGE_SIZE = Number(config.pageSize) > 0 ? Number(config.pageSize) : 50;
    const ControlsEarly = window.ScribeControls || {};

    // Replace static Index .app-x partials with createDismissX before caching refs.
    if (typeof ControlsEarly.wireDismissXButtons === "function") {
        ControlsEarly.wireDismissXButtons(document);
    }

    function mountAppSwitch(hostId, options) {
        const host = document.querySelector(hostId);
        if (!host) {
            return null;
        }
        if (typeof ControlsEarly.mountSwitch === "function") {
            return ControlsEarly.mountSwitch(host, options);
        }
        if (typeof ControlsEarly.createSwitch === "function") {
            host.replaceChildren();
            const el = ControlsEarly.createSwitch(options);
            host.append(el);
            return el._input || el.querySelector("input[type='checkbox']");
        }
        return null;
    }

    // Shared switches — mount before any input lookups so #ids resolve.
    const nsfwBlurInput = mountAppSwitch("#nsfw-blur-host", {
        id: "nsfw-blur",
        checked: true,
        labelHtml: "Blur<br>NSFW",
        ariaLabel: "Blur NSFW"
    });
    const nsfwHideInput = mountAppSwitch("#nsfw-hide-host", {
        id: "nsfw-hide",
        checked: false,
        labelHtml: "Hide<br>NSFW",
        ariaLabel: "Hide NSFW"
    });
    const editNsfwMounted = mountAppSwitch("#edit-nsfw-host", {
        id: "edit-nsfw",
        checked: false,
        label: "NSFW",
        ariaLabel: "NSFW",
        nsfw: true
    });
    const uploadNsfwMounted = mountAppSwitch("#upload-nsfw-host", {
        id: "upload-nsfw",
        checked: false,
        label: "NSFW",
        ariaLabel: "NSFW",
        nsfw: true
    });
    const uploadIgnoreDuplicatesMounted = mountAppSwitch("#upload-ignore-duplicates-host", {
        id: "upload-ignore-duplicates",
        checked: true,
        labelHtml: "Ignore<br>Duplicates",
        ariaLabel: "Ignore Duplicates",
        nsfw: true
    });
    const cloudWizardNsfwMounted = mountAppSwitch("#cloud-wizard-nsfw-host", {
        id: "cloud-wizard-nsfw",
        checked: false,
        label: "NSFW",
        ariaLabel: "NSFW",
        nsfw: true
    });
    const cloudWizardHideAdditionalMounted = mountAppSwitch("#cloud-wizard-hide-additional-wrap", {
        id: "cloud-wizard-hide-additional",
        checked: true,
        labelHtml: "Hide Additional<br>Nodes &amp; Fields",
        ariaLabel: "Hide Additional Nodes and Fields",
        className: "cloud-wizard-hide-switch"
    });
    const projectDeleteSourceAssetsMounted = mountAppSwitch("#project-delete-source-assets-host", {
        id: "project-delete-source-assets",
        checked: false,
        labelHtml: "Delete<br>input assets",
        ariaLabel: "Delete input assets",
        nsfw: true
    });
    const projectDeleteOutputAssetsMounted = mountAppSwitch("#project-delete-output-assets-host", {
        id: "project-delete-output-assets",
        checked: false,
        labelHtml: "Delete<br>output assets",
        ariaLabel: "Delete output assets",
        nsfw: true
    });
    const projectDeleteWorkflowsMounted = mountAppSwitch("#project-delete-workflows-host", {
        id: "project-delete-workflows",
        checked: false,
        labelHtml: "Delete<br>workflows",
        ariaLabel: "Delete workflows",
        nsfw: true
    });
    const projectDeletePipelinesMounted = mountAppSwitch("#project-delete-pipelines-host", {
        id: "project-delete-pipelines",
        checked: false,
        labelHtml: "Delete<br>pipelines",
        ariaLabel: "Delete pipelines",
        nsfw: true
    });
    const cloudLoadStripMounted = mountAppSwitch("#cloud-load-strip-host", {
        id: "cloud-load-strip-metadata",
        checked: true,
        labelHtml: "Strip<br>metadata",
        ariaLabel: "Strip metadata",
        nsfw: true,
        className: "cloud-load-strip"
    });

    const searchInput = document.querySelector("#search");
    const searchGo = document.querySelector("#search-go");
    const typeInput = document.querySelector("#file-type");
    const tagFilter = document.querySelector("#tag-filter");
    const filtersClear = document.querySelector("#filters-clear");
    const status = document.querySelector("#status");
    const cards = document.querySelector("#cards");
    const assetsEmpty = document.querySelector("#assets-empty");
    const library = cards ? cards.closest(".library") : null;
    const pager = document.querySelector("#pager");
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
    const scrim = document.querySelector("#scrim");
    const sidebar = document.querySelector("#sidebar");
    const sidebarMedia = document.querySelector("#sidebar-media");
    const sidebarPayload = document.querySelector("#sidebar-payload");
    const sidebarPayloadTabs = document.querySelector("#sidebar-payload-tabs");
    const sidebarPanelMetadata = document.querySelector("#sidebar-panel-metadata");
    const sidebarPanelWorkflow = document.querySelector("#sidebar-panel-workflow");
    const sidebarPanelLinks = document.querySelector("#sidebar-panel-links");
    const sidebarTabButtons = Array.from(document.querySelectorAll("[data-sidebar-tab].mode-main"));
    const sidebarClose = document.querySelector("#sidebar-close");
    const sidebarFind = document.querySelector("#sidebar-find");
    const sidebarTitle = document.querySelector("#sidebar-title");
    const sidebarHead = document.querySelector("#sidebar-head");
    const sidebarTags = document.querySelector("#sidebar-tags");
    const sidebarActionsToggle = document.querySelector("#sidebar-actions-toggle");
    const sidebarActionsPanel = document.querySelector("#sidebar-actions-panel");
    const sidebarActionsBackdrop = document.querySelector("#sidebar-actions-backdrop");
    const exportButton = document.querySelector("#sidebar-export");
    const publishButton = document.querySelector("#sidebar-publish");
    const cloudLoadButton = document.querySelector("#sidebar-cloud-load");
    const cloudRunButton = document.querySelector("#sidebar-cloud-run");
    const sidebarSaveWorkflow = document.querySelector("#sidebar-save-workflow");
    const sidebarAddToProject = document.querySelector("#sidebar-add-to-project");
    const projectsOpen = document.querySelector("#projects-open");
    const projectModeBar = document.querySelector("#project-mode-bar");
    const projectModeName = document.querySelector("#project-mode-name");
    const projectModeExit = document.querySelector("#project-mode-exit");
    const projectAssetRolePanel = document.querySelector("#project-asset-role-panel");
    const projectAssetRoleTabs = document.querySelector("#project-asset-role-tabs");
    const projectRoleSource = document.querySelector("#project-role-source");
    const projectRoleAll = document.querySelector("#project-role-all");
    const projectRoleOutput = document.querySelector("#project-role-output");
    const projectRoleSourceTab = projectRoleSource ? projectRoleSource.closest(".mode-tab") : null;
    const projectRoleAllTab = projectRoleAll ? projectRoleAll.closest(".mode-tab") : null;
    const projectRoleOutputTab = projectRoleOutput ? projectRoleOutput.closest(".mode-tab") : null;
    const projectSheet = document.querySelector("#project-sheet");
    const projectSheetSearch = document.querySelector("#project-sheet-search");
    const projectSheetCount = document.querySelector("#project-sheet-count");
    const projectSheetCreate = document.querySelector("#project-sheet-create");
    const projectSheetClose = document.querySelector("#project-sheet-close");
    const projectSheetList = document.querySelector("#project-sheet-list");
    const projectSheetEmpty = document.querySelector("#project-sheet-empty");
    const projectEditDialog = document.querySelector("#project-edit-dialog");
    const projectEditForm = document.querySelector("#project-edit-form");
    const projectEditHeading = document.querySelector("#project-edit-heading");
    const projectEditName = document.querySelector("#project-edit-name");
    const projectEditDescription = document.querySelector("#project-edit-description");
    const projectEditSubmit = document.querySelector("#project-edit-submit");
    const projectEditCancel = document.querySelector("#project-edit-cancel");
    const projectViewDialog = document.querySelector("#project-view-dialog");
    const projectViewName = document.querySelector("#project-view-name");
    const projectViewDescription = document.querySelector("#project-view-description");
    const projectInfoFields = document.querySelector("#project-info-fields");
    const projectViewOpen = document.querySelector("#project-view-open");
    const projectViewFinish = document.querySelector("#project-view-finish");
    const projectViewUnfreeze = document.querySelector("#project-view-unfreeze");
    const projectViewDelete = document.querySelector("#project-view-delete");
    const projectViewEdit = document.querySelector("#project-view-edit");
    const projectViewClose = document.querySelector("#project-view-close");
    const projectServerStatusOpen = document.querySelector("#project-server-status-open");
    const projectServerStatusLabel = document.querySelector("#project-server-status-label");
    const projectDeleteDialog = document.querySelector("#project-delete-dialog");
    const projectDeleteSourceAssets = projectDeleteSourceAssetsMounted
        || document.querySelector("#project-delete-source-assets");
    const projectDeleteOutputAssets = projectDeleteOutputAssetsMounted
        || document.querySelector("#project-delete-output-assets");
    const projectDeleteWorkflows = projectDeleteWorkflowsMounted
        || document.querySelector("#project-delete-workflows");
    const projectDeletePipelines = projectDeletePipelinesMounted
        || document.querySelector("#project-delete-pipelines");
    const projectDeleteConfirm = document.querySelector("#project-delete-confirm");
    const projectDeleteCancel = document.querySelector("#project-delete-cancel");
    const pipelinesOpen = document.querySelector("#pipelines-open");
    const pipelineSheet = document.querySelector("#pipeline-sheet");
    const pipelineSheetSearch = document.querySelector("#pipeline-sheet-search");
    const pipelineSheetCount = document.querySelector("#pipeline-sheet-count");
    const pipelineSheetCreate = document.querySelector("#pipeline-sheet-create");
    const pipelineSheetClose = document.querySelector("#pipeline-sheet-close");
    const pipelineSheetList = document.querySelector("#pipeline-sheet-list");
    const pipelineSheetEmpty = document.querySelector("#pipeline-sheet-empty");
    const pipelineSetup = document.querySelector("#pipeline-setup");
    const pipelineSetupTitle = document.querySelector("#pipeline-setup-title");
    const pipelineSetupClose = document.querySelector("#pipeline-setup-close");
    const pipelineSetupName = document.querySelector("#pipeline-setup-name");
    const pipelineSetupDescription = document.querySelector("#pipeline-setup-description");
    const pipelineSetupAddStage = document.querySelector("#pipeline-setup-add-stage");
    const pipelineSetupStages = document.querySelector("#pipeline-setup-stages");
    const pipelineSetupStep1 = document.querySelector("#pipeline-setup-step-1");
    const pipelineSetupStep2 = document.querySelector("#pipeline-setup-step-2");
    const pipelineSetupStepLabel1 = document.querySelector("#pipeline-setup-step-label-1");
    const pipelineSetupStepLabel2 = document.querySelector("#pipeline-setup-step-label-2");
    const pipelineSetupPins = document.querySelector("#pipeline-setup-pins");
    const pipelineSetupPinsEmpty = document.querySelector("#pipeline-setup-pins-empty");
    const pipelineSetupBack = document.querySelector("#pipeline-setup-back");
    const pipelineSetupNext = document.querySelector("#pipeline-setup-next");
    const pipelineSetupSave = document.querySelector("#pipeline-setup-save");
    const pipelineSetupCancel = document.querySelector("#pipeline-setup-cancel");
    const pipelineViewDialog = document.querySelector("#pipeline-view-dialog");
    const pipelineViewMenu = document.querySelector("#pipeline-view-menu");
    const pipelineViewName = document.querySelector("#pipeline-view-name");
    const pipelineViewDescription = document.querySelector("#pipeline-view-description");
    const pipelineInfoFields = document.querySelector("#pipeline-info-fields");
    const pipelineViewStages = document.querySelector("#pipeline-view-stages");
    const pipelineViewRun = document.querySelector("#pipeline-view-run");
    const pipelineInfoActions = document.querySelector("#pipeline-info-actions");
    const pipelineRunPauseHost = document.querySelector("#pipeline-run-pause-host");
    /** @type {HTMLInputElement|null} */
    let pipelineRunPause = null;
    let pipelineRunPauseWired = false;
    const pipelineViewEdit = document.querySelector("#pipeline-view-edit");
    const pipelineViewDelete = document.querySelector("#pipeline-view-delete");
    const pipelineViewClose = document.querySelector("#pipeline-view-close");
    const pipelineNavButtons = Array.from(
        document.querySelectorAll("#pipeline-view-menu [data-pipeline-panel].job-nav")
    );
    const pipelinePanels = Array.from(
        document.querySelectorAll("#pipeline-view-dialog [data-pipeline-panel].job-panel")
    );
    const pipelineProgressList = document.querySelector("#pipeline-progress-list");
    const pipelineProgressEmpty = document.querySelector("#pipeline-progress-empty");
    const pipelineRunBar = document.querySelector("#pipeline-run-bar");
    const pipelineRunStatus = document.querySelector("#pipeline-run-status");
    const pipelineRunContinue = document.querySelector("#pipeline-run-continue");
    const pipelineRunCancel = document.querySelector("#pipeline-run-cancel");
    const projectPicker = document.querySelector("#project-picker");
    const projectPickerList = document.querySelector("#project-picker-list");
    const projectPickerEmpty = document.querySelector("#project-picker-empty");
    const projectPickerCancel = document.querySelector("#project-picker-cancel");
    const cloudLoadDialog = document.querySelector("#cloud-load-dialog");
    const cloudLoadForm = document.querySelector("#cloud-load-form");
    const cloudLoadFilename = document.querySelector("#cloud-load-filename");
    const cloudLoadStripMetadata = cloudLoadStripMounted
        || document.querySelector("#cloud-load-strip-metadata");
    const cloudLoadSubmit = document.querySelector("#cloud-load-submit");
    const cloudLoadCancel = document.querySelector("#cloud-load-cancel");
    const editButton = document.querySelector("#sidebar-edit");
    const deleteButton = document.querySelector("#sidebar-delete");
    const discardButton = document.querySelector("#sidebar-discard");
    const saveButton = document.querySelector("#sidebar-save");
    const editForm = document.querySelector("#edit-form");
    const editNsfw = editNsfwMounted || document.querySelector("#edit-nsfw");
    const editComment = document.querySelector("#edit-comment");
    const revealButton = document.querySelector("#reveal");
    const lightbox = document.querySelector("#lightbox");
    const lightboxImage = document.querySelector("#lightbox-image");
    const lightboxClose = document.querySelector("#lightbox-close");
    const uploadOpen = document.querySelector("#upload-open");
    const uploadDialog = document.querySelector("#upload-dialog");
    const uploadForm = document.querySelector("#upload-form");
    const uploadFile = document.querySelector("#upload-file");
    const uploadBrowse = document.querySelector("#upload-browse");
    const uploadDrop = document.querySelector("#upload-drop");
    const uploadQueueEl = document.querySelector("#upload-queue");
    const uploadQueueActions = document.querySelector("#upload-queue-actions");
    const uploadRetryFailed = document.querySelector("#upload-retry-failed");
    const uploadPreview = document.querySelector("#upload-preview");
    const uploadPreviewMedia = document.querySelector("#upload-preview-media");
    const uploadReveal = document.querySelector("#upload-reveal");
    const uploadNsfw = uploadNsfwMounted || document.querySelector("#upload-nsfw");
    const uploadIgnoreDuplicates = uploadIgnoreDuplicatesMounted
        || document.querySelector("#upload-ignore-duplicates");
    const uploadSubmit = document.querySelector("#upload-submit");
    const uploadCancel = document.querySelector("#upload-cancel");
    const uploadComment = document.querySelector("#upload-comment");
    const workflowUploadDialog = document.querySelector("#workflow-upload-dialog");
    const workflowUploadForm = document.querySelector("#workflow-upload-form");
    const workflowUploadFile = document.querySelector("#workflow-upload-file");
    const workflowUploadBrowse = document.querySelector("#workflow-upload-browse");
    const workflowUploadDrop = document.querySelector("#workflow-upload-drop");
    const workflowUploadQueueEl = document.querySelector("#workflow-upload-queue");
    const workflowUploadName = document.querySelector("#workflow-upload-name");
    const workflowUploadNameSection = document.querySelector("#workflow-upload-name-section");
    const workflowUploadSubmit = document.querySelector("#workflow-upload-submit");
    const workflowUploadCancel = document.querySelector("#workflow-upload-cancel");
    const workflowViewDialog = document.querySelector("#workflow-view-dialog");
    const workflowViewName = document.querySelector("#workflow-view-name");
    const workflowViewTags = document.querySelector("#workflow-view-tags");
    const workflowViewFlags = document.querySelector("#workflow-view-flags");
    const workflowInfoView = document.querySelector("#workflow-info-view");
    const workflowInfoActions = document.querySelector("#workflow-info-actions");
    const workflowInfoFields = document.querySelector("#workflow-info-fields");
    const workflowEditForm = document.querySelector("#workflow-edit-form");
    const workflowEditName = document.querySelector("#workflow-edit-name");
    const workflowNodesPayload = document.querySelector("#workflow-nodes-payload");
    const workflowNavButtons = Array.from(document.querySelectorAll("[data-workflow-panel].job-nav"));
    const workflowPanels = Array.from(document.querySelectorAll("[data-workflow-panel].job-panel"));
    const workflowViewRun = document.querySelector("#workflow-view-run");
    const workflowViewExport = document.querySelector("#workflow-view-export");
    const workflowViewAddProject = document.querySelector("#workflow-view-add-project");
    const workflowViewDelete = document.querySelector("#workflow-view-delete");
    const workflowViewEdit = document.querySelector("#workflow-view-edit");
    const workflowViewSave = document.querySelector("#workflow-view-save");
    const workflowViewDiscard = document.querySelector("#workflow-view-discard");
    const workflowViewClose = document.querySelector("#workflow-view-close");
    const workflowServerStatusOpen = document.querySelector("#workflow-server-status-open");
    const workflowServerStatusLabel = document.querySelector("#workflow-server-status-label");
    const jobCompareLabelSource = document.querySelector("#job-compare-label-source");
    const jobCompareLabelOutput = document.querySelector("#job-compare-label-output");
    const workflowSaveDialog = document.querySelector("#workflow-save-dialog");
    const workflowSaveForm = document.querySelector("#workflow-save-form");
    const workflowSaveName = document.querySelector("#workflow-save-name");
    const workflowSaveSubmit = document.querySelector("#workflow-save-submit");
    const workflowSaveCancel = document.querySelector("#workflow-save-cancel");
    const batchToggle = document.querySelector("#batch-toggle");
    const batchPanel = document.querySelector("#batch-panel");
    const batchDelete = document.querySelector("#batch-delete");
    const batchPickBar = document.querySelector("#batch-pick");
    const batchPickCount = document.querySelector("#batch-pick-count");
    const batchPickAll = document.querySelector("#batch-pick-all");
    const batchPickGo = document.querySelector("#batch-pick-go");
    const batchPickCancel = document.querySelector("#batch-pick-cancel");
    const batchEditToggle = document.querySelector("#batch-edit-toggle");
    const selectBar = document.querySelector("#select-bar");
    const selectBarCount = document.querySelector("#select-bar-count");
    const selectAddTag = document.querySelector("#select-add-tag");
    const selectRemoveTag = document.querySelector("#select-remove-tag");
    const selectNsfwOn = document.querySelector("#select-nsfw-on");
    const selectNsfwOff = document.querySelector("#select-nsfw-off");
    const selectClear = document.querySelector("#select-clear");
    const bulkTagDialog = document.querySelector("#bulk-tag-dialog");
    const bulkTagForm = document.querySelector("#bulk-tag-form");
    const bulkTagTitle = document.querySelector("#bulk-tag-title");
    const bulkTagApply = document.querySelector("#bulk-tag-apply");
    const bulkTagCancel = document.querySelector("#bulk-tag-cancel");
    const confirmTitle = document.querySelector("#confirm-title");
    const confirmDialog = document.querySelector("#confirm-dialog");
    const confirmText = document.querySelector("#confirm-text");
    const confirmDelete = document.querySelector("#confirm-delete");
    const confirmCancel = document.querySelector("#confirm-cancel");
    const uploadFailDialog = document.querySelector("#upload-fail-dialog");
    const uploadFailPanel = uploadFailDialog
        ? uploadFailDialog.querySelector(".upload-fail-dialog")
        : null;
    const uploadFailSummary = document.querySelector("#upload-fail-summary");
    const uploadFailList = document.querySelector("#upload-fail-list");
    const uploadFailClose = document.querySelector("#upload-fail-close");
    const toastHost = document.querySelector("#toast-host");
    const toastStack = document.querySelector("#toast-stack");
    const tagPicker = document.querySelector("#tag-picker");
    const tagPickerSearch = document.querySelector("#tag-picker-search");
    const tagPickerList = document.querySelector("#tag-picker-list");
    const tagPickerClose = document.querySelector("#tag-picker-close");
    const tagPickerCreate = document.querySelector("#tag-picker-create");
    const tagPickerSelect = document.querySelector("#tag-picker-select");
    const tagPickerNote = document.querySelector("#tag-picker-note");
    const tagList = document.querySelector("#tag-list");
    const tagListClose = document.querySelector("#tag-list-close");
    const tagListPills = document.querySelector("#tag-list-pills");
    const tagsToggle = document.querySelector("#tags-toggle");
    const tagsPanel = document.querySelector("#tags-panel");
    const tagsOpen = document.querySelector("#tags-open");
    const tagSheet = document.querySelector("#tag-sheet");
    const tagSheetSearch = document.querySelector("#tag-sheet-search");
    const tagSheetCount = document.querySelector("#tag-sheet-count");
    const tagSheetClose = document.querySelector("#tag-sheet-close");
    const tagSheetCreate = document.querySelector("#tag-sheet-create");
    const tagSheetList = document.querySelector("#tag-sheet-list");
    const modeSwitch = document.querySelector(".toolbar-main > .mode-switch");
    const modeAssets = document.querySelector("#mode-assets");
    const modeWorkflows = document.querySelector("#mode-workflows");
    const modeJobs = document.querySelector("#mode-jobs");
    const modeAssetsTab = modeAssets ? modeAssets.closest(".mode-tab") : null;
    const modeWorkflowsTab = modeWorkflows ? modeWorkflows.closest(".mode-tab") : null;
    const modeJobsTab = modeJobs ? modeJobs.closest(".mode-tab") : null;
    const assetsDashboard = document.querySelector("#assets-dashboard");
    const workflowsDashboard = document.querySelector("#workflows-dashboard");
    const workflowsSheetList = document.querySelector("#workflows-sheet-list");
    const workflowsSheetEmpty = document.querySelector("#workflows-sheet-empty");
    const jobsDashboard = document.querySelector("#jobs-dashboard");
    const jobsSheetList = document.querySelector("#jobs-sheet-list");
    const jobAssetsCompare = document.querySelector("#job-assets-compare");
    const jobSheet = document.querySelector("#job-sheet");
    const jobSheetClose = document.querySelector("#job-sheet-close");
    const jobMenu = document.querySelector("#job-menu");
    const jobWorkTitle = document.querySelector("#job-work-title");
    const jobInfoFields = document.querySelector("#job-info-fields");
    const jobInfoActions = document.querySelector("#job-info-actions");
    const jobAssetSource = document.querySelector("#job-asset-source");
    const jobAssetOutput = document.querySelector("#job-asset-output");
    const jobAssetSourceActions = document.querySelector("#job-asset-source-actions");
    const jobAssetOutputOpenActions = document.querySelector("#job-asset-output-open-actions");
    const jobAssetOutputActions = document.querySelector("#job-asset-output-actions");
    const jobAssetsBlurSwitchHost = document.querySelector("#job-assets-blur-switch-host");
    const jobCompareSwitchHost = document.querySelector("#job-compare-switch-host");
    const jobCompareStack = document.querySelector("#job-compare-stack");
    // Scope to #job-sheet only — Pipeline/Workflow View also reuse .job-nav / .job-panel.
    const jobNavButtons = Array.from(document.querySelectorAll("#job-sheet .job-nav"));
    const jobPanels = Array.from(document.querySelectorAll("#job-sheet .job-panel"));
    const jobServerStatusOpen = document.querySelector("#job-server-status-open");
    const jobServerStatusLabel = document.querySelector("#job-server-status-label");
    const jobsSheetEmpty = document.querySelector("#jobs-sheet-empty");
    const navCredits = document.querySelector("#nav-credits");
    const navCreditsValue = document.querySelector("#nav-credits-value");
    const searchLine = document.querySelector(".toolbar-main > .search-line");
    const settingsOpen = document.querySelector("#settings-open");
    const settingsSheet = document.querySelector("#settings-sheet");
    const settingsSheetClose = document.querySelector("#settings-sheet-close");
    const settingsMenu = document.querySelector("#settings-menu");
    const settingsPanels = Array.from(document.querySelectorAll(".settings-panel"));
    const settingsNavButtons = Array.from(document.querySelectorAll(".settings-nav"));
    const comfyCloudStatus = document.querySelector("#comfy-cloud-status");
    const comfyCloudCredits = document.querySelector("#comfy-cloud-credits");
    const comfyCloudCreditsRefresh = document.querySelector("#comfy-cloud-credits-refresh");
    const comfyCloudBaseInput = document.querySelector("#comfy-cloud-base");
    const comfyCloudBaseSave = document.querySelector("#comfy-cloud-base-save");
    const comfyCloudKeyInput = document.querySelector("#comfy-cloud-key");
    const comfyCloudSave = document.querySelector("#comfy-cloud-save");
    const comfyCloudTest = document.querySelector("#comfy-cloud-test");
    const comfyCloudClear = document.querySelector("#comfy-cloud-clear");
    const serverStatusOpen = document.querySelector("#server-status-open");
    const serverStatusLabel = document.querySelector("#server-status-label");
    const serverSettingsStatus = document.querySelector("#server-settings-status");
    const serverTabCloseHost = document.querySelector("#server-tab-close-host");
    const serverSettingsIntro = document.querySelector("#server-settings-intro");
    const serverStatusRefresh = document.querySelector("#server-status-refresh");
    const serverShutdown = document.querySelector("#server-shutdown");
    const serverUpdateBlock = document.querySelector("#settings-block-updates");
    const serverUpdateCheck = document.querySelector("#server-update-check");
    const serverUpdateInstall = document.querySelector("#server-update-install");
    const updatesEnabled = !!(window.SCRIBE && window.SCRIBE.updatesEnabled);
    const COMFY_DEFAULT_BASE_URL = "https://cloud.comfy.org";
    const SERVER_READY_POLL_MS = 5000;
    let serverStatusPollTimer = 0;
    let serverStatusBusy = false;
    let serverStatusState = "checking";
    let serverShutdownBusy = false;
    let serverTabCloseMode = "keep";
    let serverTabCloseControl = null;
    let serverTabCloseSaveBusy = false;
    let serverUpdateBusy = false;
    let serverUpdateCanInstall = false;
    const TAB_CLOSE_OPTIONS = [
        {
            value: "shutdown",
            label: "Shutdown on close",
            description: "Closing this tab stops Scribe and Seaweed storage."
        },
        {
            value: "ask",
            label: "Ask every time",
            description: "When you close this tab, Scribe asks whether to shut down or keep running."
        },
        {
            value: "keep",
            label: "Keep running",
            description: "Closing this tab leaves Scribe running in the background."
        }
    ];
    let serverStatusVisBound = false;
    const cloudWizard = document.querySelector("#cloud-wizard");
    const cloudWizardTitle = document.querySelector("#cloud-wizard-title");
    const cloudWizardStepsOl = document.querySelector("#cloud-wizard-steps");
    const cloudWizardClose = document.querySelector("#cloud-wizard-close");
    const cloudWizardCancel = document.querySelector("#cloud-wizard-cancel");
    const cloudWizardBack = document.querySelector("#cloud-wizard-back");
    const cloudWizardNext = document.querySelector("#cloud-wizard-next");
    const cloudWizardSkip = document.querySelector("#cloud-wizard-skip");
    const cloudWizardRun = document.querySelector("#cloud-wizard-run");
    const cloudWizardBody = cloudWizard
        ? cloudWizard.querySelector(".cloud-wizard-body")
        : document.querySelector("#cloud-wizard .cloud-wizard-body");
    const cloudWizardStep1 = document.querySelector("#cloud-wizard-step-1");
    const cloudWizardStep2 = document.querySelector("#cloud-wizard-step-2");
    const cloudWizardStepLabel1 = document.querySelector("#cloud-wizard-step-label-1");
    const cloudWizardStepLabel2 = document.querySelector("#cloud-wizard-step-label-2");
    const cloudWizardNodes = document.querySelector("#cloud-wizard-nodes");
    const cloudWizardNodesEmpty = document.querySelector("#cloud-wizard-nodes-empty");
    const cloudWizardIngestForm = document.querySelector("#cloud-wizard-ingest-form");
    const cloudWizardComment = document.querySelector("#cloud-wizard-comment");
    const cloudWizardNsfw = cloudWizardNsfwMounted
        || document.querySelector("#cloud-wizard-nsfw");
    const cloudWizardHideAdditional = cloudWizardHideAdditionalMounted
        || document.querySelector("#cloud-wizard-hide-additional");
    const cloudWizardHideAdditionalWrap = document.querySelector("#cloud-wizard-hide-additional-wrap");
    const cloudAssetPicker = document.querySelector("#cloud-asset-picker");
    const cloudAssetPickerClose = document.querySelector("#cloud-asset-picker-close");
    const cloudAssetPickerSearch = document.querySelector("#cloud-asset-picker-search");
    const cloudAssetPickerGrid = document.querySelector("#cloud-asset-picker-grid");
    const cloudAssetPickerEmpty = document.querySelector("#cloud-asset-picker-empty");
    const cloudAssetPickerMore = document.querySelector("#cloud-asset-picker-more");

    try {
        localStorage.removeItem("scribe.globalFilters");
    } catch (error) {
        // Ignore private-mode / quota failures.
    }
    let comfyCloudConfigured = false;
    let comfyCreditsRemaining = null;
    let comfyCreditsAvailable = false;
    let comfyCreditsMessage = "";
    let comfyCreditsPollTimer = 0;
    let comfyCreditsBusy = false;
    const COMFY_CREDITS_POLL_MS = 45000;
    let cloudRunBusy = false;
    let cloudLoadBusy = false;
    let cloudPollTimer = 0;
    let cloudWizardAsset = null;
    let cloudWizardSource = "asset";
    /** @type {"asset"|"workflow"|"pipeline"} */
    let cloudWizardMode = "asset";
    let cloudWizardPrompt = null;
    let cloudWizardStep = 1;
    let cloudWizardLoading = false;
    /** Pipeline Run wizard: one node step per stage, then shared ingest metadata. */
    let pipelineWizardId = 0;
    let pipelineWizardName = "";
    /** @type {Array<{workflowId:number,name:string,prompt:object|null,bindings:Map<string, any>}>} */
    let pipelineWizardStages = [];
    let pipelineWizardStageIndex = 0;
    let pipelineWizardPause = false;
    /** Kept after Run so Continue can send the next stage’s edited Prompt/bindings. */
    let pipelineRunStageDrafts = null;
    /** @type {Map<string, {nodeId:string,input:string,assetId:number,fileName:string,thumbnail:string,isVideo:boolean}>} */
    let cloudWizardInputBindings = new Map();
    let cloudAssetPickerTarget = null;
    let cloudAssetPickerPage = 1;
    let cloudAssetPickerSearchValue = "";
    let cloudAssetPickerBusy = false;
    let cloudAssetPickerTicket = 0;
    let cloudAssetPickerHasMore = false;
    let cloudSaveBusy = false;
    let jobsSheetItems = [];
    let jobsSheetTicket = 0;
    let jobsSheetBusy = false;
    let jobsHistoryPollTimer = 0;
    let jobsHistoryPollPaused = false;
    let jobsActionBusy = false;
    let dashboardMode = "assets";
    document.documentElement.dataset.dashboardMode = dashboardMode;
    /** @type {{ id: number, name: string, description?: string|null, isFinished?: boolean } | null} */
    let activeProject = null;
    let projectAssetRole = "Source";
    // sessionStorage survives F5; cleared on Exit or browser process/tab restart.
    const PROJECT_MODE_STORAGE_KEY = "scribe.projectMode";
    let projectSheetItems = [];
    let projectSheetTicket = 0;
    let projectEditId = 0;
    let projectDeleteId = 0;
    /** @type {{ kind: "asset"|"workflow", id: number } | null} */
    let projectPickerTarget = null;
    let workflowsSheetItems = [];
    let workflowsSheetTicket = 0;
    let workflowsSheetBusy = false;
    let openWorkflowView = null;
    let openWorkflowViewPanel = "info";
    let workflowEditing = false;
    let workflowEditBusy = false;
    let workflowUploadFiles = [];
    let workflowRemovalId = 0;
    let pipelineRemovalId = 0;
    let sidebarActiveTab = "metadata";
    let sidebarLinkedWorkflowId = 0;
    // Job source sidebars stay on Jobs and have no gallery neighbors.
    let sidebarJobContext = false;
    /** @type {object | null} */
    let openJobModalJob = null;
    let openJobModalPanel = "info";
    let openJobModalTicket = 0;
    let jobAssetsMediaGen = 0;
    /** @type {AbortController | null} */
    let jobModalAbort = null;
    let jobCompareOnlyChanged = true;
    let jobCompareSwitchWired = false;
    let jobAssetsNsfwBlur = true;
    let jobAssetsBlurSwitchWired = false;
    let jobComparePairsCache = null;
    let jobCompareCacheKey = "";
    let cloudPollJobId = 0;
    let sidebarLinkedJobId = 0;
    let sidebarLinkedJobTicket = 0;
    let sidebarUsedModelsTicket = 0;
    /** Compare helpers live only in job-compare.js (ScribeJobCompare). Soft fallbacks caused silent empty UI. */
    const JobCompare = (function resolveJobCompare() {
        const api = globalThis.ScribeJobCompare;
        if (!api || typeof api.assertApiComplete !== "function") {
            console.error("[compare] ScribeJobCompare missing — load job-compare.js before site.js");
            return null;
        }
        try {
            return api.assertApiComplete(api);
        } catch (error) {
            console.error("[compare]", error);
            return null;
        }
    })();
    /** @type {Array<{id:number, jobContext:boolean}>} */
    let sidebarReturnStack = [];
    // Match GET /api/cloud-jobs?limit=50; keep client history from growing past that.
    const JOBS_SHEET_MAX = 50;
    const TOASTED_JOB_MAX = 200;
    const toastedJobCompletions = new Set();
    let pageLifetimeVisBound = false;
    let cloudPollPaused = false;
    /** @type {{ tick: Function } | null} */
    let cloudPollResume = null;

    const tagEditors = new Map();
    let tagCatalog = [];
    let tagCatalogTicket = 0;
    let tagSheetItems = [];
    let tagSheetEditing = 0;
    let tagSheetDraft = "";
    let tagSheetTicket = 0;
    let tagSheetBusy = false;
    let tagRemovalId = 0;
    let tagRemovalName = "";
    let tagPickerEditor = null;
    let tagPickerBusy = false;
    const tagPickerSelected = new Set();
    let listRequest = null;
    let listTicket = 0;
    let batchPick = "";
    let batchPickBusy = false;
    const batchPicked = new Set();
    let selectMode = false;
    let selectBusy = false;
    let bulkTagMode = "";
    const selectedIds = new Set();
    let assetPage = 1;
    let appliedSearch = "";
    let searchLock = false;
    let loadTicket = 0;
    let activeItem = null;
    let revealed = false;
    const revealedIds = new Set();
    let editing = false;
    let placeTicket = 0;
    let placeMove = false;
    let placeBody = null;
    let galleryItems = [];
    let galleryTotal = 0;
    let removalKind = "library";
    let uploadPreviewUrl = null;
    let uploadPreviewShown = false;
    let uploadQueue = [];
    let uploadQueueSeq = 1;
    let uploadBusy = false;
    let uploadFailDetails = [];
    let uploadDuplicateDetails = [];
    let uploadBackground = false;
    let uploadSharedTags = [];
    let uploadSharedNsfw = false;
    // Keep under server MaxBatchUploadFiles (30) and MaxUploadBytes (1 GiB) per request.
    const UPLOAD_BATCH_CHUNK_SIZE = 25;
    const UPLOAD_QUEUE_MAX = 1000;
    const UPLOAD_ERROR_BY_CODE = {
        13: "ExifTool could not read this asset.",
        14: "This media format is not supported.",
        15: "Could not save the asset to the database.",
        16: "This asset is already in the library.",
        21: "Seaweed Filer is down or unreachable.",
        22: "Send at least one asset.",
        23: "Too many assets in one batch request."
    };
    let lightboxZoomed = false;
    let lightboxX = 0;
    let lightboxY = 0;
    let lightboxDrag = null;
    let lightboxIgnoreClick = false;
    const Controls = window.ScribeControls || {};

    function ctaButton(options) {
        if (typeof Controls.createCtaButton === "function") {
            return Controls.createCtaButton(options);
        }
        const button = document.createElement("button");
        button.type = options && options.type || "button";
        const tone = options && options.tone;
        button.className = [
            "app-cta",
            tone === "green" ? "app-cta-green" : "",
            tone === "red" ? "app-cta-red" : "",
            options && options.className || ""
        ].filter(Boolean).join(" ");
        button.textContent = (options && options.label) || "";
        if (options && options.disabled) {
            button.disabled = true;
        }
        if (options && typeof options.onClick === "function") {
            button.addEventListener("click", options.onClick);
        }
        return button;
    }

    function sectionAction(options) {
        if (typeof Controls.createSectionAction === "function") {
            return Controls.createSectionAction(options);
        }
        const button = document.createElement("button");
        button.type = "button";
        button.className = "section-action-pill";
        button.textContent = (options && options.label) || "View";
        button.setAttribute("aria-label", (options && (options.ariaLabel || options.label)) || "View");
        if (options && typeof options.onClick === "function") {
            button.addEventListener("click", (event) => {
                event.preventDefault();
                event.stopPropagation();
                options.onClick(event);
            });
        }
        return button;
    }

    function textInput(options) {
        if (typeof Controls.createTextInput === "function") {
            return Controls.createTextInput(options);
        }
        const input = document.createElement("input");
        input.type = (options && options.type) || "text";
        if (options && options.className) {
            input.className = options.className;
        }
        if (options && options.value != null) {
            input.value = String(options.value);
        }
        if (options && options.ariaLabel) {
            input.setAttribute("aria-label", options.ariaLabel);
        }
        if (options && options.readOnly) {
            input.readOnly = true;
        }
        if (options && options.disabled) {
            input.disabled = true;
        }
        return input;
    }

    function checkbox(options) {
        if (typeof Controls.createCheckbox === "function") {
            return Controls.createCheckbox(options);
        }
        const input = document.createElement("input");
        input.type = "checkbox";
        input.checked = Boolean(options && options.checked);
        input.disabled = Boolean(options && options.disabled);
        if (options && typeof options.onChange === "function") {
            input.addEventListener("change", () => options.onChange(input.checked, input));
        }
        return input;
    }

    function overlayOpen(overlay, open) {
        if (typeof Controls.setOverlayOpen === "function") {
            Controls.setOverlayOpen(overlay, open);
            return;
        }
        if (!overlay) {
            return;
        }
        overlay.hidden = !open;
    }

    if (typeof Controls.applySelectChrome === "function") {
        Controls.applySelectChrome(typeInput);
        Controls.applySelectChrome(tagFilter);
        document.querySelectorAll(".library-menu .filter-panel select").forEach((el) => {
            Controls.applySelectChrome(el);
        });
    }
    // Shared M3 CTA classes — Add/Save green, Cancel/Delete red, rest gold.
    if (typeof Controls.wireCtaButtons === "function") {
        Controls.wireCtaButtons([
            [uploadSubmit, "green"],
            [tagPickerCreate, "green"],
            [tagSheetCreate, "green"],
            [selectAddTag, "green"],
            [saveButton, "green"],
            [bulkTagApply, "green"],
            [comfyCloudSave, "green"],
            [comfyCloudBaseSave, "green"],
            [cloudWizardRun, "green"],
            [uploadCancel, "red"],
            [bulkTagCancel, "red"],
            [confirmDelete, "red"],
            [confirmCancel, "red"],
            [deleteButton, "red"],
            [discardButton, "red"],
            [selectClear, "red"],
            [selectNsfwOn, "red"],
            [selectNsfwOff, "red"],
            [filtersClear, "red"],
            [batchDelete, "red"],
            [batchPickCancel, "red"],
            [comfyCloudClear, "red"],
            [cloudWizardCancel, "red"],
            [serverShutdown, "red"],
            [serverUpdateInstall, "red"],
            [uploadBrowse, "gold"],
            [workflowUploadBrowse, "gold"],
            [workflowUploadSubmit, "green"],
            [workflowUploadCancel, "red"],
            [workflowSaveSubmit, "green"],
            [workflowSaveCancel, "red"],
            [projectSheetCreate, "green"],
            [projectEditSubmit, "green"],
            [projectEditCancel, "red"],
            [projectViewOpen, "green"],
            [projectViewFinish, "gold"],
            [projectViewUnfreeze, "gold"],
            [projectViewDelete, "red"],
            [projectViewEdit, "gold"],
            [projectModeExit, "gold"],
            [projectDeleteConfirm, "red"],
            [projectDeleteCancel, "red"],
            [projectPickerCancel, "red"],
            [pipelineSheetCreate, "green"],
            [pipelineSetupAddStage, "gold"],
            [pipelineSetupBack, "gold"],
            [pipelineSetupNext, "gold"],
            [pipelineSetupSave, "green"],
            [pipelineSetupCancel, "red"],
            [pipelineViewRun, "green"],
            [pipelineViewEdit, "gold"],
            [pipelineViewDelete, "red"],
            [pipelineRunContinue, "green"],
            [pipelineRunCancel, "red"],
            [tagPickerSelect, "gold"],
            [selectRemoveTag, "gold"],
            [comfyCloudTest, "gold"],
            [comfyCloudCreditsRefresh, "gold"],
            [serverStatusRefresh, "gold"],
            [serverUpdateCheck, "gold"],
            [cloudWizardBack, "gold"],
            [cloudWizardNext, "gold"],
            [cloudWizardSkip, "gold"],
            [editButton, "gold"],
            [workflowViewRun, "green"],
            [workflowViewExport, "gold"],
            [workflowViewAddProject, "gold"],
            [workflowViewDelete, "red"],
            [workflowViewEdit, "gold"],
            [workflowViewSave, "green"],
            [workflowViewDiscard, "red"],
            [sidebarActionsToggle, "gold"],
            [cloudRunButton, "gold"],
            [cloudLoadSubmit, "gold"],
            [cloudLoadCancel, "red"],
            [searchGo, "gold"]
        ]);
    }

    function closeSidebarActions() {
        if (sidebarActionsPanel) {
            sidebarActionsPanel.hidden = true;
        }
        if (sidebarActionsBackdrop) {
            sidebarActionsBackdrop.hidden = true;
        }
        if (sidebarActionsToggle) {
            sidebarActionsToggle.setAttribute("aria-expanded", "false");
        }
    }

    function openSidebarActions() {
        if (!sidebarActionsPanel || !sidebarActionsToggle || sidebar.hidden) {
            return;
        }
        sidebarActionsPanel.hidden = false;
        if (sidebarActionsBackdrop) {
            sidebarActionsBackdrop.hidden = false;
        }
        sidebarActionsToggle.setAttribute("aria-expanded", "true");
    }

    function toggleSidebarActions() {
        if (!sidebarActionsPanel) {
            return;
        }
        if (sidebarActionsPanel.hidden) {
            openSidebarActions();
        } else {
            closeSidebarActions();
        }
    }
    const toasts = typeof Controls.createToastHost === "function"
        ? Controls.createToastHost({
            host: toastHost,
            stack: toastStack,
            selectBar: selectBar,
            batchPickBar: batchPickBar
        })
        : null;
    const progressToast = typeof Controls.createProgressToast === "function"
        ? Controls.createProgressToast({
            host: toastHost,
            stack: document.querySelector("#progress-stack"),
            template: document.querySelector("#batch-toast-template"),
            selectBar: selectBar,
            batchPickBar: batchPickBar
        })
        : null;
    const TOAST_INFO_MS = (toasts && toasts.INFO_MS) || 4000;
    const TOAST_ERROR_MS = (toasts && toasts.ERROR_MS) || 4000;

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
        uploadPreviewShown = false;
        applyBlur();
        showInfoToast(
            nsfwBlurInput.checked ? "NSFW blur enabled." : "NSFW blur disabled.",
            { title: "Settings", success: true }
        );
    });
    nsfwHideInput.addEventListener("change", () => {
        assetPage = 1;
        refreshActiveLibrary();
        if (cloudAssetPicker && !cloudAssetPicker.hidden) {
            void loadCloudAssetPickerPage(1, false);
        }
    });
    if (comfyCloudBaseSave) {
        comfyCloudBaseSave.addEventListener("click", () => saveComfyCloudBaseUrl());
    }
    if (comfyCloudSave) {
        comfyCloudSave.addEventListener("click", () => saveComfyCloudKey());
    }
    if (comfyCloudClear) {
        comfyCloudClear.addEventListener("click", () => clearComfyCloudKey());
    }
    if (comfyCloudTest) {
        comfyCloudTest.addEventListener("click", () => testComfyCloudConnection());
    }
    if (comfyCloudCreditsRefresh) {
        comfyCloudCreditsRefresh.addEventListener("click", () => refreshComfyCredits({ force: true }));
    }
    if (comfyCloudBaseInput) {
        comfyCloudBaseInput.addEventListener("keydown", (event) => {
            if (event.key === "Enter") {
                event.preventDefault();
                void saveComfyCloudBaseUrl();
            }
        });
    }
    if (comfyCloudKeyInput) {
        comfyCloudKeyInput.addEventListener("keydown", (event) => {
            if (event.key === "Enter") {
                event.preventDefault();
                void saveComfyCloudKey();
            }
        });
    }
    typeInput.addEventListener("change", () => {
        assetPage = 1;
        refreshActiveLibrary();
    });
    tagFilter.addEventListener("change", () => {
        assetPage = 1;
        refreshActiveLibrary();
    });
    filtersClear.addEventListener("click", () => {
        typeInput.value = "";
        tagFilter.value = "";
        assetPage = 1;
        modelPage = 1;
        filterPanel.hidden = true;
        filtersToggle.setAttribute("aria-expanded", "false");
        refreshActiveLibrary();
    });
    searchGo.addEventListener("click", () => commitSearch());
    searchInput.addEventListener("keydown", (event) => {
        if (event.key === "Enter") {
            event.preventDefault();
            commitSearch();
        }
    });
    pagePrev.addEventListener("click", () => {
        if (assetPage <= 1) {
            return;
        }
        assetPage -= 1;
        void refresh({ keepPick: true });
    });
    pageNext.addEventListener("click", () => {
        assetPage += 1;
        void refresh({ keepPick: true });
    });
    sidebarClose.addEventListener("click", () => closeSidebar());
    scrim.addEventListener("click", () => closeSidebar());
    editButton.addEventListener("click", () => {
        if (dashboardMode === "models" && window.__scribeModels && window.__scribeModels.active) {
            window.__scribeModels.enterEdit();
            return;
        }
        enterEdit();
    });
    discardButton.addEventListener("click", () => {
        if (dashboardMode === "models" && window.__scribeModels) {
            window.__scribeModels.exitEdit();
            showInfoToast("Changes discarded.", { title: "Discarded" });
            return;
        }
        exitEdit();
        showInfoToast("Changes discarded.", { title: "Discarded" });
    });
    deleteButton.addEventListener("click", () => {
        if (dashboardMode === "models" && window.__scribeModels && window.__scribeModels.active) {
            window.__scribeModels.confirmDelete();
            return;
        }
        if (!activeItem) {
            return;
        }
        if (isProjectModeActive()) {
            showConfirm(
                "library",
                "Remove from project?",
                "This asset will be removed from the project (not deleted from the library).",
                "Remove"
            );
            return;
        }
        showConfirm("library", "Delete this asset?", "This asset will be removed.", "Delete");
    });
    if (sidebarActionsToggle) {
        sidebarActionsToggle.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            toggleSidebarActions();
        });
    }
    if (sidebarActionsBackdrop) {
        sidebarActionsBackdrop.addEventListener("click", () => closeSidebarActions());
    }
    if (sidebarActionsPanel) {
        sidebarActionsPanel.addEventListener("click", (event) => {
            const target = event.target && event.target.closest
                ? event.target.closest("button")
                : null;
            if (target && !target.disabled) {
                // Let the action handler run; close after.
                queueMicrotask(() => closeSidebarActions());
            }
        });
    }
    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape"
            && sidebarActionsPanel
            && !sidebarActionsPanel.hidden) {
            closeSidebarActions();
        }
    });
    exportButton.addEventListener("click", () => {
        if (!activeItem || !hasExportableMeta(activeItem)) {
            return;
        }
        void exportWorkflow(activeItem);
    });
    if (sidebarSaveWorkflow) {
        sidebarSaveWorkflow.addEventListener("click", () => openWorkflowSaveDialog());
    }
    for (const button of sidebarTabButtons) {
        button.addEventListener("click", () => {
            setSidebarPayloadTab(button.dataset.sidebarTab || "metadata");
        });
    }
    publishButton.addEventListener("click", () => {
        if (!activeItem || !hasPublishableMeta(activeItem)) {
            return;
        }
        void publishAsset(activeItem);
    });
    if (cloudLoadButton) {
        cloudLoadButton.addEventListener("click", () => {
            if (!activeItem || !canLoadToComfy(activeItem) || cloudLoadBusy) {
                return;
            }
            openCloudLoadDialog(activeItem);
        });
    }
    if (cloudLoadCancel) {
        cloudLoadCancel.addEventListener("click", () => closeCloudLoadDialog());
    }
    if (cloudLoadForm) {
        cloudLoadForm.addEventListener("submit", (event) => {
            event.preventDefault();
            void submitCloudLoadDialog();
        });
    }
    if (cloudRunButton) {
        cloudRunButton.addEventListener("click", () => {
            if (!activeItem || !canRunOnCloud(activeItem) || cloudRunBusy || cloudWizardLoading) {
                return;
            }
            void openCloudWizard(activeItem);
        });
    }
    if (cloudWizardCancel) {
        cloudWizardCancel.addEventListener("click", () => closeCloudWizard());
    }
    if (cloudWizardBack) {
        cloudWizardBack.addEventListener("click", () => cloudWizardGoBack());
    }
    if (cloudWizardNext) {
        cloudWizardNext.addEventListener("click", () => cloudWizardGoNext());
    }
    if (cloudWizardSkip) {
        cloudWizardSkip.addEventListener("click", () => submitCloudWizard({ skipIngest: true }));
    }
    if (cloudWizardRun) {
        cloudWizardRun.addEventListener("click", () => submitCloudWizard({ skipIngest: false }));
    }
    if (cloudWizardHideAdditional) {
        cloudWizardHideAdditional.addEventListener("change", () => {
            if (cloudWizardShowsNodes()) {
                renderCloudWizardNodes();
            }
        });
    }
    if (cloudAssetPickerClose) {
        cloudAssetPickerClose.addEventListener("click", () => closeCloudAssetPicker());
    }
    if (cloudAssetPickerMore) {
        cloudAssetPickerMore.addEventListener("click", () => loadCloudAssetPickerPage(cloudAssetPickerPage + 1, true));
    }
    if (cloudAssetPickerSearch) {
        cloudAssetPickerSearch.addEventListener("keydown", (event) => {
            if (event.key !== "Enter") {
                return;
            }
            event.preventDefault();
            cloudAssetPickerSearchValue = String(cloudAssetPickerSearch.value || "").trim();
            void loadCloudAssetPickerPage(1, false);
        });
        const searchClear = cloudAssetPickerSearch.closest(".search-field")
            ? cloudAssetPickerSearch.closest(".search-field").querySelector(".search-clear")
            : null;
        if (searchClear) {
            searchClear.addEventListener("click", () => {
                cloudAssetPickerSearch.value = "";
                cloudAssetPickerSearchValue = "";
                void loadCloudAssetPickerPage(1, false);
            });
        }
    }
    editForm.addEventListener("submit", (event) => {
        event.preventDefault();
        void saveEdit();
    });
    revealButton.addEventListener("click", () => {
        const modelActive = window.__scribeModels && window.__scribeModels.active;
        const target = activeItem || modelActive;
        if (!target) {
            return;
        }
        revealed = !revealed;
        if (revealed) {
            revealedIds.add(revealKey(target.id));
        } else {
            revealedIds.delete(revealKey(target.id));
        }
        applyBlur();
    });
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
    window.addEventListener("resize", () => {
        if (!lightbox.hidden) {
            layoutLightbox(lightboxZoomed && lightboxExceedsScreen());
        }
        if (sidebar && !sidebar.hidden) {
            layoutTagRows(sidebar);
        }
    });
    if (uploadOpen) {
        uploadOpen.addEventListener("click", () => {
            // Tab-aware Add — no dropdown. Jobs hides the control via CSS.
            if (dashboardMode === "workflows") {
                openWorkflowUpload();
                return;
            }
            if (dashboardMode === "models") {
                if (window.__scribeModels && typeof window.__scribeModels.openCreate === "function") {
                    window.__scribeModels.openCreate();
                }
                return;
            }
            if (dashboardMode === "jobs") {
                return;
            }
            openUpload();
        });
    }
    uploadCancel.addEventListener("click", () => closeUpload());
    if (workflowUploadCancel) {
        workflowUploadCancel.addEventListener("click", () => closeWorkflowUpload());
    }
    if (workflowUploadForm) {
        workflowUploadForm.addEventListener("submit", (event) => submitWorkflowUpload(event));
    }
    if (workflowUploadBrowse && workflowUploadFile) {
        workflowUploadBrowse.addEventListener("click", () => workflowUploadFile.click());
    }
    if (workflowUploadFile) {
        workflowUploadFile.addEventListener("change", () => {
            setWorkflowUploadFiles(workflowUploadFile.files || []);
            workflowUploadFile.value = "";
        });
    }
    if (workflowUploadDrop) {
        workflowUploadDrop.addEventListener("dragenter", (event) => {
            event.preventDefault();
            workflowUploadDrop.classList.add("is-dragover");
        });
        workflowUploadDrop.addEventListener("dragover", (event) => {
            event.preventDefault();
            workflowUploadDrop.classList.add("is-dragover");
        });
        workflowUploadDrop.addEventListener("dragleave", (event) => {
            if (!workflowUploadDrop.contains(event.relatedTarget)) {
                workflowUploadDrop.classList.remove("is-dragover");
            }
        });
        workflowUploadDrop.addEventListener("drop", (event) => {
            event.preventDefault();
            workflowUploadDrop.classList.remove("is-dragover");
            const files = [...(event.dataTransfer && event.dataTransfer.files
                ? event.dataTransfer.files
                : [])];
            setWorkflowUploadFiles(files);
        });
    }
    if (workflowViewClose) {
        workflowViewClose.addEventListener("click", () => closeWorkflowView());
    }
    if (workflowViewEdit) {
        workflowViewEdit.addEventListener("click", () => enterWorkflowEdit());
    }
    if (workflowViewSave) {
        workflowViewSave.addEventListener("click", () => submitWorkflowEdit());
    }
    if (workflowViewDiscard) {
        workflowViewDiscard.addEventListener("click", () => discardWorkflowEdit());
    }
    if (workflowServerStatusOpen) {
        workflowServerStatusOpen.addEventListener("click", () => openSettingsSheet("server"));
    }
    for (const button of workflowNavButtons) {
        button.addEventListener("click", () => {
            selectWorkflowPanel(button.dataset.workflowPanel || "info");
        });
    }
    if (workflowViewRun) {
        workflowViewRun.addEventListener("click", () => {
            if (!openWorkflowView || workflowEditing) {
                return;
            }
            const item = openWorkflowView;
            closeWorkflowView();
            void openCloudWizard(item, { source: "workflow" });
        });
    }
    if (workflowViewExport) {
        workflowViewExport.addEventListener("click", () => {
            if (openWorkflowView && !workflowEditing) {
                void exportLibraryWorkflow(openWorkflowView);
            }
        });
    }
    if (workflowViewDelete) {
        workflowViewDelete.addEventListener("click", () => {
            if (!openWorkflowView || workflowEditing) {
                return;
            }
            workflowRemovalId = Number(openWorkflowView.id) || 0;
            if (isProjectModeActive()) {
                showConfirm(
                    "workflow",
                    "Remove from project?",
                    "This workflow will be removed from the project (not deleted from the library).",
                    "Remove"
                );
                return;
            }
            showConfirm(
                "workflow",
                "Delete this workflow?",
                "This workflow will be removed from the library.",
                "Delete"
            );
        });
    }
    if (workflowSaveForm) {
        workflowSaveForm.addEventListener("submit", (event) => submitWorkflowSave(event));
    }
    if (workflowSaveCancel) {
        workflowSaveCancel.addEventListener("click", () => closeWorkflowSaveDialog());
    }
    uploadBrowse.addEventListener("click", () => uploadFile.click());
    uploadFile.addEventListener("change", () => {
        const picked = [...(uploadFile.files || [])];
        uploadFile.value = "";
        addFilesToUploadQueue(picked, { autoStartMulti: true });
    });
    uploadDrop.addEventListener("dragenter", (event) => {
        event.preventDefault();
        uploadDrop.classList.add("is-dragover");
    });
    uploadDrop.addEventListener("dragover", (event) => {
        event.preventDefault();
        uploadDrop.classList.add("is-dragover");
    });
    uploadDrop.addEventListener("dragleave", (event) => {
        if (!uploadDrop.contains(event.relatedTarget)) {
            uploadDrop.classList.remove("is-dragover");
        }
    });
    uploadDrop.addEventListener("drop", (event) => {
        event.preventDefault();
        uploadDrop.classList.remove("is-dragover");
        if (uploadBusy) {
            return;
        }
        const files = [...(event.dataTransfer && event.dataTransfer.files ? event.dataTransfer.files : [])];
        addFilesToUploadQueue(files, { autoStartMulti: true });
    });
    uploadRetryFailed.addEventListener("click", () => {
        for (const item of uploadQueue) {
            if (item.status === "failed") {
                item.status = "pending";
                item.error = "";
                item.progress = 0;
                item.phase = "queued";
            }
        }
        renderUploadQueue();
        void submitUpload({ retryFailedOnly: true });
    });
    uploadQueueEl.addEventListener("click", (event) => {
        const button = event.target.closest("[data-upload-action]");
        if (!button) {
            return;
        }
        const id = Number(button.getAttribute("data-upload-id"));
        const action = button.getAttribute("data-upload-action");
        const item = uploadQueue.find((entry) => entry.id === id);
        if (!item) {
            return;
        }
        if (action === "retry") {
            if (uploadBusy || item.status !== "failed") {
                return;
            }
            item.status = "pending";
            item.error = "";
            item.progress = 0;
            item.phase = "queued";
            renderUploadQueue();
            void submitUpload({ onlyIds: [item.id] });
            return;
        }
        if (action === "remove") {
            if (uploadBusy && (item.status === "uploading" || item.status === "processing")) {
                return;
            }
            uploadQueue = uploadQueue.filter((entry) => entry.id !== id);
            renderUploadQueue();
            const previewFile = uploadQueue.find((entry) => entry.status !== "done");
            showUploadPreview(previewFile ? previewFile.file : (uploadQueue[0] && uploadQueue[0].file) || null);
        }
    });
    uploadReveal.addEventListener("click", () => {
        uploadPreviewShown = !uploadPreviewShown;
        applyUploadPreviewBlur();
    });
    uploadForm.addEventListener("submit", (event) => {
        event.preventDefault();
        void submitUpload();
    });
    batchToggle.addEventListener("click", () => {
        const open = batchPanel.hidden;
        batchPanel.hidden = !open;
        batchToggle.setAttribute("aria-expanded", open ? "true" : "false");
    });
    batchDelete.addEventListener("click", () => enterBatchPick("delete"));
    batchPickAll.addEventListener("click", () => {
        for (const item of batchPickItems()) {
            const id = batchPickItemId(item);
            if (!id) {
                continue;
            }
            batchPicked.add(id);
            item.classList.add("is-picked");
            syncCardCheck(item, true);
        }
        updateBatchPickCount();
    });
    batchPickGo.addEventListener("click", () => {
        if (batchPicked.size === 0) {
            return;
        }
        const count = batchPicked.size;
        const workflows = isWorkflowsDashboardActive();
        const models = dashboardMode === "models";
        const nounOne = workflows ? "workflow" : models ? "model" : "asset";
        const nounMany = workflows ? "workflows" : models ? "models" : "assets";
        if (isProjectModeActive() && !models) {
            showConfirm(
                "batch-pick",
                count === 1
                    ? ("Remove this " + nounOne + " from the project?")
                    : ("Remove these " + count + " " + nounMany + " from the project?"),
                count === 1
                    ? "It will stay in the library."
                    : "They will stay in the library.",
                "Remove"
            );
            return;
        }
        showConfirm(
            "batch-pick",
            count === 1
                ? ("Delete this " + nounOne + "?")
                : ("Delete these " + count + " " + nounMany + "?"),
            count === 1
                ? ("This " + nounOne + " will be removed.")
                : ("These " + nounMany + " will be removed."),
            "Delete"
        );
    });
    batchPickCancel.addEventListener("click", () => leaveBatchPick());
    if (batchEditToggle) {
        batchEditToggle.addEventListener("click", () => {
            if (selectMode) {
                leaveSelectMode();
            } else {
                enterSelectMode();
            }
        });
    }
    if (selectAddTag) {
        selectAddTag.addEventListener("click", () => openBulkTagDialog("add"));
    }
    if (selectRemoveTag) {
        selectRemoveTag.addEventListener("click", () => openBulkTagDialog("remove"));
    }
    if (selectNsfwOn) {
        selectNsfwOn.addEventListener("click", () => applyBulkNsfw(true));
    }
    if (selectNsfwOff) {
        selectNsfwOff.addEventListener("click", () => applyBulkNsfw(false));
    }
    if (selectClear) {
        selectClear.addEventListener("click", () => clearSelection());
    }
    if (bulkTagForm) {
        bulkTagForm.addEventListener("submit", (event) => {
            event.preventDefault();
            void applyBulkTags();
        });
    }
    if (bulkTagCancel) {
        bulkTagCancel.addEventListener("click", () => closeBulkTagDialog());
    }
    confirmCancel.addEventListener("click", () => {
        if (removalKind === "tab-close-ask") {
            void resolveTabCloseAsk("keep");
            return;
        }
        closeConfirm();
    });
    confirmDelete.addEventListener("click", () => confirmRemoval());
    if (uploadFailClose) {
        uploadFailClose.addEventListener("click", () => closeUploadFailDialog());
    }
    bindOverlayBackdropClose(uploadFailDialog, closeUploadFailDialog);
    bindOverlayBackdropClose(uploadDialog, closeUpload);
    bindOverlayBackdropClose(workflowUploadDialog, closeWorkflowUpload);
    bindOverlayBackdropClose(workflowViewDialog, closeWorkflowView);
    bindOverlayBackdropClose(workflowSaveDialog, closeWorkflowSaveDialog);
    bindOverlayBackdropClose(bulkTagDialog, closeBulkTagDialog);
    bindOverlayBackdropClose(confirmDialog, closeConfirm);
    bindOverlayBackdropClose(tagPicker, closeTagPicker);
    bindOverlayBackdropClose(tagList, closeTagList);
    bindOverlayBackdropClose(tagSheet, closeTagSheet);
    bindOverlayBackdropClose(settingsSheet, closeSettingsSheet);
    bindOverlayBackdropClose(jobSheet, closeJobSheet);
    if (typeof Controls.wireNodeEditModal === "function") {
        Controls.wireNodeEditModal({
            overlay: cloudWizard,
            body: cloudWizardBody,
            step: cloudWizardStep1,
            nodesHost: cloudWizardNodes,
            closeButton: cloudWizardClose,
            onClose: () => closeCloudWizard()
        });
    } else {
        bindOverlayBackdropClose(cloudWizard, closeCloudWizard);
        if (cloudWizardClose) {
            cloudWizardClose.addEventListener("click", () => closeCloudWizard());
        }
        if (typeof Controls.clampNodeEditOverflow === "function") {
            Controls.clampNodeEditOverflow({
                body: cloudWizardBody,
                step: cloudWizardStep1,
                nodesHost: cloudWizardNodes
            });
        }
    }
    bindOverlayBackdropClose(cloudAssetPicker, closeCloudAssetPicker);
    bindOverlayBackdropClose(cloudLoadDialog, closeCloudLoadDialog);
    if (tagsToggle && tagsPanel) {
        tagsToggle.addEventListener("click", () => {
            const willOpen = tagsPanel.hidden;
            tagsPanel.hidden = !willOpen;
            tagsToggle.setAttribute("aria-expanded", willOpen ? "true" : "false");
        });
    }
    if (tagsOpen) {
        tagsOpen.addEventListener("click", () => openTagSheet());
    }
    tagSheetClose.addEventListener("click", () => closeTagSheet());
    tagSheetCreate.addEventListener("click", () => createCatalogTag());
    tagSheetSearch.addEventListener("input", () => {
        syncTagSheetCreate();
        if (!tagSheet.hidden) {
            renderTagSheet();
        }
    });
    if (modeAssets) {
        modeAssets.addEventListener("click", () => setDashboardMode("assets", { manual: true }));
    }
    if (modeWorkflows) {
        modeWorkflows.addEventListener("click", () => setDashboardMode("workflows", { manual: true }));
    }
    if (modeJobs) {
        modeJobs.addEventListener("click", () => setDashboardMode("jobs", { manual: true }));
    }
    settingsOpen.addEventListener("click", () => openSettingsSheet());
    settingsSheetClose.addEventListener("click", () => closeSettingsSheet());
    if (jobSheetClose) {
        jobSheetClose.addEventListener("click", () => closeJobSheet());
    }
    if (jobMenu) {
        jobMenu.addEventListener("click", (event) => {
            const button = event.target.closest(".job-nav");
            if (!button || !jobMenu.contains(button)) {
                return;
            }
            selectJobPanel(button.dataset.jobPanel || "info");
        });
    }
    if (serverStatusOpen) {
        serverStatusOpen.addEventListener("click", () => openSettingsSheet("server"));
    }
    if (jobServerStatusOpen) {
        jobServerStatusOpen.addEventListener("click", () => openSettingsSheet("server"));
    }
    if (serverStatusRefresh) {
        serverStatusRefresh.addEventListener("click", () => refreshServerStatus({
            force: true,
            toast: true
        }));
    }
    if (serverShutdown) {
        serverShutdown.addEventListener("click", () => {
            showConfirm(
                "shutdown",
                "Shut down Scribe?",
                "This stops the background server and Seaweed storage. Relaunch from the Start Menu shortcut when you want to use Scribe again.",
                "Shutdown"
            );
        });
    }
    if (serverUpdateBlock) {
        serverUpdateBlock.hidden = !updatesEnabled;
    }
    if (updatesEnabled && serverUpdateCheck) {
        serverUpdateCheck.addEventListener("click", () => {
            void checkForAppUpdates();
        });
    }
    if (updatesEnabled && serverUpdateInstall) {
        serverUpdateInstall.addEventListener("click", () => {
            showConfirm(
                "app-update-install",
                "Install update?",
                "Scribe will download the MSI for this PC, verify its hash, prompt for elevation, shut down, run a silent upgrade, then relaunch. Save any in-progress work first.",
                "Install"
            );
        });
    }
    if (settingsMenu) {
        settingsMenu.addEventListener("click", (event) => {
            const button = event.target.closest(".settings-nav");
            if (!button || !settingsMenu.contains(button)) {
                return;
            }
            selectSettingsPanel(button.dataset.settingsPanel || "");
        });
    }
    tagPickerClose.addEventListener("click", () => closeTagPicker());
    tagPickerSelect.addEventListener("click", () => applyTagPicker());
    if (tagPickerCreate) {
        tagPickerCreate.addEventListener("click", () => createTagPickerTag());
    }
    tagPickerSearch.addEventListener("input", () => {
        syncTagPickerCreate();
        renderTagPicker();
    });
    tagPickerSearch.addEventListener("keydown", (event) => {
        if (event.key === "Enter") {
            event.preventDefault();
            if (tagPickerCreate && !tagPickerCreate.disabled) {
                void createTagPickerTag();
            }
        }
    });
    tagListClose.addEventListener("click", () => closeTagList());
    sidebarFind.addEventListener("input", () => {
        applyPromptSearch(sidebarPayload, sidebarFind.value, sidebarFind);
    });

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape") {
            if (!confirmDialog.hidden) {
                closeConfirm();
                return;
            }
            if (!lightbox.hidden) {
                closeLightbox();
                return;
            }
            if (!tagPicker.hidden) {
                closeTagPicker();
                return;
            }
            if (bulkTagDialog && !bulkTagDialog.hidden) {
                closeBulkTagDialog();
                return;
            }
            if (!tagList.hidden) {
                closeTagList();
                return;
            }
            if (!tagSheet.hidden) {
                closeTagSheet();
                return;
            }
            // Job modal on top of asset sidebar: close the job first.
            if (jobSheet && !jobSheet.hidden
                && !sidebar.hidden
                && !(viewer && viewer.classList.contains("is-asset-over-job"))) {
                closeJobSheet();
                return;
            }
            // Sidebar above job modal / normal asset sidebar: close the elevated asset first.
            if (!sidebar.hidden) {
                if (editing) {
                    exitEdit();
                    return;
                }
                closeSidebar();
                return;
            }
            if (jobSheet && !jobSheet.hidden) {
                closeJobSheet();
                return;
            }
            if (!settingsSheet.hidden) {
                closeSettingsSheet();
                return;
            }
            if (cloudAssetPicker && !cloudAssetPicker.hidden) {
                closeCloudAssetPicker();
                return;
            }
            if (cloudWizard && !cloudWizard.hidden) {
                closeCloudWizard();
                return;
            }
            if (!uploadDialog.hidden) {
                closeUpload();
                return;
            }
            if (uploadFailDialog && !uploadFailDialog.hidden) {
                closeUploadFailDialog();
                return;
            }
            if (batchPickBusy) {
                leaveBatchPick();
                return;
            }
            if (selectMode) {
                if (selectedIds.size > 0) {
                    clearSelection();
                    return;
                }
                leaveSelectMode();
            }
            return;
        }

        if (event.ctrlKey || event.metaKey || event.altKey) {
            return;
        }

        if (event.key === "/") {
            if (isTypingTarget(event.target) || dashboardMode === "jobs") {
                return;
            }
            event.preventDefault();
            searchInput.focus();
            searchInput.select();
            return;
        }

        // Sidebar neighbor strip is vertical; accept ↑↓ as well as ←→.
        if (
            event.key !== "ArrowLeft"
            && event.key !== "ArrowRight"
            && event.key !== "ArrowUp"
            && event.key !== "ArrowDown"
        ) {
            return;
        }
        if (event.shiftKey || isFieldTarget(event.target) || overlayBlocksAssetNav()) {
            return;
        }
        if (sidebar.hidden || !placeBody) {
            return;
        }
        const goPrev = event.key === "ArrowLeft" || event.key === "ArrowUp";
        const neighbor = goPrev ? placeBody.previous : placeBody.next;
        if (!neighbor) {
            return;
        }
        event.preventDefault();
        void openNeighbor(neighbor);
    });

    wireSearchClears();
    mountTagEditors();
    void bootstrapApp();

    async function bootstrapApp() {
        const boot = window.ScribeBoot;
        const setBoot = (title, detail, ratio) => {
            if (boot && typeof boot.set === "function") {
                boot.set(title, detail, ratio);
            }
        };

        try {
            setBoot("Starting Scribe…", "Checking server readiness…", 0.12);
            try {
                let ready = null;
                for (let attempt = 0; attempt < 20; attempt += 1) {
                    const readyResponse = await fetch("/api/ready", { cache: "no-store" });
                    if (!readyResponse.ok) {
                        break;
                    }
                    ready = await readyResponse.json();
                    if (!ready || ready.filer !== false) {
                        break;
                    }
                    setBoot(
                        "Starting Scribe…",
                        "Server up — waiting on Seaweed storage…",
                        0.22 + Math.min(0.12, attempt * 0.01)
                    );
                    await new Promise((resolve) => window.setTimeout(resolve, 500));
                }
                setBoot(
                    "Starting Scribe…",
                    ready && ready.filer === false
                        ? "Storage still starting — loading what we can…"
                        : "Server ready — loading the library…",
                    0.36
                );
            } catch (error) {
                // Ready probe is best-effort; continue client boot.
            }

            setBoot("Loading tags…", "Fetching the tag catalog…", 0.48);
            await loadTagCatalog();

            setBoot("Loading settings…", "Reading Comfy API settings…", 0.68);
            await loadComfyCloudConfigured();
            bindSessionTabCloseAsk();
            await loadServerTabCloseSettings();
            bindPageLifetimeVisibility();
            startServerStatusPolling();

            setBoot("Loading assets…", "Fetching the library…", 0.86);
            // Restore Project Mode before the first library fetch so filters apply.
            await restoreProjectModeFromSession();
            await refresh();
            if (activeProject && dashboardMode === "workflows") {
                void loadWorkflowsSheet();
            } else if (activeProject && dashboardMode === "jobs") {
                void loadJobsSheet();
            }

            setBoot("Ready", "Opening the library…", 1);
            if (boot && typeof boot.done === "function") {
                boot.done();
            }
        } catch (error) {
            if (boot && typeof boot.fail === "function") {
                boot.fail("The library could not finish loading.");
            }
            // Still try to show whatever UI we can.
            try {
                await refresh();
            } catch (refreshError) {
                // Ignore — toast already reports failure.
            }
            if (boot && typeof boot.done === "function") {
                window.setTimeout(() => boot.done(), 1600);
            }
        }
    }

    function filerUrl(key) {
        const value = String(key || "").replace(/^\/+/, "");
        if (!value) {
            return "";
        }
        return FILER_BASE + "/" + value;
    }

    function normalizeShort(item) {
        const isVideo = Boolean(item.isVideo)
            || String(item.fileType || item.FileType || "").toLowerCase() === "video"
            || String(item.mimeType || item.MIMEType || "").toLowerCase().startsWith("video/")
            || (Number(item.duration ?? item.Duration) > 0 && Number(item.frameRate ?? item.FrameRate) > 0);
        return {
            id: Number(item.id),
            fileName: String(item.fileName || item.FileName || "").trim(),
            thumbnail: filerUrl(item.thumbnailStorageKey || item.ThumbnailStorageKey),
            assetUrl: filerUrl(item.assetStorageKey || item.AssetStorageKey),
            thumbnailStorageKey: item.thumbnailStorageKey || item.ThumbnailStorageKey || "",
            assetStorageKey: item.assetStorageKey || item.AssetStorageKey || "",
            nsfw: Boolean(item.isNSFW ?? item.IsNSFW),
            isVideo: isVideo,
            type: isVideo ? "video" : "image"
        };
    }

    function normalizeDetail(item) {
        const isVideo = String(item.fileType || "").toLowerCase() === "video"
            || String(item.mimeType || "").toLowerCase().startsWith("video/")
            || (Number(item.duration) > 0);
        return {
            id: Number(item.id),
            fileName: item.fileName || "",
            fileType: item.fileType || (isVideo ? "video" : "image"),
            mimeType: item.mimeType || "",
            contentHash: item.contentHash || "",
            nsfw: Boolean(item.isNSFW),
            size: Number(item.sizeBytes) || 0,
            comment: item.comment || "",
            thumbnail: filerUrl(item.thumbnailStorageKey),
            assetUrl: filerUrl(item.assetStorageKey),
            thumbnailStorageKey: item.thumbnailStorageKey || "",
            assetStorageKey: item.assetStorageKey || "",
            width: Number(item.pixelWidth) || 0,
            height: Number(item.pixelHeight) || 0,
            duration: item.duration == null ? null : Number(item.duration),
            megapixels: item.megapixels == null ? null : Number(item.megapixels),
            frameRate: item.frameRate == null ? null : Number(item.frameRate),
            uploadDate: Number(item.uploadDate) || 0,
            // Accept camelCase or PascalCase from preview/library payloads.
            hasWorkflow: Boolean(item.hasWorkflow ?? item.HasWorkflow),
            hasPrompt: Boolean(item.hasPrompt ?? item.HasPrompt),
            nodes: Array.isArray(item.comfyUINodes) ? item.comfyUINodes : [],
            tags: Array.isArray(item.tags) ? item.tags : [],
            type: isVideo ? "video" : "image",
            isVideo: isVideo
        };
    }

    function assetQuery() {
        const params = new URLSearchParams();
        if (appliedSearch) {
            params.set("Search", appliedSearch);
        }
        params.set("PageNumber", String(assetPage));
        params.set("PageSize", String(PAGE_SIZE));
        if (nsfwHideInput.checked) {
            params.set("Filter.HideNSFW", "true");
        }
        if (typeInput.value === "image") {
            params.set("Filter.MediaKind", "Image");
        } else if (typeInput.value === "video") {
            params.set("Filter.MediaKind", "Video");
        }
        if (tagFilter.value) {
            params.set("Filter.TagId", tagFilter.value);
        }
        if (activeProject && activeProject.id > 0) {
            params.set("Filter.ProjectId", String(activeProject.id));
            // All omits role → any membership; Source/Output filter by role.
            if (projectAssetRole === "Output") {
                params.set("Filter.ProjectAssetRole", "Output");
            } else if (projectAssetRole === "Source") {
                params.set("Filter.ProjectAssetRole", "Source");
            }
        }
        return "?" + params.toString();
    }

    function isTypingTarget(target) {
        if (!target || target === document.body) {
            return false;
        }
        const tag = String(target.tagName || "").toUpperCase();
        if (tag === "TEXTAREA") {
            return true;
        }
        if (tag === "INPUT") {
            const type = String(target.type || "text").toLowerCase();
            return type !== "button"
                && type !== "checkbox"
                && type !== "radio"
                && type !== "submit"
                && type !== "reset"
                && type !== "file"
                && type !== "image"
                && type !== "range"
                && type !== "color"
                && type !== "hidden";
        }
        return Boolean(target.isContentEditable);
    }

    function isFieldTarget(target) {
        if (!target || target === document.body) {
            return false;
        }
        const tag = String(target.tagName || "").toUpperCase();
        if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT") {
            return true;
        }
        return Boolean(target.isContentEditable);
    }

    function overlayBlocksAssetNav() {
        return !confirmDialog.hidden
            || (uploadFailDialog && !uploadFailDialog.hidden)
            || !lightbox.hidden
            || !tagPicker.hidden
            || (cloudAssetPicker && !cloudAssetPicker.hidden)
            || (bulkTagDialog && !bulkTagDialog.hidden)
            || !tagList.hidden
            || !tagSheet.hidden
            || !settingsSheet.hidden
            || (jobSheet && !jobSheet.hidden)
            || (cloudWizard && !cloudWizard.hidden)
            || (cloudLoadDialog && !cloudLoadDialog.hidden)
            || !uploadDialog.hidden;
    }

    function bindOverlayBackdropClose(overlay, closeFn) {
        if (typeof Controls.bindOverlayBackdropClose === "function") {
            Controls.bindOverlayBackdropClose(overlay, closeFn);
            return;
        }
        if (!overlay || typeof closeFn !== "function") {
            return;
        }
        overlay.addEventListener("click", (event) => {
            if (event.target === overlay) {
                closeFn();
            }
        });
    }

    function syncPlaceLock() {
        if (!place) {
            return;
        }
        const locked = editing || placeMove;
        place.classList.toggle("is-locked", locked);
        if (!placeLabel) {
            return;
        }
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
        if (!host) {
            return;
        }
        host.replaceChildren();
        if (!item) {
            host.hidden = true;
            return;
        }
        const shortItem = item.thumbnail || item.assetUrl
            ? item
            : normalizeShort(item);
        const frame = thumbnail(shortItem, () => openNeighbor(shortItem));
        if (!frame) {
            host.hidden = true;
            return;
        }
        frame.dataset.id = String(shortItem.id);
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

    function galleryQueryForPage(page) {
        const params = new URLSearchParams(assetQuery().replace(/^\?/, ""));
        params.set("PageNumber", String(Math.max(1, Number(page) || 1)));
        params.set("PageSize", String(PAGE_SIZE));
        return "?" + params.toString();
    }

    async function fetchGalleryPageItems(page) {
        const response = await fetch("/api/assets" + galleryQueryForPage(page));
        if (!response.ok) {
            return [];
        }
        const body = await response.json();
        return (body.items || []).map(normalizeShort);
    }

    function galleryIndexOf(id) {
        return galleryItems.findIndex((entry) => String(entry.id) === String(id));
    }

    async function resolveGalleryNeighbors(id) {
        const localIndex = galleryIndexOf(id);
        if (localIndex < 0) {
            return null;
        }
        const total = Math.max(0, Number(galleryTotal) || 0);
        const globalIndex = (assetPage - 1) * PAGE_SIZE + localIndex + 1;
        let previous = localIndex > 0 ? galleryItems[localIndex - 1] : null;
        let next = localIndex + 1 < galleryItems.length ? galleryItems[localIndex + 1] : null;

        // Page edges: pull the adjacent gallery page via the existing list API (not /place).
        if (!previous && assetPage > 1) {
            const prior = await fetchGalleryPageItems(assetPage - 1);
            if (prior.length) {
                previous = prior[prior.length - 1];
            }
        }
        if (!next && globalIndex < total) {
            const following = await fetchGalleryPageItems(assetPage + 1);
            if (following.length) {
                next = following[0];
            }
        }

        return {
            index: globalIndex,
            total: total,
            previous: previous,
            next: next
        };
    }

    async function loadPlace() {
        const item = activeItem;
        if (!item || !place || sidebar.hidden) {
            return;
        }
        const ticket = ++placeTicket;
        try {
            const body = await resolveGalleryNeighbors(item.id);
            if (ticket !== placeTicket) {
                return;
            }
            if (!body || !activeItem || String(activeItem.id) !== String(item.id)) {
                renderPlace(null);
                return;
            }
            renderPlace(body);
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
        const page = Math.ceil(neighborIndex / PAGE_SIZE);
        try {
            await openAsset(item);
            if (sidebar.hidden || !activeItem || String(activeItem.id) !== String(item.id)) {
                return;
            }
            if (page !== assetPage) {
                assetPage = page;
                await refresh({ keepOpen: true, keepId: item.id });
            }
            await loadPlace();
        } finally {
            placeMove = false;
            syncPlaceLock();
        }
    }

    async function readRemovalFollow() {
        const currentId = activeItem && activeItem.id;
        if (!currentId) {
            return null;
        }
        let current = placeBody;
        if (!current || current.index == null) {
            try {
                current = await resolveGalleryNeighbors(currentId);
            } catch (error) {
                return null;
            }
        }
        if (!current || current.index == null) {
            return null;
        }
        const index = Number(current.index);
        if (!Number.isFinite(index) || index < 1) {
            return null;
        }
        if (current.next && current.next.id && String(current.next.id) !== String(currentId)) {
            return { item: current.next, index: index };
        }
        if (current.previous && current.previous.id && index > 1 && String(current.previous.id) !== String(currentId)) {
            return { item: current.previous, index: index - 1 };
        }
        return null;
    }

    async function openRemovedNeighbor(follow, removedId) {
        const index = Number(follow.index);
        assetPage = Math.max(1, Math.ceil(index / PAGE_SIZE));
        await refresh({ keepOpen: true, keepId: follow.item.id });
        if (sidebar.hidden || (activeItem && String(activeItem.id) !== String(removedId))) {
            return;
        }
        await openAsset(follow.item);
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
        await loadPlace();
    }

    function commitSearch() {
        if (searchLock || dashboardMode === "jobs") {
            return;
        }
        const next = searchInput.value.trim();
        if (next === appliedSearch) {
            return;
        }
        appliedSearch = next;
        assetPage = 1;
        if (window.__scribeModels && typeof window.__scribeModels.resetPage === "function") {
            window.__scribeModels.resetPage();
        }
        refreshActiveLibrary();
    }

    /** Reload the active library list (Assets, Workflows, or Models) with current search/filters. */
    function refreshActiveLibrary(options) {
        if (dashboardMode === "jobs") {
            return;
        }
        if (isWorkflowsDashboardActive()) {
            void loadWorkflowsSheet();
            return;
        }
        if (dashboardMode === "models" && window.__scribeModels) {
            window.__scribeModels.refresh(options);
            return;
        }
        void refresh(options);
    }

    function showPager(page, total) {
        const count = Math.max(0, Number(total) || 0);
        const pages = Math.max(1, Math.ceil(count / PAGE_SIZE));
        const current = Math.min(Math.max(1, Number(page) || 1), pages);
        pageLabel.textContent = current + " / " + pages;
        pagePrev.disabled = current <= 1;
        pageNext.disabled = current >= pages || count === 0;
        if (pager) {
            pager.hidden = count === 0;
        }
        if (assetsEmpty) {
            assetsEmpty.hidden = count !== 0;
            if (count === 0) {
                assetsEmpty.textContent = appliedSearch
                    ? "No assets match."
                    : "No assets yet.";
            }
        }
        if (assetsDashboard) {
            assetsDashboard.classList.toggle("is-empty", count === 0);
        }
        showLibraryCount(count);
        return current;
    }

    function showLibraryCount(total) {
        const count = Math.max(0, Number(total) || 0);
        if (!appliedSearch) {
            searchInput.classList.remove("is-empty");
            searchInput.removeAttribute("title");
            const badge = document.querySelector("#search-count");
            if (badge) {
                badge.hidden = true;
            }
            return;
        }
        const empty = count === 0;
        searchInput.classList.toggle("is-empty", empty);
        if (empty) {
            searchInput.title = "No matches";
        } else {
            searchInput.removeAttribute("title");
        }
        const badge = document.querySelector("#search-count");
        if (!badge) {
            return;
        }
        badge.hidden = false;
        badge.textContent = String(count);
        badge.classList.toggle("is-zero", empty);
        badge.setAttribute("aria-label", count === 1 ? "1 match" : count + " matches");
    }

    function beginListLoad() {
        status.textContent = "Loading records…";
        status.classList.add("is-quiet");
    }

    function endListLoad(message) {
        status.classList.remove("is-quiet");
        status.textContent = message || "";
    }

    async function refresh(options) {
        if (!(options && options.keepPick)) {
            leaveBatchPick();
        }
        if (!(options && options.keepSelect)) {
            leaveSelectMode();
        }
        const keepId = options && options.keepId;
        const keepOpen = Boolean(options && options.keepOpen);
        const ticket = ++listTicket;
        if (listRequest) {
            listRequest.abort();
        }
        if (!keepId && !keepOpen) {
            closeSidebar();
        }
        // Keep existing cards visible until the new list arrives (no blank gallery flash).
        listRequest = new AbortController();
        beginListLoad();
        try {
            const response = await fetch("/api/assets" + assetQuery(), { signal: listRequest.signal });
            if (ticket !== listTicket) {
                return;
            }
            if (!response.ok) {
                galleryItems = [];
                galleryTotal = 0;
                cards.replaceChildren();
                endListLoad("");
                showErrorToast("The asset list could not be loaded.", { title: "Load failed" });
                showPager(1, 0);
                return;
            }
            const body = await response.json();
            if (ticket !== listTicket) {
                return;
            }
            const items = (body.items || []).map(normalizeShort);
            galleryItems = items;
            galleryTotal = Math.max(0, Number(body.totalCount) || 0);
            assetPage = showPager(assetPage, galleryTotal);
            endListLoad("");
            const fragment = document.createDocumentFragment();
            for (const item of items) {
                fragment.append(renderCard(item));
            }
            cards.replaceChildren(fragment);
            settleBatchPick();
            if (keepOpen && keepId) {
                markOpenCard(keepId);
                if (activeItem && String(activeItem.id) === String(keepId)) {
                    void loadPlace();
                }
            } else if (keepId) {
                const match = items.find((item) => item.id === keepId);
                const card = [...cards.querySelectorAll(".card")].find((entry) => entry.dataset.id === String(keepId));
                if (!match || !card) {
                    closeSidebar();
                } else {
                    markOpenCard(keepId);
                    void openAsset(match, card);
                }
            }
        } catch (error) {
            if (error.name === "AbortError" || ticket !== listTicket) {
                return;
            }
            galleryItems = [];
            galleryTotal = 0;
            cards.replaceChildren();
            endListLoad("");
            showErrorToast("The asset list could not be loaded.", { title: "Load failed" });
            showPager(1, 0);
        }
    }

    /**
     * Prefetch new Add results into the gallery (page 1, no search) so cards appear
     * before the list GET finishes. Soft refresh still reconciles totals/order.
     */
    function prependUploadedAssets(assets) {
        if (!Array.isArray(assets) || assets.length === 0) {
            return;
        }
        if (assetPage !== 1 || appliedSearch) {
            return;
        }
        if (activeProject && activeProject.id > 0) {
            // Project Mode list is membership-filtered; wait for refresh after auto-link.
            return;
        }
        const existing = new Set(galleryItems.map((item) => Number(item.id)));
        const incoming = [];
        for (const raw of assets) {
            if (!raw || !(Number(raw.id) > 0)) {
                continue;
            }
            const short = normalizeShort(raw);
            if (existing.has(short.id)) {
                continue;
            }
            existing.add(short.id);
            incoming.push(short);
        }
        if (!incoming.length) {
            return;
        }
        // Newest first (matches default gallery order).
        for (let i = incoming.length - 1; i >= 0; i--) {
            const item = incoming[i];
            galleryItems.unshift(item);
            cards.prepend(renderCard(item));
        }
        galleryTotal += incoming.length;
        showPager(assetPage, galleryTotal);
    }

    function markOpenCard(id) {
        for (const card of cards.querySelectorAll(".card")) {
            card.classList.toggle("is-open", card.dataset.id === String(id));
        }
    }

    function renderCard(item) {
        const card = document.createElement("article");
        card.className = "card";
        card.dataset.id = String(item.id);
        const open = () => {
            if (batchPickBusy) {
                togglePick(card);
                return;
            }
            if (selectMode) {
                toggleSelection(card);
                return;
            }
            void openAsset(item, card);
        };
        const preview = thumbnail(item, open);
        if (preview) {
            card.append(preview);
        }
        card.append(checkButton(card));
        const picked = (selectMode && selectedIds.has(card.dataset.id))
            || (batchPickBusy && batchPicked.has(card.dataset.id));
        if (picked) {
            card.classList.add("is-picked");
        }
        return card;
    }

    function syncCardCheck(card, selected) {
        const check = card.querySelector(".card-check");
        if (!check) {
            return;
        }
        check.setAttribute("aria-pressed", selected ? "true" : "false");
        check.setAttribute("aria-label", selected ? "Deselect" : "Select");
    }

    function checkButton(card) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "card-check";
        const picking = selectMode || batchPickBusy;
        button.hidden = !picking;
        const selected = (selectMode && selectedIds.has(card.dataset.id))
            || (batchPickBusy && batchPicked.has(card.dataset.id));
        button.setAttribute("aria-label", selected ? "Deselect" : "Select");
        button.setAttribute("aria-pressed", selected ? "true" : "false");
        button.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            if (batchPickBusy) {
                togglePick(card);
                return;
            }
            if (!selectMode) {
                return;
            }
            toggleSelection(card);
        });
        return button;
    }

    function thumbnail(item, onOpen) {
        const src = item.thumbnail || item.assetUrl || "";
        if (!src) {
            return null;
        }
        const censor = Boolean(item.nsfw);
        const frame = document.createElement("div");
        frame.className = "thumb-frame";
        const image = document.createElement("img");
        image.className = "thumb";
        image.alt = "";
        image.dataset.nsfw = censor ? "true" : "false";
        const reveal = revealKey(item.id);
        const shown = censor && revealedIds.has(reveal);
        if (censor && nsfwBlurInput.checked && !shown) {
            image.classList.add("is-blurred");
        }
        // Keep the openable frame even when the thumb 404s — removing it made cards unclickable.
        image.addEventListener("error", () => {
            image.removeAttribute("src");
            image.alt = "";
            frame.classList.add("is-thumb-missing");
        });
        image.src = src;
        frame.append(image);
        frame.append(cardInfoLine(item));
        if (censor) {
            const eye = document.createElement("button");
            eye.type = "button";
            eye.className = "reveal";
            eye.hidden = !nsfwBlurInput.checked;
            eye.setAttribute("aria-pressed", shown ? "true" : "false");
            eye.setAttribute("aria-label", shown ? "Blur this asset" : "Show this asset");
            eye.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" fill="none" stroke="currentColor" stroke-width="2" /><circle cx="12" cy="12" r="3" fill="currentColor" /><path class="reveal-slash" d="M4 20 L20 4" fill="none" stroke="currentColor" stroke-width="2" /></svg>';
            eye.addEventListener("click", (event) => {
                event.preventDefault();
                event.stopPropagation();
                const next = !revealedIds.has(reveal);
                if (next) {
                    revealedIds.add(reveal);
                } else {
                    revealedIds.delete(reveal);
                }
                if (activeItem && String(activeItem.id) === String(item.id)) {
                    revealed = next;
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
        const video = item.type === "video" || item.isVideo;
        const line = document.createElement("div");
        line.className = "card-info";
        const kind = document.createElement("span");
        kind.className = "card-info-kind" + (video ? " is-video" : "");
        if (item.latestModelType) {
            kind.textContent = String(item.latestModelType);
        } else {
            kind.innerHTML = video
                ? '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="6" width="18" height="12" rx="2" fill="none" stroke="currentColor" stroke-width="1.75"/><path d="M10 9.2 L15 12 L10 14.8 Z" fill="currentColor"/></svg>'
                : '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3.5" y="5" width="17" height="14" rx="2" fill="none" stroke="currentColor" stroke-width="1.75"/><circle cx="8.5" cy="9.5" r="1.4" fill="currentColor"/><path d="M4 16.5 L9 12.2 L12.2 14.6 L15.2 11.2 L20 16.5" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linejoin="round"/></svg>';
            kind.append(document.createTextNode(video ? "Video" : "Image"));
        }
        line.append(kind);
        if (item.nsfw) {
            const mark = document.createElement("span");
            mark.className = "card-info-nsfw";
            mark.textContent = "NSFW";
            line.append(mark);
        }
        return line;
    }

    async function openAsset(item, card, options) {
        const jobContext = Boolean(options && options.jobContext);
        sidebarJobContext = jobContext;
        if (!(options && options.keepReturnStack)) {
            sidebarReturnStack = [];
        }
        const ticket = ++loadTicket;
        exitEdit();
        activeItem = null;
        renderPlace(null);
        setSidebarOpen(true);
        markOpenCard(jobContext ? null : item.id);
        // Show thumbnail immediately so Add/open feels instant while detail + full Filer load.
        if (item && (item.thumbnail || item.assetUrl)) {
            presentMedia(sidebarMedia, item, { preferThumb: true });
        }
        try {
            const response = await fetch("/api/assets/" + item.id);
            if (ticket !== loadTicket) {
                return;
            }
            if (!response.ok) {
                showErrorToast("The asset could not be loaded.", { title: "Open failed" });
                return;
            }
            const detail = normalizeDetail(await response.json());
            if (ticket !== loadTicket) {
                return;
            }
            activeItem = detail;
            revealed = revealedIds.has(revealKey(detail.id));
            presentMedia(sidebarMedia, detail, { preferThumb: false });
            // Opening from top-bar search results: mirror the committed query into
            // sidebar find so the same client-side highlight/filter runs as typing there.
            if (!jobContext && appliedSearch && sidebarFind) {
                sidebarFind.value = appliedSearch;
            }
            fillPayload(detail);
            applyBlur();
            setSidebarOpen(true);
            if (jobContext) {
                // Job source: no next/previous neighbors.
                renderPlace(null);
                if (place) {
                    place.hidden = true;
                }
            } else {
                await loadPlace();
            }
        } catch (error) {
            if (ticket !== loadTicket) {
                return;
            }
            showErrorToast("The asset could not be loaded.", { title: "Open failed" });
        }
    }

    function presentMedia(container, item, options) {
        container.replaceChildren();
        delete container.dataset.placeholder;
        const preferThumb = Boolean(options && options.preferThumb);
        const url = preferThumb
            ? (item.thumbnail || item.assetUrl || "")
            : (item.assetUrl || item.thumbnail || "");
        if (!url) {
            return;
        }
        // Thumb-first open always uses an <img> (including video posters) so the
        // sidebar paints before the full asset/video is fetched from Filer.
        if (!preferThumb && (item.type === "video" || item.isVideo)) {
            const video = document.createElement("video");
            video.controls = true;
            video.playsInline = true;
            video.src = url;
            if (item.thumbnail) {
                video.poster = item.thumbnail;
            }
            container.append(video);
            return;
        }
        const image = document.createElement("img");
        image.alt = item.fileName || "Saved image";
        image.src = url;
        if (!preferThumb) {
            image.addEventListener("click", () => openLightbox(url, image.alt));
        }
        container.append(image);
    }

    function clearSidebarPayloadPanels() {
        if (sidebarPanelMetadata) {
            sidebarPanelMetadata.replaceChildren();
        }
        if (sidebarPanelWorkflow) {
            sidebarPanelWorkflow.replaceChildren();
        }
        if (sidebarPanelLinks) {
            sidebarPanelLinks.replaceChildren();
        }
    }

    function setSidebarPayloadTab(tabId) {
        const selected = tabId === "workflow" || tabId === "links" ? tabId : "metadata";
        sidebarActiveTab = selected;
        const index = selected === "workflow" ? 1 : selected === "links" ? 2 : 0;
        if (sidebarPayloadTabs) {
            // Tab chrome stays hidden in Edit; only update selection index.
            sidebarPayloadTabs.hidden = editing || sidebar.hidden;
            sidebarPayloadTabs.dataset.index = String(index);
        }
        if (sidebarPayload) {
            sidebarPayload.dataset.activeTab = selected;
        }
        for (const button of sidebarTabButtons) {
            const on = (button.dataset.sidebarTab || "") === selected;
            button.classList.toggle("is-selected", on);
            button.setAttribute("aria-selected", on ? "true" : "false");
            const tab = button.closest(".mode-tab");
            if (tab) {
                tab.classList.toggle("is-selected", on);
            }
        }
        if (sidebarPanelMetadata) {
            sidebarPanelMetadata.hidden = selected !== "metadata";
        }
        if (sidebarPanelWorkflow) {
            sidebarPanelWorkflow.hidden = selected !== "workflow";
        }
        if (sidebarPanelLinks) {
            sidebarPanelLinks.hidden = selected !== "links";
        }
        if (selected === "workflow") {
            expandSidebarWorkflowNodes();
        }
        if (sidebarFind && sidebarPayload) {
            applyPromptSearch(sidebarPayload, sidebarFind.value, sidebarFind);
        }
    }

    function expandSidebarWorkflowNodes() {
        const host = sidebarPanelWorkflow || sidebarPayload;
        if (!host) {
            return;
        }
        for (const detail of host.querySelectorAll("dd.recipe-comfy")) {
            if (typeof detail.setComfyExpanded === "function") {
                detail.setComfyExpanded(true, false);
            } else {
                detail.classList.remove("is-collapsed");
                const toggle = detail.previousElementSibling
                    && detail.previousElementSibling.querySelector(".section-toggle");
                if (toggle) {
                    toggle.setAttribute("aria-expanded", "true");
                    toggle.setAttribute("aria-label", "Collapse ComfyUI nodes");
                }
            }
        }
    }

    function isWorkflowSourcedJob(job) {
        return Number(job && (job.sourceWorkflowId || job.SourceWorkflowId)) > 0;
    }

    function fillPayload(item) {
        clearSidebarPayloadPanels();
        const fullName = item.fileName || "Asset";
        showSidebarTitle(fullName);
        showSidebarTags(item);
        const metaHost = sidebarPanelMetadata || sidebarPayload;
        const workflowHost = sidebarPanelWorkflow || sidebarPayload;
        const linksHost = sidebarPanelLinks || sidebarPayload;
        addFullNameField(metaHost, fullName);
        addPromptField(metaHost, "Comment", item.comment || "", true);
        const fileRows = [
            { label: "Width", value: formatDimension(item.width) },
            { label: "Height", value: formatDimension(item.height) },
            { label: "Size", value: formatSize(item.size) },
            { label: "NSFW", value: item.nsfw ? "Yes" : "No" },
            { label: "Megapixels", value: formatMeasure(item.megapixels) },
            { label: "FileType", value: item.fileType || "Unknown" },
            { label: "MIME", value: item.mimeType || "Unknown" }
        ];
        if (item.type === "video") {
            fileRows.push(
                { label: "Duration", value: formatMeasure(item.duration) },
                { label: "Frame rate", value: formatMeasure(item.frameRate) }
            );
        }
        if (item.uploadDate) {
            fileRows.push({ label: "Uploaded", value: formatUploadDate(item.uploadDate) });
        }
        addNode(metaHost, item.type === "video" ? "Video" : "Image", "recipe-file", fileRows);
        addNodes(workflowHost, item.nodes || []);
        if (!(item.nodes || []).length) {
            const empty = document.createElement("p");
            empty.className = "settings-hint";
            empty.textContent = "No workflow nodes on this asset.";
            workflowHost.append(empty);
        }
        // Links come from the linked Cloud job (Job + optional Workflow) plus Used models.
        // Save-from-asset is fire-and-forget — no workflow↔asset backlink.
        void refreshSidebarJobSection(item && item.id);
        void refreshSidebarUsedModels(item);
        setSidebarPayloadTab(sidebarActiveTab || "metadata");
        applyPromptSearch(sidebarPayload, sidebarFind.value, sidebarFind);
    }

    function addFullNameField(list, fileName) {
        const name = String(fileName || "").trim();
        if (!name) {
            return;
        }
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-file";
        term.dataset.searchText = "Filename";
        term.textContent = "Filename";
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-file sidebar-fullname";
        detail.dataset.searchText = name;
        detail.textContent = name;
        list.append(term, detail);
    }

    function showSidebarTitle(text) {
        sidebarTitle.textContent = text || "";
        sidebarTitle.dataset.searchText = text || "";
        sidebarTitle.hidden = !text;
        sidebarTitle.classList.remove("is-model");
        sidebarTitle.classList.add("is-asset");
        sidebarHead.classList.remove("is-model");
        sidebarHead.classList.add("is-asset");
        const top = sidebarHead.closest(".sidebar-top");
        if (top) {
            top.classList.remove("is-model");
            top.classList.add("is-asset");
        }
    }

    function showSidebarModelTitle(text) {
        sidebarTitle.textContent = text || "";
        sidebarTitle.dataset.searchText = text || "";
        sidebarTitle.hidden = !text;
        sidebarTitle.classList.remove("is-asset");
        sidebarTitle.classList.add("is-model");
        sidebarHead.classList.remove("is-asset");
        sidebarHead.classList.add("is-model");
        const top = sidebarHead.closest(".sidebar-top");
        if (top) {
            top.classList.remove("is-asset");
            top.classList.add("is-model");
        }
    }

    function clearSidebarTitle() {
        sidebarTitle.textContent = "";
        delete sidebarTitle.dataset.searchText;
        sidebarTitle.hidden = true;
        sidebarTitle.classList.remove("is-asset", "is-model");
        sidebarHead.classList.remove("is-asset", "is-model");
        const top = sidebarHead.closest(".sidebar-top");
        if (top) {
            top.classList.remove("is-asset", "is-model");
        }
        sidebarTags.replaceChildren();
        if (sidebar) {
            delete sidebar.dataset.sidebarSearchMode;
        }
        if (sidebarFind) {
            sidebarFind.placeholder = "Search...";
            sidebarFind.setAttribute("aria-label", "Search");
        }
        sidebarLinkedJobTicket += 1;
        sidebarUsedModelsTicket += 1;
        sidebarLinkedJobId = 0;
        sidebarLinkedWorkflowId = 0;
        removeSidebarJobSection();
        removeSidebarWorkflowLinkSection();
        removeSidebarUsedModelsSection();
    }

    function showSidebarTags(item) {
        fillTagRow(sidebarTags, assetTagEntries(item));
        requestAnimationFrame(() => layoutTagRows(sidebar));
    }

    function fillTagRow(row, entries, actionable) {
        if (!row) {
            return;
        }
        const clickable = actionable !== false;
        row.classList.add("tags", "is-fit");
        row._entries = (entries || []).slice();
        row.replaceChildren();
        for (const entry of row._entries) {
            row.append(createTag(entry, clickable));
        }
        const more = document.createElement("button");
        more.type = "button";
        more.className = "tag tag-more";
        more.textContent = "More";
        more.hidden = true;
        more.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            openTagList(row._entries || []);
        });
        row.append(more);
        layoutTagRow(row);
    }

    function assetTagEntries(item) {
        const entries = [];
        if (item.type === "video" || item.isVideo) {
            entries.push({ text: "Video", kind: "video" });
        } else {
            entries.push({ text: "Image", kind: "image" });
        }
        if (item.nsfw) {
            entries.push({ text: "NSFW", kind: "nsfw" });
        }
        if ((item.nodes || []).length > 0) {
            entries.push({ text: "ComfyUI", kind: "comfy" });
        }
        for (const tag of item.tags || []) {
            const name = String(tag && tag.name || "").trim();
            if (!name) {
                continue;
            }
            entries.push({ text: name, kind: "custom", color: tag.color || "", id: tag.id });
        }
        return entries;
    }

    function createTag(entry, actionable) {
        const bubble = actionable ? document.createElement("button") : document.createElement("span");
        if (actionable) {
            bubble.type = "button";
            bubble.addEventListener("click", (event) => {
                event.preventDefault();
                event.stopPropagation();
                activateSidebarTag(entry);
            });
        }
        if (entry.color) {
            bubble.style.setProperty("--tag-color", entry.color);
        }
        bubble.className = "tag tag-" + (entry.kind || "base");
        bubble.dataset.searchText = String(entry.text || "");
        bubble.textContent = entry.text;
        return bubble;
    }

    function activateSidebarTag(entry) {
        closeTagList();
        if (!closeSidebar()) {
            return;
        }
        if (entry.kind === "image" || entry.kind === "video") {
            typeInput.value = entry.kind;
            filterPanel.hidden = false;
            filtersToggle.setAttribute("aria-expanded", "true");
            assetPage = 1;
            refreshActiveLibrary();
            return;
        }
        if (entry.kind === "custom" && entry.id) {
            tagFilter.value = String(entry.id);
            filterPanel.hidden = false;
            filtersToggle.setAttribute("aria-expanded", "true");
            assetPage = 1;
            refreshActiveLibrary();
            return;
        }
        if (entry.kind === "nsfw") {
            // No dedicated NSFW-only filter; leave blur/hide controls as the UX for NSFW.
            return;
        }
        if (entry.kind === "comfy") {
            searchInput.value = "ComfyUI";
            commitSearch();
        }
    }

    function addNodes(list, nodes) {
        const visible = Array.isArray(nodes) ? nodes : [];
        if (!visible.length) {
            return;
        }
        // One outer ComfyUI section (collapsed by default); each node is a subsection.
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-comfy";
        term.dataset.searchText = "ComfyUI Nodes";
        const toggle = document.createElement("button");
        toggle.type = "button";
        toggle.className = "section-toggle";
        toggle.setAttribute("aria-expanded", "false");
        toggle.setAttribute("aria-label", "Expand ComfyUI nodes");
        toggle.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 10 L12 14 L16 10" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></svg>';
        const name = document.createElement("span");
        name.textContent = "ComfyUI Nodes";
        const count = document.createElement("span");
        count.className = "section-count";
        count.textContent = String(visible.length);
        term.append(toggle, name, count);

        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-comfy is-collapsed";
        detail.comfyUserExpanded = false;
        const body = document.createElement("div");
        body.className = "comfy-nodes-body";

        for (const node of visible) {
            body.append(buildComfyNodeSubsection(node));
        }

        detail.append(body);
        const setExpanded = (expanded, fromUser) => {
            detail.classList.toggle("is-collapsed", !expanded);
            toggle.setAttribute("aria-expanded", expanded ? "true" : "false");
            toggle.setAttribute("aria-label", expanded ? "Collapse ComfyUI nodes" : "Expand ComfyUI nodes");
            if (fromUser) {
                detail.comfyUserExpanded = expanded;
            }
        };
        detail.setComfyExpanded = setExpanded;
        toggle.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            setExpanded(detail.classList.contains("is-collapsed"), true);
        });
        term.addEventListener("click", (event) => {
            if (event.target.closest("button")) {
                return;
            }
            setExpanded(detail.classList.contains("is-collapsed"), true);
        });
        list.append(term, detail);
    }

    function buildComfyNodeSubsection(node) {
        const title = node.title || node.classType || node.comfyUIId || "Node";
        const classType = String(node.classType || "").trim();
        const section = typeof Controls.createNodeCard === "function"
            ? Controls.createNodeCard({
                variant: "default",
                title: title,
                classType: classType,
                searchText: String(title || ""),
                showClassType: false
            })
            : (() => {
                const el = document.createElement("section");
                el.className = "comfy-node node-edit-card";
                const heading = document.createElement("h4");
                heading.className = "comfy-node-title";
                const titleText = document.createElement("span");
                titleText.className = "comfy-node-title-text";
                titleText.dataset.searchText = String(title || "");
                titleText.textContent = title;
                heading.append(titleText);
                const gridFallback = document.createElement("ul");
                gridFallback.className = "recipe-grid";
                el.append(heading, gridFallback);
                el._grid = gridFallback;
                return el;
            })();
        const grid = section._grid || section.querySelector(".recipe-grid");

        const rows = [];
        if (node.comfyUIId != null && node.comfyUIId !== "") {
            rows.push({ label: "id", value: node.comfyUIId });
        }
        if (classType) {
            rows.push({ label: "class_type", value: classType });
        }
        const inputs = normalizeNodeInputs(node.inputs);
        if (inputs && typeof inputs === "object" && !Array.isArray(inputs)) {
            for (const [key, value] of Object.entries(inputs)) {
                rows.push({ label: key, value: value });
            }
        } else if (inputs != null && inputs !== "") {
            rows.push({ label: "inputs", value: inputs });
        }

        for (const row of rows) {
            if (row.value == null && row.value !== 0) {
                continue;
            }
            grid.append(buildNodeInputRow(row.label, row.value));
        }
        section.dataset.searchText = [
            title,
            node.comfyUIId || "",
            classType,
            searchTextFromValue(inputs)
        ].join(" ");
        return section;
    }

    function buildNodeInputRow(label, value) {
        const item = document.createElement("li");
        const structured = value !== null && typeof value === "object";
        if (structured || (typeof value === "string" && (value.length > 80 || value.includes("\n")))) {
            item.classList.add("is-multiline");
        }
        if (structured) {
            item.classList.add("is-structured");
        }
        const key = document.createElement("span");
        key.className = "recipe-key";
        key.dataset.searchText = String(label || "");
        key.textContent = label;
        const host = document.createElement("div");
        host.className = "recipe-value-host";
        host.dataset.searchText = searchTextFromValue(value);
        appendStructuredValue(host, value);
        item.dataset.searchText = (key.dataset.searchText + " " + host.dataset.searchText).trim();
        item.append(key, host);
        return item;
    }

    function isHttpUrlValue(value) {
        if (typeof value !== "string") {
            return false;
        }
        return /^https?:\/\/\S+$/i.test(value.trim());
    }

    function appendRecipeValueChip(host, value, className) {
        const text = String(value);
        const trimmed = text.trim();
        if (isHttpUrlValue(trimmed)) {
            const link = document.createElement("a");
            link.className = ["recipe-value", "download-link", className || ""].filter(Boolean).join(" ");
            link.href = trimmed;
            link.target = "_blank";
            link.rel = "noopener noreferrer";
            link.dataset.searchText = text;
            link.textContent = text;
            host.append(link);
            return;
        }
        const chip = document.createElement("span");
        chip.className = ["recipe-value", className || ""].filter(Boolean).join(" ");
        chip.dataset.searchText = text;
        chip.textContent = text;
        host.append(chip);
    }

    function appendStructuredValue(host, value) {
        if (value == null) {
            return;
        }
        if (Array.isArray(value)) {
            const list = document.createElement("div");
            list.className = "node-array";
            value.forEach((entry, index) => {
                if (entry !== null && typeof entry === "object") {
                    const nest = document.createElement("div");
                    nest.className = "node-nested";
                    const idx = document.createElement("span");
                    idx.className = "recipe-key";
                    idx.textContent = String(index);
                    nest.append(idx);
                    appendStructuredValue(nest, entry);
                    list.append(nest);
                } else {
                    appendRecipeValueChip(list, entry, "node-array-item");
                }
            });
            host.append(list);
            return;
        }
        if (typeof value === "object") {
            const nest = document.createElement("ul");
            nest.className = "recipe-grid node-object";
            for (const [key, entry] of Object.entries(value)) {
                nest.append(buildNodeInputRow(key, entry));
            }
            host.append(nest);
            return;
        }
        appendRecipeValueChip(host, value);
    }

    function searchTextFromValue(value) {
        if (value == null) {
            return "";
        }
        if (typeof value === "string" || typeof value === "number" || typeof value === "boolean") {
            return String(value);
        }
        try {
            return JSON.stringify(value);
        } catch (error) {
            return String(value);
        }
    }

    function normalizeNodeInputs(inputs) {
        if (inputs == null || inputs === "") {
            return null;
        }
        if (typeof inputs === "string") {
            try {
                return JSON.parse(inputs);
            } catch (error) {
                return inputs;
            }
        }
        // Tolerate accidental JsonDocument-style wrappers if ever present.
        if (typeof inputs === "object" && inputs.root && typeof inputs.root === "object") {
            return inputs.root;
        }
        return inputs;
    }

    function addNode(list, title, tone, rows) {
        const term = document.createElement("dt");
        term.className = "recipe-heading " + tone;
        term.dataset.searchText = String(title || "");
        term.textContent = title;
        const detail = document.createElement("dd");
        detail.className = "recipe-card " + tone;
        const grid = document.createElement("ul");
        grid.className = "recipe-grid";
        for (const row of rows) {
            if (!row.value && row.value !== 0) {
                continue;
            }
            grid.append(buildNodeInputRow(row.label, row.value));
        }
        if (!grid.children.length) {
            return;
        }
        detail.append(grid);
        list.append(term, detail);
    }

    function addPromptField(list, label, value, collapsible) {
        if (!value) {
            return;
        }
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-prompt";
        term.dataset.searchText = String(label || "");
        const name = document.createElement("span");
        name.textContent = label;
        term.append(name, copyButton(value));
        const detail = document.createElement("dd");
        detail.className = "prompt-field recipe-card recipe-prompt";
        detail.promptValue = value;
        detail.promptQuery = "";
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
        writePrompt(detail.promptText, full ? value : preview, full ? query : "");
        const button = detail.promptButton;
        if (!button) {
            return;
        }
        button.textContent = full ? "Collapse" : "Expand";
        button.setAttribute("aria-expanded", full ? "true" : "false");
    }

    function writePrompt(target, value, query) {
        writeHighlightedText(target, value, query);
    }

    function writeHighlightedText(target, value, query) {
        target.replaceChildren();
        const source = String(value || "");
        const needle = String(query || "").trim().toLowerCase();
        if (!needle) {
            target.textContent = source;
            return 0;
        }
        const lower = source.toLowerCase();
        let index = 0;
        let hits = 0;
        while (index < source.length) {
            const hit = lower.indexOf(needle, index);
            if (hit === -1) {
                target.append(document.createTextNode(source.slice(index)));
                break;
            }
            if (hit > index) {
                target.append(document.createTextNode(source.slice(index, hit)));
            }
            const mark = document.createElement("mark");
            mark.className = "prompt-hit";
            mark.textContent = source.slice(hit, hit + needle.length);
            target.append(mark);
            hits += 1;
            index = hit + needle.length;
        }
        return hits;
    }

    function restoreModelDescriptionHtml(root) {
        if (!root) {
            return;
        }
        if (root.dataset.searchHtml != null) {
            root.innerHTML = root.dataset.searchHtml;
            return;
        }
        let mark;
        while ((mark = root.querySelector("mark.prompt-hit"))) {
            mark.replaceWith(document.createTextNode(mark.textContent || ""));
        }
        root.normalize();
    }

    /**
     * Highlight needle matches inside sanitized HTML by wrapping text-node
     * slices in <mark class="prompt-hit">. Restores from dataset.searchHtml first.
     */
    function highlightHtmlTextNodes(root, query) {
        if (!root) {
            return 0;
        }
        restoreModelDescriptionHtml(root);
        const needle = String(query || "").trim().toLowerCase();
        if (!needle) {
            return 0;
        }
        const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
        const textNodes = [];
        let node;
        while ((node = walker.nextNode())) {
            if (node.parentElement && node.parentElement.closest("mark.prompt-hit")) {
                continue;
            }
            textNodes.push(node);
        }
        let hits = 0;
        for (const textNode of textNodes) {
            const source = String(textNode.nodeValue || "");
            if (!source) {
                continue;
            }
            const lower = source.toLowerCase();
            if (lower.indexOf(needle) === -1) {
                continue;
            }
            const frag = document.createDocumentFragment();
            let index = 0;
            while (index < source.length) {
                const hit = lower.indexOf(needle, index);
                if (hit === -1) {
                    frag.append(document.createTextNode(source.slice(index)));
                    break;
                }
                if (hit > index) {
                    frag.append(document.createTextNode(source.slice(index, hit)));
                }
                const mark = document.createElement("mark");
                mark.className = "prompt-hit";
                mark.textContent = source.slice(hit, hit + needle.length);
                frag.append(mark);
                hits += 1;
                index = hit + needle.length;
            }
            textNode.parentNode.replaceChild(frag, textNode);
        }
        return hits;
    }

    function countNeedleHits(value, needle) {
        if (!needle) {
            return 0;
        }
        const source = String(value || "").toLowerCase();
        if (!source) {
            return 0;
        }
        let hits = 0;
        let index = 0;
        while (index < source.length) {
            const hit = source.indexOf(needle, index);
            if (hit === -1) {
                break;
            }
            hits += 1;
            index = hit + needle.length;
        }
        return hits;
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

    function copyButton(value) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "copy-prompt";
        button.setAttribute("aria-label", "Copy");
        button.innerHTML = [
            '<svg class="icon-copy" viewBox="0 0 24 24" aria-hidden="true">',
            '<rect x="8" y="8" width="11" height="13" rx="2" fill="none" stroke="currentColor" stroke-width="1.75"/>',
            '<path d="M6 16 H5 a2 2 0 0 1 -2 -2 V5 a2 2 0 0 1 2 -2 h9 a2 2 0 0 1 2 2 v1" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round"/>',
            "</svg>",
            '<svg class="icon-check" viewBox="0 0 24 24" aria-hidden="true" hidden>',
            '<path d="M5 12.5 L10 17.5 L19 7.5" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"/>',
            "</svg>",
            '<span class="copy-state"></span>'
        ].join("");
        const iconCopy = button.querySelector(".icon-copy");
        const iconCheck = button.querySelector(".icon-check");
        const state = button.querySelector(".copy-state");
        let resetTimer = 0;
        const reset = () => {
            button.classList.remove("is-copied", "is-failed", "is-pressed");
            iconCopy.removeAttribute("hidden");
            iconCheck.setAttribute("hidden", "");
            state.textContent = "";
            button.setAttribute("aria-label", "Copy");
        };
        button.addEventListener("click", async (event) => {
            event.preventDefault();
            event.stopPropagation();
            button.classList.add("is-pressed");
            if (resetTimer) {
                window.clearTimeout(resetTimer);
            }
            try {
                await navigator.clipboard.writeText(String(value ?? ""));
                button.classList.remove("is-failed");
                button.classList.add("is-copied");
                iconCopy.setAttribute("hidden", "");
                iconCheck.removeAttribute("hidden");
                state.textContent = "Copied";
                button.setAttribute("aria-label", "Copied");
            } catch (error) {
                button.classList.remove("is-copied");
                button.classList.add("is-failed");
                iconCopy.setAttribute("hidden", "");
                iconCheck.setAttribute("hidden", "");
                state.textContent = "Failed";
                button.setAttribute("aria-label", "Copy failed");
            }
            resetTimer = window.setTimeout(reset, 1400);
        });
        return button;
    }

    function isModelVersionSidebarSearch() {
        return Boolean(sidebar && sidebar.dataset.sidebarSearchMode === "model-version");
    }

    function applyPromptSearch(list, query, input) {
        // Client-side only: filter/highlight sidebar detail (no server round-trip).
        // Models mode: only the selected version’s fields / payload / files.
        const needle = String(query || "").trim().toLowerCase();
        let hits = 0;

        if (isModelVersionSidebarSearch()) {
            hits = applyModelVersionSidebarSearch(list, needle);
            markSearch(input, !needle || hits > 0);
            showFindCount(input, hits);
            return;
        }

        // Asset mode: title/tags + every Metadata / Workflow / Links panel field.
        applySidebarTitleSearch(needle);
        applySidebarTagsSearch(needle);
        applySidebarPayloadSearch(list, needle);

        if (!needle) {
            // Empty query must leave no leftover first-letter / prior-match marks.
            clearSidebarSearchHighlights(list);
            markSearch(input, true);
            showFindCount(input, 0);
            return;
        }

        // Badge = visible field highlights across all tabs (ignore inactive-tab panel[hidden]).
        hits = countVisiblePromptHits(
            [sidebarTitle, sidebarTags, list],
            { ignorePanelHidden: true }
        );
        markSearch(input, hits > 0);
        showFindCount(input, hits);
    }

    function listSidebarRecipeHeadings(list) {
        if (!list) {
            return [];
        }
        // Models/Assets put sections inside .sidebar-payload-panel <dl>s, not as
        // direct children of #sidebar-payload — :scope > alone misses every field.
        const direct = Array.from(list.querySelectorAll(":scope > dt.recipe-heading"));
        if (direct.length) {
            return direct;
        }
        // Walk every tab panel (Metadata / Workflow / Links), not just Metadata.
        return Array.from(list.querySelectorAll(
            ":scope > .sidebar-payload-panel > dt.recipe-heading"
        ));
    }

    function isSearchHitNodeVisible(el, options) {
        const ignorePanelHidden = Boolean(options && options.ignorePanelHidden);
        let node = el;
        while (node && node.nodeType === 1) {
            // Inactive asset tabs keep panels [hidden]; matches there still count.
            if (ignorePanelHidden
                && node.classList
                && node.classList.contains("sidebar-payload-panel")) {
                node = node.parentElement;
                continue;
            }
            if (node.hidden || node.hasAttribute("hidden")) {
                return false;
            }
            node = node.parentElement;
        }
        return Boolean(el);
    }

    function countVisiblePromptHits(roots, options) {
        let hits = 0;
        for (const root of roots) {
            if (!root) {
                continue;
            }
            for (const mark of root.querySelectorAll("mark.prompt-hit")) {
                if (isSearchHitNodeVisible(mark, options)) {
                    hits += 1;
                }
            }
        }
        return hits;
    }

    function applyModelVersionSidebarSearch(list, needle) {
        // Title/tags stay visible; every recipe section filters fields and may hide.
        if (sidebarTitle && sidebarTitle.dataset.searchText != null) {
            sidebarTitle.textContent = String(sidebarTitle.dataset.searchText || "");
        }
        if (sidebarTags) {
            for (const tag of sidebarTags.querySelectorAll(".tag:not(.tag-more)")) {
                const raw = String(tag.dataset.searchText || tag.textContent || "");
                tag.dataset.searchText = raw;
                writeHighlightedText(tag, raw, "");
                tag.hidden = false;
            }
            layoutTagRow(sidebarTags);
        }

        const headings = listSidebarRecipeHeadings(list);
        for (const heading of headings) {
            const detail = heading.nextElementSibling;
            if (!detail || detail.tagName !== "DD") {
                continue;
            }
            const sectionHits = applyModelVersionSectionSearch(heading, detail, needle);
            if (!needle) {
                heading.hidden = false;
                detail.hidden = false;
                continue;
            }
            const htmlSection = detail.classList.contains("model-description-html");
            if (htmlSection) {
                // Visible HTML marks only — not payload corpus.
                const show = sectionHits > 0;
                heading.hidden = !show;
                detail.hidden = !show;
                continue;
            }
            const visibleFields = Array.from(
                detail.querySelectorAll(":scope > .recipe-grid > li")
            ).filter((row) => !row.hidden);
            // Hide sections with no matching fields.
            const show = visibleFields.length > 0;
            heading.hidden = !show;
            detail.hidden = !show;
        }

        if (!needle && list) {
            clearSidebarSearchHighlights(list);
            if (sidebarVersionDetail) {
                clearSidebarSearchHighlights(sidebarVersionDetail);
            }
            return 0;
        }

        // Badge = visible highlighted matches only (after field/section filtering).
        return countVisiblePromptHits([list, sidebarVersionDetail]);
    }

    function applyModelVersionSectionSearch(heading, detail, needle) {
        // Paint heading for context, but badge counts visible marks after filter.
        paintHeadingSearch(heading, headingSearchText(heading), needle || "");

        if (detail.classList.contains("model-description-html")) {
            return highlightHtmlTextNodes(detail, needle);
        }

        // parentHits=0 so each field hides independently across every section.
        return applyRecipeGridSearch(detail, needle, 0);
    }

    function clearSidebarSearchHighlights(list) {
        const roots = [sidebarTitle, sidebarTags, list].filter(Boolean);
        for (const root of roots) {
            for (const htmlHost of root.querySelectorAll(".model-description-html")) {
                restoreModelDescriptionHtml(htmlHost);
            }
            let mark;
            while ((mark = root.querySelector("mark.prompt-hit"))) {
                const parent = mark.parentElement;
                if (parent && parent.classList.contains("model-description-html")) {
                    restoreModelDescriptionHtml(parent);
                    continue;
                }
                if (parent && parent.dataset.searchText != null && !parent.classList.contains("model-description-html")) {
                    parent.textContent = parent.dataset.searchText;
                    continue;
                }
                mark.replaceWith(document.createTextNode(mark.textContent || ""));
            }
            root.normalize();
        }
    }

    function applySidebarTitleSearch(needle) {
        if (!sidebarTitle || sidebarTitle.hidden) {
            return 0;
        }
        const raw = String(sidebarTitle.dataset.searchText || "");
        if (!needle) {
            sidebarTitle.textContent = raw;
            sidebarTitle.hidden = !raw;
            return 0;
        }
        const count = countNeedleHits(raw, needle);
        writeHighlightedText(sidebarTitle, raw, needle);
        // Keep the title visible while searching so filename context remains.
        sidebarTitle.hidden = !raw;
        return count;
    }

    function applySidebarTagsSearch(needle) {
        if (!sidebarTags) {
            return 0;
        }
        let hits = 0;
        // Never toggle .tag-more here — layoutTagRow owns More visibility.
        for (const tag of sidebarTags.querySelectorAll(".tag:not(.tag-more)")) {
            const raw = String(tag.dataset.searchText || tag.textContent || "");
            if (!tag.dataset.searchText) {
                tag.dataset.searchText = raw;
            }
            if (!needle) {
                writeHighlightedText(tag, raw, "");
                tag.hidden = false;
                continue;
            }
            const count = countNeedleHits(raw, needle);
            if (count > 0) {
                writeHighlightedText(tag, raw, needle);
                tag.hidden = false;
                hits += count;
            } else {
                writeHighlightedText(tag, raw, "");
                tag.hidden = true;
            }
        }
        const more = sidebarTags.querySelector(".tag-more");
        if (!needle) {
            layoutTagRow(sidebarTags);
        } else if (more) {
            more.hidden = true;
        }
        return hits;
    }

    function applySidebarPayloadSearch(list, needle) {
        if (!list) {
            return;
        }
        // Filter/highlight every section in every tab panel (same field rules as Models).
        const headings = listSidebarRecipeHeadings(list);
        for (const heading of headings) {
            const detail = heading.nextElementSibling;
            if (!detail || detail.tagName !== "DD") {
                continue;
            }
            const sectionHits = applySidebarSectionSearch(heading, detail, needle);
            if (!needle) {
                heading.hidden = false;
                detail.hidden = false;
                continue;
            }
            if (detail.classList.contains("prompt-field")) {
                const show = sectionHits > 0;
                heading.hidden = !show;
                detail.hidden = !show;
                continue;
            }
            if (detail.classList.contains("recipe-comfy")) {
                const visibleNodes = Array.from(
                    detail.querySelectorAll(":scope > .comfy-nodes-body > .comfy-node")
                ).filter((node) => !node.hidden);
                const show = visibleNodes.length > 0;
                heading.hidden = !show;
                detail.hidden = !show;
                continue;
            }
            const grid = detail.querySelector(":scope > .recipe-grid");
            if (!grid) {
                // Plain text cards (Filename, Workflow link name).
                const show = sectionHits > 0;
                heading.hidden = !show;
                detail.hidden = !show;
                continue;
            }
            const visibleFields = Array.from(
                detail.querySelectorAll(":scope > .recipe-grid > li")
            ).filter((row) => !row.hidden);
            const show = visibleFields.length > 0;
            heading.hidden = !show;
            detail.hidden = !show;
        }
    }

    function applySidebarSectionSearch(heading, detail, needle) {
        // Paint heading for context; badge counts visible field marks after filter.
        paintHeadingSearch(heading, headingSearchText(heading), needle || "");

        if (detail.classList.contains("prompt-field")) {
            detail.promptQuery = needle || "";
            const value = String(detail.promptValue || "");
            const valueHits = countNeedleHits(value, needle);
            if (!needle) {
                paintPrompt(detail, false, "");
                return 0;
            }
            if (valueHits > 0) {
                paintPrompt(detail, true, needle);
                return valueHits;
            }
            paintPrompt(detail, false, "");
            return 0;
        }

        if (detail.classList.contains("recipe-comfy")) {
            // parentHits=0 so nodes/rows filter independently (Models-style).
            return applyComfySectionSearch(heading, detail, needle, 0);
        }

        // Plain text cards (Filename, Workflow link) have searchText but no grid.
        const grid = detail.querySelector(":scope > .recipe-grid");
        if (!grid) {
            const raw = String(detail.dataset.searchText || detail.textContent || "");
            if (!detail.dataset.searchText) {
                detail.dataset.searchText = raw;
            }
            if (!needle) {
                writeHighlightedText(detail, raw, "");
                return 0;
            }
            const valueHits = countNeedleHits(raw, needle);
            writeHighlightedText(detail, raw, valueHits > 0 ? needle : "");
            return valueHits;
        }

        // parentHits=0 so each field hides independently across every section.
        return applyRecipeGridSearch(detail, needle, 0);
    }

    function applyComfySectionSearch(heading, detail, needle, headingHits) {
        let hits = 0;
        const nodes = Array.from(detail.querySelectorAll(":scope > .comfy-nodes-body > .comfy-node"));
        let matchedNodes = 0;
        for (const node of nodes) {
            const title = node.querySelector(".comfy-node-title-text")
                || node.querySelector(".comfy-node-title");
            const titleRaw = title ? String(title.dataset.searchText || title.textContent || "") : "";
            if (title && !title.dataset.searchText) {
                title.dataset.searchText = titleRaw;
            }
            const titleHits = countNeedleHits(titleRaw, needle);
            if (title) {
                writeHighlightedText(title, titleRaw, needle || "");
            }
            const rowHits = applyRecipeGridSearch(node, needle, titleHits + headingHits);
            const nodeHits = titleHits + rowHits;
            if (!needle) {
                node.hidden = false;
            } else if (headingHits > 0 || nodeHits > 0) {
                node.hidden = false;
                matchedNodes += 1;
                hits += nodeHits;
            } else {
                node.hidden = true;
            }
        }
        if (!needle) {
            if (typeof detail.setComfyExpanded === "function") {
                detail.setComfyExpanded(Boolean(detail.comfyUserExpanded), false);
            }
        } else if (headingHits > 0 || matchedNodes > 0) {
            if (typeof detail.setComfyExpanded === "function") {
                detail.setComfyExpanded(true, false);
            }
        }
        return hits;
    }

    function applyRecipeGridSearch(root, needle, parentHits) {
        let hits = 0;
        const targets = Array.from(root.querySelectorAll(".recipe-grid > li")).filter((row) => {
            return !row.parentElement.classList.contains("node-object");
        });
        for (const row of targets) {
            const key = row.querySelector(":scope > .recipe-key");
            const host = row.querySelector(":scope > .recipe-value-host");
            const plain = row.querySelector(":scope > .recipe-value");
            const keyRaw = key ? String(key.dataset.searchText || key.textContent || "") : "";
            const valueRaw = host
                ? String(host.dataset.searchText || "")
                : plain
                    ? String(plain.dataset.searchText || plain.textContent || "")
                    : "";
            if (key && !key.dataset.searchText) {
                key.dataset.searchText = keyRaw;
            }
            if (plain && !plain.dataset.searchText) {
                plain.dataset.searchText = valueRaw;
            }
            const keyHits = countNeedleHits(keyRaw, needle);
            const valueHits = countNeedleHits(valueRaw, needle);
            const rowHits = keyHits + valueHits;
            if (key) {
                writeHighlightedText(key, keyRaw, needle && (rowHits > 0 || parentHits > 0) ? needle : "");
            }
            if (plain && !host) {
                writeHighlightedText(plain, valueRaw, needle && (rowHits > 0 || parentHits > 0) ? needle : "");
            } else if (host) {
                // Always repaint host chips so clearing the query removes prior marks.
                if (needle && (rowHits > 0 || parentHits > 0)) {
                    highlightStructuredHost(host, needle);
                } else {
                    clearStructuredHostHighlights(host);
                }
            }
            if (!needle) {
                row.hidden = false;
            } else if (parentHits > 0 || rowHits > 0) {
                row.hidden = false;
                hits += rowHits;
            } else {
                row.hidden = true;
            }
        }
        return hits;
    }

    function chipSearchText(chip) {
        const stored = chip.dataset.searchText;
        if (stored != null && stored !== "") {
            return stored;
        }
        // Fall back without mark wrappers if searchText was never stamped.
        const raw = String(chip.textContent || "");
        chip.dataset.searchText = raw;
        return raw;
    }

    function highlightStructuredHost(host, needle) {
        for (const chip of host.querySelectorAll(".recipe-value")) {
            const raw = chipSearchText(chip);
            writeHighlightedText(chip, raw, countNeedleHits(raw, needle) > 0 ? needle : "");
        }
    }

    function clearStructuredHostHighlights(host) {
        for (const chip of host.querySelectorAll(".recipe-value")) {
            writeHighlightedText(chip, chipSearchText(chip), "");
        }
        // Nested object keys may have been painted by an earlier search pass.
        for (const key of host.querySelectorAll(".recipe-key")) {
            const raw = String(key.dataset.searchText || "");
            if (raw || key.querySelector("mark.prompt-hit")) {
                writeHighlightedText(key, raw || String(key.textContent || ""), "");
            }
        }
    }

    function headingSearchText(heading) {
        if (heading.dataset.searchText != null) {
            return heading.dataset.searchText;
        }
        const skip = heading.querySelector(
            ".copy-prompt, .copy-action, .section-toggle, .section-count, .section-action-pill"
        );
        const parts = [];
        for (const node of heading.childNodes) {
            if (skip && (node === skip || (node.nodeType === 1 && (node === skip || node.contains?.(skip) || skip.contains?.(node))))) {
                continue;
            }
            if (node.nodeType === 1 && node.matches?.(
                ".section-toggle, .section-count, .copy-prompt, .copy-action, .section-action-pill"
            )) {
                continue;
            }
            parts.push(node.textContent || "");
        }
        const raw = parts.join("").trim() || String(heading.dataset.searchText || "").trim();
        heading.dataset.searchText = raw;
        return raw;
    }

    function paintHeadingSearch(heading, raw, needle) {
        const copy = heading.querySelector(".copy-prompt, .copy-action");
        const action = heading.querySelector(".section-action-pill");
        const toggle = heading.querySelector(".section-toggle");
        const count = heading.querySelector(".section-count");
        heading.replaceChildren();
        if (toggle) {
            heading.append(toggle);
        }
        const label = document.createElement("span");
        writeHighlightedText(label, raw, needle || "");
        heading.append(label);
        if (count) {
            heading.append(count);
        }
        if (copy) {
            heading.append(copy);
        }
        if (action) {
            heading.append(action);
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
    }

    function showFindCount(input, count) {
        const line = input && input.closest(".find-line");
        const badge = line ? line.querySelector(".find-count") : null;
        if (!badge) {
            return;
        }
        const query = String(input.value || "").trim();
        if (!query || input.hidden) {
            badge.hidden = true;
            badge.textContent = "";
            return;
        }
        badge.hidden = false;
        badge.textContent = String(count);
        badge.classList.toggle("is-zero", count === 0);
    }

    function hasWorkflowMeta(item) {
        return Boolean(item && (item.hasWorkflow || item.HasWorkflow));
    }

    function hasPromptMeta(item) {
        return Boolean(item && (item.hasPrompt || item.HasPrompt));
    }

    function hasPublishableMeta(item) {
        // Publish strips any Comfy tags — Prompt alone is enough.
        return hasWorkflowMeta(item) || hasPromptMeta(item);
    }

    function hasExportableMeta(item) {
        // Export WF prefers UI Workflow then Prompt (no Scribe envelope).
        return hasWorkflowMeta(item) || hasPromptMeta(item);
    }

    function canRunOnCloud(item) {
        return Boolean(item && hasPromptMeta(item) && comfyCloudConfigured);
    }

    function canLoadToComfy(item) {
        // Any library asset can upload to Comfy v2 assets (no Prompt required).
        return Boolean(item && item.id && comfyCloudConfigured);
    }

    function setComfySidebarActions(open) {
        const editingNow = sidebar.classList.contains("is-editing");
        const showExport = Boolean(open && hasExportableMeta(activeItem));
        const showPublish = Boolean(open && hasPublishableMeta(activeItem));
        const showSaveWorkflow = Boolean(
            open && hasPromptMeta(activeItem) && activeItem && activeItem.id
        );
        const showLoad = Boolean(open && canLoadToComfy(activeItem));
        // Actions ▾ keeps items visible; unavailable ones stay grayed (disabled).
        if (exportButton) {
            exportButton.hidden = false;
            exportButton.disabled = !showExport || editingNow;
        }
        if (publishButton) {
            publishButton.hidden = false;
            publishButton.disabled = !showPublish || editingNow;
        }
        if (sidebarSaveWorkflow) {
            // Creates are allowed in unfinished Project Mode (auto-linked); finished blocks Add.
            const showSaveWf = showSaveWorkflow
                && !(isProjectModeActive() && activeProject && activeProject.isFinished);
            sidebarSaveWorkflow.hidden = !showSaveWf;
            sidebarSaveWorkflow.disabled = !showSaveWf || editingNow;
        }
        if (sidebarAddToProject) {
            // Already scoped in Project Mode — no manual "Add to Project".
            const showAddProject = Boolean(
                open
                && activeItem
                && activeItem.id
                && !isProjectModeActive()
            );
            sidebarAddToProject.hidden = !showAddProject;
            sidebarAddToProject.disabled = !showAddProject || editingNow;
        }
        if (cloudLoadButton) {
            cloudLoadButton.hidden = false;
            cloudLoadButton.disabled = !showLoad || cloudLoadBusy || editingNow;
        }
        if (sidebarActionsToggle) {
            sidebarActionsToggle.hidden = !open;
            sidebarActionsToggle.disabled = !open;
            if (!open) {
                closeSidebarActions();
            }
        }
        if (cloudRunButton) {
            // Primary CTA stays outside the menu.
            cloudRunButton.hidden = !(open && canRunOnCloud(activeItem));
            cloudRunButton.disabled = cloudRunBusy
                || cloudWizardLoading
                || editingNow;
        }
        if (sidebarPayloadTabs) {
            // Hide Metadata|Workflow|Links while editing or closed.
            sidebarPayloadTabs.hidden = !(open && !editingNow);
        }
    }

    function setSidebarOpen(open) {
        sidebar.hidden = !open;
        scrim.hidden = !open;
        libraryMenu.hidden = open;
        if (place) {
            // Models has no neighbor strip / pagination chrome.
            place.hidden = !open || sidebarJobContext || dashboardMode === "models";
        }
        if (!open) {
            closeSidebarActions();
        }
        setComfySidebarActions(open);
        if (!open) {
            setToolEditing(false);
            placeTicket += 1;
            placeBody = null;
            renderPlace(null);
        }
    }

    function setToolEditing(on) {
        sidebar.classList.toggle("is-editing", on);
        for (const el of sidebar.querySelectorAll(".view-action")) {
            el.hidden = on;
        }
        for (const el of sidebar.querySelectorAll(".edit-action")) {
            el.hidden = !on;
        }
        applyProjectModeAssetChrome();
        syncProjectModeTagsOnlyEdit();
        for (const button of sidebar.querySelectorAll(".sidebar-tools button")) {
            if (
                button.classList.contains("sidebar-x")
                || button.classList.contains("view-action")
                || button.classList.contains("edit-action")
                || button === exportButton
                || button === publishButton
                || button === cloudLoadButton
                || button === cloudRunButton
                || button === sidebarSaveWorkflow
                || button === sidebarActionsToggle
                || (sidebarActionsPanel && sidebarActionsPanel.contains(button))
            ) {
                continue;
            }
            button.disabled = on;
        }
        if (sidebarFind) {
            sidebarFind.disabled = on;
        }
        editForm.hidden = !on;
        sidebarPayload.hidden = on;
        if (sidebarPayloadTabs) {
            sidebarPayloadTabs.hidden = on || sidebar.hidden;
        }
        setComfySidebarActions(!sidebar.hidden);
    }

    function enterEdit() {
        if (!activeItem || editing) {
            return;
        }
        editing = true;
        editComment.value = activeItem.comment || "";
        editNsfw.checked = Boolean(activeItem.nsfw);
        loadEditorTags(editForm, activeItem);
        setToolEditing(true);
        syncPlaceLock();
    }

    function exitEdit() {
        if (!editing) {
            return;
        }
        editing = false;
        clearEditorTags(editForm);
        setToolEditing(false);
        syncPlaceLock();
    }

    function setAssetOverDialog(on) {
        if (viewer) {
            viewer.classList.toggle("is-asset-over-dialog", Boolean(on));
        }
    }

    function setAssetOverJob(on) {
        if (viewer) {
            viewer.classList.toggle("is-asset-over-job", Boolean(on));
        }
    }

    function setAssetOverCloudPicker(on) {
        if (viewer) {
            viewer.classList.toggle("is-asset-over-cloud-picker", Boolean(on));
        }
    }

    function closeSidebar() {
        if (editing) {
            exitEdit();
        }
        if (window.__scribeModels) {
            window.__scribeModels.exitEdit();
            window.__scribeModels.active = null;
            window.__scribeModels.syncChrome(false);
        }
        if (sidebar) {
            sidebar.classList.remove("is-model-mode");
            delete sidebar.dataset.sidebarSearchMode;
        }
        if (sidebarFind) {
            sidebarFind.hidden = false;
            sidebarFind.placeholder = "Search...";
            sidebarFind.setAttribute("aria-label", "Search");
        }
        const civitaiLinkEl = document.querySelector("#sidebar-civitai-link");
        if (civitaiLinkEl) {
            civitaiLinkEl.hidden = true;
            civitaiLinkEl.removeAttribute("href");
        }
        const modelDownloadEl = document.querySelector("#sidebar-model-download");
        if (modelDownloadEl) {
            modelDownloadEl.hidden = true;
            modelDownloadEl.removeAttribute("href");
        }
        const sidebarVersionsEl = document.querySelector("#sidebar-versions");
        if (sidebarVersionsEl) {
            sidebarVersionsEl.hidden = true;
        }
        const versionDetailEl = document.querySelector("#sidebar-version-detail");
        if (versionDetailEl) {
            versionDetailEl.hidden = true;
            versionDetailEl.replaceChildren();
        }
        const modelEditFormEl = document.querySelector("#model-edit-form");
        if (modelEditFormEl) {
            modelEditFormEl.hidden = true;
        }
        if (saveButton) {
            saveButton.setAttribute("form", "edit-form");
        }
        if (sidebarReturnStack.length) {
            const previous = sidebarReturnStack.pop();
            const returnId = Number(previous && previous.id) || 0;
            if (returnId > 0) {
                void openAsset(
                    { id: returnId },
                    null,
                    {
                        jobContext: Boolean(previous && previous.jobContext),
                        keepReturnStack: true
                    }
                );
                // Navigated to previous asset instead of fully closing.
                return false;
            }
        }
        loadTicket += 1;
        activeItem = null;
        revealed = false;
        sidebarJobContext = false;
        sidebarReturnStack = [];
        sidebarLinkedJobTicket += 1;
        sidebarLinkedJobId = 0;
        sidebarMedia.classList.remove("is-blurred");
        sidebarMedia.replaceChildren();
        clearSidebarPayloadPanels();
        clearSidebarTitle();
        sidebarFind.value = "";
        markSearch(sidebarFind, true);
        showFindCount(sidebarFind, 0);
        if (sidebarPayloadTabs) {
            sidebarPayloadTabs.hidden = true;
        }
        setSidebarOpen(false);
        setAssetOverDialog(false);
        setAssetOverJob(false);
        setAssetOverCloudPicker(false);
        for (const card of cards.querySelectorAll(".card.is-open")) {
            card.classList.remove("is-open");
        }
        const modelCardsEl = document.querySelector("#model-cards");
        if (modelCardsEl) {
            for (const card of modelCardsEl.querySelectorAll(".card.is-open")) {
                card.classList.remove("is-open");
            }
        }
        return true;
    }

    async function saveEdit() {
        if (!activeItem || !editing) {
            return;
        }
        const tagsOnly = isProjectModeActive();
        let commentValue = activeItem.comment || null;
        let isNsfw = Boolean(activeItem.nsfw);
        if (!tagsOnly) {
            const comment = readComment(editComment.value);
            if (comment.error) {
                showErrorToast(comment.error, { title: "Cannot save" });
                return;
            }
            commentValue = comment.comment;
            isNsfw = editNsfw.checked;
        }
        saveButton.disabled = true;
        showBatchToast({
            kind: "save",
            title: "Saving…",
            detail: tagsOnly ? "Updating tags" : "Updating asset details",
            indeterminate: true
        });
        try {
            const body = {
                comment: commentValue,
                isNSFW: isNsfw,
                tags: tagsOf(editForm)
            };
            const response = await fetch("/api/assets/" + activeItem.id, {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                hideBatchToastIf("save");
                showErrorToast(await errorMessage(response, "The asset could not be saved."), { title: "Save failed" });
                return;
            }
            const id = activeItem.id;
            exitEdit();
            await loadTagCatalog();
            await refresh({ keepId: id });
            settleBatchToast({
                kind: "save",
                state: "success",
                title: "Saved",
                detail: "Asset details saved.",
                ratio: 1,
                pctText: "100%"
            });
        } catch (error) {
            hideBatchToastIf("save");
            showErrorToast("The asset could not be saved.", { title: "Save failed" });
        } finally {
            saveButton.disabled = false;
        }
    }

    function openUpload() {
        leaveBatchPick();
        leaveSelectMode();
        if (uploadBusy) {
            // Background multi-file upload still running — show the live queue.
            overlayOpen(uploadDialog, true);
            renderUploadQueue();
            return;
        }
        if (typeof projectModeBlocksAdd === "function" && projectModeBlocksAdd()) {
            return;
        }
        overlayOpen(uploadDialog, true);
        uploadBackground = false;
        uploadComment.value = "";
        uploadNsfw.checked = false;
        if (uploadIgnoreDuplicates) {
            uploadIgnoreDuplicates.checked = true;
        }
        uploadFile.value = "";
        uploadQueue = [];
        uploadSharedTags = [];
        uploadSharedNsfw = false;
        uploadDrop.classList.remove("is-dragover");
        clearEditorTags(uploadForm);
        clearUploadPreview();
        renderUploadQueue();
    }

    function closeUpload() {
        if (uploadBusy) {
            if (uploadBackground) {
                overlayOpen(uploadDialog, false);
                return;
            }
            showErrorToast("Wait for the current upload to finish. Failed assets can be retried after.", {
                title: "Upload in progress"
            });
            return;
        }
        overlayOpen(uploadDialog, false);
        uploadBackground = false;
        uploadSubmit.disabled = false;
        uploadDrop.classList.remove("is-dragover");
        uploadQueue = [];
        uploadSharedTags = [];
        uploadSharedNsfw = false;
        clearUploadPreview();
        renderUploadQueue();
    }

    function concealUploadForBackground() {
        uploadBackground = true;
        overlayOpen(uploadDialog, false);
        uploadDrop.classList.remove("is-dragover");
        clearUploadPreview();
    }

    function clearUploadPreview() {
        if (uploadPreviewUrl) {
            URL.revokeObjectURL(uploadPreviewUrl);
            uploadPreviewUrl = null;
        }
        uploadPreviewShown = false;
        uploadPreviewMedia.replaceChildren();
        uploadPreview.hidden = true;
        uploadReveal.hidden = true;
    }

    function showUploadPreview(file) {
        clearUploadPreview();
        if (!file) {
            return;
        }
        uploadPreviewUrl = URL.createObjectURL(file);
        uploadPreview.hidden = false;
        const video = chosenFileIsVideo(file);
        if (video) {
            const media = document.createElement("video");
            media.controls = true;
            media.playsInline = true;
            media.src = uploadPreviewUrl;
            uploadPreviewMedia.append(media);
        } else {
            const image = document.createElement("img");
            image.alt = file.name || "Preview";
            image.src = uploadPreviewUrl;
            uploadPreviewMedia.append(image);
        }
        uploadReveal.hidden = !uploadNsfw.checked;
        applyUploadPreviewBlur();
    }

    function applyUploadPreviewBlur() {
        const media = uploadPreviewMedia.querySelector("img, video");
        if (!media) {
            uploadPreviewMedia.classList.remove("is-blurred");
            return;
        }
        const blur = uploadNsfw.checked && nsfwBlurInput.checked && !uploadPreviewShown;
        // Blur class belongs on the preview frame; CSS targets .add-preview-media.is-blurred.
        uploadPreviewMedia.classList.toggle("is-blurred", blur);
        uploadReveal.hidden = !(uploadNsfw.checked && nsfwBlurInput.checked);
        uploadReveal.setAttribute("aria-pressed", uploadPreviewShown ? "true" : "false");
    }

    uploadNsfw.addEventListener("change", () => {
        if (!uploadPreview.hidden) {
            applyUploadPreviewBlur();
        }
    });

    function isUploadableMedia(file) {
        const type = (file.type || "").toLowerCase();
        if (type.startsWith("image/") || type.startsWith("video/")) {
            return true;
        }
        return /\.(bmp|cur|exr|gif|ico|jpe?g|pbm|pgm|ppm|png|tiff?|webp|3gp|3g2|asf|avi|dv|flv|f4v|m2ts|m4v|mkv|mov|mp4|mpg|mxf|ogv|webm)$/i
            .test(file.name || "");
    }

    function addFilesToUploadQueue(files, options) {
        options = options || {};
        const room = UPLOAD_QUEUE_MAX - uploadQueue.length;
        if (room <= 0) {
            showErrorToast("Upload queue is full (max " + UPLOAD_QUEUE_MAX + " assets).", {
                title: "Queue full"
            });
            return 0;
        }
        const accepted = [];
        let skippedType = 0;
        let skippedCap = 0;
        for (const file of files) {
            if (!file || !isUploadableMedia(file)) {
                if (file) {
                    skippedType += 1;
                }
                continue;
            }
            if (accepted.length >= room) {
                skippedCap += 1;
                continue;
            }
            accepted.push({
                id: uploadQueueSeq++,
                file,
                status: "pending",
                phase: "queued",
                progress: 0,
                error: "",
                assetId: 0
            });
        }
        if (accepted.length === 0) {
            if (skippedCap) {
                showErrorToast("Upload queue is full (max " + UPLOAD_QUEUE_MAX + " assets).", {
                    title: "Queue full"
                });
            } else if (files.length) {
                showErrorToast("Only image and video assets can be added.", {
                    title: "Unsupported assets"
                });
            }
            return 0;
        }
        uploadQueue.push(...accepted);
        const notes = [];
        if (skippedType) {
            notes.push(skippedType === 1
                ? "1 non-media item was skipped."
                : skippedType + " non-media items were skipped.");
        }
        if (skippedCap) {
            notes.push(skippedCap === 1
                ? "1 asset was not queued (max " + UPLOAD_QUEUE_MAX + ")."
                : skippedCap + " assets were not queued (max " + UPLOAD_QUEUE_MAX + ").");
        }
        if (notes.length) {
            showInfoToast(notes.join(" "), { title: "Some assets skipped" });
        }
        renderUploadQueue();
        const previewSource = uploadQueue.find((entry) => entry.status === "pending") || uploadQueue[0];
        showUploadPreview(previewSource ? previewSource.file : null);
        if (options.autoStartMulti && accepted.length > 1 && !uploadBusy) {
            beginMultiFileUpload(notes.join(" "));
        }
        return accepted.length;
    }

    function beginMultiFileUpload(note) {
        uploadSharedTags = tagsOf(uploadForm);
        uploadSharedNsfw = Boolean(uploadNsfw.checked);
        concealUploadForBackground();
        if (note) {
            showInfoToast(note, { title: "Upload note" });
        }
        void submitUpload({
            omitComment: true,
            tags: uploadSharedTags,
            nsfw: uploadSharedNsfw,
            background: true
        });
    }

    function renderUploadQueue() {
        const hasItems = uploadQueue.length > 0;
        uploadQueueEl.hidden = !hasItems;
        uploadQueueEl.replaceChildren();
        for (const item of uploadQueue) {
            const row = document.createElement("li");
            row.className = "upload-queue-item is-" + item.status;
            row.dataset.uploadId = String(item.id);

            const main = document.createElement("div");
            main.className = "upload-queue-main";

            const name = document.createElement("span");
            name.className = "upload-queue-name";
            name.textContent = item.file.name || "Untitled asset";
            main.append(name);

            const meta = document.createElement("span");
            meta.className = "upload-queue-meta";
            meta.textContent = uploadQueueStatusLabel(item);
            main.append(meta);

            row.append(main);

            const actions = document.createElement("div");
            actions.className = "upload-queue-item-actions";
            if (item.status === "failed") {
                const retry = ctaButton({
                    label: "Retry",
                    tone: "gold",
                    className: "upload-queue-retry",
                    disabled: uploadBusy
                });
                retry.dataset.uploadAction = "retry";
                retry.dataset.uploadId = String(item.id);
                actions.append(retry);
            }
            if (item.status !== "uploading" && item.status !== "processing") {
                const remove = ctaButton({
                    label: "Remove",
                    tone: "red",
                    className: "upload-queue-remove"
                });
                remove.dataset.uploadAction = "remove";
                remove.dataset.uploadId = String(item.id);
                remove.setAttribute("aria-label", "Remove " + (item.file.name || "asset"));
                actions.append(remove);
            }
            row.append(actions);
            uploadQueueEl.append(row);
        }

        const failedCount = uploadQueue.filter((entry) => entry.status === "failed").length;
        uploadQueueActions.hidden = failedCount === 0;
        uploadRetryFailed.disabled = uploadBusy || failedCount === 0;
        uploadBrowse.disabled = uploadBusy;
        uploadSubmit.disabled = uploadBusy || !uploadQueue.some((entry) => entry.status === "pending" || entry.status === "failed");
        if (!uploadBusy) {
            const pendingCount = uploadQueue.filter((entry) => entry.status === "pending").length;
            const failedOnly = pendingCount === 0 && failedCount > 0;
            uploadSubmit.textContent = failedOnly ? "Retry failed" : "Add";
        }
    }

    function uploadQueueStatusLabel(item) {
        if (item.status === "pending") {
            return "Waiting";
        }
        if (item.status === "uploading") {
            const pct = Math.max(0, Math.min(100, Math.round((item.progress || 0) * 100)));
            return pct > 0 ? "Uploading " + pct + "%" : "Uploading…";
        }
        if (item.status === "processing") {
            return "Processing metadata…";
        }
        if (item.status === "done") {
            return "Added";
        }
        if (item.status === "skipped") {
            return "Duplicate skipped";
        }
        if (item.status === "failed") {
            return "Failed";
        }
        return item.status;
    }

    function syncToastHostOffset() {
        if (toasts && typeof toasts.syncHostOffset === "function") {
            toasts.syncHostOffset();
            return;
        }
        if (progressToast && typeof progressToast.syncHostOffset === "function") {
            progressToast.syncHostOffset();
        }
    }

    function syncBatchToastOffset() {
        syncToastHostOffset();
    }

    function showErrorToast(message, options) {
        return toasts ? toasts.showError(message, options) : null;
    }

    function showInfoToast(message, options) {
        return toasts ? toasts.showInfo(message, options) : null;
    }

    function hideBatchToastIf(kind) {
        if (progressToast) {
            progressToast.hideIf(kind);
        }
    }

    function bumpJobModalTicket() {
        openJobModalTicket += 1;
        jobAssetsMediaGen += 1;
        if (jobModalAbort) {
            try {
                jobModalAbort.abort();
            } catch (error) {
                // Ignore abort races.
            }
        }
        jobModalAbort = typeof AbortController === "function" ? new AbortController() : null;
        return openJobModalTicket;
    }

    function jobModalSignal() {
        return jobModalAbort ? jobModalAbort.signal : undefined;
    }

    function jobSheetOpen() {
        return Boolean(jobSheet && !jobSheet.hidden);
    }

    function cloudJobsEqualForModal(left, right) {
        if (!left || !right) {
            return false;
        }
        if (JobCompare && typeof JobCompare.jobCompareSignature === "function") {
            return JobCompare.jobCompareSignature(left) === JobCompare.jobCompareSignature(right);
        }
        return left.id === right.id
            && left.status === right.status
            && left.updatedAt === right.updatedAt;
    }

    function showBatchToast(options) {
        if (progressToast) {
            progressToast.show(options);
        }
    }

    function updateBatchToast(options) {
        if (progressToast) {
            progressToast.update(options);
        }
    }

    function settleBatchToast(options) {
        if (progressToast) {
            progressToast.settle(options);
        }
    }

    function updateOverallUploadProgress(currentItem, chunkMeta) {
        const total = uploadQueue.length;
        if (!total) {
            return;
        }
        const done = uploadQueue.filter((entry) => entry.status === "done").length;
        const failed = uploadQueue.filter((entry) => entry.status === "failed").length;
        const skipped = uploadQueue.filter((entry) => entry.status === "skipped").length;
        const finished = done + failed + skipped;
        let ratio = finished / total;
        if (chunkMeta && chunkMeta.size > 0) {
            const chunkRatio = Math.max(0, Math.min(1, chunkMeta.ratio || 0));
            ratio = (finished + chunkRatio * chunkMeta.size) / total;
        } else if (currentItem && (currentItem.status === "uploading" || currentItem.status === "processing")) {
            const fileRatio = currentItem.status === "processing"
                ? 1
                : Math.max(0, Math.min(1, currentItem.progress || 0));
            ratio = (finished + fileRatio) / total;
        }
        const currentName = currentItem && currentItem.file ? currentItem.file.name : "";
        let label = done + " of " + total + " added";
        if (chunkMeta && chunkMeta.label) {
            label = chunkMeta.label;
        } else if (currentItem && currentItem.status === "uploading") {
            label = "Uploading " + currentName + " (" + (done + 1) + " of " + total + ")";
        } else if (currentItem && currentItem.status === "processing") {
            label = "Processing " + currentName + " (" + (done + 1) + " of " + total + ")";
        } else if (failed && finished === total) {
            label = done + " added, " + failed + " failed";
        }
        if (progressToast && typeof progressToast.isActive === "function" && progressToast.isActive("upload")) {
            const current = Math.min(total, finished + (currentItem || chunkMeta ? 1 : 0));
            updateBatchToast({
                kind: "upload",
                detail: label,
                ratio,
                current: Math.max(done, Math.min(total, current)),
                total,
                pctText: Math.round(ratio * 100) + "%"
            });
        }
    }

    function friendlyUploadError(detail, fallback) {
        if (detail && detail.message) {
            const message = String(detail.message).trim();
            if (message && !/^System\./.test(message) && message.length < 400) {
                return message;
            }
        }
        if (detail && detail.code != null && UPLOAD_ERROR_BY_CODE[detail.code]) {
            return UPLOAD_ERROR_BY_CODE[detail.code];
        }
        return fallback || "The asset could not be added.";
    }

    function parseUploadFailureMessage(result, fallback) {
        let message = fallback || "The asset could not be added.";
        try {
            const parsed = JSON.parse(result.bodyText || "null");
            if (Array.isArray(parsed) && parsed[0]) {
                message = friendlyUploadError(parsed[0], message);
            } else if (parsed && typeof parsed === "object") {
                message = friendlyUploadError(parsed, message);
            } else if (result.status === 503) {
                message = "Seaweed Filer is down or unreachable.";
            } else if (result.status === 409) {
                message = "This asset is already in the library.";
            }
        } catch (error) {
            if (result.status === 503) {
                message = "Seaweed Filer is down or unreachable.";
            } else if (/filer|connection refused|seaweed/i.test(result.bodyText || "")) {
                message = "Seaweed Filer is down or unreachable.";
            } else if (/exiftool/i.test(result.bodyText || "")) {
                message = "ExifTool could not read this asset.";
            }
        }
        return message;
    }

    function postMultipartUpload(url, formData, onProgress) {
        return new Promise((resolve, reject) => {
            const xhr = new XMLHttpRequest();
            xhr.open("POST", url);
            xhr.responseType = "text";
            xhr.upload.onprogress = (event) => {
                if (!event.lengthComputable || typeof onProgress !== "function") {
                    return;
                }
                onProgress(event.loaded / event.total);
            };
            xhr.onload = () => {
                resolve({
                    ok: xhr.status >= 200 && xhr.status < 300,
                    status: xhr.status,
                    bodyText: xhr.responseText || ""
                });
            };
            xhr.onerror = () => reject(new Error("Network error while uploading."));
            xhr.onabort = () => reject(new Error("Upload was cancelled."));
            xhr.send(formData);
        });
    }

    function appendSharedUploadFields(data, comment, tags, nsfw, ignoreDuplicates) {
        if (comment) {
            data.append("Comment", comment);
        }
        data.append("IsNSFW", nsfw ? "true" : "false");
        data.append("IgnoreDuplicates", ignoreDuplicates ? "true" : "false");
        for (const tag of tags) {
            data.append("Tags", tag);
        }
    }

    function chunkUploadTargets(targets) {
        const chunks = [];
        for (let i = 0; i < targets.length; i += UPLOAD_BATCH_CHUNK_SIZE) {
            chunks.push(targets.slice(i, i + UPLOAD_BATCH_CHUNK_SIZE));
        }
        return chunks;
    }

    function markUploadItemsFailed(items, message) {
        for (const item of items) {
            if (!uploadQueue.includes(item) || item.status === "done") {
                continue;
            }
            item.status = "failed";
            item.phase = "failed";
            item.progress = 0;
            item.error = message;
        }
    }

    async function uploadSingleQueuedItem(item, comment, tags, nsfw, ignoreDuplicates) {
        item.status = "uploading";
        item.phase = "upload";
        item.progress = 0;
        item.error = "";
        renderUploadQueue();
        updateOverallUploadProgress(item);

        const data = new FormData();
        data.append("File", item.file);
        appendSharedUploadFields(data, comment, tags, nsfw, ignoreDuplicates);

        let result;
        try {
            result = await postMultipartUpload("/api/assets", data, (ratio) => {
                item.progress = ratio;
                if (ratio >= 0.999) {
                    item.status = "processing";
                    item.phase = "processing";
                } else {
                    item.status = "uploading";
                    item.phase = "upload";
                }
                renderUploadQueue();
                updateOverallUploadProgress(item);
            });
        } catch (error) {
            item.status = "failed";
            item.phase = "failed";
            item.progress = 0;
            item.error = error && error.message
                ? error.message
                : "Network error while uploading.";
            renderUploadQueue();
            updateOverallUploadProgress(item);
            return { added: 0, lastId: 0, duplicates: [] };
        }

        item.status = "processing";
        item.phase = "processing";
        item.progress = 1;
        renderUploadQueue();
        updateOverallUploadProgress(item);

        if (!result.ok) {
            item.status = "failed";
            item.phase = "failed";
            item.error = parseUploadFailureMessage(result, "The asset could not be added.");
            renderUploadQueue();
            updateOverallUploadProgress(item);
            return { added: 0, lastId: 0, duplicates: [] };
        }

        let body = null;
        try {
            body = JSON.parse(result.bodyText || "null");
        } catch (error) {
            body = null;
        }
        // New AssetUploadResult shape: { asset, skippedDuplicate, fileName }
        // Keep reading legacy top-level id for safety.
        const skipped = Boolean(body && body.skippedDuplicate);
        const asset = body && body.asset ? body.asset : body;
        if (skipped) {
            item.status = "skipped";
            item.phase = "skipped";
            item.progress = 1;
            item.error = "";
            item.assetId = Number(body && body.existingAssetId) || 0;
            renderUploadQueue();
            updateOverallUploadProgress(item);
            return {
                added: 0,
                lastId: 0,
                duplicates: [{
                    name: (item.file && item.file.name) || (body && body.fileName) || "Untitled asset",
                    assetId: item.assetId
                }]
            };
        }
        item.status = "done";
        item.phase = "done";
        item.progress = 1;
        item.assetId = Number(asset && asset.id) || 0;
        renderUploadQueue();
        updateOverallUploadProgress(item);
        return {
            added: 1,
            lastId: item.assetId || 0,
            duplicates: [],
            assets: asset && item.assetId ? [asset] : []
        };
    }

    async function uploadBatchChunk(chunkItems, comment, tags, nsfw, ignoreDuplicates, chunkOrdinal, chunkTotal) {
        const active = chunkItems.filter((entry) => uploadQueue.includes(entry));
        if (active.length === 0) {
            return { added: 0, lastId: 0, duplicates: [] };
        }

        for (const item of active) {
            item.status = "uploading";
            item.phase = "upload";
            item.progress = 0;
            item.error = "";
        }
        renderUploadQueue();
        updateOverallUploadProgress(active[0], {
            size: active.length,
            ratio: 0,
            label: "Uploading chunk " + chunkOrdinal + " of " + chunkTotal
                + " (" + active.length + " assets)"
        });

        const data = new FormData();
        for (const item of active) {
            data.append("Files", item.file, item.file.name || "file");
        }
        appendSharedUploadFields(data, comment, tags, nsfw, ignoreDuplicates);

        let result;
        try {
            result = await postMultipartUpload("/api/assets/batch", data, (ratio) => {
                for (const item of active) {
                    item.progress = ratio;
                    if (ratio >= 0.999) {
                        item.status = "processing";
                        item.phase = "processing";
                    } else {
                        item.status = "uploading";
                        item.phase = "upload";
                    }
                }
                renderUploadQueue();
                updateOverallUploadProgress(active[0], {
                    size: active.length,
                    ratio: ratio,
                    label: ratio >= 0.999
                        ? "Processing chunk " + chunkOrdinal + " of " + chunkTotal
                        : "Uploading chunk " + chunkOrdinal + " of " + chunkTotal
                            + " (" + Math.round(ratio * 100) + "%)"
                });
            });
        } catch (error) {
            const message = error && error.message
                ? error.message
                : "Network error while uploading.";
            markUploadItemsFailed(active, message);
            renderUploadQueue();
            updateOverallUploadProgress(null);
            return { added: 0, lastId: 0, duplicates: [] };
        }

        for (const item of active) {
            item.status = "processing";
            item.phase = "processing";
            item.progress = 1;
        }
        renderUploadQueue();
        updateOverallUploadProgress(active[0], {
            size: active.length,
            ratio: 1,
            label: "Processing chunk " + chunkOrdinal + " of " + chunkTotal
        });

        if (!result.ok) {
            const message = parseUploadFailureMessage(result, "The batch could not be uploaded.");
            markUploadItemsFailed(active, message);
            renderUploadQueue();
            updateOverallUploadProgress(null);
            return { added: 0, lastId: 0, duplicates: [] };
        }

        let body = null;
        try {
            body = JSON.parse(result.bodyText || "null");
        } catch (error) {
            body = null;
        }

        const results = body && Array.isArray(body.results) ? body.results : null;
        if (!results || results.length === 0) {
            markUploadItemsFailed(active, "The server returned no batch results.");
            renderUploadQueue();
            updateOverallUploadProgress(null);
            return { added: 0, lastId: 0, duplicates: [] };
        }

        let added = 0;
        let lastId = 0;
        const duplicates = [];
        const assets = [];
        const namedDuplicates = Array.isArray(body.duplicateFileNames)
            ? body.duplicateFileNames.map((name) => ({
                name: String(name || "").trim() || "Untitled asset",
                assetId: 0
            })).filter((entry) => entry.name)
            : [];
        for (let i = 0; i < active.length; i++) {
            const item = active[i];
            const row = results.find((entry) => Number(entry.index) === i) || results[i];
            if (row && row.skippedDuplicate) {
                item.status = "skipped";
                item.phase = "skipped";
                item.progress = 1;
                item.error = "";
                item.assetId = Number(row.existingAssetId) || 0;
                duplicates.push({
                    name: (item.file && item.file.name) || row.fileName || "Untitled asset",
                    assetId: item.assetId
                });
            } else if (row && row.ok) {
                item.status = "done";
                item.phase = "done";
                item.progress = 1;
                item.error = "";
                item.assetId = Number(row.asset && row.asset.id) || 0;
                if (item.assetId) {
                    lastId = item.assetId;
                }
                if (row.asset && item.assetId) {
                    assets.push(row.asset);
                }
                added += 1;
            } else {
                item.status = "failed";
                item.phase = "failed";
                item.progress = 0;
                item.error = friendlyUploadError(
                    row && row.error,
                    "The asset could not be added."
                );
            }
        }
        renderUploadQueue();
        updateOverallUploadProgress(null);
        return {
            added,
            lastId,
            duplicates: duplicates.length ? duplicates : namedDuplicates,
            assets
        };
    }

    async function submitUpload(options) {
        options = options || {};
        if (uploadBusy) {
            return;
        }
        let targets;
        if (Array.isArray(options.onlyIds) && options.onlyIds.length) {
            const wanted = new Set(options.onlyIds.map(Number));
            targets = uploadQueue.filter((entry) => wanted.has(entry.id) && (entry.status === "pending" || entry.status === "failed"));
        } else if (options.retryFailedOnly) {
            targets = uploadQueue.filter((entry) => entry.status === "pending" || entry.status === "failed");
        } else {
            targets = uploadQueue.filter((entry) => entry.status === "pending" || entry.status === "failed");
        }
        for (const item of targets) {
            if (item.status === "failed") {
                item.status = "pending";
                item.error = "";
                item.progress = 0;
                item.phase = "queued";
            }
        }
        if (targets.length === 0) {
            showErrorToast(
                uploadQueue.length ? "Nothing left to upload." : "Choose at least one asset.",
                { title: "Cannot upload" }
            );
            renderUploadQueue();
            return;
        }
        const omitComment = Boolean(options.omitComment) || targets.length > 1;
        let commentText = "";
        if (!omitComment) {
            const comment = readComment(uploadComment.value);
            if (comment.error) {
                showErrorToast(comment.error, { title: "Cannot upload" });
                return;
            }
            commentText = comment.comment;
        }
        const tags = Array.isArray(options.tags) ? options.tags : tagsOf(uploadForm);
        const nsfw = typeof options.nsfw === "boolean" ? options.nsfw : Boolean(uploadNsfw.checked);
        const ignoreDuplicates = Boolean(
            typeof options.ignoreDuplicates === "boolean"
                ? options.ignoreDuplicates
                : (uploadIgnoreDuplicates && uploadIgnoreDuplicates.checked)
        );
        if (options.background) {
            uploadBackground = true;
        }
        uploadBusy = true;
        uploadSubmit.disabled = true;
        uploadBrowse.disabled = true;
        renderUploadQueue();
        showBatchToast({
            kind: "upload",
            title: targets.length === 1 ? "Adding asset" : "Adding " + targets.length + " assets",
            detail: "Preparing upload…",
            current: 0,
            total: targets.length,
            ratio: 0
        });
        let lastId = 0;
        let addedCount = 0;
        const duplicateNames = [];
        const uploadedAssets = [];
        try {
            if (targets.length === 1) {
                // Keep single-asset POST for clearer per-item progress.
                const single = await uploadSingleQueuedItem(
                    targets[0], commentText, tags, nsfw, ignoreDuplicates
                );
                addedCount += single.added;
                if (single.lastId) {
                    lastId = single.lastId;
                }
                for (const name of single.duplicates || []) {
                    duplicateNames.push(name);
                }
                for (const asset of single.assets || []) {
                    uploadedAssets.push(asset);
                }
            } else {
                const chunks = chunkUploadTargets(targets);
                for (let c = 0; c < chunks.length; c++) {
                    const outcome = await uploadBatchChunk(
                        chunks[c],
                        omitComment ? "" : commentText,
                        tags,
                        nsfw,
                        ignoreDuplicates,
                        c + 1,
                        chunks.length
                    );
                    addedCount += outcome.added;
                    if (outcome.lastId) {
                        lastId = outcome.lastId;
                    }
                    for (const name of outcome.duplicates || []) {
                        duplicateNames.push(name);
                    }
                    for (const asset of outcome.assets || []) {
                        uploadedAssets.push(asset);
                    }
                }
            }

            const failedLeft = uploadQueue.filter((entry) => entry.status === "failed");
            const finishedOk = uploadQueue.every(
                (entry) => entry.status === "done" || entry.status === "skipped"
            );
            const linkedAssetIds = uploadQueue
                .filter((entry) => entry.status === "done" && Number(entry.assetId) > 0)
                .map((entry) => Number(entry.assetId));
            if (addedCount > 0) {
                if (typeof autoLinkNewMembersToActiveProject === "function") {
                    await autoLinkNewMembersToActiveProject("asset", linkedAssetIds);
                }
                await loadTagCatalog();
                assetPage = 1;
                // Paint new cards immediately when possible, then soft-refresh without blanking.
                prependUploadedAssets(uploadedAssets);
                await refresh(lastId ? { keepId: lastId } : undefined);
            }
            if (failedLeft.length === 0 && finishedOk) {
                uploadBusy = false;
                hideBatchToastIf("upload");
                if (addedCount > 0) {
                    const successText = addedCount === 1
                        ? "1 asset uploaded."
                        : addedCount + " assets uploaded.";
                    showInfoToast(successText, { title: "Upload complete", success: true });
                } else if (duplicateNames.length && addedCount === 0) {
                    showInfoToast("No new assets uploaded.", { title: "Upload complete" });
                }
                showDuplicateSkipToast(duplicateNames);
                closeUpload();
                return;
            }
            if (failedLeft.length) {
                const doneCount = uploadQueue.filter((entry) => entry.status === "done").length;
                uploadFailDetails = failedLeft.map((item) => ({
                    name: (item.file && item.file.name) || "Untitled asset",
                    error: String(item.error || "").trim() || "The asset could not be added."
                }));
                hideBatchToastIf("upload");
                if (doneCount > 0) {
                    const successText = doneCount === 1
                        ? "1 asset uploaded."
                        : doneCount + " assets uploaded.";
                    showInfoToast(successText, { title: "Upload complete", success: true });
                }
                const failText = failedLeft.length === 1
                    ? "1 asset failed to upload."
                    : failedLeft.length + " assets failed to upload.";
                showErrorToast(failText, {
                    title: doneCount > 0 ? "Some assets failed" : "Upload failed",
                    autoHideMs: 0,
                    actionLabel: "View details",
                    dismissOnAction: false,
                    onAction: () => openUploadFailDialog(uploadFailDetails, {
                        title: "Upload failures",
                        summary: failText,
                        tone: "error"
                    })
                });
                showDuplicateSkipToast(duplicateNames);
                // Do not reopen the Add modal — sticky toast + Details replaces it.
                uploadBusy = false;
                uploadBackground = false;
                overlayOpen(uploadDialog, false);
                uploadQueue = [];
                uploadSharedTags = [];
                uploadSharedNsfw = false;
                clearUploadPreview();
                renderUploadQueue();
            }
        } finally {
            uploadBusy = false;
            uploadBrowse.disabled = false;
            renderUploadQueue();
        }
    }

    function chosenFileIsVideo(file) {
        const type = (file.type || "").toLowerCase();
        if (type.startsWith("video/")) {
            return true;
        }
        return /\.(mp4|webm|mov|mkv|m4v)$/i.test(file.name || "");
    }

    function batchPickItems() {
        if (isWorkflowsDashboardActive() && workflowsSheetList) {
            return Array.from(workflowsSheetList.querySelectorAll(".jobs-sheet-item[data-id]"));
        }
        if (dashboardMode === "models") {
            const modelCardsEl = document.querySelector("#model-cards");
            return modelCardsEl
                ? Array.from(modelCardsEl.querySelectorAll(".card"))
                : [];
        }
        return Array.from(cards.querySelectorAll(".card"));
    }

    function batchPickItemId(item) {
        return item && item.dataset ? String(item.dataset.id || "") : "";
    }

    function enterBatchPick(kind) {
        if (isJobsDashboardActive()) {
            showInfoToast("Batch Delete works on Assets, Workflows, and Models.", { title: "Batch" });
            return;
        }
        leaveSelectMode();
        closeSidebar();
        batchPick = kind;
        batchPickBusy = true;
        batchPicked.clear();
        batchPickBar.hidden = false;
        batchPickGo.textContent = "Delete";
        batchDelete.setAttribute("aria-pressed", "true");
        viewer.classList.add("is-selecting");
        for (const item of batchPickItems()) {
            const check = item.querySelector(".card-check");
            if (check) {
                check.hidden = false;
                syncCardCheck(item, false);
            }
            item.classList.remove("is-picked");
        }
        updateBatchPickCount();
    }

    function leaveBatchPick() {
        batchPick = "";
        batchPickBusy = false;
        batchPicked.clear();
        batchPickBar.hidden = true;
        if (!selectMode) {
            viewer.classList.remove("is-selecting");
        }
        for (const item of batchPickItems()) {
            const check = item.querySelector(".card-check");
            if (check) {
                check.hidden = !selectMode;
                syncCardCheck(item, selectMode && selectedIds.has(batchPickItemId(item)));
            }
            if (!selectMode) {
                item.classList.remove("is-picked");
            }
        }
        // Also clear asset cards when leaving from Workflows (and vice versa).
        if (isWorkflowsDashboardActive()) {
            for (const card of cards.querySelectorAll(".card")) {
                const check = card.querySelector(".card-check");
                if (check) {
                    check.hidden = true;
                    syncCardCheck(card, false);
                }
                card.classList.remove("is-picked");
            }
        } else if (workflowsSheetList) {
            for (const row of workflowsSheetList.querySelectorAll(".jobs-sheet-item")) {
                const check = row.querySelector(".card-check");
                if (check) {
                    check.hidden = true;
                    syncCardCheck(row, false);
                }
                row.classList.remove("is-picked");
            }
        }
        batchDelete.setAttribute("aria-pressed", "false");
        syncBatchToastOffset();
    }

    function settleBatchPick() {
        if (!batchPickBusy) {
            return;
        }
        viewer.classList.add("is-selecting");
        for (const item of batchPickItems()) {
            const id = batchPickItemId(item);
            const picked = batchPicked.has(id);
            const check = item.querySelector(".card-check");
            if (check) {
                check.hidden = false;
                syncCardCheck(item, picked);
            }
            item.classList.toggle("is-picked", picked);
        }
        updateBatchPickCount();
    }

    function togglePick(card) {
        const id = batchPickItemId(card);
        if (!id) {
            return;
        }
        if (batchPicked.has(id)) {
            batchPicked.delete(id);
            card.classList.remove("is-picked");
            syncCardCheck(card, false);
        } else {
            batchPicked.add(id);
            card.classList.add("is-picked");
            syncCardCheck(card, true);
        }
        updateBatchPickCount();
    }

    function updateBatchPickCount() {
        const count = batchPicked.size;
        batchPickCount.textContent = count === 1 ? "1 selected" : count + " selected";
    }

    function selectModeCards() {
        if (dashboardMode === "models") {
            const modelCardsEl = document.querySelector("#model-cards");
            return modelCardsEl
                ? Array.from(modelCardsEl.querySelectorAll(".card"))
                : [];
        }
        if (dashboardMode === "workflows" && workflowsSheetList) {
            return Array.from(workflowsSheetList.querySelectorAll(".jobs-sheet-item[data-id]"));
        }
        return Array.from(cards.querySelectorAll(".card"));
    }

    function enterSelectMode() {
        if (dashboardMode === "jobs") {
            showInfoToast("Batch Edit tags works on Assets, Workflows, and Models.", { title: "Tags" });
            return;
        }
        leaveBatchPick();
        closeSidebar();
        selectMode = true;
        selectedIds.clear();
        viewer.classList.add("is-selecting");
        if (batchEditToggle) {
            batchEditToggle.setAttribute("aria-pressed", "true");
        }
        if (tagsPanel && tagsToggle) {
            tagsPanel.hidden = false;
            tagsToggle.setAttribute("aria-expanded", "true");
        }
        // NSFW bulk is Assets/Models only; Project Mode is tags-only.
        const nsfwOff = isProjectModeActive() || dashboardMode === "workflows";
        if (selectNsfwOn) {
            selectNsfwOn.hidden = nsfwOff;
        }
        if (selectNsfwOff) {
            selectNsfwOff.hidden = nsfwOff;
        }
        for (const card of selectModeCards()) {
            const check = card.querySelector(".card-check");
            if (check) {
                check.hidden = false;
                check.setAttribute("aria-pressed", "false");
                check.setAttribute("aria-label", "Select");
            }
            card.classList.remove("is-picked");
        }
        updateSelectBar();
    }

    function settleSelectMode() {
        if (!selectMode) {
            return;
        }
        viewer.classList.add("is-selecting");
        for (const item of selectModeCards()) {
            const id = String(item.dataset.id || "");
            const picked = selectedIds.has(id);
            const check = item.querySelector(".card-check");
            if (check) {
                check.hidden = false;
                syncCardCheck(item, picked);
            }
            item.classList.toggle("is-picked", picked);
        }
        updateSelectBar();
    }

    function leaveSelectMode() {
        closeBulkTagDialog();
        selectMode = false;
        selectBusy = false;
        selectedIds.clear();
        viewer.classList.remove("is-selecting");
        if (batchEditToggle) {
            batchEditToggle.setAttribute("aria-pressed", "false");
        }
        if (selectNsfwOn) {
            selectNsfwOn.hidden = false;
        }
        if (selectNsfwOff) {
            selectNsfwOff.hidden = false;
        }
        for (const card of selectModeCards()) {
            const check = card.querySelector(".card-check");
            if (check) {
                check.hidden = true;
                check.setAttribute("aria-pressed", "false");
                check.setAttribute("aria-label", "Select");
            }
            if (!batchPickBusy) {
                card.classList.remove("is-picked");
            }
        }
        updateSelectBar();
    }

    function clearSelection() {
        selectedIds.clear();
        for (const card of selectModeCards()) {
            card.classList.remove("is-picked");
            syncCardCheck(card, false);
        }
        updateSelectBar();
    }

    function toggleSelection(card) {
        if (!selectMode || selectBusy) {
            return;
        }
        const id = card.dataset.id;
        if (selectedIds.has(id)) {
            selectedIds.delete(id);
            card.classList.remove("is-picked");
            syncCardCheck(card, false);
        } else {
            selectedIds.add(id);
            card.classList.add("is-picked");
            syncCardCheck(card, true);
        }
        updateSelectBar();
    }

    function updateSelectBar() {
        if (!selectBar || !selectBarCount) {
            return;
        }
        const count = selectedIds.size;
        const open = selectMode && count > 0;
        selectBarCount.textContent = count === 1 ? "1 selected" : count + " selected";
        selectBar.hidden = !open;
        if (library) {
            library.classList.toggle("has-select-bar", open);
        }
        setSelectBarBusy(selectBusy);
        syncBatchToastOffset();
    }

    function setSelectBarBusy(busy) {
        selectBusy = Boolean(busy);
        const disabled = selectBusy || selectedIds.size === 0;
        for (const button of [selectAddTag, selectRemoveTag, selectNsfwOn, selectNsfwOff, selectClear]) {
            if (button) {
                button.disabled = disabled;
            }
        }
    }

    function openBulkTagDialog(mode) {
        if (!bulkTagDialog || !selectMode || selectedIds.size === 0 || selectBusy) {
            return;
        }
        bulkTagMode = mode === "remove" ? "remove" : "add";
        if (bulkTagTitle) {
            bulkTagTitle.textContent = bulkTagMode === "remove" ? "Remove tag" : "Add tag";
        }
        if (bulkTagApply) {
            bulkTagApply.textContent = "Apply";
        }
        clearEditorTags(bulkTagForm);
        bulkTagDialog.hidden = false;
        const input = bulkTagForm && bulkTagForm.querySelector(".tag-editor-field input");
        if (input) {
            input.focus();
        }
    }

    function closeBulkTagDialog() {
        if (!bulkTagDialog) {
            return;
        }
        bulkTagDialog.hidden = true;
        bulkTagMode = "";
        if (bulkTagApply) {
            bulkTagApply.disabled = false;
        }
        clearEditorTags(bulkTagForm);
    }

    function tagNamesOf(detail) {
        const names = [];
        const seen = new Set();
        for (const entry of detail && detail.tags || []) {
            const name = String(entry && entry.name || entry || "").trim();
            const key = name.toLowerCase();
            if (!name || seen.has(key)) {
                continue;
            }
            seen.add(key);
            names.push(name);
        }
        return names;
    }

    async function fetchAssetDetail(id) {
        const response = await fetch("/api/assets/" + id);
        if (!response.ok) {
            throw new Error(await errorMessage(response, "The asset could not be loaded."));
        }
        return normalizeDetail(await response.json());
    }

    async function putAssetDetail(id, body) {
        const response = await fetch("/api/assets/" + id, {
            method: "PUT",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(body)
        });
        if (!response.ok) {
            throw new Error(await errorMessage(response, "The asset could not be saved."));
        }
    }

    async function fetchModelDetailForTags(id) {
        const response = await fetch("/api/models/" + id);
        if (!response.ok) {
            throw new Error(await errorMessage(response, "The model could not be loaded."));
        }
        return normalizeModelDetail(await response.json());
    }

    async function putModelDetailForTags(id, detail, nextTags) {
        const response = await fetch("/api/models/" + id, {
            method: "PUT",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                name: detail.name || "",
                isNSFW: Boolean(detail.nsfw),
                description: detail.description || "",
                civitAIId: detail.civitAIId,
                civitAIURL: detail.civitAIURL || "",
                tags: nextTags
            })
        });
        if (!response.ok) {
            throw new Error(await errorMessage(response, "The model could not be saved."));
        }
    }

    async function fetchWorkflowDetailForTags(id) {
        const response = await fetch("/api/workflows/" + id);
        if (!response.ok) {
            throw new Error(await errorMessage(response, "The workflow could not be loaded."));
        }
        return normalizeWorkflow(await response.json());
    }

    async function putWorkflowDetailForTags(id, detail, nextTags) {
        const response = await fetch("/api/workflows/" + id, {
            method: "PUT",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                name: detail.name || "",
                tags: nextTags
            })
        });
        if (!response.ok) {
            throw new Error(await errorMessage(response, "The workflow could not be saved."));
        }
    }

    function nextTagNames(current, tags, mode, removeKeys) {
        if (mode === "remove") {
            return current.filter((name) => !removeKeys.has(name.toLowerCase()));
        }
        const next = current.slice();
        const seen = new Set(current.map((name) => name.toLowerCase()));
        for (const name of tags) {
            const key = name.toLowerCase();
            if (seen.has(key)) {
                continue;
            }
            seen.add(key);
            next.push(name);
        }
        return next;
    }

    async function applyBulkTags() {
        if (!selectMode || selectedIds.size === 0 || selectBusy || !bulkTagMode) {
            return;
        }
        const tags = tagsOf(bulkTagForm);
        if (!tags.length) {
            showErrorToast(
                bulkTagMode === "remove"
                    ? "Choose at least one tag to remove."
                    : "Add or browse at least one tag.",
                { title: "Cannot apply tags" }
            );
            return;
        }
        const ids = [...selectedIds];
        const mode = bulkTagMode;
        const onModels = dashboardMode === "models";
        const onWorkflows = dashboardMode === "workflows";
        const entityLabel = onModels ? "model" : onWorkflows ? "workflow" : "asset";
        const entityLabelPlural = onModels ? "models" : onWorkflows ? "workflows" : "assets";
        const removeKeys = new Set(tags.map((name) => name.toLowerCase()));
        setSelectBarBusy(true);
        if (bulkTagApply) {
            bulkTagApply.disabled = true;
        }
        closeBulkTagDialog();
        showBatchToast({
            kind: "bulk-tag",
            title: mode === "remove" ? "Removing tags" : "Adding tags",
            detail: "Updating 0 of " + ids.length + "…",
            current: 0,
            total: ids.length,
            ratio: 0
        });
        let failed = 0;
        let completed = 0;
        let lastError = "";
        try {
            for (const id of ids) {
                try {
                    if (onModels) {
                        const detail = await fetchModelDetailForTags(id);
                        const next = nextTagNames(tagNamesOf(detail), tags, mode, removeKeys);
                        await putModelDetailForTags(id, detail, next);
                    } else if (onWorkflows) {
                        const detail = await fetchWorkflowDetailForTags(id);
                        const next = nextTagNames(tagNamesOf(detail), tags, mode, removeKeys);
                        await putWorkflowDetailForTags(id, detail, next);
                    } else {
                        const detail = await fetchAssetDetail(id);
                        const next = nextTagNames(tagNamesOf(detail), tags, mode, removeKeys);
                        await putAssetDetail(id, {
                            comment: detail.comment || "",
                            isNSFW: Boolean(detail.nsfw),
                            tags: next
                        });
                    }
                } catch (error) {
                    failed += 1;
                    lastError = error && error.message ? error.message : lastError;
                }
                completed += 1;
                updateBatchToast({
                    kind: "bulk-tag",
                    detail: "Updating " + completed + " of " + ids.length + "…",
                    current: completed,
                    total: ids.length,
                    ratio: completed / ids.length
                });
            }
            await loadTagCatalog();
            if (onModels) {
                await refreshModels({ keepSelect: true, quiet: true });
            } else if (onWorkflows) {
                await loadWorkflowsSheet();
                settleSelectMode();
            } else {
                await refresh({ keepSelect: true, keepOpen: true });
            }
            if (failed) {
                const failText = failed === ids.length
                    ? (lastError || ("The selected " + entityLabelPlural + " could not be updated."))
                    : failed + " of " + ids.length + " " + entityLabelPlural + " could not be updated.";
                settleBatchToast({
                    kind: "bulk-tag",
                    state: failed === ids.length ? "error" : "partial",
                    title: failed === ids.length ? "Tag update failed" : "Tag update partial",
                    detail: failText,
                    ratio: (ids.length - failed) / ids.length,
                    pctText: (ids.length - failed) + "/" + ids.length
                });
            } else {
                const okText = mode === "remove"
                    ? (ids.length === 1
                        ? "Tag removed from 1 " + entityLabel + "."
                        : "Tag removed from " + ids.length + " " + entityLabelPlural + ".")
                    : (ids.length === 1
                        ? "Tag added to 1 " + entityLabel + "."
                        : "Tag added to " + ids.length + " " + entityLabelPlural + ".");
                settleBatchToast({
                    kind: "bulk-tag",
                    state: "success",
                    title: mode === "remove" ? "Tags removed" : "Tags added",
                    detail: okText,
                    ratio: 1,
                    pctText: "100%"
                });
            }
        } finally {
            if (bulkTagApply) {
                bulkTagApply.disabled = false;
            }
            setSelectBarBusy(false);
            updateSelectBar();
        }
    }

    async function applyBulkNsfw(value) {
        // Project Mode keeps NSFW entity fields read-only (tags-only). Workflows have no NSFW.
        if (!selectMode || selectedIds.size === 0 || selectBusy || isProjectModeActive()) {
            return;
        }
        if (dashboardMode === "workflows" || dashboardMode === "jobs") {
            return;
        }
        const onModels = dashboardMode === "models";
        const ids = [...selectedIds];
        const entityLabel = onModels ? "model" : "asset";
        const entityLabelPlural = onModels ? "models" : "assets";
        setSelectBarBusy(true);
        showBatchToast({
            kind: "bulk-nsfw",
            title: value ? "Marking NSFW" : "Clearing NSFW",
            detail: "Updating 0 of " + ids.length + "…",
            current: 0,
            total: ids.length,
            ratio: 0
        });
        let failed = 0;
        let completed = 0;
        let lastError = "";
        try {
            for (const id of ids) {
                try {
                    if (onModels) {
                        const detail = await fetchModelDetailForTags(id);
                        await putModelDetailForTags(id, Object.assign({}, detail, { nsfw: Boolean(value) }), tagNamesOf(detail));
                    } else {
                        const detail = await fetchAssetDetail(id);
                        await putAssetDetail(id, {
                            comment: detail.comment || "",
                            isNSFW: Boolean(value),
                            tags: tagNamesOf(detail)
                        });
                    }
                } catch (error) {
                    failed += 1;
                    lastError = error && error.message ? error.message : lastError;
                }
                completed += 1;
                updateBatchToast({
                    kind: "bulk-nsfw",
                    detail: "Updating " + completed + " of " + ids.length + "…",
                    current: completed,
                    total: ids.length,
                    ratio: completed / ids.length
                });
            }
            if (onModels) {
                await refreshModels({ keepSelect: true, quiet: true });
            } else {
                await refresh({ keepSelect: true, keepOpen: true });
            }
            if (failed) {
                const failText = failed === ids.length
                    ? (lastError || ("The selected " + entityLabelPlural + " could not be updated."))
                    : failed + " of " + ids.length + " " + entityLabelPlural + " could not be updated.";
                settleBatchToast({
                    kind: "bulk-nsfw",
                    state: failed === ids.length ? "error" : "partial",
                    title: "NSFW update incomplete",
                    detail: failText,
                    ratio: (ids.length - failed) / ids.length,
                    pctText: (ids.length - failed) + "/" + ids.length
                });
            } else {
                const okText = value
                    ? (ids.length === 1
                        ? "Marked 1 " + entityLabel + " NSFW."
                        : "Marked " + ids.length + " " + entityLabelPlural + " NSFW.")
                    : (ids.length === 1
                        ? "Cleared NSFW on 1 " + entityLabel + "."
                        : "Cleared NSFW on " + ids.length + " " + entityLabelPlural + ".");
                settleBatchToast({
                    kind: "bulk-nsfw",
                    state: "success",
                    title: value ? "NSFW marked" : "NSFW cleared",
                    detail: okText,
                    ratio: 1,
                    pctText: "100%"
                });
            }
        } finally {
            setSelectBarBusy(false);
            updateSelectBar();
        }
    }

    function showConfirm(kind, title, text, action, cancelAction) {
        removalKind = kind;
        confirmTitle.textContent = title;
        confirmText.textContent = text;
        confirmDelete.textContent = action || "Delete";
        confirmDelete.disabled = false;
        if (confirmCancel) {
            confirmCancel.textContent = cancelAction || "Cancel";
            if (typeof Controls.applyCtaTone === "function") {
                Controls.applyCtaTone(
                    confirmCancel,
                    kind === "tab-close-ask" ? "gold" : "red"
                );
            }
        }
        overlayOpen(confirmDialog, true);
    }

    function closeConfirm() {
        overlayOpen(confirmDialog, false);
        confirmDelete.disabled = false;
        if (confirmCancel) {
            confirmCancel.textContent = "Cancel";
            if (typeof Controls.applyCtaTone === "function") {
                Controls.applyCtaTone(confirmCancel, "red");
            }
        }
        if (removalKind === "tab-close-ask") {
            const sessionApi = window.ScribeSession;
            if (sessionApi && typeof sessionApi.resolveAskPrompt === "function") {
                sessionApi.resolveAskPrompt("cancel");
            }
        }
        removalKind = "library";
    }

    function showDuplicateSkipToast(entries) {
        const unique = [];
        const seen = new Set();
        for (const raw of entries || []) {
            const name = typeof raw === "string"
                ? (String(raw || "").trim() || "Untitled asset")
                : (String(raw && raw.name || "").trim() || "Untitled asset");
            const assetId = typeof raw === "object" && raw
                ? (Number(raw.assetId) || 0)
                : 0;
            const key = name.toLowerCase() + "#" + assetId;
            if (seen.has(key)) {
                continue;
            }
            seen.add(key);
            unique.push({ name: name, assetId: assetId });
        }
        if (!unique.length) {
            return;
        }
        uploadDuplicateDetails = unique.map((entry) => ({
            name: entry.name,
            assetId: entry.assetId,
            error: "Already in the library."
        }));
        const detail = unique.length === 1
            ? "1 duplicate asset was skipped."
            : unique.length + " duplicate assets were skipped.";
        showInfoToast(detail, {
            title: "Duplicates skipped",
            autoHideMs: 0,
            actionLabel: "View details",
            dismissOnAction: false,
            onAction: () => openUploadFailDialog(uploadDuplicateDetails, {
                title: "Skipped duplicates",
                summary: detail,
                tone: "skip"
            })
        });
    }

    function openUploadFailDialog(failures, options) {
        if (!uploadFailDialog || !uploadFailList) {
            return;
        }
        options = options || {};
        const rows = Array.isArray(failures) ? failures : uploadFailDetails;
        const tone = options.tone === "skip" ? "skip" : "error";
        const titleEl = document.querySelector("#upload-fail-title");
        if (titleEl) {
            titleEl.textContent = options.title
                || (tone === "skip" ? "Skipped duplicates" : "Upload failures");
        }
        if (uploadFailPanel) {
            uploadFailPanel.classList.toggle("is-error", tone === "error");
            uploadFailPanel.classList.toggle("is-skip", tone === "skip");
        }
        uploadFailList.replaceChildren();
        if (uploadFailSummary) {
            uploadFailSummary.textContent = options.summary
                || (tone === "skip"
                    ? (rows.length === 1 ? "1 duplicate asset was skipped." : rows.length + " duplicate assets were skipped.")
                    : (rows.length === 1 ? "1 asset failed." : rows.length + " assets failed."));
        }
        rows.forEach((row, index) => {
            const item = document.createElement("li");
            item.className = "upload-fail-item";
            item.style.setProperty("--fail-i", String(index));
            const rowHost = document.createElement("div");
            rowHost.className = "upload-fail-item-row";
            const body = document.createElement("div");
            body.className = "upload-fail-body";
            const name = document.createElement("p");
            name.className = "upload-fail-name";
            name.textContent = row && row.name ? row.name : "Untitled asset";
            body.append(name);
            if (row && row.error) {
                const error = document.createElement("p");
                error.className = "upload-fail-error";
                error.textContent = row.error;
                body.append(error);
            }
            rowHost.append(body);
            const assetId = Number(row && row.assetId) || 0;
            if (tone === "skip" && assetId > 0) {
                const view = ctaButton({
                    label: "View",
                    tone: "gold",
                    className: "upload-fail-view",
                    onClick: () => {
                        // Keep the details dialog open underneath; elevate the asset sidebar.
                        setAssetOverDialog(true);
                        void openAsset({ id: assetId });
                    }
                });
                rowHost.append(view);
            }
            item.append(rowHost);
            uploadFailList.append(item);
        });
        uploadFailDialog.hidden = false;
        if (uploadFailPanel) {
            uploadFailPanel.classList.remove("is-enter");
            void uploadFailPanel.offsetWidth;
            uploadFailPanel.classList.add("is-enter");
        }
        if (uploadFailClose) {
            uploadFailClose.focus();
        }
    }

    function closeUploadFailDialog() {
        if (!uploadFailDialog) {
            return;
        }
        uploadFailDialog.hidden = true;
        setAssetOverDialog(false);
        if (uploadFailPanel) {
            uploadFailPanel.classList.remove("is-enter", "is-skip");
            uploadFailPanel.classList.add("is-error");
        }
        if (uploadFailList) {
            uploadFailList.replaceChildren();
        }
        if (uploadFailSummary) {
            uploadFailSummary.textContent = "";
        }
    }

    async function confirmRemoval() {
        if (removalKind === "tab-close-ask") {
            await resolveTabCloseAsk("shutdown");
            return;
        }
        if (removalKind === "app-update-install") {
            await runAppUpdateInstall();
            return;
        }
        if (removalKind === "shutdown") {
            await runServerShutdown();
            return;
        }
        if (removalKind === "batch-pick") {
            closeConfirm();
            await runBatchDeletes();
            return;
        }
        if (removalKind === "model") {
            closeConfirm();
            if (window.__scribeModels) {
                await window.__scribeModels.runDelete();
            }
            return;
        }
        if (removalKind === "model-version") {
            closeConfirm();
            if (window.__scribeModels) {
                await window.__scribeModels.runDeleteVersion();
            }
            return;
        }
        if (removalKind === "workflow") {
            const id = Number(workflowRemovalId) || 0;
            confirmDelete.disabled = true;
            try {
                if (!(id > 0)) {
                    closeConfirm();
                    return;
                }
                if (isProjectModeActive()) {
                    const ok = await unlinkMemberFromActiveProject("workflow", id);
                    if (!ok) {
                        showErrorToast("Could not remove the workflow from the project.", {
                            title: "Remove failed"
                        });
                        return;
                    }
                    closeConfirm();
                    closeWorkflowView();
                    showInfoToast("Removed from project.", { title: "Project", success: true });
                    if (isWorkflowsDashboardActive()) {
                        void loadWorkflowsSheet();
                    }
                    return;
                }
                const response = await fetch("/api/workflows/" + id, { method: "DELETE" });
                if (!response.ok) {
                    showErrorToast(await errorMessage(response, "The workflow could not be deleted."), {
                        title: "Delete failed"
                    });
                    return;
                }
                closeConfirm();
                closeWorkflowView();
                showInfoToast("Workflow deleted.", { title: "Deleted", success: true });
                if (isWorkflowsDashboardActive()) {
                    void loadWorkflowsSheet();
                }
            } catch (error) {
                showErrorToast(
                    isProjectModeActive()
                        ? "Could not remove the workflow from the project."
                        : "The workflow could not be deleted.",
                    { title: isProjectModeActive() ? "Remove failed" : "Delete failed" }
                );
            } finally {
                confirmDelete.disabled = false;
                workflowRemovalId = 0;
            }
            return;
        }
        if (removalKind === "pipeline") {
            const id = Number(pipelineRemovalId) || 0;
            confirmDelete.disabled = true;
            try {
                if (!(id > 0)) {
                    closeConfirm();
                    return;
                }
                if (isProjectModeActive() && activeProject && activeProject.id > 0) {
                    const ok = await unlinkMemberFromActiveProject("pipeline", id);
                    if (!ok) {
                        showErrorToast("Could not remove the pipeline from the project.", {
                            title: "Remove failed"
                        });
                        return;
                    }
                    closeConfirm();
                    closePipelineView();
                    showInfoToast("Removed from project.", { title: "Project", success: true });
                    if (pipelineSheet && !pipelineSheet.hidden) {
                        await loadPipelineSheet();
                    }
                    return;
                }
                const response = await fetch("/api/pipelines/" + id, { method: "DELETE" });
                if (!response.ok && response.status !== 204) {
                    showErrorToast(await errorMessage(response, "Could not delete pipeline."), {
                        title: "Pipelines"
                    });
                    return;
                }
                closeConfirm();
                closePipelineView();
                showInfoToast("Pipeline deleted.", { title: "Pipelines", success: true });
                if (pipelineSheet && !pipelineSheet.hidden) {
                    await loadPipelineSheet();
                }
            } catch (error) {
                showErrorToast(
                    isProjectModeActive()
                        ? "Could not remove the pipeline from the project."
                        : "Could not delete pipeline.",
                    { title: isProjectModeActive() ? "Remove failed" : "Pipelines" }
                );
            } finally {
                confirmDelete.disabled = false;
                pipelineRemovalId = 0;
            }
            return;
        }
        if (removalKind === "tag") {
            const id = tagRemovalId;
            const removedName = tagRemovalName;
            confirmDelete.disabled = true;
            try {
                const response = await fetch("/api/tags/" + id, { method: "DELETE" });
                if (!response.ok) {
                    const message = await errorMessage(response, "The tag could not be deleted.");
                    showErrorToast(message, { title: "Delete failed" });
                    return;
                }
                closeConfirm();
                if (removedName && optionLabel(tagFilter, tagFilter.value).toLowerCase() === removedName.trim().toLowerCase()) {
                    tagFilter.value = "";
                }
                if (tagSheetEditing === id) {
                    tagSheetEditing = 0;
                    tagSheetDraft = "";
                }
                await loadTagCatalog();
                if (!tagSheet.hidden) {
                    await loadTagSheet();
                }
                showInfoToast("Tag deleted.", { title: "Deleted", success: true });
                refreshActiveLibrary();
            } catch (error) {
                showErrorToast("The tag could not be deleted.", { title: "Delete failed" });
            } finally {
                confirmDelete.disabled = false;
            }
            return;
        }
        if (!activeItem) {
            closeConfirm();
            return;
        }
        confirmDelete.disabled = true;
        const removedId = activeItem.id;
        const follow = await readRemovalFollow();
        try {
            if (isProjectModeActive()) {
                const ok = await unlinkMemberFromActiveProject("asset", removedId);
                if (!ok) {
                    showErrorToast("Could not remove the asset from the project.", {
                        title: "Remove failed"
                    });
                    return;
                }
                closeConfirm();
                if (follow) {
                    await openRemovedNeighbor(follow, removedId);
                    if (!sidebar.hidden && activeItem && String(activeItem.id) !== String(removedId)) {
                        showInfoToast("Removed from project.", { title: "Project", success: true });
                        void refresh();
                        return;
                    }
                }
                closeSidebar();
                showInfoToast("Removed from project.", { title: "Project", success: true });
                void refresh();
                return;
            }
            const response = await fetch("/api/assets/" + removedId, { method: "DELETE" });
            if (!response.ok) {
                const message = await errorMessage(response, "The asset could not be deleted.");
                showErrorToast(message, { title: "Delete failed" });
                return;
            }
            closeConfirm();
            if (follow) {
                await openRemovedNeighbor(follow, removedId);
                if (!sidebar.hidden && activeItem && String(activeItem.id) !== String(removedId)) {
                    showInfoToast("Asset deleted.", { title: "Deleted", success: true });
                    return;
                }
            }
            closeSidebar();
            showInfoToast("Asset deleted.", { title: "Deleted", success: true });
            void refresh();
        } catch (error) {
            showErrorToast(
                isProjectModeActive()
                    ? "Could not remove the asset from the project."
                    : "The asset could not be deleted.",
                { title: isProjectModeActive() ? "Remove failed" : "Delete failed" }
            );
        } finally {
            confirmDelete.disabled = false;
        }
    }

    async function runBatchDeletes() {
        const ids = [...batchPicked].map((id) => Number(id)).filter((id) => id > 0);
        if (ids.length === 0) {
            leaveBatchPick();
            return;
        }
        const workflows = isWorkflowsDashboardActive();
        const models = dashboardMode === "models";
        const noun = workflows
            ? (ids.length === 1 ? "workflow" : "workflows")
            : models
                ? (ids.length === 1 ? "model" : "models")
                : (ids.length === 1 ? "asset" : "assets");
        const unlinkOnly = isProjectModeActive() && !models;
        batchPickBusy = true;
        showBatchToast({
            kind: "batch-delete",
            title: unlinkOnly
                ? (ids.length === 1 ? "Removing " + noun : "Removing " + ids.length + " " + noun)
                : (ids.length === 1 ? "Deleting " + noun : "Deleting " + ids.length + " " + noun),
            detail: unlinkOnly ? "Removing from project…" : "Removing from library…",
            indeterminate: true,
            pctText: ids.length === 1 ? "1" : "0/" + ids.length
        });
        try {
            if (unlinkOnly) {
                let failed = 0;
                for (let i = 0; i < ids.length; i++) {
                    const ok = await unlinkMemberFromActiveProject(
                        workflows ? "workflow" : "asset",
                        ids[i]
                    );
                    if (!ok) {
                        failed += 1;
                    }
                    if (ids.length > 1) {
                        showBatchToast({
                            kind: "batch-delete",
                            title: "Removing " + ids.length + " " + noun,
                            detail: "Removing from project…",
                            current: i + 1,
                            total: ids.length,
                            ratio: (i + 1) / ids.length,
                            pctText: (i + 1) + "/" + ids.length
                        });
                    }
                }
                if (failed === ids.length) {
                    settleBatchToast({
                        kind: "batch-delete",
                        state: "error",
                        title: "Remove failed",
                        detail: workflows
                            ? "The workflows could not be removed from the project."
                            : "The assets could not be removed from the project.",
                        ratio: 0,
                        pctText: "0/" + ids.length
                    });
                    return;
                }
            } else {
                const params = new URLSearchParams();
                for (const id of ids) {
                    params.append("ids", String(id));
                }
                const endpoint = workflows
                    ? ("/api/workflows?" + params.toString())
                    : models
                        ? ("/api/models?" + params.toString())
                        : ("/api/assets?" + params.toString());
                const response = await fetch(endpoint, { method: "DELETE" });
                if (!response.ok) {
                    const message = await errorMessage(
                        response,
                        workflows
                            ? "The workflows could not be deleted."
                            : models
                                ? "The models could not be deleted."
                                : "The assets could not be deleted."
                    );
                    settleBatchToast({
                        kind: "batch-delete",
                        state: "error",
                        title: "Delete failed",
                        detail: message,
                        ratio: 0,
                        pctText: "0/" + ids.length
                    });
                    return;
                }
            }
            if (!workflows && !models && activeItem && ids.includes(Number(activeItem.id))) {
                closeSidebar();
            }
            if (models && window.__scribeModels && window.__scribeModels.active
                && ids.includes(Number(window.__scribeModels.active.id))) {
                closeSidebar();
            }
            if (workflows && openWorkflowView && ids.includes(Number(openWorkflowView.id))) {
                closeWorkflowView();
            }
            leaveBatchPick();
            const okText = unlinkOnly
                ? (ids.length === 1
                    ? "Removed from project."
                    : ids.length + " " + noun + " removed from project.")
                : (ids.length === 1
                    ? "1 " + noun + " deleted."
                    : ids.length + " " + noun + " deleted.");
            settleBatchToast({
                kind: "batch-delete",
                state: "success",
                title: unlinkOnly ? "Project" : "Deleted",
                detail: okText,
                ratio: 1,
                pctText: "100%"
            });
            if (workflows) {
                void loadWorkflowsSheet();
            } else if (models && window.__scribeModels) {
                window.__scribeModels.refresh({ quiet: true });
            } else {
                void refresh();
            }
        } catch (error) {
            settleBatchToast({
                kind: "batch-delete",
                state: "error",
                title: unlinkOnly ? "Remove failed" : "Delete failed",
                detail: unlinkOnly
                    ? (workflows
                        ? "The workflows could not be removed from the project."
                        : "The assets could not be removed from the project.")
                    : (workflows
                        ? "The workflows could not be deleted."
                        : models
                            ? "The models could not be deleted."
                            : "The assets could not be deleted."),
                ratio: 0,
                pctText: "0/" + ids.length
            });
        }
    }

    function applyBlur() {
        const blurOn = nsfwBlurInput.checked;
        const modelCardsEl = document.querySelector("#model-cards");
        const frames = [
            ...cards.querySelectorAll(".thumb-frame"),
            ...(modelCardsEl ? modelCardsEl.querySelectorAll(".thumb-frame") : []),
            ...(place ? place.querySelectorAll(".thumb-frame") : [])
        ];
        for (const frame of frames) {
            const image = frame.querySelector("img.thumb");
            const eye = frame.querySelector(".reveal");
            if (!image) {
                continue;
            }
            const censor = image.dataset.nsfw === "true";
            const card = frame.closest(".card");
            const placeHost = frame.closest(".place-thumb");
            const id = (card && card.dataset.id)
                || (placeHost && frame.dataset.id)
                || frame.dataset.id;
            const shown = id && revealedIds.has(revealKey(id));
            image.classList.toggle("is-blurred", censor && blurOn && !shown);
            if (eye) {
                eye.hidden = !(censor && blurOn);
                eye.setAttribute("aria-pressed", shown ? "true" : "false");
                eye.setAttribute("aria-label", shown ? "Blur this asset" : "Show this asset");
            }
        }
        if (cloudAssetPickerGrid) {
            for (const image of cloudAssetPickerGrid.querySelectorAll(".cloud-asset-picker-thumb img[data-nsfw]")) {
                const censor = image.dataset.nsfw === "true";
                // Picker has no reveal eye — NSFW stays blurred while the global switch is on.
                image.classList.toggle("is-blurred", censor && blurOn);
            }
        }
        const modelActive = window.__scribeModels && window.__scribeModels.active;
        const blurTarget = activeItem || modelActive;
        if (blurTarget && sidebarMedia.querySelector("img, video")) {
            const censor = Boolean(blurTarget.nsfw);
            // Blur class belongs on the media frame; CSS targets .sidebar-media.is-blurred.
            sidebarMedia.classList.toggle("is-blurred", censor && blurOn && !revealed);
            revealButton.hidden = !(censor && blurOn);
            revealButton.setAttribute("aria-pressed", revealed ? "true" : "false");
            revealButton.setAttribute(
                "aria-label",
                revealed
                    ? (modelActive ? "Blur this model" : "Blur this asset")
                    : (modelActive ? "Show this model" : "Show this asset")
            );
        } else {
            sidebarMedia.classList.remove("is-blurred");
            revealButton.hidden = true;
        }
        syncJobAssetBlur(jobAssetSource);
        syncJobAssetBlur(jobAssetOutput);
    }

    function revealKey(id) {
        // Namespace by library so Asset #N and Model #N do not share blur state.
        return (dashboardMode === "models" ? "model:" : "asset:") + id;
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
        if (!url) {
            return;
        }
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
            width: Number.parseFloat(lightboxImage.style.width) || 0,
            height: Number.parseFloat(lightboxImage.style.height) || 0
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

    function wireSearchClears() {
        for (const clear of document.querySelectorAll(".search-clear")) {
            clear.addEventListener("click", () => {
                const field = clear.closest(".search-field");
                const input = field && field.querySelector("input");
                if (!input) {
                    return;
                }
                input.value = "";
                input.dispatchEvent(new Event("input", { bubbles: true }));
                if (input === searchInput) {
                    commitSearch();
                }
                input.focus();
            });
        }
    }

    function mountTagEditors() {
        mountTagEditor(uploadForm);
        mountTagEditor(workflowUploadForm);
        mountTagEditor(editForm);
        mountTagEditor(workflowEditForm);
        mountTagEditor(bulkTagForm);
        mountTagEditor(cloudWizardIngestForm);
        mountTagEditor(document.querySelector("#model-create-form"));
        mountTagEditor(document.querySelector("#model-edit-form"));
    }

    function mountTagEditor(form) {
        const host = form && form.querySelector(".tag-editor-host");
        if (!host || tagEditors.has(form)) {
            return;
        }
        // Shared tag Browse control — Browse-only in asset edit / Cloud Runner ingest.
        if (typeof Controls.mountTagEditor !== "function") {
            return;
        }
        const mounted = Controls.mountTagEditor({
            host: host,
            onBrowse(editorApi) {
                openTagPicker(editorApi);
            },
            onAdd(name, state, helpers) {
                const read = readTagName(name);
                if (read.error) {
                    showErrorToast(read.error, { title: "Cannot add tag" });
                    return;
                }
                if (state.some((entry) => entry.name.toLowerCase() === read.name.toLowerCase())) {
                    showErrorToast("Tag already added.", { title: "Cannot add tag" });
                    return;
                }
                const known = tagCatalog.find(
                    (entry) => String(entry && entry.name || "").toLowerCase() === read.name.toLowerCase()
                );
                // Name field is for new tags only; existing catalog tags are selected via Browse.
                if (known) {
                    showErrorToast("Use Browse to select existing tags.", { title: "Cannot add tag" });
                    return;
                }
                state.push({ name: read.name, color: "" });
                if (helpers && helpers.input) {
                    helpers.input.value = "";
                }
                if (helpers && typeof helpers.render === "function") {
                    helpers.render();
                }
            }
        });
        if (!mounted) {
            return;
        }
        const editor = {
            clear: () => mounted.clear(),
            load: (tags) => mounted.load(tags),
            value: () => mounted.value(),
            render: () => mounted.render(),
            addNamed: (name) => mounted.addNamed(name)
        };
        tagEditors.set(form, editor);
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

    function openTagPicker(editor) {
        tagPickerEditor = editor;
        tagPickerBusy = false;
        tagPickerSelected.clear();
        for (const name of editor.value()) {
            tagPickerSelected.add(name.toLowerCase());
        }
        tagPickerSearch.value = "";
        tagPickerNote.hidden = true;
        tagPicker.hidden = false;
        syncTagPickerCreate();
        renderTagPicker();
        tagPickerSearch.focus();
    }

    function closeTagPicker() {
        tagPicker.hidden = true;
        tagPickerEditor = null;
        tagPickerBusy = false;
        tagPickerSelected.clear();
        tagPickerList.replaceChildren();
        syncTagPickerCreate();
    }

    function syncTagPickerCreate() {
        if (!tagPickerCreate) {
            return;
        }
        const length = tagPickerSearch.value.trim().length;
        tagPickerCreate.disabled = tagPickerBusy || tagPicker.hidden || length < 3 || length > 30;
    }

    function renderTagPicker() {
        const needle = tagPickerSearch.value.trim().toLowerCase();
        tagPickerList.replaceChildren();
        const items = tagCatalog.filter((entry) => {
            const name = String(entry && entry.name || "");
            return name && (!needle || name.toLowerCase().includes(needle));
        });
        if (!items.length) {
            tagPickerNote.hidden = false;
            tagPickerNote.textContent = "No tags";
            return;
        }
        tagPickerNote.hidden = true;
        for (const entry of items) {
            const name = String(entry.name || "");
            const key = name.toLowerCase();
            const button = document.createElement("button");
            button.type = "button";
            button.className = "tag-picker-option";
            if (tagPickerSelected.has(key)) {
                button.classList.add("is-selected");
            }
            const pill = document.createElement("span");
            pill.className = "tag tag-custom";
            if (entry.color) {
                pill.style.setProperty("--tag-color", entry.color);
            }
            pill.textContent = name;
            button.append(pill);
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

    async function createTagPickerTag() {
        if (!tagPickerCreate || tagPickerBusy || tagPicker.hidden) {
            return;
        }
        const read = readTagName(tagPickerSearch.value);
        if (read.error) {
            showErrorToast(read.error, { title: "Cannot add tag" });
            tagPickerSearch.focus();
            return;
        }
        const key = read.name.toLowerCase();
        const known = tagCatalog.find((entry) => String(entry && entry.name || "").toLowerCase() === key);
        if (known) {
            tagPickerSelected.add(key);
            tagPickerSearch.value = "";
            syncTagPickerCreate();
            renderTagPicker();
            tagPickerSearch.focus();
            return;
        }
        tagPickerBusy = true;
        syncTagPickerCreate();
        try {
            const response = await fetch("/api/tags?tagName=" + encodeURIComponent(read.name), { method: "POST" });
            if (!response.ok) {
                tagPickerBusy = false;
                syncTagPickerCreate();
                if (!tagPicker.hidden) {
                    showErrorToast(await errorMessage(response, "The tag could not be added."), {
                        title: "Add tag failed"
                    });
                    tagPickerSearch.focus();
                }
                return;
            }
            await loadTagCatalog();
            tagPickerSelected.add(key);
            tagPickerSearch.value = "";
            tagPickerBusy = false;
            syncTagPickerCreate();
            if (!tagPicker.hidden) {
                renderTagPicker();
                tagPickerSearch.focus();
            }
            showInfoToast("Tag \"" + read.name + "\" added.", { title: "Tag added", success: true });
        } catch (error) {
            tagPickerBusy = false;
            syncTagPickerCreate();
            if (!tagPicker.hidden) {
                showErrorToast("The tag could not be added.", { title: "Add tag failed" });
                tagPickerSearch.focus();
            }
        }
    }

    function applyTagPicker() {
        if (!tagPickerEditor) {
            closeTagPicker();
            return;
        }
        const selected = [];
        for (const entry of tagCatalog) {
            const name = String(entry && entry.name || "");
            if (name && tagPickerSelected.has(name.toLowerCase())) {
                selected.push({ name: name, color: entry.color || "" });
            }
        }
        tagPickerEditor.load(selected);
        closeTagPicker();
    }

    function openTagList(entries) {
        tagListPills.replaceChildren();
        for (const entry of entries) {
            tagListPills.append(createTag(entry, true));
        }
        tagList.hidden = false;
    }

    function closeTagList() {
        tagList.hidden = true;
        tagListPills.replaceChildren();
    }

    function openTagSheet() {
        leaveBatchPick();
        leaveSelectMode();
        tagSheetSearch.value = "";
        tagSheetEditing = 0;
        tagSheetDraft = "";
        tagSheetItems = [];
        tagSheetList.replaceChildren();
        tagSheetCount.hidden = true;
        tagSheet.hidden = false;
        syncTagSheetCreate();
        tagSheetSearch.focus();
        void loadTagSheet();
    }

    function closeTagSheet() {
        tagSheet.hidden = true;
        tagSheetEditing = 0;
        tagSheetDraft = "";
        tagSheetItems = [];
        tagSheetTicket += 1;
        tagSheetBusy = false;
        tagSheetList.replaceChildren();
        tagSheetCount.hidden = true;
        syncTagSheetCreate();
    }

    function openSettingsSheet(panelId) {
        leaveBatchPick();
        leaveSelectMode();
        const selected = panelId || "comfy-cloud";
        selectSettingsPanel(selected);
        overlayOpen(settingsSheet, true);
        if (selected === "server") {
            if (serverShutdown) {
                serverShutdown.focus();
            } else {
                settingsSheetClose.focus();
            }
        } else if (selected === "comfy-cloud") {
            if (comfyCloudBaseInput) {
                comfyCloudBaseInput.focus();
            } else if (comfyCloudKeyInput) {
                comfyCloudKeyInput.focus();
            } else {
                settingsSheetClose.focus();
            }
        } else {
            settingsSheetClose.focus();
        }
    }

    function selectJobPanel(panelId) {
        const raw = String(panelId || "info");
        const selected = raw === "assets" || raw === "compare" ? raw : "info";
        const previous = openJobModalPanel;
        openJobModalPanel = selected;
        for (const button of jobNavButtons) {
            button.setAttribute(
                "aria-pressed",
                (button.dataset.jobPanel || "") === selected ? "true" : "false"
            );
        }
        for (const panel of jobPanels) {
            panel.hidden = (panel.dataset.jobPanel || "") !== selected;
        }
        if (jobWorkTitle) {
            // Info uses top actions instead of a content header; Assets/Compare keep titles.
            if (selected === "info") {
                jobWorkTitle.hidden = true;
                jobWorkTitle.textContent = "";
            } else {
                jobWorkTitle.hidden = false;
                jobWorkTitle.textContent = selected === "assets" ? "Assets" : "Compare";
            }
        }
        if (jobInfoActions) {
            jobInfoActions.hidden = selected !== "info";
        }
        if (jobAssetsBlurSwitchHost) {
            jobAssetsBlurSwitchHost.hidden = selected !== "assets";
            if (selected === "assets") {
                ensureJobAssetsBlurSwitch();
            }
        }
        if (selected !== "assets") {
            if (previous === "assets") {
                jobAssetsMediaGen += 1;
            }
            clearJobAssetOutputActions();
            clearJobAssetPaneOpenActions();
            hideBatchToastIf("job-assets-output");
        }
        if (jobCompareSwitchHost) {
            jobCompareSwitchHost.hidden = selected !== "compare";
            if (selected === "compare") {
                ensureJobCompareSwitch();
            }
        }
        if (selected === "assets" && openJobModalJob) {
            void renderJobAssetsPanel(openJobModalJob);
        }
        if (selected === "compare" && openJobModalJob) {
            void renderJobComparePanel(openJobModalJob);
        }
    }

    function closeJobSheet() {
        if (!jobSheet) {
            return;
        }
        overlayOpen(jobSheet, false);
        openJobModalJob = null;
        bumpJobModalTicket();
        if (jobInfoFields) {
            jobInfoFields.replaceChildren();
        }
        if (jobInfoActions) {
            jobInfoActions.replaceChildren();
        }
        clearJobAssetMedia(jobAssetSource);
        clearJobAssetMedia(jobAssetOutput);
        clearJobAssetOutputActions();
        clearJobAssetPaneOpenActions();
        hideBatchToastIf("job-assets-output");
        if (jobCompareStack) {
            jobCompareStack.replaceChildren();
        }
        jobComparePairsCache = null;
        jobCompareCacheKey = "";
        selectJobPanel("info");
    }

    async function openJobSheet(jobId, options) {
        if (!jobSheet) {
            return;
        }
        const id = Number(jobId);
        if (!Number.isFinite(id) || id <= 0) {
            return;
        }
        let job = jobsSheetItems.find((row) => row.id === id) || null;
        // In-progress jobs stay on the Jobs list only — open after terminal status.
        if (job && isCloudJobLive(job)) {
            showInfoToast("This job is still running. Open it when it finishes.", {
                title: "Jobs"
            });
            return;
        }
        const ticket = bumpJobModalTicket();
        openJobModalJob = null;
        jobComparePairsCache = null;
        jobCompareCacheKey = "";
        clearJobAssetMedia(jobAssetSource);
        clearJobAssetMedia(jobAssetOutput);
        clearJobAssetOutputActions();
        hideBatchToastIf("job-assets-output");
        if (jobCompareStack) {
            jobCompareStack.replaceChildren();
        }
        const preferredPanel = options && options.panel === "assets" ? "assets" : "info";
        selectJobPanel(preferredPanel);
        overlayOpen(jobSheet, true);
        if (jobSheetClose) {
            jobSheetClose.focus();
        }
        if (job) {
            openJobModalJob = job;
            renderJobSheet(job);
        } else if (jobInfoFields) {
            jobInfoFields.replaceChildren();
            const loading = document.createElement("p");
            loading.className = "settings-hint";
            loading.textContent = "Loading…";
            jobInfoFields.append(loading);
        }
        try {
            const response = await fetch("/api/cloud-jobs/" + id, {
                signal: jobModalSignal()
            });
            if (ticket !== openJobModalTicket) {
                return;
            }
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not load job."), {
                    title: "Job"
                });
                if (!openJobModalJob) {
                    closeJobSheet();
                }
                return;
            }
            job = normalizeCloudJob(await response.json());
            upsertJobsSheetItem(job);
            if (isCloudJobLive(job)) {
                closeJobSheet();
                showInfoToast("This job is still running. Open it when it finishes.", {
                    title: "Jobs"
                });
                return;
            }
            openJobModalJob = job;
            renderJobSheet(job);
        } catch (error) {
            if (ticket !== openJobModalTicket || (error && error.name === "AbortError")) {
                return;
            }
            showErrorToast("Could not load job.", { title: "Job" });
            if (!openJobModalJob) {
                closeJobSheet();
            }
        }
    }

    function renderJobSheet(job) {
        if (!job) {
            return;
        }
        void renderJobInfoPanel(job);
        renderJobInfoActions(job);
        if (openJobModalPanel === "assets") {
            void renderJobAssetsPanel(job);
        }
        if (openJobModalPanel === "compare") {
            void renderJobComparePanel(job);
        }
    }

    function infoFieldText(value) {
        return value == null || value === "" ? "—" : String(value);
    }

    function appendInfoFieldRow(grid, label, value, options) {
        const text = infoFieldText(value);
        const row = buildNodeInputRow(label, text);
        if (options && options.status) {
            const chip = row.querySelector(".recipe-value");
            if (chip) {
                chip.dataset.status = options.status;
            }
        }
        grid.append(row);
        return row;
    }

    function appendInfoTagsRow(grid, label, tagNames) {
        const item = document.createElement("li");
        item.classList.add("is-multiline");
        const key = document.createElement("span");
        key.className = "recipe-key";
        key.textContent = label;
        const host = document.createElement("div");
        host.className = "recipe-value-host";
        const names = (tagNames || [])
            .map((raw) => String(raw || "").trim())
            .filter(Boolean);
        if (!names.length) {
            const chip = document.createElement("span");
            chip.className = "recipe-value";
            chip.textContent = "—";
            host.append(chip);
        } else {
            const tags = document.createElement("div");
            tags.className = "tags job-info-tags";
            for (const name of names) {
                const known = tagCatalog.find(
                    (entry) => String(entry && entry.name || "").toLowerCase() === name.toLowerCase()
                );
                tags.append(createTag({
                    text: known && known.name ? String(known.name) : name,
                    kind: "custom",
                    color: (known && known.color) || "",
                    id: known && known.id
                }, false));
            }
            host.append(tags);
        }
        item.append(key, host);
        grid.append(item);
        return item;
    }

    function appendInfoSection(host, title, tone, buildRows) {
        const term = document.createElement("dt");
        term.className = "recipe-heading " + tone;
        term.textContent = title;
        const detail = document.createElement("dd");
        detail.className = "recipe-card " + tone;
        const grid = document.createElement("ul");
        grid.className = "recipe-grid";
        const extra = typeof buildRows === "function" ? buildRows(grid) : null;
        if (!grid.children.length && !extra) {
            return null;
        }
        if (grid.children.length) {
            detail.append(grid);
        }
        if (extra) {
            detail.append(extra);
        }
        host.append(term, detail);
        return detail;
    }

    const jobInfoAssetNameCache = new Map();

    function cloudJobPrimaryOutputName(job) {
        const outputs = Array.isArray(job && job.outputs) ? job.outputs : [];
        for (const output of outputs) {
            const name = output && String(output.name || "").trim();
            if (name) {
                return name;
            }
        }
        return "";
    }

    async function resolveLibraryAssetName(assetId) {
        const id = Number(assetId) || 0;
        if (id <= 0) {
            return "";
        }
        if (jobInfoAssetNameCache.has(id)) {
            return jobInfoAssetNameCache.get(id) || "";
        }
        try {
            const response = await fetch("/api/assets/" + id, {
                signal: jobModalSignal()
            });
            if (!response.ok) {
                jobInfoAssetNameCache.set(id, "");
                return "";
            }
            const detail = await response.json();
            const name = String(
                (detail && (detail.fileName || detail.FileName)) || ""
            ).trim();
            jobInfoAssetNameCache.set(id, name);
            return name;
        } catch (error) {
            if (error && error.name === "AbortError") {
                throw error;
            }
            jobInfoAssetNameCache.set(id, "");
            return "";
        }
    }

    async function renderJobInfoPanel(job) {
        if (!jobInfoFields) {
            return;
        }
        const ticket = openJobModalTicket;
        const outputName = cloudJobPrimaryOutputName(job);
        const savedId = cloudJobSavedAssetId(job);
        const ingestedIds = Array.isArray(job.ingestedAssetIds)
            ? job.ingestedAssetIds
                .map((id) => Number(id))
                .filter((id) => Number.isFinite(id) && id > 0)
            : [];
        const nameIds = [];
        if (savedId > 0) {
            nameIds.push(savedId);
        }
        for (const id of ingestedIds) {
            if (!nameIds.includes(id)) {
                nameIds.push(id);
            }
        }
        const resolvedNames = {};
        try {
            await Promise.all(nameIds.map(async (id) => {
                resolvedNames[id] = await resolveLibraryAssetName(id);
            }));
        } catch (error) {
            if (error && error.name === "AbortError") {
                return;
            }
        }
        if (ticket !== openJobModalTicket || !jobInfoFields) {
            return;
        }

        jobInfoFields.replaceChildren();

        appendInfoSection(jobInfoFields, "Job", "recipe-job", (grid) => {
            appendInfoFieldRow(grid, "Status", job.status || "unknown", {
                status: job.status || "unknown"
            });
            appendInfoFieldRow(grid, "Local id", job.id || "—");
            appendInfoFieldRow(grid, "Cloud job id", job.cloudJobId || "—");
            if (isWorkflowSourcedJob(job)) {
                appendInfoFieldRow(
                    grid,
                    "Source workflow",
                    String(job.sourceWorkflowName || "").trim() || "—"
                );
            } else {
                const sourceName = String(job.sourceFileName || "").trim();
                appendInfoFieldRow(
                    grid,
                    "Source asset",
                    sourceName || "—"
                );
            }
            appendInfoFieldRow(grid, "Created", formatUploadDate(job.createdAt) || "—");
            appendInfoFieldRow(grid, "Updated", formatUploadDate(job.updatedAt) || "—");
            appendInfoFieldRow(
                grid,
                "Credits used",
                job.creditsUsed != null && Number.isFinite(job.creditsUsed)
                    ? formatComfyCredits(job.creditsUsed)
                    : "—"
            );
            appendInfoFieldRow(grid, "Has stored Prompt", job.hasPrompt ? "Yes" : "No");
            const savedLabel = (savedId > 0 && resolvedNames[savedId])
                || outputName
                || "—";
            appendInfoFieldRow(grid, "Saved asset", savedLabel);
            if (ingestedIds.length) {
                appendInfoFieldRow(
                    grid,
                    "Ingested assets",
                    ingestedIds.map((id) => {
                        const libName = resolvedNames[id];
                        if (libName) {
                            return libName;
                        }
                        return outputName || "—";
                    }).join(", ")
                );
            }
            if (Array.isArray(job.outputs) && job.outputs.length) {
                appendInfoFieldRow(
                    grid,
                    "Outputs",
                    job.outputs.map((o) => {
                        const bits = [o.name || o.id || "output"];
                        if (o.type) {
                            bits.push(o.type);
                        }
                        if (o.contentType) {
                            bits.push(o.contentType);
                        }
                        if (o.sizeBytes != null) {
                            bits.push(formatSize(o.sizeBytes));
                        }
                        return bits.join(" · ");
                    }).join("; ")
                );
            }
        });

        const overall = cloudProgressRatio(job);
        appendInfoSection(jobInfoFields, "Progress", "recipe-file", (grid) => {
            appendInfoFieldRow(
                grid,
                "Overall progress",
                overall == null ? (job.progressMessage || "—") : (Math.round(overall * 100) + "%")
            );
            if (job.progressMessage) {
                appendInfoFieldRow(grid, "Progress message", job.progressMessage);
            }
            if (job.progressStep != null || job.progressSteps != null) {
                appendInfoFieldRow(
                    grid,
                    "Current step",
                    (job.progressStep != null ? job.progressStep : "—")
                        + " / "
                        + (job.progressSteps != null ? job.progressSteps : "—")
                );
            }
            if (job.progressNodesDone != null || job.progressNodesTotal != null) {
                appendInfoFieldRow(
                    grid,
                    "Nodes",
                    (job.progressNodesDone != null ? job.progressNodesDone : "—")
                        + " / "
                        + (job.progressNodesTotal != null ? job.progressNodesTotal : "—")
                );
            }
            if (job.progressCurrentNodeClass || job.progressCurrentNode) {
                appendInfoFieldRow(
                    grid,
                    "Current node",
                    job.progressCurrentNodeClass
                        ? (job.progressCurrentNodeClass
                            + (job.progressCurrentNode ? (" (" + job.progressCurrentNode + ")") : ""))
                        : job.progressCurrentNode
                );
            }
            if (!isCloudJobLive(job)) {
                return null;
            }
            const progressHost = document.createElement("div");
            progressHost.className = "job-info-progress";
            const overallRatio = cloudProgressRatio(job);
            appendJobsProgressRow(progressHost, {
                kind: "overall",
                caption: overallRatio == null
                    ? "Overall"
                    : ("Overall " + Math.round(overallRatio * 100) + "%"),
                ratio: overallRatio
            });
            const stepRatio = cloudStepProgressRatio(job);
            if (stepRatio != null
                || (job.progressStep != null && job.progressSteps != null && job.progressSteps > 0)) {
                appendJobsProgressRow(progressHost, {
                    kind: "step",
                    caption: (job.progressCurrentNodeClass
                        ? (job.progressCurrentNodeClass + " ")
                        : "")
                        + (job.progressStep != null && job.progressSteps != null
                            ? (job.progressStep + "/" + job.progressSteps)
                            : "Step"),
                    ratio: stepRatio == null ? 0 : stepRatio
                });
            }
            return progressHost;
        });

        if (job.ingestMeta) {
            appendInfoSection(jobInfoFields, "Ingest", "recipe-job", (grid) => {
                const tags = Array.isArray(job.ingestMeta.tags) ? job.ingestMeta.tags : [];
                const tagNames = tags
                    .map((raw) => String(raw || "").trim())
                    .filter(Boolean);
                // Empty ingest tags: omit the row entirely (no placeholder —).
                if (tagNames.length) {
                    appendInfoTagsRow(grid, "Ingest tags", tagNames);
                }
                appendInfoFieldRow(
                    grid,
                    "Ingest NSFW",
                    job.ingestMeta.isNsfw ? "Yes" : "No"
                );
                if (job.ingestMeta.comment) {
                    appendInfoFieldRow(grid, "Ingest comment", job.ingestMeta.comment);
                }
            });
        }

        if (job.errorMessage) {
            appendInfoSection(jobInfoFields, "Error", "recipe-job", (grid) => {
                appendInfoFieldRow(grid, "Message", job.errorMessage);
            });
        }
    }

    function renderJobInfoActions(job) {
        if (!jobInfoActions) {
            return;
        }
        jobInfoActions.replaceChildren();
        const append = (label, tone, onClick) => {
            const button = ctaButton({ label: label, tone: tone, onClick: onClick });
            jobInfoActions.append(button);
        };
        // Project Mode: jobs are read-only — no Cancel / Rerun. View/Open stay elsewhere.
        if (!isProjectModeActive()) {
            if (cloudJobCanCancel(job)) {
                append("Cancel", "red", () => cancelCloudJobFromHistory(job.id));
            }
            if (job.hasPrompt) {
                append("Rerun", "green", () => {
                    closeJobSheet();
                    void rerunCloudJobFromHistory(job.id);
                });
            }
        }
        // Open Source / Open Saved Asset live on the Assets pane headers.
    }

    function scribeLogoSrc() {
        const mark = document.querySelector("img.brand-mark");
        return (mark && mark.getAttribute("src")) || "/images/scribe-logo.png";
    }

    function clearJobAssetMedia(host) {
        if (!host) {
            return;
        }
        host.replaceChildren();
        host.classList.remove("is-blurred", "is-loading");
        delete host.dataset.nsfw;
        delete host.dataset.revealId;
    }

    function setJobAssetEmpty(host, message) {
        clearJobAssetMedia(host);
        if (!host) {
            return;
        }
        const empty = document.createElement("p");
        empty.className = "job-asset-empty";
        empty.textContent = message || "No media";
        host.append(empty);
    }

    function setJobAssetLoading(host, label) {
        clearJobAssetMedia(host);
        if (!host) {
            return;
        }
        host.classList.add("is-loading");
        const mark = document.createElement("div");
        mark.className = "load-mark is-compact job-asset-load-mark";
        mark.setAttribute("role", "status");
        const ring = document.createElement("span");
        ring.className = "load-mark-ring";
        ring.setAttribute("aria-hidden", "true");
        const logo = document.createElement("img");
        logo.src = scribeLogoSrc();
        logo.alt = "";
        ring.append(logo);
        const text = document.createElement("span");
        text.className = "load-mark-text";
        text.textContent = label || "Loading…";
        mark.append(ring, text);
        host.append(mark);
    }

    function jobAssetRevealId(options) {
        const assetId = Number(options && options.assetId) || 0;
        if (assetId > 0) {
            return revealKey(assetId);
        }
        const custom = options && options.revealId != null ? String(options.revealId).trim() : "";
        return custom;
    }

    function syncJobAssetBlur(host) {
        // Only real media counts — ignore the S-logo inside .load-mark.
        if (!host || !host.querySelector(":scope > img, :scope > video")) {
            return;
        }
        const censor = host.dataset.nsfw === "true";
        const blurOn = Boolean(jobAssetsNsfwBlur);
        const revealId = host.dataset.revealId || "";
        const shown = Boolean(revealId && revealedIds.has(revealId));
        host.classList.toggle("is-blurred", censor && blurOn && !shown);
        const eye = host.querySelector(":scope > .reveal");
        if (eye) {
            eye.hidden = !(censor && blurOn);
            eye.setAttribute("aria-pressed", shown ? "true" : "false");
            eye.setAttribute("aria-label", shown ? "Blur this asset" : "Show this asset");
        }
    }

    function appendJobAssetReveal(host, revealId) {
        if (!host) {
            return;
        }
        const eye = document.createElement("button");
        eye.type = "button";
        eye.className = "reveal";
        eye.hidden = !jobAssetsNsfwBlur;
        eye.setAttribute("aria-pressed", "false");
        eye.setAttribute("aria-label", "Show this asset");
        eye.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" fill="none" stroke="currentColor" stroke-width="2" /><circle cx="12" cy="12" r="3" fill="currentColor" /><path class="reveal-slash" d="M4 20 L20 4" fill="none" stroke="currentColor" stroke-width="2" /></svg>';
        eye.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            if (!revealId) {
                return;
            }
            const next = !revealedIds.has(revealId);
            if (next) {
                revealedIds.add(revealId);
            } else {
                revealedIds.delete(revealId);
            }
            if (activeItem && revealId === revealKey(activeItem.id)) {
                revealed = next;
            }
            applyBlur();
        });
        host.append(eye);
    }

    function presentJobMedia(host, options) {
        const showLoader = Boolean(options && options.showLoader);
        const mediaGen = options && Object.prototype.hasOwnProperty.call(options, "mediaGen")
            ? options.mediaGen
            : null;
        if (showLoader) {
            setJobAssetLoading(host, (options && options.loaderLabel) || "Loading…");
        } else {
            clearJobAssetMedia(host);
        }
        if (!host) {
            if (typeof (options && options.onSettled) === "function") {
                options.onSettled({ ok: false, reason: "missing-host" });
            }
            return;
        }
        const url = options && options.url;
        if (!url) {
            setJobAssetEmpty(host, (options && options.empty) || "No media");
            if (typeof (options && options.onSettled) === "function") {
                options.onSettled({ ok: false, reason: "missing-url" });
            }
            return;
        }
        const isVideo = Boolean(options.isVideo)
            || String(options.mimeType || "").toLowerCase().startsWith("video/")
            || String(options.fileType || "").toLowerCase() === "video";
        const censor = Boolean(options && options.nsfw);
        const revealId = jobAssetRevealId(options);
        let settled = false;
        const settle = (result) => {
            if (settled) {
                return;
            }
            if (mediaGen != null && mediaGen !== jobAssetsMediaGen) {
                return;
            }
            settled = true;
            const loader = host.querySelector(":scope > .load-mark");
            if (loader) {
                loader.remove();
            }
            host.classList.remove("is-loading");
            if (result && result.ok) {
                const media = host.querySelector(":scope > img, :scope > video");
                if (media) {
                    media.hidden = false;
                }
                // NSFW eye only after the media has actually loaded.
                if (censor && !host.querySelector(":scope > .reveal")) {
                    appendJobAssetReveal(host, revealId);
                }
                syncJobAssetBlur(host);
            } else if (showLoader) {
                setJobAssetEmpty(host, (options && options.empty) || "Output unavailable");
            }
            if (typeof (options && options.onSettled) === "function") {
                options.onSettled(result);
            }
        };
        host.dataset.nsfw = censor ? "true" : "false";
        if (revealId) {
            host.dataset.revealId = revealId;
        }
        if (isVideo) {
            const video = document.createElement("video");
            video.controls = true;
            video.playsInline = true;
            video.hidden = showLoader;
            video.addEventListener("loadeddata", () => settle({ ok: true, kind: "video" }), { once: true });
            video.addEventListener("error", () => settle({ ok: false, reason: "media-error" }), { once: true });
            video.src = url;
            host.append(video);
            if (video.readyState >= 2) {
                settle({ ok: true, kind: "video" });
            }
        } else {
            const image = document.createElement("img");
            image.alt = (options && options.alt) || "Job media";
            image.hidden = showLoader;
            image.addEventListener("load", () => settle({ ok: true, kind: "image" }), { once: true });
            image.addEventListener("error", () => settle({ ok: false, reason: "media-error" }), { once: true });
            image.src = url;
            image.addEventListener("click", () => {
                if (host.classList.contains("is-blurred")) {
                    return;
                }
                openLightbox(url, image.alt);
            });
            host.append(image);
            if (image.complete && image.naturalWidth > 0) {
                settle({ ok: true, kind: "image" });
            }
        }
        // Source / non-loader path: show NSFW eye immediately with the media.
        // settle() may already have attached it when the image was cached.
        if (!showLoader && censor && !host.querySelector(":scope > .reveal")) {
            appendJobAssetReveal(host, revealId);
            syncJobAssetBlur(host);
        }
    }

    function beginJobAssetsOutputLoadToast(label) {
        showBatchToast({
            kind: "job-assets-output",
            title: "Loading output…",
            detail: label || "Fetching output image",
            indeterminate: true
        });
    }

    function endJobAssetsOutputLoadToast(ticket, mediaGen, ok) {
        if (ticket !== openJobModalTicket || mediaGen !== jobAssetsMediaGen) {
            return;
        }
        if (!jobSheetOpen() || openJobModalPanel !== "assets") {
            hideBatchToastIf("job-assets-output");
            return;
        }
        if (ok) {
            hideBatchToastIf("job-assets-output");
            return;
        }
        settleBatchToast({
            kind: "job-assets-output",
            state: "error",
            title: "Output unavailable",
            detail: "Could not load the output image.",
            ratio: 1,
            pctText: ""
        });
    }

    function clearJobAssetOutputActions() {
        if (!jobAssetOutputActions) {
            return;
        }
        jobAssetOutputActions.replaceChildren();
        jobAssetOutputActions.hidden = true;
    }

    function clearJobAssetPaneOpenActions() {
        if (jobAssetSourceActions) {
            jobAssetSourceActions.replaceChildren();
            jobAssetSourceActions.hidden = true;
        }
        if (jobAssetOutputOpenActions) {
            jobAssetOutputOpenActions.replaceChildren();
            jobAssetOutputOpenActions.hidden = true;
        }
    }

    function appendJobAssetPaneAction(host, label, onClick) {
        if (!host) {
            return;
        }
        const button = ctaButton({ label: label, tone: "gold", onClick: onClick });
        host.append(button);
        host.hidden = false;
    }

    function renderJobAssetPaneOpenActions(job) {
        clearJobAssetPaneOpenActions();
        if (openJobModalPanel !== "assets" || !job) {
            return;
        }
        // Source pane: Open Source only when a library source asset is present.
        if (!isWorkflowSourcedJob(job) && job.sourceAssetId > 0) {
            appendJobAssetPaneAction(jobAssetSourceActions, "Open Source", () => {
                openJobSourceAsset(job.sourceAssetId);
            });
        }
        // Output pane: Open Saved Asset when the Cloud output is already in the library.
        const savedId = cloudJobSavedAssetId(job);
        if (savedId) {
            appendJobAssetPaneAction(jobAssetOutputOpenActions, "Open Saved Asset", () => {
                openSavedJobAsset(savedId);
            });
        }
    }

    function renderJobAssetOutputActions(job) {
        clearJobAssetOutputActions();
        if (!jobAssetOutputActions
            || openJobModalPanel !== "assets"
            || !cloudJobCanSaveOutput(job)
            || (isProjectModeActive() && activeProject && activeProject.isFinished)) {
            return;
        }
        const saveBtn = ctaButton({
                label: "Save Output To Library",
                tone: "green",
                onClick: () => saveJobOutputFromAssets(job.id)
            });
        jobAssetOutputActions.append(saveBtn);
        jobAssetOutputActions.hidden = false;
    }

    async function renderJobAssetsPanel(job) {
        if (!jobAssetSource || !jobAssetOutput) {
            return;
        }
        const ticket = openJobModalTicket;
        const mediaGen = ++jobAssetsMediaGen;
        clearJobAssetOutputActions();
        renderJobAssetPaneOpenActions(job);
        // Workflow-sourced jobs never couple to a library source asset (even when the
        // workflow was Save-from-asset). Assets pane is output-only.
        const workflowSourced = isWorkflowSourcedJob(job);
        if (jobAssetsCompare) {
            jobAssetsCompare.classList.toggle("is-output-only", workflowSourced);
        }
        if (workflowSourced) {
            clearJobAssetMedia(jobAssetSource);
        } else {
            const sourceNsfw = Boolean(job.sourceIsNsfw);
            if (job.sourceAssetUrl || job.sourceThumbnail) {
                presentJobMedia(jobAssetSource, {
                    url: job.sourceAssetUrl || job.sourceThumbnail,
                    mimeType: job.sourceMimeType,
                    fileType: job.sourceFileType,
                    alt: job.sourceFileName || "Source",
                    nsfw: sourceNsfw,
                    assetId: job.sourceAssetId,
                    mediaGen: mediaGen
                });
            } else if (job.sourceAssetId > 0) {
                setJobAssetEmpty(jobAssetSource, "Loading source…");
                try {
                    const response = await fetch("/api/assets/" + job.sourceAssetId, {
                        signal: jobModalSignal()
                    });
                    if (ticket !== openJobModalTicket || mediaGen !== jobAssetsMediaGen) {
                        return;
                    }
                    if (response.ok) {
                        const detail = normalizeDetail(await response.json());
                        presentJobMedia(jobAssetSource, {
                            url: detail.assetUrl || detail.thumbnail,
                            mimeType: detail.mimeType,
                            fileType: detail.fileType || detail.type,
                            isVideo: detail.type === "video" || detail.isVideo,
                            alt: detail.fileName || "Source",
                            nsfw: Boolean(detail.nsfw),
                            assetId: detail.id || job.sourceAssetId,
                            mediaGen: mediaGen
                        });
                    } else {
                        setJobAssetEmpty(jobAssetSource, "Source unavailable");
                    }
                } catch (error) {
                    if (ticket !== openJobModalTicket
                        || mediaGen !== jobAssetsMediaGen
                        || (error && error.name === "AbortError")) {
                        return;
                    }
                    setJobAssetEmpty(jobAssetSource, "Source unavailable");
                }
            } else {
                setJobAssetEmpty(jobAssetSource, "No source asset");
            }
        }

        const savedId = cloudJobSavedAssetId(job);
        if (savedId) {
            setJobAssetLoading(jobAssetOutput, "Loading output…");
            beginJobAssetsOutputLoadToast("Library asset #" + savedId);
            try {
                const response = await fetch("/api/assets/" + savedId, {
                    signal: jobModalSignal()
                });
                if (ticket !== openJobModalTicket || mediaGen !== jobAssetsMediaGen) {
                    return;
                }
                if (response.ok) {
                    const detail = normalizeDetail(await response.json());
                    presentJobMedia(jobAssetOutput, {
                        url: detail.assetUrl || detail.thumbnail,
                        mimeType: detail.mimeType,
                        fileType: detail.fileType || detail.type,
                        isVideo: detail.type === "video" || detail.isVideo,
                        alt: detail.fileName || "Output",
                        nsfw: Boolean(detail.nsfw),
                        assetId: detail.id || savedId,
                        showLoader: true,
                        loaderLabel: "Loading output…",
                        empty: "Output unavailable",
                        mediaGen: mediaGen,
                        onSettled: (result) => endJobAssetsOutputLoadToast(
                            ticket,
                            mediaGen,
                            Boolean(result && result.ok)
                        )
                    });
                } else {
                    setJobAssetEmpty(jobAssetOutput, "Output unavailable");
                    endJobAssetsOutputLoadToast(ticket, mediaGen, false);
                }
            } catch (error) {
                if (ticket !== openJobModalTicket
                    || mediaGen !== jobAssetsMediaGen
                    || (error && error.name === "AbortError")) {
                    return;
                }
                setJobAssetEmpty(jobAssetOutput, "Output unavailable");
                endJobAssetsOutputLoadToast(ticket, mediaGen, false);
            }
            return;
        }

        const output = Array.isArray(job.outputs)
            ? job.outputs.find((o) => o && o.id)
            : null;
        if (!output) {
            hideBatchToastIf("job-assets-output");
            setJobAssetEmpty(
                jobAssetOutput,
                isCloudJobLive(job) ? "Output pending…" : "No output yet"
            );
            return;
        }
        const outputNsfw = Boolean(job.ingestMeta && job.ingestMeta.isNsfw);
        beginJobAssetsOutputLoadToast(output.name || ("Output " + output.id));
        presentJobMedia(jobAssetOutput, {
            url: "/api/cloud-jobs/" + job.id + "/outputs/"
                + encodeURIComponent(output.id) + "/content",
            mimeType: output.contentType,
            fileType: output.type,
            alt: output.name || "Output",
            nsfw: outputNsfw,
            revealId: "job-output:" + job.id + ":" + output.id,
            showLoader: true,
            loaderLabel: "Loading output…",
            empty: "Output unavailable",
            mediaGen: mediaGen,
            onSettled: (result) => endJobAssetsOutputLoadToast(
                ticket,
                mediaGen,
                Boolean(result && result.ok)
            )
        });
        if (ticket === openJobModalTicket && mediaGen === jobAssetsMediaGen) {
            renderJobAssetOutputActions(job);
        }
    }

    function ensureJobAssetsBlurSwitch() {
        if (!jobAssetsBlurSwitchHost || jobAssetsBlurSwitchWired) {
            return;
        }
        jobAssetsBlurSwitchHost.replaceChildren();
        if (typeof Controls.createSwitch !== "function") {
            return;
        }
        if (typeof Controls.mountSwitch === "function") {
            Controls.mountSwitch(jobAssetsBlurSwitchHost, {
                id: "job-assets-nsfw-blur",
                checked: jobAssetsNsfwBlur,
                nsfw: true,
                labelHtml: "Blur<br>NSFW",
                ariaLabel: "Blur NSFW assets",
                onChange: (checked) => {
                    jobAssetsNsfwBlur = Boolean(checked);
                    if (!checked) {
                        for (const host of [jobAssetSource, jobAssetOutput]) {
                            const revealId = host && host.dataset.revealId;
                            if (revealId) {
                                revealedIds.delete(revealId);
                            }
                        }
                    }
                    syncJobAssetBlur(jobAssetSource);
                    syncJobAssetBlur(jobAssetOutput);
                }
            });
        } else {
            const switchEl = Controls.createSwitch({
                id: "job-assets-nsfw-blur",
                checked: jobAssetsNsfwBlur,
                nsfw: true,
                labelHtml: "Blur<br>NSFW",
                ariaLabel: "Blur NSFW assets",
                onChange: (checked) => {
                    jobAssetsNsfwBlur = Boolean(checked);
                    if (!checked) {
                        for (const host of [jobAssetSource, jobAssetOutput]) {
                            const revealId = host && host.dataset.revealId;
                            if (revealId) {
                                revealedIds.delete(revealId);
                            }
                        }
                    }
                    syncJobAssetBlur(jobAssetSource);
                    syncJobAssetBlur(jobAssetOutput);
                }
            });
            jobAssetsBlurSwitchHost.append(switchEl);
        }
        jobAssetsBlurSwitchWired = true;
    }

    function ensureJobCompareSwitch() {
        if (!jobCompareSwitchHost || jobCompareSwitchWired) {
            return;
        }
        jobCompareSwitchHost.replaceChildren();
        if (typeof Controls.createSwitch !== "function") {
            return;
        }
        const compareSwitchOpts = {
            id: "job-compare-only-changed",
            checked: jobCompareOnlyChanged,
            labelHtml: "Display Only<br>Changed Nodes",
            ariaLabel: "Display only changed nodes",
            onChange: (checked) => {
                jobCompareOnlyChanged = Boolean(checked);
                if (jobComparePairsCache
                    && openJobModalJob
                    && openJobModalPanel === "compare") {
                    renderComparePairs(jobComparePairsCache);
                    return;
                }
                if (openJobModalJob && openJobModalPanel === "compare") {
                    void renderJobComparePanel(openJobModalJob);
                }
            }
        };
        if (typeof Controls.mountSwitch === "function") {
            Controls.mountSwitch(jobCompareSwitchHost, compareSwitchOpts);
        } else {
            const switchEl = Controls.createSwitch(compareSwitchOpts);
            jobCompareSwitchHost.append(switchEl);
        }
        jobCompareSwitchWired = true;
    }

    function appendCompareStringDiff(host, value, otherValue, side) {
        const text = String(value);
        const otherText = otherValue == null ? "" : String(otherValue);
        const parts = JobCompare.diffCompareTokens(
            side === "source" ? text : otherText,
            side === "source" ? otherText : text
        );
        if (!parts) {
            appendStructuredValue(host, text);
            markCompareSideChangedValue(host, side);
            return true;
        }
        const chip = document.createElement("span");
        chip.className = "recipe-value is-diff";
        chip.dataset.searchText = text;
        const keep = side === "source"
            ? (part) => part.type === "equal" || part.type === "del"
            : (part) => part.type === "equal" || part.type === "ins";
        const markClass = side === "source" ? "diff-del" : "diff-ins";
        const markType = side === "source" ? "del" : "ins";
        for (const part of parts) {
            if (!keep(part)) {
                continue;
            }
            if (part.type === "equal") {
                chip.append(document.createTextNode(part.text));
                continue;
            }
            if (part.type !== markType) {
                continue;
            }
            const mark = document.createElement("span");
            mark.className = markClass;
            mark.textContent = part.text;
            chip.append(mark);
        }
        if (!chip.childNodes.length) {
            chip.textContent = text;
        }
        host.append(chip);
        return true;
    }

    function counterpartCompareValue(node, key) {
        if (!node) {
            return undefined;
        }
        if (key === "class_type") {
            return node.classType;
        }
        const inputs = node.inputs && typeof node.inputs === "object" && !Array.isArray(node.inputs)
            ? node.inputs
            : null;
        if (!inputs || !Object.prototype.hasOwnProperty.call(inputs, key)) {
            return undefined;
        }
        return inputs[key];
    }

    function markCompareSideChangedValue(host, side) {
        const markClass = side === "source" ? "diff-del" : "diff-ins";
        const directChip = host.querySelector(":scope > .recipe-value");
        if (directChip) {
            directChip.classList.add(markClass);
            return;
        }
        const arrayItems = host.querySelectorAll(":scope > .node-array > .recipe-value.node-array-item");
        if (arrayItems.length) {
            arrayItems.forEach((chip) => chip.classList.add(markClass));
            return;
        }
        // Nested object grids: avoid word-diff line-through on the whole host.
        host.classList.add("is-changed-block", markClass);
    }

    function buildCompareInputRow(label, value, otherValue, changed, side) {
        const item = document.createElement("li");
        const structured = value !== null && typeof value === "object";
        if (structured || (typeof value === "string" && (value.length > 80 || value.includes("\n")))) {
            item.classList.add("is-multiline");
        }
        if (structured) {
            item.classList.add("is-structured");
        }
        const key = document.createElement("span");
        key.className = "recipe-key";
        key.dataset.searchText = String(label || "");
        key.textContent = label;
        const host = document.createElement("div");
        host.className = "recipe-value-host";
        host.dataset.searchText = searchTextFromValue(value);
        const bothStrings = typeof value === "string"
            && (otherValue === undefined || typeof otherValue === "string");
        if (changed && bothStrings
            && !JobCompare.compareValuesEqual(value, otherValue == null ? "" : otherValue)) {
            appendCompareStringDiff(host, value, otherValue, side);
        } else {
            appendStructuredValue(host, value);
            if (changed) {
                markCompareSideChangedValue(host, side);
            }
        }
        item.dataset.searchText = (key.dataset.searchText + " " + host.dataset.searchText).trim();
        item.append(key, host);
        return item;
    }

    function buildCompareNodeCard(node, otherNode, changedKeys, options) {
        const opts = options || {};
        if (!node) {
            const empty = document.createElement("p");
            empty.className = "job-compare-placeholder";
            empty.textContent = opts.missingLabel || "—";
            return empty;
        }
        const onlyChanged = Boolean(opts.onlyChanged);
        const side = opts.side === "output" ? "output" : "source";
        const section = typeof Controls.createNodeCard === "function"
            ? Controls.createNodeCard({
                variant: "compare",
                title: node.title || node.classType || node.comfyUIId || "Node",
                classType: node.classType || "",
                nodeId: node.comfyUIId || "",
                showClassType: false,
                changed: Boolean(opts.changed)
            })
            : (() => {
                const el = document.createElement("section");
                el.className = "comfy-node node-edit-card" + (opts.changed ? " is-changed" : "");
                const heading = document.createElement("h4");
                heading.className = "comfy-node-title";
                const titleText = document.createElement("span");
                titleText.className = "comfy-node-title-text";
                titleText.textContent = node.title || node.classType || node.comfyUIId || "Node";
                heading.append(titleText);
                if (node.comfyUIId) {
                    const idLabel = document.createElement("span");
                    idLabel.className = "comfy-node-id";
                    idLabel.textContent = "#" + node.comfyUIId;
                    heading.append(idLabel);
                }
                const gridFallback = document.createElement("ul");
                gridFallback.className = "recipe-grid";
                el.append(heading, gridFallback);
                el._grid = gridFallback;
                return el;
            })();
        const grid = section._grid || section.querySelector(".recipe-grid");
        const rows = [];
        if (node.classType) {
            rows.push({
                label: "class_type",
                value: node.classType,
                key: "class_type",
                keep: true
            });
        }
        const inputs = node.inputs && typeof node.inputs === "object" && !Array.isArray(node.inputs)
            ? node.inputs
            : null;
        if (inputs) {
            for (const [key, value] of Object.entries(inputs)) {
                rows.push({ label: key, value: value, key: key });
            }
        } else if (node.inputs != null && node.inputs !== "") {
            rows.push({ label: "inputs", value: node.inputs, key: "inputs" });
        }
        for (const row of rows) {
            if (row.value == null && row.value !== 0) {
                continue;
            }
            const changed = Boolean(changedKeys && changedKeys.has(row.key));
            if (onlyChanged && !row.keep && !changed) {
                continue;
            }
            const otherValue = counterpartCompareValue(otherNode, row.key);
            grid.append(buildCompareInputRow(row.label, row.value, otherValue, changed, side));
        }
        if (!grid.children.length) {
            if (grid.parentNode) {
                grid.remove();
            }
            const none = document.createElement("p");
            none.className = "job-compare-placeholder";
            none.textContent = onlyChanged ? "No changed fields" : "No inputs";
            section.append(none);
            return section;
        }
        return section;
    }

    function renderComparePairs(pairs) {
        if (!jobCompareStack || !JobCompare) {
            return;
        }
        jobCompareStack.replaceChildren();
        const workflowSourced = isWorkflowSourcedJob(openJobModalJob);
        const visible = jobCompareOnlyChanged
            ? pairs.filter((pair) => JobCompare.pairHasChanges(pair))
            : pairs.slice();
        if (!visible.length) {
            const empty = document.createElement("p");
            empty.className = "job-compare-empty";
            empty.textContent = pairs.length
                ? "No changed nodes."
                : "No workflow nodes to compare.";
            jobCompareStack.append(empty);
            return;
        }
        for (const pair of visible) {
            try {
                const changed = JobCompare.pairHasChanges(pair);
                const keys = JobCompare.collectPairHighlightKeys(pair);
                const row = document.createElement("div");
                row.className = "job-compare-row";
                const left = document.createElement("div");
                left.className = "job-compare-cell";
                left.append(buildCompareNodeCard(pair.source, pair.output, keys, {
                    changed: Boolean(pair.source) && changed,
                    onlyChanged: jobCompareOnlyChanged,
                    missingLabel: workflowSourced ? "No workflow node" : "No source node",
                    side: "source"
                }));
                const right = document.createElement("div");
                right.className = "job-compare-cell";
                right.append(buildCompareNodeCard(pair.output, pair.source, keys, {
                    changed: Boolean(pair.output) && changed,
                    onlyChanged: jobCompareOnlyChanged,
                    missingLabel: workflowSourced ? "No submitted node" : "No output node",
                    side: "output"
                }));
                row.append(left, right);
                jobCompareStack.append(row);
            } catch (error) {
                console.warn("[compare] node pair render failed", error);
                const row = document.createElement("div");
                row.className = "job-compare-row";
                const note = document.createElement("p");
                note.className = "job-compare-placeholder";
                note.textContent = "Could not render this node pair.";
                row.append(note);
                jobCompareStack.append(row);
            }
        }
    }

    /**
     * Compare node load result.
     * - null: aborted / stale ticket (ignore)
     * - { ok:true, nodes } : success (nodes may be empty)
     * - { ok:false, message } : user-visible failure (do not treat as empty graph)
     */
    // Nodes-only endpoint for Compare; null/missing source → empty side.
    // Workflow-sourced jobs: DB workflow Prompt (never a source asset).
    async function loadJobCompareSourceNodes(job, ticket) {
        const workflowId = Number(job && job.sourceWorkflowId) || 0;
        if (workflowId > 0) {
            try {
                const response = await fetch("/api/workflows/" + workflowId + "/prompt", {
                    signal: jobModalSignal()
                });
                if (ticket !== openJobModalTicket) {
                    return null;
                }
                if (!response.ok) {
                    return {
                        ok: false,
                        message: "Could not load workflow Prompt for Compare (" + response.status + ")."
                    };
                }
                const data = await response.json();
                const prompt = data && data.prompt && typeof data.prompt === "object"
                    ? data.prompt
                    : null;
                return { ok: true, nodes: JobCompare.nodesFromPromptGraph(prompt) };
            } catch (error) {
                if (ticket !== openJobModalTicket || (error && error.name === "AbortError")) {
                    return null;
                }
                console.warn("[compare] workflow prompt nodes load failed", error);
                return {
                    ok: false,
                    message: "Could not load workflow Prompt for Compare."
                };
            }
        }
        const sourceId = Number(job && job.sourceAssetId) || 0;
        if (sourceId <= 0) {
            return { ok: true, nodes: [] };
        }
        try {
            const response = await fetch("/api/assets/" + sourceId + "/nodes", {
                signal: jobModalSignal()
            });
            if (ticket !== openJobModalTicket) {
                return null;
            }
            if (!response.ok) {
                return {
                    ok: false,
                    message: response.status === 404
                        ? "Source asset nodes were not found."
                        : "Could not load source nodes (" + response.status + ")."
                };
            }
            return {
                ok: true,
                nodes: JobCompare.nodesFromNodesEndpointPayload(await response.json())
            };
        } catch (error) {
            if (ticket !== openJobModalTicket || (error && error.name === "AbortError")) {
                return null;
            }
            console.warn("[compare] source nodes load failed", error);
            return { ok: false, message: "Could not load source nodes." };
        }
    }

    async function loadSubmittedPromptNodes(job, ticket, options) {
        const opts = options || {};
        if (!(job && job.hasPrompt) || !(job && job.id)) {
            return { ok: true, nodes: [] };
        }
        try {
            const response = await fetch("/api/cloud-jobs/" + job.id + "/prompt", {
                signal: jobModalSignal()
            });
            if (ticket !== openJobModalTicket) {
                return null;
            }
            if (!response.ok) {
                return {
                    ok: false,
                    message: opts.failMessage
                        || ("Could not load submitted job Prompt (" + response.status + ").")
                };
            }
            const data = await response.json();
            const prompt = data && data.prompt && typeof data.prompt === "object"
                ? data.prompt
                : null;
            return { ok: true, nodes: JobCompare.nodesFromPromptGraph(prompt) };
        } catch (error) {
            if (ticket !== openJobModalTicket || (error && error.name === "AbortError")) {
                return null;
            }
            console.warn("[compare] submitted job prompt load failed", error);
            return {
                ok: false,
                message: opts.failMessage || "Could not load submitted job Prompt."
            };
        }
    }

    // Asset-sourced jobs: saved output AssetNodes, else submitted job Prompt.
    // Workflow-sourced jobs: always the Prompt submitted for the job (wizard edits).
    async function loadJobCompareOutputNodes(job, ticket) {
        if (isWorkflowSourcedJob(job)) {
            return loadSubmittedPromptNodes(job, ticket, {
                failMessage: "Could not load submitted job Prompt."
            });
        }

        const savedId = cloudJobSavedAssetId(job);
        let savedLoadFailed = false;
        if (savedId) {
            try {
                const response = await fetch("/api/assets/" + savedId + "/nodes", {
                    signal: jobModalSignal()
                });
                if (ticket !== openJobModalTicket) {
                    return null;
                }
                if (response.ok) {
                    const nodes = JobCompare.nodesFromNodesEndpointPayload(await response.json());
                    if (nodes.length) {
                        return { ok: true, nodes: nodes };
                    }
                    // Empty AssetNodes — fall through to prompt when available.
                } else {
                    savedLoadFailed = true;
                }
            } catch (error) {
                if (ticket !== openJobModalTicket || (error && error.name === "AbortError")) {
                    return null;
                }
                console.warn("[compare] saved output nodes load failed", error);
                savedLoadFailed = true;
            }
        }
        if (!(job && job.hasPrompt) || !(job && job.id)) {
            if (savedLoadFailed) {
                return { ok: false, message: "Could not load output nodes." };
            }
            return { ok: true, nodes: [] };
        }
        return loadSubmittedPromptNodes(job, ticket, {
            failMessage: savedLoadFailed
                ? "Could not load output nodes or job prompt."
                : "Could not load job prompt."
        });
    }

    function syncJobCompareLabels(job) {
        const workflowSourced = isWorkflowSourcedJob(job);
        if (jobCompareLabelSource) {
            jobCompareLabelSource.textContent = workflowSourced ? "Workflow" : "Source";
        }
        if (jobCompareLabelOutput) {
            jobCompareLabelOutput.textContent = workflowSourced ? "Submitted" : "Output";
        }
    }

    function jobCompareDataKey(job) {
        return [
            Number(job && job.id) || 0,
            Number(job && job.sourceAssetId) || 0,
            Number(job && job.sourceWorkflowId) || 0,
            cloudJobSavedAssetId(job) || 0,
            job && job.hasPrompt ? 1 : 0,
            String((job && job.status) || "")
        ].join(":");
    }

    function showCompareLoadFailure(message) {
        jobComparePairsCache = null;
        jobCompareCacheKey = "";
        if (!jobCompareStack) {
            return;
        }
        jobCompareStack.replaceChildren();
        const failed = document.createElement("p");
        failed.className = "job-compare-empty";
        failed.textContent = message || "Could not load nodes to compare.";
        jobCompareStack.append(failed);
        showErrorToast(message || "Could not load nodes to compare.", { title: "Compare" });
    }

    async function renderJobComparePanel(job) {
        if (!jobCompareStack) {
            return;
        }
        if (!JobCompare) {
            showCompareLoadFailure("Compare module failed to load. Reload the page.");
            return;
        }
        syncJobCompareLabels(job);
        ensureJobCompareSwitch();
        const ticket = openJobModalTicket;
        const cacheKey = jobCompareDataKey(job);
        if (jobComparePairsCache && jobCompareCacheKey === cacheKey) {
            renderComparePairs(jobComparePairsCache);
            return;
        }
        jobCompareStack.replaceChildren();
        const loading = document.createElement("p");
        loading.className = "job-compare-empty";
        loading.textContent = "Loading nodes…";
        jobCompareStack.append(loading);
        try {
            const [sourceResult, outputResult] = await Promise.all([
                loadJobCompareSourceNodes(job, ticket),
                loadJobCompareOutputNodes(job, ticket)
            ]);
            if (ticket !== openJobModalTicket
                || sourceResult == null
                || outputResult == null) {
                return;
            }
            if (!sourceResult.ok || !outputResult.ok) {
                const parts = [];
                if (!sourceResult.ok && sourceResult.message) {
                    parts.push(sourceResult.message);
                }
                if (!outputResult.ok && outputResult.message) {
                    parts.push(outputResult.message);
                }
                showCompareLoadFailure(parts.join(" ") || "Could not load nodes to compare.");
                return;
            }
            const pairs = JobCompare.matchCompareNodePairs(
                sourceResult.nodes,
                outputResult.nodes
            );
            jobComparePairsCache = pairs;
            jobCompareCacheKey = cacheKey;
            renderComparePairs(pairs);
        } catch (error) {
            if (ticket !== openJobModalTicket) {
                return;
            }
            console.warn("[compare] panel render failed", error);
            showCompareLoadFailure("Could not load nodes to compare.");
        }
    }

    function jobLinksAssetAsOutput(job, assetId) {
        const id = Number(assetId);
        if (!job || !Number.isFinite(id) || id <= 0) {
            return false;
        }
        if (Array.isArray(job.ingestedAssetIds)
            && job.ingestedAssetIds.some((ingested) => Number(ingested) === id)) {
            return true;
        }
        return Number(job.savedAssetId) === id;
    }

    function removeSidebarJobSection() {
        const host = sidebarPanelLinks || sidebarPayload;
        if (!host) {
            return;
        }
        for (const node of Array.from(host.querySelectorAll(".recipe-job"))) {
            node.remove();
        }
    }

    function removeSidebarWorkflowLinkSection() {
        const host = sidebarPanelLinks || sidebarPayload;
        if (!host) {
            return;
        }
        for (const node of Array.from(host.querySelectorAll(".recipe-workflow-link"))) {
            node.remove();
        }
    }

    function renderSidebarJobSection(job, assetId) {
        removeSidebarJobSection();
        const host = sidebarPanelLinks || sidebarPayload;
        if (!host || !job || !jobLinksAssetAsOutput(job, assetId)) {
            sidebarLinkedJobId = 0;
            removeSidebarWorkflowLinkSection();
            return;
        }
        sidebarLinkedJobId = Number(job.id) || 0;
        const workflowSourced = isWorkflowSourcedJob(job);
        // Workflow-sourced output assets: Workflow + Job only (no source-asset link).
        if (workflowSourced) {
            renderSidebarWorkflowLink({
                id: Number(job.sourceWorkflowId) || 0,
                name: job.sourceWorkflowName || ""
            });
        } else {
            removeSidebarWorkflowLinkSection();
        }

        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-job";
        term.dataset.searchText = "Job";
        const title = document.createElement("span");
        title.textContent = "Job";
        const viewJob = sectionAction({
            label: "View",
            ariaLabel: "View job",
            onClick: () => {
                if (sidebarLinkedJobId > 0) {
                    // Job modal on top of the current asset sidebar.
                    setAssetOverJob(false);
                    void openJobSheet(sidebarLinkedJobId);
                }
            }
        });
        term.append(title, viewJob);

        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-job";
        const grid = document.createElement("ul");
        grid.className = "recipe-grid";

        const creditsRow = document.createElement("li");
        const creditsKey = document.createElement("span");
        creditsKey.className = "recipe-key";
        creditsKey.dataset.searchText = "Credits used";
        creditsKey.textContent = "Credits used";
        const creditsHost = document.createElement("div");
        creditsHost.className = "recipe-value-host";
        const creditsValue = document.createElement("span");
        creditsValue.className = "recipe-value";
        const creditsText = job.creditsUsed != null && Number.isFinite(job.creditsUsed)
            ? formatComfyCredits(job.creditsUsed)
            : "—";
        creditsValue.dataset.searchText = creditsText;
        creditsValue.textContent = creditsText;
        creditsHost.dataset.searchText = creditsText;
        creditsHost.append(creditsValue);
        creditsRow.dataset.searchText = "Credits used " + creditsText;
        creditsRow.append(creditsKey, creditsHost);
        grid.append(creditsRow);

        let sourceName = "";
        if (!workflowSourced) {
            const sourceId = Number(job.sourceAssetId) || 0;
            sourceName = job.sourceFileName
                ? String(job.sourceFileName)
                : (sourceId > 0 ? ("#" + sourceId) : "—");
            const sourceRow = document.createElement("li");
            sourceRow.classList.add("is-multiline");
            const sourceKey = document.createElement("span");
            sourceKey.className = "recipe-key";
            sourceKey.dataset.searchText = "Source asset";
            sourceKey.textContent = "Source asset";
            const sourceHost = document.createElement("div");
            sourceHost.className = "recipe-value-host";
            const sourceWrap = document.createElement("div");
            sourceWrap.className = "recipe-job-source";
            const sourceLabel = document.createElement("span");
            sourceLabel.className = "recipe-value recipe-job-source-name";
            sourceLabel.dataset.searchText = sourceName;
            sourceLabel.textContent = sourceName;
            sourceWrap.append(sourceLabel);
            if (sourceId > 0) {
                const viewSource = sectionAction({
                    label: "View",
                    ariaLabel: "View source asset",
                    onClick: () => openSidebarSourceFromJobSection(sourceId)
                });
                sourceWrap.append(viewSource);
            }
            sourceHost.dataset.searchText = sourceName;
            sourceHost.append(sourceWrap);
            sourceRow.dataset.searchText = "Source asset " + sourceName;
            sourceRow.append(sourceKey, sourceHost);
            grid.append(sourceRow);
        }

        detail.append(grid);
        detail.dataset.searchText = [
            "Job",
            creditsText,
            sourceName
        ].join(" ").trim();

        host.prepend(detail);
        host.prepend(term);
    }

    function renderSidebarWorkflowLink(workflow) {
        removeSidebarWorkflowLinkSection();
        const host = sidebarPanelLinks || sidebarPayload;
        if (!host || !workflow || !(Number(workflow.id) > 0)) {
            sidebarLinkedWorkflowId = 0;
            return;
        }
        sidebarLinkedWorkflowId = Number(workflow.id) || 0;
        const name = String(workflow.name || ("Workflow #" + workflow.id));
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-workflow-link";
        term.dataset.searchText = "Workflow";
        const title = document.createElement("span");
        title.textContent = "Workflow";
        const viewBtn = sectionAction({
            label: "View",
            ariaLabel: "View workflow",
            onClick: () => {
                if (sidebarLinkedWorkflowId > 0) {
                    void openWorkflowViewModal(sidebarLinkedWorkflowId);
                }
            }
        });
        term.append(title, viewBtn);
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-workflow-link";
        detail.dataset.searchText = name;
        detail.textContent = name;
        host.append(term, detail);
    }

    function openSidebarSourceFromJobSection(sourceAssetId) {
        const id = Number(sourceAssetId);
        if (!Number.isFinite(id) || id <= 0) {
            return;
        }
        if (activeItem && Number(activeItem.id) > 0) {
            sidebarReturnStack.push({
                id: Number(activeItem.id),
                jobContext: sidebarJobContext
            });
        }
        // Source opens on top of the current output asset sidebar; close restores it.
        void openAsset({ id: id }, null, { jobContext: true, keepReturnStack: true });
    }

    async function refreshSidebarJobSection(assetId) {
        const id = Number(assetId);
        if (!Number.isFinite(id) || id <= 0) {
            sidebarLinkedJobId = 0;
            removeSidebarJobSection();
            return;
        }
        const cached = jobsSheetItems.find((job) => jobLinksAssetAsOutput(job, id));
        if (cached) {
            renderSidebarJobSection(cached, id);
        } else {
            sidebarLinkedJobId = 0;
            removeSidebarJobSection();
            removeSidebarWorkflowLinkSection();
        }
        const ticket = ++sidebarLinkedJobTicket;
        try {
            const response = await fetch("/api/assets/" + id + "/cloud-job");
            if (ticket !== sidebarLinkedJobTicket) {
                return;
            }
            if (response.status === 404) {
                sidebarLinkedJobId = 0;
                removeSidebarJobSection();
                removeSidebarWorkflowLinkSection();
                return;
            }
            if (!response.ok) {
                return;
            }
            const job = normalizeCloudJob(await response.json());
            upsertJobsSheetItem(job);
            if (ticket !== sidebarLinkedJobTicket) {
                return;
            }
            if (!jobLinksAssetAsOutput(job, id)) {
                sidebarLinkedJobId = 0;
                removeSidebarJobSection();
                removeSidebarWorkflowLinkSection();
                return;
            }
            renderSidebarJobSection(job, id);
        } catch (error) {
            // Keep cached Job section if present.
        }
    }

    function collectSafetensorsFilenames(nodes) {
        const found = new Set();
        function walk(value) {
            if (typeof value === "string") {
                const trimmed = value.trim();
                if (!/\.safetensors$/i.test(trimmed)) {
                    return;
                }
                found.add(trimmed);
                const base = trimmed.split(/[/\\]/).pop();
                if (base) {
                    found.add(base);
                }
                return;
            }
            if (Array.isArray(value)) {
                for (const entry of value) {
                    walk(entry);
                }
                return;
            }
            if (value && typeof value === "object") {
                for (const entry of Object.values(value)) {
                    walk(entry);
                }
            }
        }
        for (const node of Array.isArray(nodes) ? nodes : []) {
            walk(node && node.inputs);
        }
        return Array.from(found);
    }

    function removeSidebarUsedModelsSection() {
        const host = sidebarPanelLinks || sidebarPayload;
        if (!host) {
            return;
        }
        for (const node of Array.from(host.querySelectorAll(".recipe-used-models"))) {
            node.remove();
        }
    }

    function renderSidebarUsedModels(matches) {
        removeSidebarUsedModelsSection();
        const host = sidebarPanelLinks || sidebarPayload;
        const list = Array.isArray(matches) ? matches : [];
        if (!host || !list.length) {
            return;
        }
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-model recipe-used-models";
        term.dataset.searchText = "Used models";
        term.textContent = "Used models";
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-model recipe-used-models";
        const grid = document.createElement("ul");
        grid.className = "recipe-grid";
        const searchBits = ["Used models"];
        for (const match of list) {
            const modelId = Number(match.modelId || match.ModelId) || 0;
            const versionId = Number(match.versionId || match.VersionId) || 0;
            const modelName = String(match.modelName || match.ModelName || ("Model #" + modelId));
            const versionName = String(match.versionName || match.VersionName || "");
            const filename = String(match.filename || match.Filename || "");
            const modelType = String(match.modelType || match.ModelType || "");
            const labelParts = [modelName];
            if (versionName) {
                labelParts.push(versionName);
            }
            if (modelType) {
                labelParts.push(modelType);
            }
            const label = labelParts.join(" · ");
            const row = document.createElement("li");
            row.classList.add("is-multiline", "used-model-row");
            const key = document.createElement("span");
            key.className = "recipe-key";
            key.dataset.searchText = filename || modelName;
            key.textContent = filename || "Model";
            const hostValue = document.createElement("div");
            hostValue.className = "recipe-value-host";
            const wrap = document.createElement("div");
            wrap.className = "recipe-job-source";
            const nameEl = document.createElement("span");
            nameEl.className = "recipe-value recipe-job-source-name";
            nameEl.dataset.searchText = label;
            nameEl.textContent = label;
            wrap.append(nameEl);
            if (modelId > 0) {
                const viewBtn = sectionAction({
                    label: "View",
                    ariaLabel: "View model " + modelName,
                    onClick: () => openUsedModelFromAssetLinks(modelId, modelName, versionId)
                });
                wrap.append(viewBtn);
            }
            hostValue.dataset.searchText = label;
            hostValue.append(wrap);
            row.dataset.searchText = [filename, label].join(" ").trim();
            row.append(key, hostValue);
            grid.append(row);
            searchBits.push(filename, label);
        }
        detail.append(grid);
        detail.dataset.searchText = searchBits.join(" ").trim();
        host.append(term, detail);
    }

    function openUsedModelFromAssetLinks(modelId, modelName, versionId) {
        const id = Number(modelId);
        if (!Number.isFinite(id) || id <= 0) {
            return;
        }
        // keepId so Models refresh does not close the sidebar openModel is about to show.
        setDashboardMode("models", { explore: true, keepId: id });
        if (window.__scribeModels && typeof window.__scribeModels.open === "function") {
            window.__scribeModels.open({
                id: id,
                name: modelName || ("Model #" + id),
                latestVersionId: versionId || null,
                versionId: versionId || null
            });
            return;
        }
        showErrorToast("Models library is not ready.", { title: "Used models" });
    }

    async function refreshSidebarUsedModels(item) {
        const ticket = ++sidebarUsedModelsTicket;
        removeSidebarUsedModelsSection();
        const filenames = collectSafetensorsFilenames(item && item.nodes);
        if (!filenames.length) {
            return;
        }
        try {
            const response = await fetch("/api/models/by-filenames", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ filenames: filenames })
            });
            if (ticket !== sidebarUsedModelsTicket) {
                return;
            }
            if (!response.ok) {
                showErrorToast(
                    await errorMessage(response, "Could not match used models."),
                    { title: "Used models" }
                );
                return;
            }
            const matches = await response.json();
            if (ticket !== sidebarUsedModelsTicket) {
                return;
            }
            renderSidebarUsedModels(matches);
            applyPromptSearch(sidebarPayload, sidebarFind.value, sidebarFind);
        } catch (error) {
            if (ticket !== sidebarUsedModelsTicket) {
                return;
            }
            showErrorToast("Could not match used models.", { title: "Used models" });
        }
    }

    function closeSettingsSheet() {
        overlayOpen(settingsSheet, false);
        if (comfyCloudKeyInput) {
            comfyCloudKeyInput.value = "";
        }
        if (!isJobsDashboardActive()) {
            stopComfyCreditsPoll();
        }
    }

    function isJobsDashboardActive() {
        return dashboardMode === "jobs";
    }

    function isWorkflowsDashboardActive() {
        return dashboardMode === "workflows";
    }

    function dashboardModeIndex(mode) {
        if (mode === "workflows") {
            return 1;
        }
        if (mode === "jobs") {
            return 2;
        }
        if (mode === "models") {
            return 3;
        }
        return 0;
    }

    function collapseLibraryMenuPanels() {
        if (filterPanel) {
            filterPanel.hidden = true;
        }
        if (filtersToggle) {
            filtersToggle.setAttribute("aria-expanded", "false");
        }
        if (batchPanel) {
            batchPanel.hidden = true;
        }
        if (batchToggle) {
            batchToggle.setAttribute("aria-expanded", "false");
        }
        if (tagsPanel) {
            tagsPanel.hidden = true;
        }
        if (tagsToggle) {
            tagsToggle.setAttribute("aria-expanded", "false");
        }
    }

    function setDashboardMode(next, options) {
        // Tab changes only from manual mode-switch or Explore — never Rerun/View/Save/Run/modals.
        const allowSwitch = Boolean(options && (options.manual || options.explore));
        const manual = allowSwitch;
        const mode = next === "jobs"
            ? "jobs"
            : next === "workflows"
                ? "workflows"
                : next === "models"
                    ? "models"
                    : "assets";
        if (mode === dashboardMode && !allowSwitch) {
            if (mode === "jobs") {
                void loadJobsSheet();
            } else if (mode === "workflows") {
                void loadWorkflowsSheet();
            } else if (mode === "models" && window.__scribeModels) {
                window.__scribeModels.refresh();
            }
            return;
        }
        if (mode !== dashboardMode && !allowSwitch) {
            return;
        }

        const modeChanged = mode !== dashboardMode;
        dashboardMode = mode;
        // Root data attr drives full-app accent theme CSS vars (Project Mode still wins).
        document.documentElement.dataset.dashboardMode = mode;
        const jobs = mode === "jobs";
        const workflows = mode === "workflows";
        const models = mode === "models";
        viewer.classList.toggle("is-jobs", jobs);
        viewer.classList.toggle("is-workflows", workflows);
        viewer.classList.toggle("is-models", models);

        if (modeAssets) {
            modeAssets.classList.toggle("is-selected", mode === "assets");
            modeAssets.setAttribute("aria-selected", mode === "assets" ? "true" : "false");
        }
        if (modeWorkflows) {
            modeWorkflows.classList.toggle("is-selected", workflows);
            modeWorkflows.setAttribute("aria-selected", workflows ? "true" : "false");
        }
        if (modeJobs) {
            modeJobs.classList.toggle("is-selected", jobs);
            modeJobs.setAttribute("aria-selected", jobs ? "true" : "false");
        }
        const modeModelsBtn = document.querySelector("#mode-models");
        const modeModelsTabEl = modeModelsBtn ? modeModelsBtn.closest(".mode-tab") : null;
        if (modeModelsBtn) {
            modeModelsBtn.classList.toggle("is-selected", models);
            modeModelsBtn.setAttribute("aria-selected", models ? "true" : "false");
        }
        if (modeAssetsTab) {
            modeAssetsTab.classList.toggle("is-selected", mode === "assets");
        }
        if (modeWorkflowsTab) {
            modeWorkflowsTab.classList.toggle("is-selected", workflows);
        }
        if (modeJobsTab) {
            modeJobsTab.classList.toggle("is-selected", jobs);
        }
        if (modeModelsTabEl) {
            modeModelsTabEl.classList.toggle("is-selected", models);
        }
        if (modeSwitch) {
            modeSwitch.dataset.index = String(dashboardModeIndex(mode));
        }

        if (assetsDashboard) {
            assetsDashboard.hidden = mode !== "assets";
        }
        if (workflowsDashboard) {
            workflowsDashboard.hidden = !workflows;
        }
        if (jobsDashboard) {
            jobsDashboard.hidden = !jobs;
        }
        const modelsDashboardEl = document.querySelector("#models-dashboard");
        if (modelsDashboardEl) {
            modelsDashboardEl.hidden = !models;
        }
        if (uploadOpen) {
            uploadOpen.hidden = jobs;
        }

        syncTopSearchEnabled(!jobs);

        if (modeChanged) {
            clearDashboardSearchAndFilters();
            leaveBatchPick();
            leaveSelectMode();
            collapseLibraryMenuPanels();
            closeSidebar();
        }

        // Role panel is Assets-only; keep chrome in sync on every sticky tab switch.
        if (typeof syncProjectModeChrome === "function") {
            syncProjectModeChrome();
        }

        if (jobs) {
            void loadJobsSheet();
            scheduleJobsHistoryPoll();
            void refreshComfyCredits();
            scheduleComfyCreditsPoll();
            return;
        }

        stopComfyCreditsPoll();
        // Keep polling while jobs are still in flight (progress + completion toasts).
        if (!jobsSheetItems.some(isCloudJobLive)) {
            stopJobsHistoryPoll();
        } else {
            scheduleJobsHistoryPoll();
        }

        if (workflows) {
            void loadWorkflowsSheet();
            return;
        }

        if (models) {
            if (window.__scribeModels) {
                if (options && options.explore) {
                    // Used-models Explore: quiet gallery refresh without clobbering openModel.
                    const keepId = options.keepId;
                    window.__scribeModels.refresh({
                        keepId: keepId || undefined,
                        keepOpen: Boolean(keepId),
                        quiet: true
                    });
                    return;
                }
                window.__scribeModels.refresh();
            }
            return;
        }

        // Explore sets filters then refresh() itself — avoid a pre-filter fetch.
        if (options && options.explore) {
            return;
        }

        if (manual || modeChanged) {
            void refresh();
        }
    }

    function clearDashboardSearchAndFilters() {
        appliedSearch = "";
        assetPage = 1;
        if (window.__scribeModels && typeof window.__scribeModels.resetPage === "function") {
            window.__scribeModels.resetPage();
        }
        if (searchInput) {
            searchInput.value = "";
            searchInput.classList.remove("is-empty");
            searchInput.removeAttribute("title");
        }
        const badge = document.querySelector("#search-count");
        if (badge) {
            badge.hidden = true;
        }
        if (typeInput) {
            typeInput.value = "";
        }
        if (tagFilter) {
            tagFilter.value = "";
        }
        if (nsfwHideInput) {
            nsfwHideInput.checked = false;
        }
        if (sidebarFind) {
            sidebarFind.value = "";
            markSearch(sidebarFind, true);
            showFindCount(sidebarFind, 0);
            if (!sidebar.hidden && sidebarPayload) {
                clearSidebarSearchHighlights(sidebarPayload);
                applyPromptSearch(sidebarPayload, "", sidebarFind);
            }
        }
        if (filterPanel) {
            filterPanel.hidden = true;
        }
        if (filtersToggle) {
            filtersToggle.setAttribute("aria-expanded", "false");
        }
    }

    function syncTopSearchEnabled(enabled) {
        if (searchInput) {
            searchInput.disabled = !enabled;
            if (!enabled) {
                searchInput.blur();
            }
        }
        if (searchGo) {
            searchGo.disabled = !enabled;
        }
        if (searchLine) {
            searchLine.classList.toggle("is-disabled", !enabled);
            searchLine.setAttribute("aria-disabled", enabled ? "false" : "true");
        }
        const clearBtn = searchLine && searchLine.querySelector(".search-clear");
        if (clearBtn) {
            clearBtn.disabled = !enabled;
        }
    }

    function openJobsSheet() {
        // Do not switch the global Assets|Workflows|Jobs tab. Refresh only when already on Jobs.
        if (isJobsDashboardActive()) {
            void loadJobsSheet();
            scheduleJobsHistoryPoll();
            void refreshComfyCredits();
            scheduleComfyCreditsPoll();
            return;
        }
        scheduleJobsHistoryPoll();
    }

    function normalizeWorkflow(row) {
        return {
            id: Number(row && (row.id ?? row.Id)) || 0,
            name: (row && (row.name || row.Name)) || "",
            hasPrompt: Boolean(row && (row.hasPrompt ?? row.HasPrompt)),
            hasWorkflow: Boolean(row && (row.hasWorkflow ?? row.HasWorkflow)),
            createdAt: Number(row && (row.createdAt || row.CreatedAt)) || 0,
            updatedAt: Number(row && (row.updatedAt || row.UpdatedAt)) || 0,
            tags: Array.isArray(row && row.tags)
                ? row.tags
                : (Array.isArray(row && row.Tags) ? row.Tags : []),
            prompt: row && (row.prompt ?? row.Prompt) || null,
            workflow: row && (row.workflow ?? row.Workflow) || null
        };
    }

    async function loadWorkflowsSheet() {
        if (!workflowsSheetList) {
            return;
        }
        const ticket = ++workflowsSheetTicket;
        workflowsSheetBusy = true;
        try {
            const params = new URLSearchParams();
            params.set("pageNumber", "1");
            params.set("pageSize", String(PAGE_SIZE));
            if (appliedSearch) {
                params.set("search", appliedSearch);
            }
            // Same navbar Tag filter as Assets (Type / Hide NSFW do not apply to workflows).
            if (tagFilter && tagFilter.value) {
                params.set("tagId", tagFilter.value);
            }
            if (activeProject && activeProject.id > 0) {
                params.set("projectId", String(activeProject.id));
            }
            const response = await fetch("/api/workflows?" + params.toString());
            if (!response.ok) {
                if (ticket !== workflowsSheetTicket) {
                    return;
                }
                showErrorToast(await errorMessage(response, "Could not load workflows."), {
                    title: "Workflows"
                });
                return;
            }
            const payload = await response.json();
            if (ticket !== workflowsSheetTicket) {
                return;
            }
            const rows = Array.isArray(payload && payload.items)
                ? payload.items
                : (Array.isArray(payload && payload.Items) ? payload.Items : []);
            workflowsSheetItems = rows.map(normalizeWorkflow);
            showLibraryCount(Number(payload && (payload.totalCount ?? payload.TotalCount)) || rows.length);
            renderWorkflowsSheet();
        } catch (error) {
            if (ticket !== workflowsSheetTicket) {
                return;
            }
            showErrorToast("Could not load workflows.", { title: "Workflows" });
        } finally {
            if (ticket === workflowsSheetTicket) {
                workflowsSheetBusy = false;
            }
        }
    }

    function renderWorkflowsSheet() {
        if (!workflowsSheetList) {
            return;
        }
        workflowsSheetList.replaceChildren();
        const empty = !workflowsSheetItems.length;
        if (workflowsDashboard) {
            workflowsDashboard.classList.toggle("is-empty", empty);
        }
        if (!workflowsSheetItems.length) {
            if (workflowsSheetEmpty) {
                workflowsSheetEmpty.hidden = false;
            }
            return;
        }
        if (workflowsSheetEmpty) {
            workflowsSheetEmpty.hidden = true;
        }
        for (const workflow of workflowsSheetItems) {
            workflowsSheetList.append(buildWorkflowsSheetItem(workflow));
        }
        if (batchPickBusy && isWorkflowsDashboardActive()) {
            settleBatchPick();
        }
        if (selectMode && isWorkflowsDashboardActive()) {
            settleSelectMode();
        }
    }

    function buildWorkflowsSheetItem(workflow) {
        const tagEntries = (workflow.tags || [])
            .map((tag) => {
                const label = String(tag && (tag.name || tag.Name) || "").trim();
                if (!label) {
                    return null;
                }
                return {
                    text: label,
                    kind: "custom",
                    color: tag && (tag.color || tag.Color) || "",
                    id: tag && (tag.id || tag.Id)
                };
            })
            .filter(Boolean);
        let tagsExtra = null;
        if (tagEntries.length) {
            tagsExtra = document.createElement("div");
            tagsExtra.className = "tags jobs-sheet-tags";
            for (const entry of tagEntries) {
                tagsExtra.append(createTag(entry, false));
            }
        }
        const bits = [];
        if (workflow.hasPrompt) {
            bits.push("Prompt");
        }
        if (workflow.hasWorkflow) {
            bits.push("Workflow");
        }
        const flags = document.createElement("span");
        flags.className = "jobs-sheet-status";
        flags.textContent = bits.join(" · ") || "Empty";
        const time = document.createElement("span");
        time.className = "jobs-sheet-time";
        time.textContent = formatUploadDate(workflow.updatedAt || workflow.createdAt);
        const pickWorkflowRow = () => {
            const row = workflowsSheetList
                && workflowsSheetList.querySelector(
                    '.jobs-sheet-item[data-id="' + workflow.id + '"]'
                );
            if (!row) {
                return;
            }
            if (batchPickBusy && isWorkflowsDashboardActive()) {
                togglePick(row);
                return;
            }
            if (selectMode && isWorkflowsDashboardActive()) {
                toggleSelection(row);
            }
        };
        const actions = [
            {
                label: "View",
                tone: "gold",
                onClick: () => {
                    if ((batchPickBusy || selectMode) && isWorkflowsDashboardActive()) {
                        pickWorkflowRow();
                        return;
                    }
                    void openWorkflowViewModal(workflow.id);
                }
            }
        ];
        if (workflow.hasPrompt && comfyCloudConfigured) {
            actions.push({
                label: "Run",
                tone: "gold",
                onClick: () => {
                    if ((batchPickBusy || selectMode) && isWorkflowsDashboardActive()) {
                        pickWorkflowRow();
                        return;
                    }
                    void openCloudWizard(workflow, { source: "workflow" });
                }
            });
        }
        const row = Controls.createSheetListItem({
            name: workflow.name || ("Workflow #" + workflow.id),
            className: "is-workflow",
            dataset: { workflowId: workflow.id, id: workflow.id },
            nameExtras: tagsExtra ? [tagsExtra] : [],
            metaNodes: [flags, time],
            actions: actions,
            onMainClick: () => {
                if (batchPickBusy && isWorkflowsDashboardActive()) {
                    togglePick(row);
                } else if (selectMode && isWorkflowsDashboardActive()) {
                    toggleSelection(row);
                }
            }
        });
        row.append(checkButton(row));
        if (
            (batchPickBusy && batchPicked.has(row.dataset.id))
            || (selectMode && selectedIds.has(row.dataset.id))
        ) {
            row.classList.add("is-picked");
        }
        return row;
    }

    function workflowNameFromJsonFileName(fileName) {
        let base = String(fileName || "").replace(/\.json$/i, "").trim();
        if (!base) {
            return "";
        }
        if (base.length > 50) {
            base = base.slice(0, 50);
        }
        if (base.length < 5) {
            // Clamp to min 5 so Add can succeed without retyping short stems.
            base = (base + "-----").slice(0, 5);
        }
        return base;
    }

    function syncWorkflowUploadNameVisibility() {
        const multi = workflowUploadFiles.length >= 2;
        if (workflowUploadNameSection) {
            workflowUploadNameSection.hidden = multi;
        }
        if (!workflowUploadName) {
            return;
        }
        if (multi || !workflowUploadFiles.length) {
            // Batch keeps server RandomName(); clear the single-name field.
            workflowUploadName.value = "";
            return;
        }
        // Single file: autofill from filename (strip .json, clamp 5–50).
        workflowUploadName.value = workflowNameFromJsonFileName(
            workflowUploadFiles[0] && workflowUploadFiles[0].name
        );
    }

    function renderWorkflowUploadQueue() {
        if (!workflowUploadQueueEl) {
            return;
        }
        workflowUploadQueueEl.replaceChildren();
        if (!workflowUploadFiles.length) {
            workflowUploadQueueEl.hidden = true;
            syncWorkflowUploadNameVisibility();
            return;
        }
        workflowUploadQueueEl.hidden = false;
        for (const file of workflowUploadFiles) {
            const li = document.createElement("li");
            li.textContent = file.name || "workflow.json";
            workflowUploadQueueEl.append(li);
        }
        syncWorkflowUploadNameVisibility();
    }

    function setWorkflowUploadFiles(files) {
        workflowUploadFiles = Array.from(files || []).filter((file) => file && file.size >= 0);
        renderWorkflowUploadQueue();
    }

    function openWorkflowUpload() {
        if (typeof projectModeBlocksAdd === "function" && projectModeBlocksAdd()) {
            return;
        }
        if (!workflowUploadDialog) {
            return;
        }
        workflowUploadFiles = [];
        if (workflowUploadFile) {
            workflowUploadFile.value = "";
        }
        if (workflowUploadName) {
            workflowUploadName.value = "";
        }
        if (workflowUploadDrop) {
            workflowUploadDrop.classList.remove("is-dragover");
        }
        clearEditorTags(workflowUploadForm);
        renderWorkflowUploadQueue();
        workflowUploadDialog.hidden = false;
    }

    function closeWorkflowUpload() {
        if (!workflowUploadDialog) {
            return;
        }
        workflowUploadDialog.hidden = true;
        workflowUploadFiles = [];
        if (workflowUploadFile) {
            workflowUploadFile.value = "";
        }
        if (workflowUploadName) {
            workflowUploadName.value = "";
        }
        if (workflowUploadDrop) {
            workflowUploadDrop.classList.remove("is-dragover");
        }
        clearEditorTags(workflowUploadForm);
        renderWorkflowUploadQueue();
    }

    function classifyWorkflowJson(parsed) {
        if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) {
            return { kind: "invalid" };
        }
        const hasPromptKey = Object.prototype.hasOwnProperty.call(parsed, "Prompt")
            || Object.prototype.hasOwnProperty.call(parsed, "prompt");
        const hasWorkflowKey = Object.prototype.hasOwnProperty.call(parsed, "Workflow")
            || Object.prototype.hasOwnProperty.call(parsed, "workflow");
        if (hasPromptKey || hasWorkflowKey) {
            return {
                kind: "envelope",
                prompt: parsed.Prompt ?? parsed.prompt,
                workflow: parsed.Workflow ?? parsed.workflow
            };
        }
        if (Array.isArray(parsed.nodes) && Array.isArray(parsed.links)) {
            return { kind: "ui", workflow: parsed };
        }
        // API Prompt: object of node entries with class_type.
        const values = Object.values(parsed);
        if (values.some((node) => node && typeof node === "object" && !Array.isArray(node)
            && (node.class_type || node.classType))) {
            return { kind: "prompt", prompt: parsed };
        }
        return { kind: "invalid" };
    }

    async function submitWorkflowUpload(event) {
        if (event) {
            event.preventDefault();
        }
        if (!workflowUploadFiles.length) {
            showErrorToast("Choose at least one .json workflow.", { title: "Add workflows" });
            return;
        }
        const tags = tagsOf(workflowUploadForm);
        if (workflowUploadFiles.length === 1) {
            const name = String(workflowUploadName && workflowUploadName.value || "").trim();
            if (name.length < 5 || name.length > 50) {
                showErrorToast("Workflow name must be 5–50 characters.", { title: "Add workflows" });
                return;
            }
            try {
                const text = await workflowUploadFiles[0].text();
                let parsed;
                try {
                    parsed = JSON.parse(text);
                } catch (error) {
                    showErrorToast("JSON is not valid.", { title: "Add workflows" });
                    return;
                }
                const classified = classifyWorkflowJson(parsed);
                if (classified.kind === "invalid") {
                    showErrorToast("JSON is not an API Prompt, UI Workflow, or Scribe envelope.", {
                        title: "Add workflows"
                    });
                    return;
                }
                const body = { name: name, tags: tags };
                if (classified.kind === "envelope") {
                    if (classified.prompt != null) {
                        body.prompt = classified.prompt;
                    }
                    if (classified.workflow != null) {
                        body.workflow = classified.workflow;
                    }
                } else if (classified.kind === "ui") {
                    body.workflow = classified.workflow;
                } else {
                    body.prompt = classified.prompt;
                }
                showBatchToast({
                    kind: "workflow-add",
                    title: "Adding workflow…",
                    detail: name,
                    indeterminate: true
                });
                const response = await fetch("/api/workflows", {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(body)
                });
                if (!response.ok) {
                    hideBatchToastIf("workflow-add");
                    showErrorToast(await errorMessage(response, "Could not add workflow."), {
                        title: "Add workflows"
                    });
                    return;
                }
                const created = await response.json();
                const createdId = Number(created && (created.id ?? created.Id)) || 0;
                closeWorkflowUpload();
                settleBatchToast({
                    kind: "workflow-add",
                    state: "success",
                    title: "Workflow added",
                    detail: name,
                    ratio: 1,
                    pctText: "100%"
                });
                if (typeof autoLinkNewMembersToActiveProject === "function") {
                    await autoLinkNewMembersToActiveProject("workflow", [createdId]);
                }
                void loadWorkflowsSheet();
            } catch (error) {
                hideBatchToastIf("workflow-add");
                showErrorToast("Could not add workflow.", { title: "Add workflows" });
            }
            return;
        }

        const data = new FormData();
        for (const file of workflowUploadFiles) {
            data.append("Files", file, file.name || "workflow.json");
        }
        for (const tag of tags) {
            data.append("Tags", tag);
        }
        closeWorkflowUpload();
        showBatchToast({
            kind: "workflow-add",
            title: "Adding workflows…",
            detail: workflowUploadFiles.length + " files",
            indeterminate: true
        });
        try {
            const response = await fetch("/api/workflows/batch", {
                method: "POST",
                body: data
            });
            if (!response.ok) {
                hideBatchToastIf("workflow-add");
                showErrorToast(await errorMessage(response, "Could not add workflows."), {
                    title: "Add workflows"
                });
                return;
            }
            const result = await response.json();
            const items = Array.isArray(result && result.items)
                ? result.items
                : (Array.isArray(result && result.Items) ? result.Items : []);
            const errors = Array.isArray(result && result.errors)
                ? result.errors
                : (Array.isArray(result && result.Errors) ? result.Errors : []);
            if (errors.length && !items.length) {
                settleBatchToast({
                    kind: "workflow-add",
                    state: "error",
                    title: "Add failed",
                    detail: errors.length + " workflow" + (errors.length === 1 ? "" : "s") + " failed.",
                    ratio: 0,
                    pctText: "0%"
                });
            } else if (errors.length) {
                settleBatchToast({
                    kind: "workflow-add",
                    state: "partial",
                    title: "Partially added",
                    detail: items.length + " added, " + errors.length + " failed.",
                    ratio: items.length / (items.length + errors.length),
                    pctText: items.length + "/" + (items.length + errors.length)
                });
            } else {
                settleBatchToast({
                    kind: "workflow-add",
                    state: "success",
                    title: "Workflows added",
                    detail: items.length === 1
                        ? "1 workflow added."
                        : items.length + " workflows added.",
                    ratio: 1,
                    pctText: "100%"
                });
            }
            if (typeof autoLinkNewMembersToActiveProject === "function") {
                const createdIds = items
                    .map((row) => Number(row && (row.id ?? row.Id)) || 0)
                    .filter((id) => id > 0);
                await autoLinkNewMembersToActiveProject("workflow", createdIds);
            }
            void loadWorkflowsSheet();
        } catch (error) {
            hideBatchToastIf("workflow-add");
            showErrorToast("Could not add workflows.", { title: "Add workflows" });
        }
    }

    function selectWorkflowPanel(panelId) {
        const selected = panelId === "nodes" ? "nodes" : "info";
        openWorkflowViewPanel = selected;
        for (const button of workflowNavButtons) {
            button.setAttribute(
                "aria-pressed",
                (button.dataset.workflowPanel || "") === selected ? "true" : "false"
            );
        }
        for (const panel of workflowPanels) {
            panel.hidden = (panel.dataset.workflowPanel || "") !== selected;
        }
        syncWorkflowEditChrome();
        if (selected === "nodes" && openWorkflowView) {
            renderWorkflowNodesPanel(openWorkflowView);
        }
    }

    function setWorkflowEditing(on) {
        workflowEditing = Boolean(on);
        if (workflowViewDialog) {
            workflowViewDialog.classList.toggle("is-editing", workflowEditing);
        }
        syncWorkflowEditChrome();
    }

    function syncWorkflowEditChrome() {
        const editing = workflowEditing;
        if (workflowViewEdit) {
            // Edit is Info-only; Nodes stay read-only. Project Mode Edit is tags-only.
            workflowViewEdit.hidden = editing || openWorkflowViewPanel !== "info";
        }
        if (workflowViewSave) {
            workflowViewSave.hidden = !editing;
            workflowViewSave.disabled = workflowEditBusy;
        }
        if (workflowViewDiscard) {
            workflowViewDiscard.hidden = !editing;
            workflowViewDiscard.disabled = workflowEditBusy;
        }
        // Run/Export/Delete live in the head with Edit — Info-only, hidden while editing.
        const showWorkflowActions = !editing && openWorkflowViewPanel === "info";
        if (workflowViewRun) {
            workflowViewRun.disabled = editing || workflowEditBusy;
        }
        if (workflowViewExport) {
            workflowViewExport.hidden = !showWorkflowActions;
            workflowViewExport.disabled = editing || workflowEditBusy;
        }
        if (workflowViewAddProject) {
            const showAddProject = showWorkflowActions && !isProjectModeActive();
            workflowViewAddProject.hidden = !showAddProject;
            workflowViewAddProject.disabled = !showAddProject || editing || workflowEditBusy;
        }
        if (workflowViewDelete) {
            workflowViewDelete.hidden = !showWorkflowActions;
            workflowViewDelete.disabled = editing || workflowEditBusy;
        }
        if (workflowInfoActions) {
            workflowInfoActions.hidden = !showWorkflowActions;
        }
        if (workflowInfoView) {
            workflowInfoView.hidden = editing && openWorkflowViewPanel === "info";
        }
        if (workflowEditForm) {
            workflowEditForm.hidden = !(editing && openWorkflowViewPanel === "info");
        }
        syncProjectModeTagsOnlyEdit();
        syncWorkflowViewTagsVisibility();
    }

    function syncWorkflowViewTagsVisibility() {
        if (!workflowViewTags) {
            return;
        }
        const show = Boolean(
            openWorkflowView
            && !workflowEditing
            && openWorkflowViewPanel === "info"
            && Array.isArray(workflowViewTags._entries)
            && workflowViewTags._entries.length > 0
        );
        workflowViewTags.hidden = !show;
        if (show) {
            requestAnimationFrame(() => layoutTagRow(workflowViewTags));
        }
    }

    function renderWorkflowInfoFields(detail) {
        if (!workflowInfoFields) {
            return;
        }
        workflowInfoFields.replaceChildren();
        appendInfoSection(workflowInfoFields, "Workflow", "recipe-file", (grid) => {
            appendInfoFieldRow(grid, "Id", detail.id || "—");
            appendInfoFieldRow(grid, "Prompt", detail.hasPrompt ? "Yes" : "No");
            appendInfoFieldRow(grid, "UI Workflow", detail.hasWorkflow ? "Yes" : "No");
            if (detail.updatedAt || detail.createdAt) {
                appendInfoFieldRow(
                    grid,
                    "Updated",
                    formatUploadDate(detail.updatedAt || detail.createdAt)
                );
            }
        });
        // Save-from-asset is fire-and-forget: no asset backlink on the workflow row.
    }

    function paintWorkflowViewHeader(detail) {
        if (workflowViewName) {
            workflowViewName.textContent = detail.name || ("Workflow #" + detail.id);
        }
        if (workflowViewTags) {
            const tagEntries = (detail.tags || [])
                .map((tag) => {
                    const text = String(tag && (tag.name || tag.Name) || "").trim();
                    if (!text) {
                        return null;
                    }
                    return {
                        text: text,
                        kind: "custom",
                        color: tag && (tag.color || tag.Color) || "",
                        id: tag && (tag.id || tag.Id)
                    };
                })
                .filter(Boolean);
            fillTagRow(workflowViewTags, tagEntries, false);
            workflowViewTags.classList.add("sidebar-tags");
        }
        syncWorkflowViewTagsVisibility();
        renderWorkflowInfoFields(detail);
        if (workflowViewFlags) {
            workflowViewFlags.hidden = true;
        }
        if (workflowViewRun) {
            workflowViewRun.hidden = !(detail.hasPrompt && comfyCloudConfigured);
        }
    }

    function parseWorkflowPromptObject(detail) {
        const raw = detail && detail.prompt;
        if (!raw) {
            return null;
        }
        if (typeof raw === "object" && !Array.isArray(raw)) {
            return raw;
        }
        if (typeof raw === "string" && raw.trim()) {
            try {
                const parsed = JSON.parse(raw);
                return parsed && typeof parsed === "object" && !Array.isArray(parsed)
                    ? parsed
                    : null;
            } catch (error) {
                return null;
            }
        }
        return null;
    }

    function renderWorkflowNodesPanel(detail) {
        if (!workflowNodesPayload) {
            return;
        }
        workflowNodesPayload.replaceChildren();
        const prompt = parseWorkflowPromptObject(detail);
        const nodes = prompt && JobCompare && typeof JobCompare.nodesFromPromptGraph === "function"
            ? JobCompare.nodesFromPromptGraph(prompt)
            : [];
        if (!nodes.length) {
            const empty = document.createElement("p");
            empty.className = "settings-hint";
            empty.textContent = detail && detail.hasPrompt
                ? "No nodes could be parsed from this Prompt."
                : "This workflow has no Prompt nodes.";
            workflowNodesPayload.append(empty);
            return;
        }
        // Flat node cards only — no outer "ComfyUI Nodes" expand/collapse group.
        const body = document.createElement("div");
        body.className = "comfy-nodes-body";
        for (const node of nodes) {
            body.append(buildComfyNodeSubsection(node));
        }
        workflowNodesPayload.append(body);
    }

    function enterWorkflowEdit() {
        if (!openWorkflowView
            || workflowEditing
            || workflowEditBusy
            || openWorkflowViewPanel !== "info") {
            return;
        }
        if (workflowEditName) {
            workflowEditName.value = openWorkflowView.name || "";
        }
        loadEditorTags(workflowEditForm, openWorkflowView);
        setWorkflowEditing(true);
        if (isProjectModeActive()) {
            // Tags-only: keep focus in the tag editor, not the locked name field.
            const tagInput = workflowEditForm
                && workflowEditForm.querySelector(".tag-editor-field input");
            if (tagInput) {
                tagInput.focus();
            }
        } else if (workflowEditName) {
            workflowEditName.focus();
            workflowEditName.select();
        }
    }

    function discardWorkflowEdit() {
        if (!workflowEditing || workflowEditBusy) {
            return;
        }
        clearEditorTags(workflowEditForm);
        if (workflowEditName) {
            workflowEditName.value = "";
        }
        setWorkflowEditing(false);
    }

    async function submitWorkflowEdit() {
        if (!openWorkflowView || !workflowEditing || workflowEditBusy) {
            return;
        }
        const id = Number(openWorkflowView.id) || 0;
        if (!(id > 0)) {
            return;
        }
        const tagsOnly = isProjectModeActive();
        const name = tagsOnly
            ? String(openWorkflowView.name || "").trim()
            : String(workflowEditName && workflowEditName.value || "").trim();
        if (name.length < 5 || name.length > 50) {
            showErrorToast("Workflow name must be 5–50 characters.", { title: "Edit workflow" });
            return;
        }
        const tags = tagsOf(workflowEditForm);
        const body = {
            name: name,
            tags: tags
        };
        workflowEditBusy = true;
        syncWorkflowEditChrome();
        showBatchToast({
            kind: "workflow-edit",
            title: tagsOnly ? "Saving tags…" : "Saving workflow…",
            detail: name,
            indeterminate: true
        });
        try {
            const response = await fetch("/api/workflows/" + id, {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                hideBatchToastIf("workflow-edit");
                showErrorToast(await errorMessage(response, "Could not save workflow."), {
                    title: "Edit workflow"
                });
                return;
            }
            const detailResponse = await fetch("/api/workflows/" + id);
            if (!detailResponse.ok) {
                hideBatchToastIf("workflow-edit");
                showErrorToast(await errorMessage(detailResponse, "Saved, but reload failed."), {
                    title: "Edit workflow"
                });
                // Still exit edit; list refresh may pick up changes.
                setWorkflowEditing(false);
                if (isWorkflowsDashboardActive()) {
                    void loadWorkflowsSheet();
                }
                return;
            }
            const detail = normalizeWorkflow(await detailResponse.json());
            openWorkflowView = detail;
            clearEditorTags(workflowEditForm);
            setWorkflowEditing(false);
            paintWorkflowViewHeader(detail);
            if (openWorkflowViewPanel === "nodes") {
                renderWorkflowNodesPanel(detail);
            }
            if (isWorkflowsDashboardActive()) {
                void loadWorkflowsSheet();
            }
            settleBatchToast({
                kind: "workflow-edit",
                state: "success",
                title: "Workflow updated",
                detail: "Saved “" + (detail.name || name) + "”."
            });
        } catch (error) {
            hideBatchToastIf("workflow-edit");
            showErrorToast("Could not save workflow.", { title: "Edit workflow" });
        } finally {
            workflowEditBusy = false;
            syncWorkflowEditChrome();
        }
    }

    async function openWorkflowViewModal(workflowId) {
        const id = Number(workflowId);
        if (!workflowViewDialog || !(id > 0)) {
            return;
        }
        try {
            const response = await fetch("/api/workflows/" + id);
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not load workflow."), {
                    title: "Workflow"
                });
                return;
            }
            const detail = normalizeWorkflow(await response.json());
            openWorkflowView = detail;
            setWorkflowEditing(false);
            paintWorkflowViewHeader(detail);
            if (workflowNodesPayload) {
                workflowNodesPayload.replaceChildren();
            }
            selectWorkflowPanel("info");
            overlayOpen(workflowViewDialog, true);
            if (workflowViewClose) {
                workflowViewClose.focus();
            }
        } catch (error) {
            showErrorToast("Could not load workflow.", { title: "Workflow" });
        }
    }

    function closeWorkflowView() {
        if (!workflowViewDialog) {
            return;
        }
        overlayOpen(workflowViewDialog, false);
        openWorkflowView = null;
        openWorkflowViewPanel = "info";
        setWorkflowEditing(false);
        clearEditorTags(workflowEditForm);
        if (workflowEditName) {
            workflowEditName.value = "";
        }
        if (workflowNodesPayload) {
            workflowNodesPayload.replaceChildren();
        }
        if (workflowInfoFields) {
            workflowInfoFields.replaceChildren();
        }
        if (workflowViewTags) {
            workflowViewTags.replaceChildren();
            workflowViewTags._entries = [];
            workflowViewTags.hidden = true;
        }
    }

    async function exportLibraryWorkflow(workflow) {
        if (!workflow || !(workflow.id > 0)) {
            return;
        }
        if (typeof window.showSaveFilePicker !== "function") {
            // Fallback: navigate for download.
            window.location.href = "/api/workflows/" + workflow.id + "/export";
            return;
        }
        showBatchToast({
            kind: "workflow-export",
            title: "Exporting workflow…",
            detail: workflow.name || ("#" + workflow.id),
            indeterminate: true
        });
        const responsePromise = fetch("/api/workflows/" + workflow.id + "/export");
        let handle;
        try {
            try {
                handle = await window.showSaveFilePicker({
                    suggestedName: (workflow.name || "workflow") + ".json",
                    excludeAcceptAllOption: true,
                    types: [{
                        description: "JSON",
                        accept: { "application/json": [".json"] }
                    }]
                });
            } catch (error) {
                responsePromise.catch(() => {});
                hideBatchToastIf("workflow-export");
                if (error && error.name === "AbortError") {
                    return;
                }
                showErrorToast("The workflow could not be saved.", { title: "Export failed" });
                return;
            }
            const response = await responsePromise;
            if (!response.ok) {
                await discardSavedFile(handle);
                hideBatchToastIf("workflow-export");
                showErrorToast(await errorMessage(response, "Could not export workflow."), {
                    title: "Export failed"
                });
                return;
            }
            const text = await response.text();
            const writable = await handle.createWritable();
            await writable.write(new Blob([text], { type: "application/json" }));
            await writable.close();
            settleBatchToast({
                kind: "workflow-export",
                state: "success",
                title: "Exported",
                detail: "Workflow exported.",
                ratio: 1,
                pctText: "100%"
            });
        } catch (error) {
            await discardSavedFile(handle);
            hideBatchToastIf("workflow-export");
            showErrorToast("Could not export workflow.", { title: "Export failed" });
        }
    }

    function openWorkflowSaveDialog() {
        if (!workflowSaveDialog || !activeItem || !hasPromptMeta(activeItem)) {
            return;
        }
        if (typeof projectModeBlocksAdd === "function" && projectModeBlocksAdd()) {
            return;
        }
        if (workflowSaveName) {
            const base = String(activeItem.fileName || "workflow").replace(/\.[^.]+$/, "");
            const candidate = (base || "workflow").slice(0, 50);
            workflowSaveName.value = candidate.length >= 5 ? candidate : (candidate + "-wf");
        }
        workflowSaveDialog.hidden = false;
        if (workflowSaveName) {
            workflowSaveName.focus();
            workflowSaveName.select();
        }
    }

    function closeWorkflowSaveDialog() {
        if (!workflowSaveDialog) {
            return;
        }
        workflowSaveDialog.hidden = true;
        if (workflowSaveName) {
            workflowSaveName.value = "";
        }
    }

    async function submitWorkflowSave(event) {
        if (event) {
            event.preventDefault();
        }
        if (!activeItem || !(activeItem.id > 0)) {
            return;
        }
        const name = String(workflowSaveName && workflowSaveName.value || "").trim();
        if (name.length < 5 || name.length > 50) {
            showErrorToast("Workflow name must be 5–50 characters.", { title: "Save workflow" });
            return;
        }
        showBatchToast({
            kind: "workflow-save",
            title: "Saving workflow…",
            detail: name,
            indeterminate: true
        });
        try {
            const response = await fetch("/api/assets/" + activeItem.id + "/workflows", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ name: name })
            });
            if (!response.ok) {
                hideBatchToastIf("workflow-save");
                showErrorToast(await errorMessage(response, "Could not save workflow."), {
                    title: "Save workflow"
                });
                return;
            }
            const saved = normalizeWorkflow(await response.json());
            closeWorkflowSaveDialog();
            settleBatchToast({
                kind: "workflow-save",
                state: "success",
                title: "Workflow saved",
                detail: "Saved as “" + (saved.name || name) + "”."
            });
            // Unfinished Project Mode: link the new workflow (junction only).
            if (typeof autoLinkNewMembersToActiveProject === "function" && saved && saved.id) {
                await autoLinkNewMembersToActiveProject("workflow", [saved.id]);
            }
            // No Links backlink — save-from-asset is fire-and-forget.
            if (isWorkflowsDashboardActive()) {
                void loadWorkflowsSheet();
            }
        } catch (error) {
            hideBatchToastIf("workflow-save");
            showErrorToast("Could not save workflow.", { title: "Save workflow" });
        }
    }

    function normalizeCloudJob(job) {
        const ingest = job && (job.ingestMeta || job.IngestMeta) || null;
        const outputs = Array.isArray(job && job.outputs)
            ? job.outputs
            : (Array.isArray(job && job.Outputs) ? job.Outputs : []);
        const ingestedRaw = Array.isArray(job && job.ingestedAssetIds)
            ? job.ingestedAssetIds
            : (Array.isArray(job && job.IngestedAssetIds) ? job.IngestedAssetIds : []);
        const ingestedAssetIds = ingestedRaw
            .map((id) => Number(id))
            .filter((id) => Number.isFinite(id) && id > 0);
        const readInt = (camel, pascal) => {
            const raw = job && (job[camel] ?? job[pascal]);
            if (raw == null || raw === "") {
                return null;
            }
            const value = typeof raw === "number" ? raw : Number(raw);
            return Number.isFinite(value) ? value : null;
        };
        const sourceWorkflowId = Number(job && (job.sourceWorkflowId || job.SourceWorkflowId)) || 0;
        // Workflow-sourced jobs are not coupled to a library source asset — strip any
        // leaked SourceAssetId / thumb fields (e.g. workflow Save-from-asset lineage).
        const workflowSourced = sourceWorkflowId > 0;
        const sourceAssetId = workflowSourced
            ? 0
            : (Number(job && (job.sourceAssetId || job.SourceAssetId)) || 0);
        return {
            id: Number(job && (job.id ?? job.Id)) || 0,
            cloudJobId: (job && (job.cloudJobId || job.CloudJobId)) || "",
            sourceAssetId: sourceAssetId,
            sourceWorkflowId: sourceWorkflowId,
            sourceWorkflowName: (job && (job.sourceWorkflowName || job.SourceWorkflowName)) || "",
            status: String((job && job.status) || "").toLowerCase(),
            progress: typeof (job && job.progress) === "number" ? job.progress : null,
            progressMessage: (job && (job.progressMessage || job.ProgressMessage)) || "",
            progressStep: readInt("progressStep", "ProgressStep"),
            progressSteps: readInt("progressSteps", "ProgressSteps"),
            progressNodesDone: readInt("progressNodesDone", "ProgressNodesDone"),
            progressNodesTotal: readInt("progressNodesTotal", "ProgressNodesTotal"),
            progressCurrentNode:
                (job && (job.progressCurrentNode || job.ProgressCurrentNode)) || "",
            progressCurrentNodeClass:
                (job && (job.progressCurrentNodeClass || job.ProgressCurrentNodeClass)) || "",
            errorMessage: (job && (job.errorMessage || job.ErrorMessage)) || "",
            createdAt: Number(job && (job.createdAt || job.CreatedAt)) || 0,
            updatedAt: Number(job && (job.updatedAt || job.UpdatedAt)) || 0,
            hasPrompt: Boolean(job && (job.hasPrompt ?? job.HasPrompt)),
            sourceFileName: workflowSourced
                ? ""
                : ((job && (job.sourceFileName || job.SourceFileName)) || ""),
            sourceAssetStorageKey: workflowSourced
                ? ""
                : ((job && (job.sourceAssetStorageKey || job.SourceAssetStorageKey)) || ""),
            sourceAssetUrl: workflowSourced
                ? ""
                : filerUrl(
                    (job && (job.sourceAssetStorageKey || job.SourceAssetStorageKey)) || ""
                ),
            sourceThumbnailStorageKey: workflowSourced
                ? ""
                : ((job && (job.sourceThumbnailStorageKey || job.SourceThumbnailStorageKey)) || ""),
            sourceThumbnail: workflowSourced
                ? ""
                : filerUrl(
                    (job && (job.sourceThumbnailStorageKey || job.SourceThumbnailStorageKey)) || ""
                ),
            sourceMimeType: workflowSourced
                ? ""
                : ((job && (job.sourceMimeType || job.SourceMimeType)) || ""),
            sourceFileType: workflowSourced
                ? ""
                : ((job && (job.sourceFileType || job.SourceFileType)) || ""),
            sourceIsNsfw: workflowSourced
                ? false
                : Boolean(job && (job.sourceIsNsfw ?? job.SourceIsNsfw)),
            ingestedAssetIds: ingestedAssetIds,
            savedAssetId: ingestedAssetIds.length ? ingestedAssetIds[0] : 0,
            outputs: outputs.filter((o) => o && (o.id || o.Id)).map((o) => ({
                id: o.id || o.Id,
                name: o.name || o.Name || "",
                type: o.type || o.Type || "",
                contentType: o.contentType || o.ContentType || "",
                sizeBytes: o.sizeBytes || o.SizeBytes || null,
                url: o.url || o.Url || ""
            })),
            ingestMeta: {
                tags: Array.isArray(ingest && ingest.tags) ? ingest.tags.slice() : [],
                isNsfw: Boolean(ingest && (ingest.isNsfw ?? ingest.IsNsfw)),
                comment: (ingest && (ingest.comment || ingest.Comment)) || null
            },
            creditsUsed: (() => {
                const raw = job && (job.creditsUsed ?? job.CreditsUsed);
                const value = typeof raw === "number" ? raw : Number(raw);
                return Number.isFinite(value) ? value : null;
            })()
        };
    }

    function isCloudJobTerminalFailure(status) {
        const value = String(status || "").toLowerCase();
        return value === "failed"
            || value === "canceled"
            || value === "cancelled"
            || value === "expired"
            || value === "error";
    }

    function isCloudJobLive(job) {
        const status = String((job && job.status) || "").toLowerCase();
        // Failed / canceled / expired stay terminal — never keep polling or auto-retry.
        return Boolean(status)
            && status !== "succeeded"
            && !isCloudJobTerminalFailure(status);
    }

    function cloudJobCanSaveOutput(job) {
        return String((job && job.status) || "").toLowerCase() === "succeeded"
            && !cloudJobSavedAssetId(job)
            && Array.isArray(job.outputs)
            && job.outputs.some((o) => o && o.id);
    }

    function cloudJobSavedAssetId(job) {
        const id = Number(job && (job.savedAssetId || (job.ingestedAssetIds && job.ingestedAssetIds[0])));
        return Number.isFinite(id) && id > 0 ? id : 0;
    }

    function cloudJobCanCancel(job) {
        const status = String((job && job.status) || "").toLowerCase();
        return status === "queued"
            || status === "pending"
            || status === "running";
    }

    async function loadJobsSheet() {
        if (!jobsSheetList) {
            return;
        }
        const ticket = ++jobsSheetTicket;
        jobsSheetBusy = true;
        try {
            const jobParams = new URLSearchParams();
            jobParams.set("limit", "50");
            if (activeProject && activeProject.id > 0) {
                jobParams.set("projectId", String(activeProject.id));
            }
            const response = await fetch("/api/cloud-jobs?" + jobParams.toString());
            if (!response.ok) {
                if (ticket !== jobsSheetTicket) {
                    return;
                }
                showErrorToast(await errorMessage(response, "Could not load job history."), {
                    title: "Jobs"
                });
                return;
            }
            const payload = await response.json();
            if (ticket !== jobsSheetTicket) {
                return;
            }
            const rows = Array.isArray(payload) ? payload : [];
            jobsSheetItems = rows.map(normalizeCloudJob);
            pruneJobsSheetItems();
            renderJobsSheet();
            scheduleJobsHistoryPoll();
        } catch (error) {
            if (ticket !== jobsSheetTicket) {
                return;
            }
            showErrorToast("Could not load job history.", { title: "Jobs" });
        } finally {
            if (ticket === jobsSheetTicket) {
                jobsSheetBusy = false;
            }
        }
    }

    function renderJobsSheet(options) {
        if (!jobsSheetList) {
            return;
        }
        const progressOnly = Boolean(options && options.progressOnly);
        if (progressOnly && tryPatchJobsSheetProgress()) {
            return;
        }
        jobsSheetList.replaceChildren();
        const empty = !jobsSheetItems.length;
        if (jobsDashboard) {
            jobsDashboard.classList.toggle("is-empty", empty);
        }
        if (!jobsSheetItems.length) {
            if (jobsSheetEmpty) {
                jobsSheetEmpty.hidden = false;
            }
            return;
        }
        if (jobsSheetEmpty) {
            jobsSheetEmpty.hidden = true;
        }

        for (const job of jobsSheetItems) {
            jobsSheetList.append(buildJobsSheetItem(job));
        }
    }

    function tryPatchJobsSheetProgress() {
        if (!jobsSheetList || !jobsSheetList.children.length) {
            return false;
        }
        const existing = Array.from(jobsSheetList.querySelectorAll(".jobs-sheet-item[data-job-id]"));
        if (existing.length !== jobsSheetItems.length) {
            return false;
        }
        for (let i = 0; i < jobsSheetItems.length; i += 1) {
            const job = jobsSheetItems[i];
            const row = existing[i];
            if (!row || Number(row.dataset.jobId) !== Number(job.id)) {
                return false;
            }
            const wasLive = row.querySelector(".jobs-sheet-progress") != null;
            const isLive = isCloudJobLive(job);
            const wasSaved = row.classList.contains("is-saved");
            const isSaved = Boolean(cloudJobSavedAssetId(job));
            if (wasLive !== isLive || wasSaved !== isSaved) {
                return false;
            }
            const statusEl = row.querySelector(".jobs-sheet-status");
            if (!statusEl) {
                return false;
            }
            statusEl.dataset.status = job.status || "unknown";
            const ratio = cloudProgressRatio(job);
            let statusLabel = job.status || "unknown";
            if (isLive && job.progressMessage) {
                statusLabel = job.progressMessage;
            } else if (isLive && ratio != null) {
                statusLabel = (job.status || "running") + " · " + Math.round(ratio * 100) + "%";
            } else if (isCloudJobTerminalFailure(job.status) && job.errorMessage) {
                statusLabel = job.errorMessage;
            }
            statusEl.textContent = statusLabel;
            if (!isLive) {
                continue;
            }
            const progress = row.querySelector(".jobs-sheet-progress");
            if (!progress) {
                return false;
            }
            progress.classList.toggle("is-indeterminate", ratio == null);
            const overallFill = progress.querySelector(
                '.jobs-sheet-progress-row[data-kind="overall"] .jobs-sheet-progress-fill'
            );
            const overallCaption = progress.querySelector(
                '.jobs-sheet-progress-row[data-kind="overall"] .jobs-sheet-progress-caption'
            );
            if (overallFill) {
                overallFill.style.width = ratio == null ? "35%" : (Math.round(ratio * 100) + "%");
            }
            if (overallCaption) {
                overallCaption.textContent = ratio == null
                    ? "Overall"
                    : ("Overall " + Math.round(ratio * 100) + "%");
            }
            const stepFill = progress.querySelector(
                '.jobs-sheet-progress-row[data-kind="step"] .jobs-sheet-progress-fill'
            );
            const stepCaption = progress.querySelector(
                '.jobs-sheet-progress-row[data-kind="step"] .jobs-sheet-progress-caption'
            );
            const stepRatio = cloudStepProgressRatio(job);
            if (stepFill && (stepRatio != null
                || (job.progressStep != null && job.progressSteps != null && job.progressSteps > 0)
                || (job.progressNodesDone != null && job.progressNodesTotal != null && job.progressNodesTotal > 0))) {
                let nextRatio = stepRatio == null ? 0 : stepRatio;
                let nextCaption = "Step";
                if (job.progressStep != null && job.progressSteps != null) {
                    nextCaption = (job.progressCurrentNodeClass
                        ? (job.progressCurrentNodeClass + " ")
                        : "")
                        + job.progressStep + "/" + job.progressSteps;
                } else if (job.progressNodesDone != null && job.progressNodesTotal != null) {
                    nextCaption = "Nodes " + job.progressNodesDone + "/" + job.progressNodesTotal;
                    nextRatio = Math.max(0, Math.min(1, job.progressNodesDone / job.progressNodesTotal));
                }
                stepFill.style.width = Math.round(nextRatio * 100) + "%";
                if (stepCaption) {
                    stepCaption.textContent = nextCaption;
                }
            }
        }
        return true;
    }

    function buildJobsSheetItem(job) {
        const row = document.createElement("article");
        row.className = "jobs-sheet-item";
        row.dataset.jobId = String(job.id);
        const savedAssetId = cloudJobSavedAssetId(job);
        if (savedAssetId) {
            row.classList.add("is-saved");
        }

        // Jobs list is text-only — no source thumbs (asset or workflow).
        const main = document.createElement("div");
        main.className = "jobs-sheet-main";
        const nameRow = document.createElement("div");
        nameRow.className = "jobs-sheet-name-row";
        const name = document.createElement("p");
        name.className = "jobs-sheet-name";
        // Jobs list title is the Comfy Cloud job id (unique), not source name.
        name.textContent = job.cloudJobId
            || (job.id ? ("#" + job.id) : "Job");
        nameRow.append(name);
        if (savedAssetId) {
            const savedMark = document.createElement("span");
            savedMark.className = "jobs-sheet-saved-mark";
            savedMark.title = "Saved to library";
            savedMark.textContent = "Saved";
            nameRow.append(savedMark);
        }
        const meta = document.createElement("div");
        meta.className = "jobs-sheet-meta";
        const status = document.createElement("span");
        status.className = "jobs-sheet-status";
        status.dataset.status = job.status || "unknown";
        const ratio = cloudProgressRatio(job);
        let statusLabel = job.status || "unknown";
        if (isCloudJobLive(job) && job.progressMessage) {
            statusLabel = job.progressMessage;
        } else if (isCloudJobLive(job) && ratio != null) {
            statusLabel = (job.status || "running") + " · " + Math.round(ratio * 100) + "%";
        } else if (isCloudJobTerminalFailure(job.status) && job.errorMessage) {
            statusLabel = job.errorMessage;
        }
        status.textContent = statusLabel;
        const time = document.createElement("span");
        time.className = "jobs-sheet-time";
        time.textContent = formatUploadDate(job.createdAt);
        meta.append(status, time);
        if (job.creditsUsed != null && Number.isFinite(job.creditsUsed)) {
            const credits = document.createElement("span");
            credits.className = "jobs-sheet-credits";
            credits.textContent = formatComfyCredits(job.creditsUsed) + " credits";
            meta.append(credits);
        }
        if (isCloudJobLive(job)) {
            // Live rows: Cancel aligns with the title row; progress stays full-width below.
            // Project Mode: jobs are read-only — no Cancel.
            row.classList.add("is-live");
            if (cloudJobCanCancel(job) && !isProjectModeActive()) {
                const cancelBtn = ctaButton({
                        label: "Cancel",
                        tone: "red",
                        className: "jobs-sheet-cancel",
                        onClick: () => cancelCloudJobFromHistory(job.id)
                    });
                nameRow.append(cancelBtn);
            }
        }
        main.append(nameRow, meta);
        if (isCloudJobLive(job)) {
            const progress = document.createElement("div");
            progress.className = "jobs-sheet-progress";
            if (ratio == null) {
                progress.classList.add("is-indeterminate");
            }
            const overallPct = ratio == null ? null : Math.round(ratio * 100);
            const overallCaption = overallPct == null
                ? "Overall"
                : ("Overall " + overallPct + "%");
            appendJobsProgressRow(progress, {
                kind: "overall",
                caption: overallCaption,
                ratio: ratio
            });
            const stepRatio = cloudStepProgressRatio(job);
            if (stepRatio != null
                || (job.progressStep != null && job.progressSteps != null && job.progressSteps > 0)) {
                const stepCaption = (job.progressCurrentNodeClass
                    ? (job.progressCurrentNodeClass + " ")
                    : "")
                    + (job.progressStep != null && job.progressSteps != null
                        ? (job.progressStep + "/" + job.progressSteps)
                        : "Step");
                appendJobsProgressRow(progress, {
                    kind: "step",
                    caption: stepCaption,
                    ratio: stepRatio == null ? 0 : stepRatio
                });
            } else if (job.progressNodesDone != null
                && job.progressNodesTotal != null
                && job.progressNodesTotal > 0) {
                appendJobsProgressRow(progress, {
                    kind: "step",
                    caption: "Nodes " + job.progressNodesDone + "/" + job.progressNodesTotal,
                    ratio: Math.max(
                        0,
                        Math.min(1, job.progressNodesDone / job.progressNodesTotal)
                    )
                });
            }
            main.append(progress);
            row.append(main);
            return row;
        }
        row.append(main);

        const actions = document.createElement("div");
        actions.className = "jobs-sheet-actions";
        const viewBtn = ctaButton({
                label: "View",
                tone: "gold",
                onClick: () => openJobSheet(job.id)
            });
        actions.append(viewBtn);
        row.append(actions);
        return row;
    }

    function openSavedJobAsset(assetId) {
        // Same as source: keep Jobs selected; sidebar has no next/previous.
        openJobSourceAsset(assetId);
    }

    function openJobSourceAsset(assetId) {
        const id = Number(assetId);
        if (!Number.isFinite(id) || id <= 0) {
            return;
        }
        // Stay on Jobs; open sidebar above the job modal when it is already open.
        if (jobSheet && !jobSheet.hidden) {
            setAssetOverJob(true);
        }
        void openAsset({ id: id }, null, { jobContext: true });
    }

    function pruneJobsSheetItems() {
        if (jobsSheetItems.length > JOBS_SHEET_MAX) {
            jobsSheetItems.length = JOBS_SHEET_MAX;
        }
        pruneToastedJobCompletions();
    }

    function pruneToastedJobCompletions() {
        if (toastedJobCompletions.size <= TOASTED_JOB_MAX) {
            // Drop ids that are no longer in the visible history when over half full.
            if (toastedJobCompletions.size <= TOASTED_JOB_MAX / 2) {
                return;
            }
        }
        const keep = new Set(jobsSheetItems.map((row) => Number(row && row.id)).filter((id) => id > 0));
        for (const id of Array.from(toastedJobCompletions)) {
            if (!keep.has(id)) {
                toastedJobCompletions.delete(id);
            }
        }
        while (toastedJobCompletions.size > TOASTED_JOB_MAX) {
            const first = toastedJobCompletions.values().next().value;
            toastedJobCompletions.delete(first);
        }
    }

    function rememberToastedJob(id) {
        if (!Number.isFinite(id) || id <= 0) {
            return;
        }
        toastedJobCompletions.add(id);
        pruneToastedJobCompletions();
    }

    function upsertJobsSheetItem(job) {
        const normalized = normalizeCloudJob(job);
        const index = jobsSheetItems.findIndex((row) => row.id === normalized.id);
        if (index >= 0) {
            jobsSheetItems[index] = normalized;
        } else {
            jobsSheetItems.unshift(normalized);
            pruneJobsSheetItems();
        }
        if (isJobsDashboardActive()) {
            renderJobsSheet();
        }
        if (isCloudJobLive(normalized)) {
            scheduleJobsHistoryPoll();
        }
    }

    function stopJobsHistoryPoll() {
        if (jobsHistoryPollTimer) {
            window.clearTimeout(jobsHistoryPollTimer);
            jobsHistoryPollTimer = 0;
        }
        jobsHistoryPollPaused = false;
    }

    function scheduleJobsHistoryPoll() {
        stopJobsHistoryPoll();
        // Drive progress bars whenever any job is still in-flight (Jobs tab or not).
        const live = jobsSheetItems.filter(isCloudJobLive);
        if (!live.length) {
            return;
        }
        if (document.hidden) {
            jobsHistoryPollPaused = true;
            return;
        }
        jobsHistoryPollTimer = window.setTimeout(() => {
            void pollJobsHistoryLive();
        }, 2000);
    }

    async function pollJobsHistoryLive() {
        if (document.hidden) {
            jobsHistoryPollPaused = true;
            return;
        }
        const live = jobsSheetItems.filter(isCloudJobLive);
        if (!live.length) {
            return;
        }

        let changed = false;
        let membershipChanged = false;
        for (const job of live) {
            // Avoid dual GET /api/cloud-jobs/{id} while Run's dedicated poller owns this job.
            if (cloudPollJobId > 0 && Number(job.id) === Number(cloudPollJobId)) {
                continue;
            }
            try {
                const response = await fetch("/api/cloud-jobs/" + job.id);
                if (!response.ok) {
                    continue;
                }
                const previous = jobsSheetItems.find((row) => row.id === job.id) || job;
                const next = normalizeCloudJob(await response.json());
                const index = jobsSheetItems.findIndex((row) => row.id === next.id);
                if (index >= 0) {
                    const wasLive = isCloudJobLive(previous);
                    const isLive = isCloudJobLive(next);
                    jobsSheetItems[index] = next;
                    changed = true;
                    if (wasLive !== isLive
                        || Boolean(cloudJobSavedAssetId(previous)) !== Boolean(cloudJobSavedAssetId(next))) {
                        membershipChanged = true;
                    }
                }
                maybeToastJobCompletion(previous, next);
            } catch (error) {
                // Keep polling other live jobs.
            }
        }

        if (changed && isJobsDashboardActive()) {
            renderJobsSheet({ progressOnly: !membershipChanged });
        }
        if (changed && openJobModalJob && jobSheetOpen()) {
            const updatedOpen = jobsSheetItems.find((row) => row.id === openJobModalJob.id);
            // Remount only when THIS job's payload changed — never because another live job ticked.
            if (updatedOpen && !cloudJobsEqualForModal(openJobModalJob, updatedOpen)) {
                openJobModalJob = updatedOpen;
                if (openJobModalPanel === "info") {
                    void renderJobInfoPanel(updatedOpen);
                    renderJobInfoActions(updatedOpen);
                } else {
                    renderJobSheet(updatedOpen);
                }
            }
        }
        scheduleJobsHistoryPoll();
    }

    async function cancelCloudJobFromHistory(jobId) {
        const id = Number(jobId);
        if (!Number.isFinite(id) || id <= 0 || jobsActionBusy) {
            return;
        }
        jobsActionBusy = true;
        try {
            const response = await fetch("/api/cloud-jobs/" + id + "/cancel", {
                method: "POST"
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not cancel the job."), {
                    title: "Cancel job"
                });
                return;
            }
            const job = normalizeCloudJob(await response.json());
            // upsertJobsSheetItem already re-renders the Jobs sheet when active.
            upsertJobsSheetItem(job);
            if (openJobModalJob && openJobModalJob.id === job.id) {
                openJobModalJob = job;
                renderJobSheet(job);
            }
            const idDone = Number(job.id);
            if (Number.isFinite(idDone) && idDone > 0
                && (String(job.status || "").toLowerCase() === "canceled"
                    || String(job.status || "").toLowerCase() === "cancelled")) {
                rememberToastedJob(idDone);
            }
            const status = String(job.status || "").toLowerCase();
            const detail = status === "canceled" || status === "cancelled"
                ? "Job canceled."
                : (status === "canceling"
                    ? "Cancel requested — waiting for Comfy to stop."
                    : ("Job is now " + (job.status || "updated") + "."));
            showInfoToast(detail, {
                title: "Cancel job",
                success: true
            });
            scheduleJobsHistoryPoll();
        } catch (error) {
            showErrorToast("Could not cancel the job.", { title: "Cancel job" });
        } finally {
            jobsActionBusy = false;
        }
    }

    function maybeToastJobCompletion(previous, next) {
        if (!next || !next.id) {
            return;
        }
        const prevLive = isCloudJobLive(previous);
        const status = String((next && next.status) || "").toLowerCase();
        if (!prevLive) {
            return;
        }
        if (status === "succeeded") {
            toastJobCompleted(next);
            void refreshComfyCredits();
            return;
        }
        if (status === "canceled" || status === "cancelled") {
            // Cancel path already toasts; avoid a second "Job failed" toast.
            rememberToastedJob(Number(next.id));
            return;
        }
        if (isCloudJobTerminalFailure(status)) {
            toastJobFailed(next);
        }
    }

    function toastJobCompleted(job) {
        const id = Number(job && job.id);
        if (!Number.isFinite(id) || id <= 0 || toastedJobCompletions.has(id)) {
            return;
        }
        rememberToastedJob(id);
        const detail = job.sourceFileName
            ? (job.sourceFileName + " finished.")
            : "Cloud run finished.";
        showInfoToast(detail, {
            title: "Job complete",
            success: true,
            actionLabel: "View",
            onAction: () => openJobSheet(id)
        });
    }

    function toastJobFailed(job) {
        const id = Number(job && job.id);
        if (!Number.isFinite(id) || id <= 0 || toastedJobCompletions.has(id)) {
            return;
        }
        rememberToastedJob(id);
        showErrorToast(job.errorMessage || ("Cloud job " + (job.status || "failed") + "."), {
            title: "Job failed"
        });
    }

    async function rerunCloudJobFromHistory(jobId) {
        if (jobsActionBusy || cloudRunBusy || cloudWizardLoading) {
            return;
        }
        const existing = jobsSheetItems.find((row) => row.id === Number(jobId));
        jobsActionBusy = true;
        const rerunDetail = (JobCompare && typeof JobCompare.jobSourceDisplayName === "function" && existing)
            ? JobCompare.jobSourceDisplayName(existing)
            : ((existing && (existing.sourceWorkflowName || existing.sourceFileName)) || "Preparing runner");
        showBatchToast({
            kind: "cloud-prompt",
            title: "Loading Prompt…",
            detail: rerunDetail,
            indeterminate: true
        });
        try {
            const response = await fetch("/api/cloud-jobs/" + jobId + "/prompt");
            if (!response.ok) {
                hideBatchToastIf("cloud-prompt");
                showErrorToast(await errorMessage(response, "Could not load stored Prompt."), {
                    title: "Rerun"
                });
                return;
            }
            const data = await response.json();
            const prompt = data && data.prompt && typeof data.prompt === "object"
                ? structuredClone(data.prompt)
                : null;
            if (!prompt) {
                hideBatchToastIf("cloud-prompt");
                showErrorToast("This job has no stored Prompt for Rerun.", { title: "Rerun" });
                return;
            }
            const workflowId = Number(existing && existing.sourceWorkflowId) || 0;
            if (workflowId > 0) {
                const item = {
                    id: workflowId,
                    name: (existing && existing.sourceWorkflowName)
                        || ("Workflow #" + workflowId),
                    hasPrompt: true
                };
                hideBatchToastIf("cloud-prompt");
                await openCloudWizard(item, { source: "workflow", prompt: prompt });
            } else {
                const assetId = Number(data.assetId || (existing && existing.sourceAssetId) || 0);
                const item = {
                    id: assetId,
                    fileName: (existing && existing.sourceFileName) || ("Asset #" + assetId),
                    hasPrompt: true
                };
                hideBatchToastIf("cloud-prompt");
                await openCloudWizard(item, { prompt: prompt });
            }
        } catch (error) {
            hideBatchToastIf("cloud-prompt");
            showErrorToast("Could not load stored Prompt.", { title: "Rerun" });
        } finally {
            jobsActionBusy = false;
        }
    }

    function selectSettingsPanel(panelId) {
        const selected = panelId || "comfy-cloud";
        for (const button of settingsNavButtons) {
            button.setAttribute("aria-pressed", button.dataset.settingsPanel === selected ? "true" : "false");
        }
        for (const panel of settingsPanels) {
            panel.hidden = panel.dataset.settingsPanel !== selected;
        }
        if (selected === "comfy-cloud") {
            void refreshComfyCloudSettings();
            void refreshComfyCredits();
            scheduleComfyCreditsPoll();
            if (comfyCloudBaseInput) {
                comfyCloudBaseInput.focus();
            } else if (comfyCloudKeyInput) {
                comfyCloudKeyInput.focus();
            }
        } else {
            if (!isJobsDashboardActive()) {
                stopComfyCreditsPoll();
            }
            if (selected === "civitai") {
                if (window.__scribeModels) {
                    window.__scribeModels.refreshSettings();
                }
                const civitaiKey = document.querySelector("#civitai-key");
                if (civitaiKey) {
                    civitaiKey.focus();
                }
            } else if (selected === "server") {
                void refreshServerStatus({ force: true });
                void loadServerTabCloseSettings();
                if (serverShutdown) {
                    serverShutdown.focus();
                }
            }
        }
    }

    function applyServerStatusView(state, detail) {
        serverStatusState = state || "checking";
        const label = detail || (
            serverStatusState === "ready" ? "Online"
                : serverStatusState === "degraded" ? "Storage down"
                    : serverStatusState === "offline" ? "Offline"
                        : "Checking…"
        );
        if (serverStatusLabel) {
            serverStatusLabel.textContent = label;
        }
        if (serverStatusOpen) {
            serverStatusOpen.dataset.state = serverStatusState;
            serverStatusOpen.title = "Server status: " + label;
        }
        if (jobServerStatusLabel) {
            jobServerStatusLabel.textContent = label;
        }
        if (jobServerStatusOpen) {
            jobServerStatusOpen.dataset.state = serverStatusState;
            jobServerStatusOpen.title = "Server status: " + label;
        }
        if (workflowServerStatusLabel) {
            workflowServerStatusLabel.textContent = label;
        }
        if (workflowServerStatusOpen) {
            workflowServerStatusOpen.dataset.state = serverStatusState;
            workflowServerStatusOpen.title = "Server status: " + label;
        }
        if (projectServerStatusLabel) {
            projectServerStatusLabel.textContent = label;
        }
        if (projectServerStatusOpen) {
            projectServerStatusOpen.dataset.state = serverStatusState;
            projectServerStatusOpen.title = "Server status: " + label;
        }
        if (serverSettingsStatus) {
            serverSettingsStatus.dataset.state = serverStatusState;
            serverSettingsStatus.textContent = label
                + (serverStatusState === "ready"
                    ? " — Scribe and Seaweed are up."
                    : serverStatusState === "degraded"
                        ? " — Scribe is up; Seaweed storage is not ready."
                        : serverStatusState === "offline"
                            ? " — Cannot reach the Scribe host."
                            : "");
        }
        if (serverShutdown) {
            serverShutdown.disabled = serverShutdownBusy || serverStatusState === "offline";
        }
    }

    function normalizeTabCloseMode(mode) {
        const value = String(mode || "").trim().toLowerCase();
        if (value === "shutdown" || value === "ask") {
            return value;
        }
        return "keep";
    }

    function applyTabCloseMode(mode, options) {
        options = options || {};
        serverTabCloseMode = normalizeTabCloseMode(mode);
        const sessionApi = window.ScribeSession;
        if (sessionApi && typeof sessionApi.setTabCloseMode === "function") {
            sessionApi.setTabCloseMode(serverTabCloseMode);
        }
        if (serverTabCloseControl && typeof serverTabCloseControl.setValue === "function") {
            serverTabCloseControl.setValue(serverTabCloseMode, true);
        }
        if (serverSettingsIntro) {
            if (serverTabCloseMode === "shutdown") {
                serverSettingsIntro.textContent =
                    "Closing this tab stops Scribe and Seaweed. Use Shutdown below to stop them without closing the tab.";
            } else if (serverTabCloseMode === "ask") {
                serverSettingsIntro.textContent =
                    "Closing this tab asks whether to shut down or keep running. Use Shutdown below to stop Scribe any time.";
            } else {
                serverSettingsIntro.textContent =
                    "Closing this tab leaves Scribe running in the background. Use Shutdown below to stop Scribe and Seaweed storage.";
            }
        }
        if (options.toast) {
            const label = TAB_CLOSE_OPTIONS.find((row) => row.value === serverTabCloseMode);
            showInfoToast(
                label && label.description
                    ? label.description
                    : "Tab close setting saved.",
                { title: "Server", success: true }
            );
        }
    }

    function showTabCloseAskPrompt() {
        if (removalKind === "tab-close-ask" && confirmDialog && !confirmDialog.hidden) {
            return;
        }
        showConfirm(
            "tab-close-ask",
            "Close this tab?",
            "Shut down Scribe and Seaweed, or keep the server running after this tab closes?",
            "Shut down",
            "Keep running"
        );
    }

    async function resolveTabCloseAsk(decision) {
        const sessionApi = window.ScribeSession;
        const resolved = sessionApi && typeof sessionApi.resolveAskPrompt === "function"
            ? sessionApi.resolveAskPrompt(decision)
            : decision;
        // Clear kind before closeConfirm so cancel path does not overwrite the decision.
        removalKind = "library";
        closeConfirm();
        if (resolved === "shutdown") {
            await runServerShutdown();
            return;
        }
        if (resolved === "keep") {
            showInfoToast("You can close the tab now — Scribe will keep running.", {
                title: "Keep running",
                success: true
            });
        }
    }

    function mountServerTabCloseControl() {
        if (!serverTabCloseHost || serverTabCloseControl) {
            return;
        }
        if (typeof Controls.createSegmentedControl !== "function") {
            return;
        }
        serverTabCloseControl = Controls.createSegmentedControl({
            ariaLabel: "When this tab closes",
            value: serverTabCloseMode,
            options: TAB_CLOSE_OPTIONS,
            onChange: (value) => {
                void saveServerTabCloseMode(value);
            }
        });
        serverTabCloseHost.replaceChildren(serverTabCloseControl);
    }

    async function loadServerTabCloseSettings(options) {
        options = options || {};
        mountServerTabCloseControl();
        try {
            const response = await fetch("/api/settings/server", { cache: "no-store" });
            if (!response.ok) {
                applyTabCloseMode(serverTabCloseMode);
                return;
            }
            const data = await response.json();
            applyTabCloseMode(data && (data.tabCloseMode || data.TabCloseMode));
        } catch (error) {
            applyTabCloseMode(serverTabCloseMode);
            if (options.toastOnError) {
                showErrorToast("Could not load server settings.", { title: "Server" });
            }
        }
    }

    async function saveServerTabCloseMode(mode) {
        const next = normalizeTabCloseMode(mode);
        if (serverTabCloseSaveBusy) {
            applyTabCloseMode(serverTabCloseMode);
            return;
        }
        if (next === serverTabCloseMode) {
            applyTabCloseMode(next);
            return;
        }
        serverTabCloseSaveBusy = true;
        try {
            const response = await fetch("/api/settings/server", {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ tabCloseMode: next })
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not save tab close setting."), {
                    title: "Server"
                });
                applyTabCloseMode(serverTabCloseMode);
                return;
            }
            const data = await response.json();
            applyTabCloseMode(data && (data.tabCloseMode || data.TabCloseMode), { toast: true });
        } catch (error) {
            showErrorToast("Could not save tab close setting.", { title: "Server" });
            applyTabCloseMode(serverTabCloseMode);
        } finally {
            serverTabCloseSaveBusy = false;
        }
    }

    function bindSessionTabCloseAsk() {
        const sessionApi = window.ScribeSession;
        if (!sessionApi) {
            return;
        }
        if (typeof sessionApi.setAskPromptHandler === "function") {
            sessionApi.setAskPromptHandler(() => showTabCloseAskPrompt());
        }
        if (typeof sessionApi.setTabCloseMode === "function") {
            sessionApi.setTabCloseMode(serverTabCloseMode);
        }
    }

    async function refreshServerStatus(options) {
        options = options || {};
        if (serverStatusBusy && !options.force) {
            return;
        }
        serverStatusBusy = true;
        const wantToast = Boolean(options.toast);
        if (wantToast) {
            showBatchToast({
                kind: "server-status",
                title: "Server",
                detail: "Checking status…",
                indeterminate: true
            });
        } else if (options.force && serverStatusState === "offline") {
            applyServerStatusView("checking");
        }
        try {
            // SPA Server Status polls GET /api/ready (alias: /api/health).
            // After first Seaweed success the server caches filer ready in-process.
            const response = await fetch("/api/ready", { cache: "no-store" });
            if (!response.ok) {
                applyServerStatusView("offline", "Offline");
                if (wantToast) {
                    settleBatchToast({
                        kind: "server-status",
                        state: "error",
                        title: "Server",
                        detail: "Server status check failed."
                    });
                } else if (options.toastOnError) {
                    showErrorToast("Server status check failed.", { title: "Server" });
                }
                return;
            }
            const data = await response.json();
            if (data && data.filer === false) {
                applyServerStatusView("degraded", "Storage down");
                if (wantToast) {
                    hideBatchToastIf("server-status");
                    showInfoToast("Scribe is up; Seaweed storage is not ready.", {
                        title: "Server"
                    });
                }
            } else {
                applyServerStatusView("ready", "Online");
                if (wantToast) {
                    settleBatchToast({
                        kind: "server-status",
                        state: "success",
                        title: "Server",
                        detail: "Scribe and Seaweed are up.",
                        ratio: 1
                    });
                }
            }
        } catch (error) {
            applyServerStatusView("offline", "Offline");
            if (wantToast) {
                settleBatchToast({
                    kind: "server-status",
                    state: "error",
                    title: "Server",
                    detail: "Server is unreachable."
                });
            } else if (options.toastOnError) {
                showErrorToast("Server is unreachable.", { title: "Server" });
            }
        } finally {
            serverStatusBusy = false;
        }
    }

    function stopServerStatusPolling() {
        if (serverStatusPollTimer) {
            window.clearInterval(serverStatusPollTimer);
            serverStatusPollTimer = 0;
        }
    }

    function startServerStatusPolling() {
        stopServerStatusPolling();
        void refreshServerStatus();
        serverStatusPollTimer = window.setInterval(() => {
            if (document.hidden) {
                return;
            }
            void refreshServerStatus();
        }, SERVER_READY_POLL_MS);
        if (!serverStatusVisBound) {
            serverStatusVisBound = true;
            document.addEventListener("visibilitychange", () => {
                if (!document.hidden) {
                    void refreshServerStatus();
                }
            });
        }
    }

    async function runServerShutdown() {
        if (serverShutdownBusy) {
            return;
        }
        serverShutdownBusy = true;
        confirmDelete.disabled = true;
        try {
            const sessionApi = window.ScribeSession;
            const ok = sessionApi && typeof sessionApi.requestShutdown === "function"
                ? await sessionApi.requestShutdown()
                : false;
            if (!ok) {
                showErrorToast("Shutdown was refused. Try Refresh, then Shutdown again.", {
                    title: "Shutdown failed"
                });
                return;
            }
            closeConfirm();
            applyServerStatusView("offline", "Shutting down…");
            showInfoToast("Scribe is shutting down. Relaunch from the Start Menu when you need it again.", {
                title: "Shutdown"
            });
            // Poll until the host is gone so the chip settles on Offline.
            for (let attempt = 0; attempt < 20; attempt += 1) {
                await new Promise((resolve) => window.setTimeout(resolve, 400));
                try {
                    const response = await fetch("/api/ready", { cache: "no-store" });
                    if (!response.ok) {
                        break;
                    }
                } catch (error) {
                    break;
                }
            }
            applyServerStatusView("offline", "Offline");
        } catch (error) {
            showErrorToast("Could not shut down the server.", { title: "Shutdown failed" });
        } finally {
            serverShutdownBusy = false;
            confirmDelete.disabled = false;
            if (serverShutdown) {
                serverShutdown.disabled = serverStatusState === "offline";
            }
        }
    }

    function applyServerUpdateInstallVisibility(data) {
        serverUpdateCanInstall = !!(data && (data.canInstall || data.CanInstall));
        if (serverUpdateInstall) {
            serverUpdateInstall.hidden = !serverUpdateCanInstall;
            serverUpdateInstall.disabled = !serverUpdateCanInstall || serverUpdateBusy;
        }
    }

    function toastForUpdateCheck(data) {
        const state = ((data && (data.state || data.State)) || "").toLowerCase();
        const current = (data && (data.currentVersion || data.CurrentVersion)) || "";
        const latest = (data && (data.latestVersion || data.LatestVersion)) || "";
        const message = (data && (data.message || data.Message)) || "";
        if (state === "available") {
            showInfoToast(
                message
                || ((current && latest)
                    ? ("Update " + latest + " is available (current " + current + ").")
                    : "An update is available."),
                { title: "Check for updates" }
            );
            return;
        }
        if (state === "uptodate") {
            showInfoToast(
                message || (current ? ("You are up to date (" + current + ").") : "You are up to date."),
                { title: "Check for updates" }
            );
            return;
        }
        showErrorToast(
            message || "Could not check for updates.",
            { title: "Check for updates" }
        );
    }

    async function checkForAppUpdates() {
        if (!updatesEnabled || serverUpdateBusy) {
            return;
        }
        serverUpdateBusy = true;
        if (serverUpdateCheck) {
            serverUpdateCheck.disabled = true;
        }
        if (serverUpdateInstall) {
            serverUpdateInstall.disabled = true;
        }
        showInfoToast("Checking GitHub Releases…", { title: "Check for updates" });
        try {
            const response = await fetch("/api/updates/status", { cache: "no-store" });
            if (!response.ok) {
                throw new Error("status " + response.status);
            }
            const data = await response.json();
            applyServerUpdateInstallVisibility(data);
            toastForUpdateCheck(data);
        } catch (error) {
            serverUpdateCanInstall = false;
            if (serverUpdateInstall) {
                serverUpdateInstall.hidden = true;
                serverUpdateInstall.disabled = true;
            }
            showErrorToast("Could not reach the update service.", { title: "Check for updates" });
        } finally {
            serverUpdateBusy = false;
            if (serverUpdateCheck) {
                serverUpdateCheck.disabled = false;
            }
            if (serverUpdateInstall) {
                serverUpdateInstall.disabled = !serverUpdateCanInstall;
            }
        }
    }

    async function runAppUpdateInstall() {
        if (!updatesEnabled || serverUpdateBusy || !serverUpdateCanInstall) {
            return;
        }
        serverUpdateBusy = true;
        confirmDelete.disabled = true;
        if (serverUpdateCheck) {
            serverUpdateCheck.disabled = true;
        }
        if (serverUpdateInstall) {
            serverUpdateInstall.disabled = true;
        }
        showInfoToast("Downloading and verifying MSI…", { title: "Updating" });
        try {
            const response = await fetch("/api/updates/apply", { method: "POST" });
            const data = await response.json().catch(() => null);
            if (!response.ok || !data || !(data.accepted || data.Accepted)) {
                closeConfirm();
                const message = (data && (data.message || data.Message))
                    || ("Install failed (HTTP " + response.status + ").");
                showErrorToast(message, { title: "Update failed" });
                return;
            }
            closeConfirm();
            applyServerStatusView("offline", "Updating…");
            showInfoToast(
                data.message || data.Message
                || "Approve the elevation prompt. Scribe will shut down, install, then relaunch.",
                { title: "Updating" }
            );
            for (let attempt = 0; attempt < 40; attempt += 1) {
                await new Promise((resolve) => window.setTimeout(resolve, 500));
                try {
                    const ready = await fetch("/api/ready", { cache: "no-store" });
                    if (!ready.ok) {
                        break;
                    }
                } catch (error) {
                    break;
                }
            }
            applyServerStatusView("offline", "Offline");
        } catch (error) {
            closeConfirm();
            showErrorToast("Could not start the update.", { title: "Update failed" });
        } finally {
            serverUpdateBusy = false;
            confirmDelete.disabled = false;
            if (serverUpdateCheck) {
                serverUpdateCheck.disabled = false;
            }
            if (serverUpdateInstall) {
                serverUpdateInstall.disabled = !serverUpdateCanInstall;
            }
        }
    }

    function setComfyCloudStatusText(text) {
        if (comfyCloudStatus) {
            comfyCloudStatus.textContent = text || "";
        }
    }

    function applyComfyCloudSettingsData(data) {
        comfyCloudConfigured = Boolean(data && data.configured);
        const baseUrl = (data && data.baseUrl) || COMFY_DEFAULT_BASE_URL;
        if (comfyCloudBaseInput) {
            comfyCloudBaseInput.value = baseUrl;
            comfyCloudBaseInput.placeholder = COMFY_DEFAULT_BASE_URL;
        }
        const parts = [];
        parts.push("Base: " + baseUrl);
        if (data && data.maskedKey) {
            parts.push("Key: " + data.maskedKey);
        } else if (isLocalComfyBase(baseUrl)) {
            parts.push("No API key (optional for local).");
        } else {
            parts.push("No API key stored.");
        }
        setComfyCloudStatusText(parts.join(" · "));
        setComfySidebarActions(!sidebar.hidden);
        void refreshComfyCredits();
    }

    function formatComfyCredits(value) {
        const number = Number(value);
        if (!Number.isFinite(number)) {
            return "—";
        }
        return new Intl.NumberFormat(undefined, {
            maximumFractionDigits: number % 1 === 0 ? 0 : 1
        }).format(number);
    }

    function setComfyCreditsText(text) {
        if (comfyCloudCredits) {
            comfyCloudCredits.textContent = text || "—";
        }
    }

    function renderComfyCreditsUi() {
        let label = "—";
        if (comfyCreditsAvailable && comfyCreditsRemaining != null) {
            label = formatComfyCredits(comfyCreditsRemaining) + " remaining";
        } else if (comfyCreditsMessage) {
            label = comfyCreditsMessage;
        } else if (!comfyCloudConfigured) {
            label = "Save a Cloud API key to read credits.";
        }

        setComfyCreditsText(label);

        if (navCreditsValue) {
            navCreditsValue.textContent = comfyCreditsAvailable && comfyCreditsRemaining != null
                ? formatComfyCredits(comfyCreditsRemaining)
                : (comfyCreditsMessage || "—");
        }
        if (navCredits) {
            navCredits.hidden = !comfyCloudConfigured;
        }
        if (comfyCloudCreditsRefresh) {
            comfyCloudCreditsRefresh.disabled = comfyCreditsBusy || !comfyCloudConfigured;
        }
    }

    function stopComfyCreditsPoll() {
        if (comfyCreditsPollTimer) {
            window.clearTimeout(comfyCreditsPollTimer);
            comfyCreditsPollTimer = 0;
        }
    }

    function scheduleComfyCreditsPoll() {
        stopComfyCreditsPoll();
        const settingsOpenOnCloud = settingsSheet
            && !settingsSheet.hidden
            && settingsPanels.some((panel) => !panel.hidden && panel.dataset.settingsPanel === "comfy-cloud");
        if (!comfyCloudConfigured || (!isJobsDashboardActive() && !settingsOpenOnCloud)) {
            return;
        }
        if (document.hidden) {
            return;
        }
        comfyCreditsPollTimer = window.setTimeout(() => {
            void refreshComfyCredits().finally(() => scheduleComfyCreditsPoll());
        }, COMFY_CREDITS_POLL_MS);
    }

    async function refreshComfyCredits(options) {
        const force = Boolean(options && options.force);
        if (comfyCreditsBusy && !force) {
            return;
        }
        if (!comfyCloudConfigured) {
            comfyCreditsAvailable = false;
            comfyCreditsRemaining = null;
            comfyCreditsMessage = "Save a Cloud API key to read credits.";
            renderComfyCreditsUi();
            return;
        }

        comfyCreditsBusy = true;
        renderComfyCreditsUi();
        if (force) {
            setComfyCreditsText("Checking credits…");
            if (navCreditsValue) {
                navCreditsValue.textContent = "…";
            }
        }

        try {
            const response = await fetch("/api/settings/comfy-cloud/credits");
            if (!response.ok) {
                comfyCreditsAvailable = false;
                comfyCreditsRemaining = null;
                comfyCreditsMessage = await errorMessage(response, "Could not load credits.");
                renderComfyCreditsUi();
                return;
            }
            const data = await response.json();
            comfyCreditsAvailable = Boolean(data && data.available);
            const remaining = data && (data.creditsRemaining ?? data.CreditsRemaining);
            const value = typeof remaining === "number" ? remaining : Number(remaining);
            comfyCreditsRemaining = comfyCreditsAvailable && Number.isFinite(value) ? value : null;
            comfyCreditsMessage = (data && (data.message || data.Message)) || (
                comfyCreditsAvailable ? "" : "Credits unavailable."
            );
            renderComfyCreditsUi();
        } catch (error) {
            comfyCreditsAvailable = false;
            comfyCreditsRemaining = null;
            comfyCreditsMessage = "Could not load credits.";
            renderComfyCreditsUi();
        } finally {
            comfyCreditsBusy = false;
            renderComfyCreditsUi();
        }
    }

    function isLocalComfyBase(baseUrl) {
        try {
            const host = new URL(String(baseUrl || "")).hostname.toLowerCase();
            return host === "localhost" || host === "127.0.0.1" || host === "::1" || host === "[::1]";
        } catch (error) {
            return false;
        }
    }

    async function refreshComfyCloudSettings() {
        setComfyCloudStatusText("Checking…");
        try {
            const response = await fetch("/api/settings/comfy-cloud");
            if (!response.ok) {
                setComfyCloudStatusText("Could not load settings.");
                return;
            }
            applyComfyCloudSettingsData(await response.json());
        } catch (error) {
            setComfyCloudStatusText("Could not load settings.");
        }
    }

    async function loadComfyCloudConfigured() {
        try {
            const response = await fetch("/api/settings/comfy-cloud");
            if (!response.ok) {
                return;
            }
            const data = await response.json();
            comfyCloudConfigured = Boolean(data && data.configured);
            setComfySidebarActions(!sidebar.hidden);
        } catch (error) {
            // Settings probe is best-effort at startup.
        }
    }

    async function saveComfyCloudBaseUrl() {
        if (!comfyCloudBaseInput) {
            return;
        }
        const raw = String(comfyCloudBaseInput.value || "").trim();
        // Empty input resets to Cloud default.
        const baseUrl = raw || "";
        if (comfyCloudBaseSave) {
            comfyCloudBaseSave.disabled = true;
        }
        try {
            const response = await fetch("/api/settings/comfy-cloud", {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ baseUrl: baseUrl })
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "The base URL could not be saved."), {
                    title: "Comfy API"
                });
                return;
            }
            applyComfyCloudSettingsData(await response.json());
            showInfoToast(
                baseUrl
                    ? "Base URL saved on the server."
                    : "Base URL reset to Comfy Cloud.",
                { title: "Comfy API", success: true }
            );
        } catch (error) {
            showErrorToast("The base URL could not be saved.", { title: "Comfy API" });
        } finally {
            if (comfyCloudBaseSave) {
                comfyCloudBaseSave.disabled = false;
            }
        }
    }

    async function saveComfyCloudKey() {
        if (!comfyCloudKeyInput) {
            return;
        }
        const apiKey = String(comfyCloudKeyInput.value || "").trim();
        if (!apiKey) {
            showErrorToast("Paste an API key or local token first.", { title: "Comfy API" });
            return;
        }
        if (comfyCloudSave) {
            comfyCloudSave.disabled = true;
        }
        try {
            const response = await fetch("/api/settings/comfy-cloud", {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ apiKey: apiKey })
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "The API key could not be saved."), {
                    title: "Comfy API"
                });
                return;
            }
            const data = await response.json();
            comfyCloudKeyInput.value = "";
            applyComfyCloudSettingsData(data);
            showInfoToast("API key saved on the server.", { title: "Comfy API", success: true });
        } catch (error) {
            showErrorToast("The API key could not be saved.", { title: "Comfy API" });
        } finally {
            if (comfyCloudSave) {
                comfyCloudSave.disabled = false;
            }
        }
    }

    async function clearComfyCloudKey() {
        if (comfyCloudClear) {
            comfyCloudClear.disabled = true;
        }
        try {
            const response = await fetch("/api/settings/comfy-cloud", { method: "DELETE" });
            if (!response.ok && response.status !== 204) {
                showErrorToast(await errorMessage(response, "The API key could not be cleared."), {
                    title: "Comfy API"
                });
                return;
            }
            if (comfyCloudKeyInput) {
                comfyCloudKeyInput.value = "";
            }
            await refreshComfyCloudSettings();
            showInfoToast("API key cleared.", { title: "Comfy API", success: true });
        } catch (error) {
            showErrorToast("The API key could not be cleared.", { title: "Comfy API" });
        } finally {
            if (comfyCloudClear) {
                comfyCloudClear.disabled = false;
            }
        }
    }

    async function testComfyCloudConnection() {
        if (!comfyCloudConfigured) {
            showErrorToast(
                "Save a Cloud API key, or set a local base URL first.",
                { title: "Comfy API" }
            );
            return;
        }
        if (comfyCloudTest) {
            comfyCloudTest.disabled = true;
        }
        try {
            const response = await fetch("/api/settings/comfy-cloud/test", { method: "POST" });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Connection test failed."), {
                    title: "Comfy API"
                });
                return;
            }
            const data = await response.json();
            if (data && data.ok) {
                const credits = data.creditsRemaining ?? data.CreditsRemaining;
                if (typeof credits === "number" && Number.isFinite(credits)) {
                    comfyCreditsAvailable = true;
                    comfyCreditsRemaining = credits;
                    comfyCreditsMessage = "";
                    renderComfyCreditsUi();
                } else {
                    void refreshComfyCredits();
                }
                showInfoToast(data.message || "Connected.", {
                    title: "Comfy API",
                    success: true
                });
            } else {
                showErrorToast((data && data.message) || "Connection test failed.", {
                    title: "Comfy API"
                });
            }
        } catch (error) {
            showErrorToast("Connection test failed.", { title: "Comfy API" });
        } finally {
            if (comfyCloudTest) {
                comfyCloudTest.disabled = false;
            }
        }
    }

    function syncTagSheetCreate() {
        const length = tagSheetSearch.value.trim().length;
        tagSheetCreate.disabled = tagSheetBusy || length < 3 || length > 30;
    }

    async function fetchAllTags(search) {
        const items = [];
        let page = 1;
        while (page < 100) {
            const params = new URLSearchParams();
            params.set("pageNumber", String(page));
            params.set("pageSize", "100");
            if (search) {
                params.set("search", search);
            }
            const response = await fetch("/api/tags?" + params.toString());
            if (!response.ok) {
                throw new Error("tags");
            }
            const body = await response.json();
            const chunk = Array.isArray(body.items) ? body.items : [];
            items.push(...chunk);
            if (items.length >= Number(body.totalCount || 0) || chunk.length === 0) {
                break;
            }
            page += 1;
        }
        return items;
    }

    async function loadTagSheet() {
        const ticket = ++tagSheetTicket;
        try {
            const items = await fetchAllTags(tagSheetSearch.value.trim() || "");
            if (ticket !== tagSheetTicket || tagSheet.hidden) {
                return;
            }
            tagSheetItems = items;
            if (tagSheetEditing && !tagSheetItems.some((entry) => Number(entry.id) === tagSheetEditing)) {
                tagSheetEditing = 0;
                tagSheetDraft = "";
            }
            renderTagSheet();
        } catch (error) {
            if (ticket === tagSheetTicket && !tagSheet.hidden) {
                showErrorToast("The tags could not be loaded.", { title: "Tags failed" });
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
        tagSheetList.replaceChildren();
        if (!shown.length) {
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

    function tagSheetItem(entry, focusEdit) {
        const id = Number(entry.id) || 0;
        const name = String(entry.name || "");
        const editingRow = id !== 0 && id === tagSheetEditing;
        const item = document.createElement("div");
        item.className = "tag-sheet-item";
        const row = document.createElement("div");
        row.className = "tag-sheet-row";
        row.dataset.id = String(id);
        if (editingRow) {
            const input = textInput({
                type: "text",
                className: "tag-sheet-rename",
                maxLength: 30,
                autocomplete: "off",
                spellcheck: false,
                value: tagSheetDraft,
                onInput: (value) => {
                    tagSheetDraft = value;
                }
            });
            input.addEventListener("keydown", (event) => {
                if (event.key === "Enter") {
                    event.preventDefault();
                    void saveTagRename(id);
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
            const pill = document.createElement("span");
            pill.className = "tag tag-custom";
            if (entry.color) {
                pill.style.setProperty("--tag-color", entry.color);
            }
            pill.textContent = name;
            row.append(pill);
        }
        const actions = document.createElement("div");
        actions.className = "tag-sheet-actions";
        if (editingRow) {
            const save = ctaButton({ label: "Save", tone: "green", className: "tag-sheet-save" });
            save.disabled = tagSheetBusy;
            save.addEventListener("click", () => saveTagRename(id));
            const cancel = ctaButton({ label: "Cancel", tone: "red", className: "tag-sheet-cancel" });
            cancel.disabled = tagSheetBusy;
            cancel.addEventListener("click", () => {
                tagSheetEditing = 0;
                tagSheetDraft = "";
                renderTagSheet();
            });
            actions.append(save, cancel);
        } else {
            const explore = ctaButton({ label: "Explore", tone: "gold", className: "tag-sheet-action tag-sheet-explore" });
            explore.addEventListener("click", () => {
                closeTagSheet();
                // Stay on Models when exploring from that tab; otherwise Assets (default).
                const targetMode = dashboardMode === "models" ? "models" : "assets";
                setDashboardMode(targetMode, { explore: true });
                tagFilter.value = String(id);
                if (filterPanel && filtersToggle) {
                    filterPanel.hidden = false;
                    filtersToggle.setAttribute("aria-expanded", "true");
                }
                if (targetMode === "models") {
                    modelPage = 1;
                    void refreshModels();
                } else {
                    assetPage = 1;
                    void refresh();
                }
            });
            const edit = ctaButton({ label: "Edit", tone: "gold", className: "tag-sheet-action tag-sheet-edit" });
            edit.disabled = tagSheetBusy;
            edit.addEventListener("click", () => {
                tagSheetEditing = id;
                tagSheetDraft = name;
                renderTagSheet({ focusEdit: true });
            });
            const remove = ctaButton({ label: "Delete", tone: "red", className: "tag-sheet-action tag-sheet-delete" });
            remove.disabled = tagSheetBusy;
            remove.addEventListener("click", () => {
                tagRemovalId = id;
                tagRemovalName = name;
                showConfirm("tag", "Delete this tag?", "It will be removed from every asset that uses it.", "Delete");
            });
            actions.append(explore, edit, remove);
        }
        row.append(actions);
        item.append(row);
        return item;
    }

    async function createCatalogTag() {
        if (tagSheetBusy || tagSheet.hidden) {
            return;
        }
        const read = readTagName(tagSheetSearch.value);
        if (read.error) {
            showErrorToast(read.error, { title: "Cannot add tag" });
            tagSheetSearch.focus();
            return;
        }
        if (tagSheetItems.some((entry) => String(entry.name || "").toLowerCase() === read.name.toLowerCase())) {
            showErrorToast("This tag already exists.", { title: "Cannot add tag" });
            tagSheetSearch.focus();
            return;
        }
        tagSheetBusy = true;
        syncTagSheetCreate();
        const ticket = tagSheetTicket;
        try {
            const response = await fetch("/api/tags?tagName=" + encodeURIComponent(read.name), { method: "POST" });
            if (!response.ok) {
                tagSheetBusy = false;
                syncTagSheetCreate();
                if (ticket === tagSheetTicket && !tagSheet.hidden) {
                            showErrorToast(await errorMessage(response, "The tag could not be added."), {
                        title: "Add tag failed"
                    });
                }
                return;
            }
            tagSheetSearch.value = "";
            tagSheetBusy = false;
            syncTagSheetCreate();
            await loadTagCatalog();
            if (!tagSheet.hidden) {
                await loadTagSheet();
            }
            showInfoToast("Tag \"" + read.name + "\" added.", { title: "Tag added", success: true });
        } catch (error) {
            tagSheetBusy = false;
            syncTagSheetCreate();
            if (ticket === tagSheetTicket && !tagSheet.hidden) {
                    showErrorToast("The tag could not be added.", { title: "Add tag failed" });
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
            renderTagSheet();
            return;
        }
        const read = readTagName(draft);
        if (read.error || tagSheetItems.some((entry) => Number(entry.id) !== id && String(entry.name || "").toLowerCase() === read.name.toLowerCase())) {
            showErrorToast(read.error || "This tag already exists.", { title: "Cannot rename" });
            renderTagSheet({ focusEdit: true });
            return;
        }
        tagSheetBusy = true;
        renderTagSheet({ focusEdit: true });
        const ticket = tagSheetTicket;
        try {
            const response = await fetch("/api/tags/" + id + "?tagName=" + encodeURIComponent(read.name), { method: "PUT" });
            if (!response.ok) {
                tagSheetBusy = false;
                if (ticket === tagSheetTicket && !tagSheet.hidden) {
                    const message = await errorMessage(response, "The tag could not be renamed.");
                    renderTagSheet({ focusEdit: true });
                    showErrorToast(message, { title: "Rename failed" });
                }
                return;
            }
            tagSheetEditing = 0;
            tagSheetDraft = "";
            tagSheetBusy = false;
            await loadTagCatalog();
            if (!tagSheet.hidden) {
                await loadTagSheet();
            }
            showInfoToast("Tag renamed to \"" + read.name + "\".", { title: "Renamed", success: true });
            void refresh();
        } catch (error) {
            tagSheetBusy = false;
            if (ticket === tagSheetTicket && !tagSheet.hidden) {
                renderTagSheet({ focusEdit: true });
                showErrorToast("The tag could not be renamed.", { title: "Rename failed" });
            }
        }
    }

    async function loadTagCatalog() {
        const ticket = ++tagCatalogTicket;
        try {
            const items = await fetchAllTags("");
            if (ticket !== tagCatalogTicket) {
                return;
            }
            tagCatalog = items;
            fillTagFilter();
            if (!tagPicker.hidden) {
                renderTagPicker();
            }
        } catch (error) {
            // Keep previous catalog on failure.
        }
    }

    function fillTagFilter() {
        const selected = tagFilter.value;
        tagFilter.replaceChildren();
        const all = document.createElement("option");
        all.value = "";
        all.textContent = "All";
        tagFilter.append(all);
        const sorted = [...tagCatalog].sort((left, right) =>
            String(left.name || "").localeCompare(String(right.name || ""), undefined, { sensitivity: "base" }));
        for (const entry of sorted) {
            const option = document.createElement("option");
            option.value = String(entry.id);
            option.textContent = entry.name || String(entry.id);
            tagFilter.append(option);
        }
        if (selected && [...tagFilter.options].some((option) => option.value === selected)) {
            tagFilter.value = selected;
            return;
        }
        if (selected) {
            tagFilter.value = "";
            assetPage = 1;
            refreshActiveLibrary();
        }
    }

    function optionLabel(select, value) {
        const option = [...select.options].find((entry) => entry.value === String(value));
        return option ? option.textContent : "";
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
        // Measure laid-out pill widths in-place. Body-clone probes inflated
        // widths (lost sidebar styles / max-width:none) and falsely showed More.
        if (tagRowContentWidth(row) <= row.clientWidth + 1) {
            return;
        }
        more.hidden = false;
        for (let index = pills.length - 1; index >= 0; index -= 1) {
            if (tagRowContentWidth(row) <= row.clientWidth + 1) {
                break;
            }
            pills[index].hidden = true;
        }
    }

    function tagRowContentWidth(row) {
        const children = [...row.children].filter((child) => !child.hidden);
        if (children.length === 0) {
            return 0;
        }
        const gap = Number.parseFloat(getComputedStyle(row).columnGap);
        const spacing = Number.isFinite(gap) ? gap : 0;
        let total = spacing * (children.length - 1);
        for (const child of children) {
            total += child.getBoundingClientRect().width;
        }
        return total;
    }

    function readComment(value) {
        const comment = String(value || "");
        if (comment.length > 4000) {
            return { comment: "", error: "Comment is too long." };
        }
        return { comment: comment, error: "" };
    }

    function isTagName(name) {
        return name.length >= 3
            && name.length <= 30
            && /[\p{L}\p{Nd}]/u.test(name)
            && /^[\p{L}\p{Nd} ]+$/u.test(name);
    }

    function readTagName(raw) {
        const name = String(raw || "").trim();
        if (!name) {
            return { name: "", error: "Tag name is required." };
        }
        if (name.length < 3) {
            return { name: name, error: "Tag names need at least 3 characters." };
        }
        if (name.length > 30) {
            return { name: name, error: "Tag names can be at most 30 characters." };
        }
        if (!isTagName(name)) {
            return { name: name, error: "Tag names can use letters, numbers, and spaces, 3 to 30 characters." };
        }
        return { name: name, error: "" };
    }

    function formatSize(bytes) {
        const value = Number(bytes) || 0;
        if (value < 1024) {
            return value + " B";
        }
        if (value < 1024 * 1024) {
            return (value / 1024).toFixed(1) + " KB";
        }
        if (value < 1024 * 1024 * 1024) {
            return (value / (1024 * 1024)).toFixed(1) + " MB";
        }
        return (value / (1024 * 1024 * 1024)).toFixed(2) + " GB";
    }

    function formatDimension(value) {
        const number = Number(value);
        return Number.isFinite(number) && number > 0 ? String(number) : "—";
    }

    function formatMeasure(value) {
        if (value == null || value === "") {
            return "—";
        }
        const number = Number(value);
        if (!Number.isFinite(number)) {
            return "—";
        }
        return String(Math.round(number * 1000) / 1000);
    }

    function formatUploadDate(value) {
        const number = Number(value);
        if (!Number.isFinite(number) || number <= 0) {
            return "—";
        }
        // UploadDate is stored as unix ms-like ticks from the backend; treat large values as ms.
        const ms = number > 1e12 ? number : number * 1000;
        try {
            return new Date(ms).toLocaleString();
        } catch (error) {
            return String(value);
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

    function workflowSuggestedName(item) {
        const name = String(item && item.fileName || "").trim();
        if (!name) {
            return "workflow.json";
        }
        const base = name.replace(/\.[^.]+$/, "");
        return (base || "workflow") + ".json";
    }

    async function exportWorkflow(item) {
        if (!item) {
            return;
        }
        if (!hasExportableMeta(item)) {
            showErrorToast("This asset has no Workflow or Prompt to export.", { title: "Export WF" });
            return;
        }
        if (typeof window.showSaveFilePicker !== "function") {
            showErrorToast("This browser cannot ask for a file name.", { title: "Export WF" });
            return;
        }
        exportButton.disabled = true;
        showBatchToast({
            kind: "export",
            title: "Exporting workflow…",
            detail: "Preparing download",
            indeterminate: true
        });
        const responsePromise = fetch("/api/assets/" + item.id + "/workflow");
        let handle;
        try {
            try {
                handle = await window.showSaveFilePicker({
                    suggestedName: workflowSuggestedName(item),
                    excludeAcceptAllOption: true,
                    types: [{
                        description: "JSON",
                        accept: { "application/json": [".json"] }
                    }]
                });
            } catch (error) {
                responsePromise.catch(() => {});
                hideBatchToastIf("export");
                if (error && error.name === "AbortError") {
                    return;
                }
                showErrorToast("The workflow could not be saved.", { title: "Export failed" });
                return;
            }
            const response = await responsePromise;
            if (response.status === 404) {
                await discardSavedFile(handle);
                hideBatchToastIf("export");
                showErrorToast("This asset has no Workflow or Prompt to export.", { title: "Export WF" });
                return;
            }
            if (!response.ok) {
                await discardSavedFile(handle);
                hideBatchToastIf("export");
                showErrorToast(await errorMessage(response, "The workflow could not be exported."), {
                    title: "Export failed"
                });
                return;
            }
            const text = await response.text();
            const writable = await handle.createWritable();
            await writable.write(new Blob([text], { type: "application/json" }));
            await writable.close();
            settleBatchToast({
                kind: "export",
                state: "success",
                title: "Exported",
                detail: "Workflow exported.",
                ratio: 1,
                pctText: "100%"
            });
        } catch (error) {
            await discardSavedFile(handle);
            hideBatchToastIf("export");
            showErrorToast("The workflow could not be exported.", { title: "Export failed" });
        } finally {
            exportButton.disabled = sidebar.classList.contains("is-editing");
        }
    }

    async function publishAsset(item) {
        if (!item) {
            return;
        }
        if (!hasPublishableMeta(item)) {
            showErrorToast("This asset has no ComfyUI metadata.", { title: "Publish" });
            return;
        }
        if (typeof window.showSaveFilePicker !== "function") {
            showErrorToast("This browser cannot ask for a file name.", { title: "Publish" });
            return;
        }
        publishButton.disabled = true;
        showBatchToast({
            kind: "publish",
            title: "Publishing…",
            detail: "Preparing download",
            indeterminate: true
        });
        const responsePromise = fetch("/api/assets/" + item.id + "/publish");
        let handle;
        try {
            const options = { suggestedName: item.fileName || "" };
            const fileType = publishFileType(item.mimeType);
            if (fileType) {
                options.excludeAcceptAllOption = true;
                options.types = [fileType];
            }
            try {
                handle = await window.showSaveFilePicker(options);
            } catch (error) {
                responsePromise.catch(() => {});
                hideBatchToastIf("publish");
                if (error && error.name === "AbortError") {
                    return;
                }
                showErrorToast("The asset could not be published.", { title: "Publish failed" });
                return;
            }
            const response = await responsePromise;
            if (!response.ok) {
                await discardSavedFile(handle);
                hideBatchToastIf("publish");
                showErrorToast(await errorMessage(response, "The asset could not be published."), {
                    title: "Publish failed"
                });
                return;
            }
            const blob = await response.blob();
            const writable = await handle.createWritable();
            await writable.write(blob);
            await writable.close();
            settleBatchToast({
                kind: "publish",
                state: "success",
                title: "Published",
                detail: "Asset published.",
                ratio: 1,
                pctText: "100%"
            });
        } catch (error) {
            await discardSavedFile(handle);
            hideBatchToastIf("publish");
            showErrorToast("The asset could not be published.", { title: "Publish failed" });
        } finally {
            publishButton.disabled = sidebar.classList.contains("is-editing");
        }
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

    function stopCloudPoll() {
        if (cloudPollTimer) {
            window.clearTimeout(cloudPollTimer);
            cloudPollTimer = 0;
        }
        cloudPollPaused = false;
        cloudPollResume = null;
        cloudPollJobId = 0;
    }

    function bindPageLifetimeVisibility() {
        if (pageLifetimeVisBound) {
            return;
        }
        pageLifetimeVisBound = true;
        document.addEventListener("visibilitychange", () => {
            if (document.hidden) {
                if (jobsHistoryPollTimer) {
                    window.clearTimeout(jobsHistoryPollTimer);
                    jobsHistoryPollTimer = 0;
                    jobsHistoryPollPaused = true;
                }
                if (cloudPollTimer) {
                    window.clearTimeout(cloudPollTimer);
                    cloudPollTimer = 0;
                    cloudPollPaused = true;
                }
                stopComfyCreditsPoll();
                return;
            }
            if (jobsHistoryPollPaused || jobsSheetItems.some(isCloudJobLive)) {
                scheduleJobsHistoryPoll();
            }
            if (cloudPollPaused && cloudPollResume && typeof cloudPollResume.tick === "function") {
                cloudPollPaused = false;
                cloudPollTimer = window.setTimeout(cloudPollResume.tick, 250);
            }
            scheduleComfyCreditsPoll();
        });
    }

    function cloudProgressRatio(job) {
        if (job && typeof job.progress === "number" && !Number.isNaN(job.progress)) {
            return Math.max(0, Math.min(1, job.progress));
        }
        return null;
    }

    function cloudStepProgressRatio(job) {
        const step = job && job.progressStep;
        const steps = job && job.progressSteps;
        if (typeof step !== "number" || typeof steps !== "number" || steps <= 0) {
            return null;
        }
        return Math.max(0, Math.min(1, step / steps));
    }

    function appendJobsProgressRow(host, options) {
        const row = document.createElement("div");
        row.className = "jobs-sheet-progress-row" + (options.kind ? (" is-" + options.kind) : "");
        if (options.kind) {
            row.dataset.kind = options.kind;
        }
        if (options.caption) {
            const caption = document.createElement("span");
            caption.className = "jobs-sheet-progress-caption";
            caption.textContent = options.caption;
            row.append(caption);
        }
        const track = document.createElement("div");
        track.className = "jobs-sheet-progress-track";
        const fill = document.createElement("div");
        fill.className = "jobs-sheet-progress-fill";
        fill.style.width = options.ratio == null
            ? "36%"
            : (Math.round(options.ratio * 100) + "%");
        track.append(fill);
        row.append(track);
        host.append(row);
        return row;
    }

    function resetCloudLoadStripMetadata() {
        if (cloudLoadStripMetadata) {
            cloudLoadStripMetadata.checked = true;
        }
    }

    function closeCloudLoadDialog() {
        if (!cloudLoadDialog || cloudLoadDialog.hidden) {
            return;
        }
        if (cloudLoadBusy) {
            return;
        }
        cloudLoadDialog.hidden = true;
        if (cloudLoadFilename) {
            cloudLoadFilename.value = "";
        }
        resetCloudLoadStripMetadata();
    }

    function openCloudLoadDialog(item) {
        if (!item || !cloudLoadDialog || cloudLoadBusy) {
            return;
        }
        if (!comfyCloudConfigured) {
            showErrorToast("Add a Comfy API key or local base URL in Settings first.", {
                title: "Load to Comfy"
            });
            return;
        }
        if (cloudLoadFilename) {
            cloudLoadFilename.value = item.fileName || "";
        }
        resetCloudLoadStripMetadata();
        cloudLoadDialog.hidden = false;
        if (cloudLoadFilename) {
            cloudLoadFilename.focus();
            cloudLoadFilename.select();
        }
    }

    async function submitCloudLoadDialog() {
        const item = activeItem;
        if (!item || !canLoadToComfy(item) || cloudLoadBusy) {
            return;
        }
        const fileName = cloudLoadFilename
            ? String(cloudLoadFilename.value || "").trim()
            : "";
        if (!fileName) {
            showErrorToast("Filename is required.", { title: "Load to Comfy" });
            if (cloudLoadFilename) {
                cloudLoadFilename.focus();
            }
            return;
        }
        if (fileName.startsWith(".")) {
            showErrorToast("Filename must not start with a dot.", { title: "Load to Comfy" });
            return;
        }

        const stripMetadata = !cloudLoadStripMetadata || cloudLoadStripMetadata.checked;

        cloudLoadBusy = true;
        setComfySidebarActions(!sidebar.hidden);
        if (cloudLoadSubmit) {
            cloudLoadSubmit.disabled = true;
        }
        if (cloudLoadCancel) {
            cloudLoadCancel.disabled = true;
        }
        if (cloudLoadStripMetadata) {
            cloudLoadStripMetadata.disabled = true;
        }
        closeCloudLoadDialogForced();
        showBatchToast({
            kind: "cloud-load",
            title: "Loading to Comfy…",
            detail: fileName,
            indeterminate: true
        });

        try {
            const response = await fetch("/api/assets/" + item.id + "/cloud-assets", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    fileName: fileName,
                    stripMetadata: stripMetadata
                })
            });
            if (!response.ok) {
                hideBatchToastIf("cloud-load");
                showErrorToast(await errorMessage(response, "Could not upload to Comfy."), {
                    title: "Load to Comfy"
                });
                return;
            }
            const data = await response.json();
            const path = data.filePath || data.FilePath || fileName;
            const comfyId = data.comfyAssetId || data.ComfyAssetId || "";
            const createdNew = data.createdNew ?? data.CreatedNew;
            const tags = Array.isArray(data.tags)
                ? data.tags
                : (Array.isArray(data.Tags) ? data.Tags : []);
            const tagNote = tags.length ? (" · " + tags.join(", ")) : "";
            const dedupeNote = createdNew === false
                ? " · linked existing bytes as Imported"
                : "";
            settleBatchToast({
                kind: "cloud-load",
                state: "success",
                title: "Loaded to Comfy Imported",
                detail: path + (comfyId ? (" · " + comfyId) : "") + tagNote + dedupeNote,
                ratio: 1,
                pctText: "100%"
            });
        } catch (error) {
            hideBatchToastIf("cloud-load");
            showErrorToast("Could not upload to Comfy.", { title: "Load to Comfy" });
        } finally {
            cloudLoadBusy = false;
            if (cloudLoadSubmit) {
                cloudLoadSubmit.disabled = false;
            }
            if (cloudLoadCancel) {
                cloudLoadCancel.disabled = false;
            }
            if (cloudLoadStripMetadata) {
                cloudLoadStripMetadata.disabled = false;
            }
            setComfySidebarActions(!sidebar.hidden);
        }
    }

    function closeCloudLoadDialogForced() {
        if (cloudLoadDialog) {
            cloudLoadDialog.hidden = true;
        }
        if (cloudLoadFilename) {
            cloudLoadFilename.value = "";
        }
        resetCloudLoadStripMetadata();
    }

    function resetCloudWizardPipelineState() {
        cloudWizardMode = "asset";
        pipelineWizardId = 0;
        pipelineWizardName = "";
        pipelineWizardStages = [];
        pipelineWizardStageIndex = 0;
        pipelineWizardPause = false;
    }

    function closeCloudWizard() {
        if (!cloudWizard || cloudWizard.hidden) {
            return;
        }
        if (cloudWizardLoading) {
            return;
        }
        // Don't leave Browse / library picker trapped under/behind the closed Runner.
        if (tagPicker && !tagPicker.hidden) {
            closeTagPicker();
        }
        closeCloudAssetPicker();
        cloudWizard.hidden = true;
        cloudWizardAsset = null;
        cloudWizardSource = "asset";
        cloudWizardPrompt = null;
        cloudWizardInputBindings = new Map();
        cloudWizardStep = 1;
        resetCloudWizardPipelineState();
        if (cloudWizardNodes) {
            cloudWizardNodes.replaceChildren();
        }
        if (cloudWizardComment) {
            cloudWizardComment.value = "";
        }
        if (cloudWizardNsfw) {
            cloudWizardNsfw.checked = false;
        }
        clearEditorTags(cloudWizardIngestForm);
        restoreCloudWizardDefaultSteps();
        setCloudWizardStep(1);
    }

    async function openCloudWizard(item, options) {
        if (!item || !cloudWizard || cloudRunBusy || cloudWizardLoading) {
            return;
        }
        const source = options && options.source === "workflow" ? "workflow" : "asset";
        const seededPrompt = options && options.prompt && typeof options.prompt === "object"
            ? structuredClone(options.prompt)
            : null;
        if (!seededPrompt && source === "asset" && !hasPromptMeta(item)) {
            showErrorToast("This asset has no Prompt metadata for Cloud run.", {
                title: "Run on Cloud"
            });
            return;
        }
        if (!seededPrompt && source === "workflow" && !hasPromptMeta(item)) {
            showErrorToast("This workflow has no Prompt for Cloud run.", {
                title: "Run on Cloud"
            });
            return;
        }
        if (!comfyCloudConfigured) {
            showErrorToast("Add a Comfy API key or local base URL in Settings first.", {
                title: "Run on Cloud"
            });
            return;
        }

        // Prefetch Prompt first (toast only). Modal opens only after load succeeds.
        // Rerun can seed the stored Prompt and skip the asset fetch.
        cloudWizardLoading = true;
        setComfySidebarActions(!sidebar.hidden);
        if (!seededPrompt) {
            showBatchToast({
                kind: "cloud-prompt",
                title: "Loading Prompt…",
                detail: item.fileName || item.name || "Preparing runner",
                indeterminate: true
            });
        }

        try {
            let prompt = seededPrompt;
            if (!prompt) {
                const promptUrl = source === "workflow"
                    ? ("/api/workflows/" + item.id + "/prompt")
                    : ("/api/assets/" + item.id + "/prompt");
                const response = await fetch(promptUrl);
                if (!response.ok) {
                    hideBatchToastIf("cloud-prompt");
                    showErrorToast(await errorMessage(response, "Could not load Prompt."), {
                        title: "Run on Cloud"
                    });
                    return;
                }
                const data = await response.json();
                prompt = data && data.prompt && typeof data.prompt === "object"
                    ? structuredClone(data.prompt)
                    : null;
            }
            if (!prompt) {
                hideBatchToastIf("cloud-prompt");
                showErrorToast(
                    source === "workflow"
                        ? "This workflow has no Prompt for Cloud run."
                        : "This asset has no Prompt metadata for Cloud run.",
                    { title: "Run on Cloud" }
                );
                return;
            }

            // Rerun / list Run may seed a thin item — refresh tags (and NSFW for assets) when needed.
            let ingestSource = item;
            if (item.id && (!Array.isArray(item.tags) || (source === "asset" && item.nsfw == null))) {
                try {
                    const detailUrl = source === "workflow"
                        ? ("/api/workflows/" + item.id)
                        : ("/api/assets/" + item.id);
                    const detailResponse = await fetch(detailUrl);
                    if (detailResponse.ok) {
                        const detail = await detailResponse.json();
                        ingestSource = source === "workflow"
                            ? Object.assign({}, item, normalizeWorkflow(detail))
                            : Object.assign({}, item, normalizeDetail(detail));
                    }
                } catch (error) {
                    // Prefill is best-effort; keep the seeded item.
                }
            }

            cloudWizardAsset = ingestSource;
            cloudWizardSource = source;
            resetCloudWizardPipelineState();
            cloudWizardMode = source;
            cloudWizardPrompt = prompt;
            cloudWizardInputBindings = new Map();
            if (cloudWizardTitle) {
                cloudWizardTitle.textContent = "Run on Cloud";
            }
            if (cloudWizardRun) {
                cloudWizardRun.textContent = "Run job";
            }
            restoreCloudWizardDefaultSteps();
            if (cloudWizardNodes) {
                cloudWizardNodes.replaceChildren();
            }
            if (cloudWizardNodesEmpty) {
                cloudWizardNodesEmpty.hidden = true;
            }
            if (cloudWizardComment) {
                // Leave comment blank — ingest comment is for the new output, not the source.
                cloudWizardComment.value = "";
            }
            if (cloudWizardNsfw) {
                cloudWizardNsfw.checked = Boolean(ingestSource.nsfw);
            }
            // Prefill tags from the source library entity; still editable on step 2.
            loadEditorTags(cloudWizardIngestForm, ingestSource);
            renderCloudWizardNodes();
            setCloudWizardStep(1);
            hideBatchToastIf("cloud-prompt");
            cloudWizard.hidden = false;
        } catch (error) {
            hideBatchToastIf("cloud-prompt");
            showErrorToast("Could not load Prompt.", { title: "Run on Cloud" });
        } finally {
            cloudWizardLoading = false;
            setComfySidebarActions(!sidebar.hidden);
        }
    }

    function closeCloudWizardForced() {
        cloudWizardLoading = false;
        if (tagPicker && !tagPicker.hidden) {
            closeTagPicker();
        }
        closeCloudAssetPicker();
        if (cloudWizard) {
            cloudWizard.hidden = true;
        }
        cloudWizardAsset = null;
        cloudWizardSource = "asset";
        cloudWizardPrompt = null;
        cloudWizardInputBindings = new Map();
        cloudWizardStep = 1;
        resetCloudWizardPipelineState();
        if (cloudWizardNodes) {
            cloudWizardNodes.replaceChildren();
        }
        clearEditorTags(cloudWizardIngestForm);
        restoreCloudWizardDefaultSteps();
        if (cloudWizardTitle) {
            cloudWizardTitle.textContent = "Run on Cloud";
        }
        if (cloudWizardRun) {
            cloudWizardRun.textContent = "Run job";
        }
    }

    function cloudWizardHidesAdditional() {
        return !cloudWizardHideAdditional || cloudWizardHideAdditional.checked;
    }

    function cloudWizardShowsNodes() {
        return cloudWizardMode === "pipeline"
            ? cloudWizardStep !== 2
            : cloudWizardStep === 1;
    }

    function restoreCloudWizardDefaultSteps() {
        if (!cloudWizardStepsOl) {
            return;
        }
        cloudWizardStepsOl.replaceChildren();
        const li1 = document.createElement("li");
        li1.id = "cloud-wizard-step-label-1";
        li1.className = "is-active";
        li1.setAttribute("aria-current", "step");
        li1.textContent = "Edit nodes";
        const li2 = document.createElement("li");
        li2.id = "cloud-wizard-step-label-2";
        li2.textContent = "Ingest metadata";
        cloudWizardStepsOl.append(li1, li2);
    }

    function rebuildPipelineWizardSteps() {
        if (!cloudWizardStepsOl) {
            return;
        }
        cloudWizardStepsOl.replaceChildren();
        pipelineWizardStages.forEach((stage, index) => {
            const li = document.createElement("li");
            li.dataset.pipelineStep = String(index);
            const short = String(stage.name || "").trim();
            li.textContent = short
                ? ("Stage " + (index + 1) + " · " + short)
                : ("Stage " + (index + 1));
            cloudWizardStepsOl.append(li);
        });
        const meta = document.createElement("li");
        meta.dataset.pipelineStep = "meta";
        meta.textContent = "Ingest metadata";
        cloudWizardStepsOl.append(meta);
    }

    function persistPipelineWizardStage() {
        if (cloudWizardMode !== "pipeline") {
            return;
        }
        const stage = pipelineWizardStages[pipelineWizardStageIndex];
        if (!stage) {
            return;
        }
        stage.prompt = cloudWizardPrompt
            ? structuredClone(cloudWizardPrompt)
            : null;
        stage.bindings = new Map(cloudWizardInputBindings);
    }

    function showPipelineWizardStage(index) {
        const stage = pipelineWizardStages[index];
        if (!stage) {
            return;
        }
        pipelineWizardStageIndex = index;
        cloudWizardPrompt = stage.prompt
            ? structuredClone(stage.prompt)
            : null;
        cloudWizardInputBindings = new Map(stage.bindings || []);
        cloudWizardStep = 1;
        renderCloudWizardNodes();
        syncCloudWizardChrome();
    }

    function showPipelineWizardMetadata() {
        persistPipelineWizardStage();
        cloudWizardStep = 2;
        syncCloudWizardChrome();
    }

    function syncCloudWizardChrome() {
        const isPipeline = cloudWizardMode === "pipeline";
        const onMeta = cloudWizardStep === 2;
        const stageCount = pipelineWizardStages.length;

        if (cloudWizardStep1) {
            cloudWizardStep1.hidden = onMeta;
        }
        if (cloudWizardStep2) {
            cloudWizardStep2.hidden = !onMeta;
        }
        if (cloudWizardHideAdditionalWrap) {
            cloudWizardHideAdditionalWrap.hidden = onMeta;
        }
        if (cloudWizardBack) {
            cloudWizardBack.hidden = isPipeline
                ? (onMeta ? false : pipelineWizardStageIndex <= 0)
                : !onMeta;
        }
        if (cloudWizardNext) {
            cloudWizardNext.hidden = onMeta;
        }
        if (cloudWizardSkip) {
            cloudWizardSkip.hidden = !onMeta;
        }
        if (cloudWizardRun) {
            cloudWizardRun.hidden = !onMeta;
            cloudWizardRun.textContent = isPipeline ? "Run pipeline" : "Run job";
        }

        if (isPipeline && cloudWizardStepsOl) {
            const items = cloudWizardStepsOl.querySelectorAll("li");
            items.forEach((li) => {
                const key = li.dataset.pipelineStep;
                const isMeta = key === "meta";
                const stageIdx = isMeta ? -1 : Number(key);
                const active = onMeta ? isMeta : stageIdx === pipelineWizardStageIndex;
                const done = onMeta
                    ? !isMeta
                    : (!isMeta && stageIdx < pipelineWizardStageIndex);
                li.classList.toggle("is-active", active);
                li.classList.toggle("is-done", done);
                if (active) {
                    li.setAttribute("aria-current", "step");
                } else {
                    li.removeAttribute("aria-current");
                }
            });
            return;
        }

        // Labels may be rebuilt — query fresh, don't use boot-time consts.
        const label1 = document.querySelector("#cloud-wizard-step-label-1");
        const label2 = document.querySelector("#cloud-wizard-step-label-2");
        if (label1) {
            label1.classList.toggle("is-active", !onMeta);
            label1.classList.toggle("is-done", onMeta);
            if (!onMeta) {
                label1.setAttribute("aria-current", "step");
            } else {
                label1.removeAttribute("aria-current");
            }
        }
        if (label2) {
            label2.classList.toggle("is-active", onMeta);
            label2.classList.remove("is-done");
            if (onMeta) {
                label2.setAttribute("aria-current", "step");
            } else {
                label2.removeAttribute("aria-current");
            }
        }
        void stageCount;
    }

    function cloudWizardGoNext() {
        if (cloudWizardMode === "pipeline") {
            if (cloudWizardStep === 2) {
                return;
            }
            persistPipelineWizardStage();
            if (pipelineWizardStageIndex + 1 < pipelineWizardStages.length) {
                showPipelineWizardStage(pipelineWizardStageIndex + 1);
                return;
            }
            showPipelineWizardMetadata();
            return;
        }
        setCloudWizardStep(2);
    }

    function cloudWizardGoBack() {
        if (cloudWizardMode === "pipeline") {
            if (cloudWizardStep === 2) {
                showPipelineWizardStage(pipelineWizardStages.length - 1);
                return;
            }
            if (pipelineWizardStageIndex > 0) {
                persistPipelineWizardStage();
                showPipelineWizardStage(pipelineWizardStageIndex - 1);
            }
            return;
        }
        setCloudWizardStep(1);
    }

    function collectWizardInputBindings() {
        return Array.from(cloudWizardInputBindings.values()).map((binding) => ({
            nodeId: binding.nodeId,
            input: binding.input,
            assetId: binding.assetId
        }));
    }

    function snapshotPipelineWizardDrafts() {
        persistPipelineWizardStage();
        return pipelineWizardStages.map((stage) => ({
            workflowId: stage.workflowId,
            name: stage.name,
            prompt: stage.prompt ? structuredClone(stage.prompt) : null,
            inputs: Array.from((stage.bindings || new Map()).values()).map((binding) => ({
                nodeId: binding.nodeId,
                input: binding.input,
                assetId: binding.assetId
            }))
        }));
    }

    function isCloudWizardAdditionalValue(value) {
        // Connection ids / link refs, plus empty labels, are "additional".
        return isCloudLinkRef(value);
    }

    function isCloudWizardAdditionalKey(key) {
        const name = String(key || "").trim();
        return !name || name === "_meta";
    }

    function setCloudWizardStep(step) {
        cloudWizardStep = step === 2 ? 2 : 1;
        syncCloudWizardChrome();
    }

    function renderCloudWizardNodes() {
        if (!cloudWizardNodes) {
            return;
        }
        cloudWizardNodes.replaceChildren();
        const prompt = cloudWizardPrompt;
        const entries = prompt && typeof prompt === "object" && !Array.isArray(prompt)
            ? Object.entries(prompt)
            : [];
        const hideAdditional = cloudWizardHidesAdditional();
        let shownNodes = 0;

        // Show ALL nodes from the Prompt graph.
        // Layout mirrors sidebar ComfyUI node subsections (title + recipe-grid).
        for (const [nodeId, node] of entries) {
            if (!node || typeof node !== "object" || Array.isArray(node)) {
                continue;
            }
            const inputs = node.inputs && typeof node.inputs === "object" && !Array.isArray(node.inputs)
                ? node.inputs
                : null;
            const inputEntries = inputs ? Object.entries(inputs) : [];
            const visibleEntries = [];
            for (const [key, value] of inputEntries) {
                const additional = isCloudWizardAdditionalKey(key) || isCloudWizardAdditionalValue(value);
                if (additional && hideAdditional) {
                    continue;
                }
                visibleEntries.push([key, value, additional]);
            }
            // Nodes that only expose connection ids / unnamed fields disappear while hidden.
            if (!visibleEntries.length) {
                continue;
            }

            const meta = node._meta && typeof node._meta === "object" && !Array.isArray(node._meta)
                ? node._meta
                : null;
            const metaTitle = String((meta && (meta.title || meta.Title)) || node.title || "").trim();
            const classType = String(node.class_type || node.classType || "").trim();
            // Title primary; classType falls back only when no graph title.
            const section = typeof Controls.createNodeCard === "function"
                ? Controls.createNodeCard({
                    variant: "wizard",
                    title: metaTitle || classType || "Node",
                    classType: classType,
                    nodeId: nodeId,
                    showClassType: Boolean(metaTitle && classType)
                })
                : (() => {
                    const el = document.createElement("section");
                    el.className = "cloud-wizard-node comfy-node node-edit-card";
                    const heading = document.createElement("h4");
                    heading.className = "comfy-node-title cloud-wizard-node-title";
                    const titleText = document.createElement("span");
                    titleText.className = "comfy-node-title-text";
                    titleText.textContent = metaTitle || classType || "Node";
                    heading.append(titleText);
                    if (metaTitle && classType) {
                        const typeLabel = document.createElement("span");
                        typeLabel.className = "cloud-wizard-node-class";
                        typeLabel.textContent = classType;
                        heading.append(typeLabel);
                    }
                    const idLabel = document.createElement("span");
                    idLabel.className = "cloud-wizard-node-id";
                    idLabel.textContent = "#" + nodeId;
                    heading.append(idLabel);
                    const gridFallback = document.createElement("ul");
                    gridFallback.className = "recipe-grid cloud-wizard-grid";
                    el.append(heading, gridFallback);
                    el._grid = gridFallback;
                    return el;
                })();
            const grid = section._grid || section.querySelector(".recipe-grid");
            for (const [key, value, additional] of visibleEntries) {
                grid.append(buildCloudWizardInputRow(key, value, (next) => {
                    inputs[key] = next;
                }, {
                    readOnly: additional,
                    nodeId: String(nodeId),
                    classType: classType,
                    inputKey: key
                }));
            }
            cloudWizardNodes.append(section);
            shownNodes += 1;
        }

        if (cloudWizardNodesEmpty) {
            cloudWizardNodesEmpty.hidden = shownNodes > 0;
            if (!shownNodes) {
                cloudWizardNodesEmpty.textContent = entries.length
                    ? "No editable fields with Additional hidden."
                    : "No nodes in this Prompt.";
            }
        }
    }

    function isCloudLinkRef(value) {
        return Array.isArray(value)
            && value.length === 2
            && (typeof value[0] === "string" || typeof value[0] === "number")
            && typeof value[1] === "number"
            && Number.isFinite(value[1]);
    }

    function cloudWizardBindingKey(nodeId, inputKey) {
        return String(nodeId) + "\0" + String(inputKey);
    }

    function isCloudCoreAssetRef(value) {
        return value !== null
            && typeof value === "object"
            && !Array.isArray(value)
            && String(value.__type || "") === "core/ASSET";
    }

    function isCloudFilenameWidget(classType, key, value) {
        if (isCloudLinkRef(value)) {
            return false;
        }
        if (isCloudCoreAssetRef(value)) {
            return true;
        }
        if (typeof value !== "string") {
            return false;
        }
        const keyNorm = String(key || "").toLowerCase();
        const ct = String(classType || "").toLowerCase();
        const known = {
            loadimage: ["image"],
            loadimagemask: ["image"],
            loadimageoutput: ["image"],
            loadvideo: ["file", "video"],
            vhs_loadvideo: ["video", "file", "image"],
            loadaudio: ["audio"],
            load3d: ["model_file"]
        };
        if (known[ct] && known[ct].includes(keyNorm)) {
            return true;
        }
        if (/^load/i.test(String(classType || ""))
            && ["image", "file", "video", "audio", "model_file"].includes(keyNorm)) {
            return true;
        }
        // Generic filename-looking string widgets (image/file).
        if (["image", "file"].includes(keyNorm) && /\.\w{2,5}$/.test(value)) {
            return true;
        }
        return false;
    }

    function cloudAssetPickerMediaKind(classType, inputKey) {
        const keyNorm = String(inputKey || "").toLowerCase();
        const ct = String(classType || "").toLowerCase();
        if (keyNorm === "video" || ct.includes("video")) {
            return "Video";
        }
        if (keyNorm === "image" || ct.includes("image")) {
            return "Image";
        }
        return "";
    }

    function buildCloudWizardInputRow(label, value, assign, options) {
        const readOnly = Boolean(options && options.readOnly);
        const disableAssetPicker = Boolean(options && options.disableAssetPicker);
        const nodeId = options && options.nodeId != null ? String(options.nodeId) : "";
        const classType = options && options.classType != null ? String(options.classType) : "";
        const inputKey = options && options.inputKey != null ? String(options.inputKey) : label;
        const item = document.createElement("li");
        item.classList.add("cloud-wizard-input");
        if (readOnly) {
            item.classList.add("is-additional", "is-readonly");
        }
        const filenameWidget = !readOnly && !disableAssetPicker && nodeId
            && isCloudFilenameWidget(classType, inputKey, value);
        const structured = value !== null && typeof value === "object" && !isCloudCoreAssetRef(value);
        const longText = typeof value === "string"
            && (value.includes("\n") || value.length > 160);
        if ((structured || longText) && !filenameWidget) {
            item.classList.add("is-multiline");
        }
        if (structured && !filenameWidget) {
            item.classList.add("is-structured");
        }
        if (filenameWidget) {
            item.classList.add("is-asset-input");
        }
        const key = document.createElement("span");
        key.className = "recipe-key";
        key.textContent = label || "(unnamed)";
        const host = document.createElement("div");
        host.className = "recipe-value-host";
        if (filenameWidget) {
            appendCloudWizardAssetField(host, value, assign, {
                nodeId: nodeId,
                classType: classType,
                inputKey: inputKey
            });
        } else {
            appendCloudWizardValue(host, value, assign, {
                readOnly: readOnly,
                nodeId: nodeId,
                classType: classType
            });
        }
        item.append(key, host);
        return item;
    }

    function displayValueForCloudAssetField(value) {
        if (isCloudCoreAssetRef(value)) {
            const info = value.info && typeof value.info === "object" ? value.info : null;
            return (info && (info.file_path || info.filePath)) || "Comfy asset";
        }
        return value == null ? "" : String(value);
    }

    function formatAssetPixelSize(width, height) {
        const w = Number(width) || 0;
        const h = Number(height) || 0;
        if (w <= 0 || h <= 0) {
            return "";
        }
        return w + "×" + h;
    }

    function appendCloudWizardAssetField(host, value, assign, options) {
        const nodeId = String(options.nodeId || "");
        const inputKey = String(options.inputKey || "");
        const classType = String(options.classType || "");
        const bindKey = cloudWizardBindingKey(nodeId, inputKey);
        let keptValue = displayValueForCloudAssetField(value);

        const wrap = document.createElement("div");
        wrap.className = "cloud-wizard-asset-field";

        // One main host: either filename field or pick card (never both).
        const main = document.createElement("div");
        main.className = "cloud-wizard-asset-main";

        const actions = document.createElement("div");
        actions.className = "cloud-wizard-asset-actions";
        const libraryBtn = ctaButton({ label: "Select from assets", tone: "gold" });
        actions.append(libraryBtn);

        const paint = () => {
            const binding = cloudWizardInputBindings.get(bindKey);
            main.replaceChildren();
            if (binding) {
                wrap.classList.add("is-picked");
                main.className = "cloud-wizard-asset-main cloud-wizard-asset-pick";
                libraryBtn.textContent = "Change";
                if (binding.thumbnail) {
                    const img = document.createElement("img");
                    img.alt = "";
                    img.src = binding.thumbnail;
                    main.append(img);
                } else {
                    const fallback = document.createElement("div");
                    fallback.className = "cloud-asset-picker-fallback";
                    fallback.textContent = binding.isVideo ? "Video" : "Image";
                    main.append(fallback);
                }
                const meta = document.createElement("div");
                meta.className = "cloud-wizard-asset-pick-meta";
                const name = document.createElement("span");
                name.className = "cloud-wizard-asset-pick-name";
                name.textContent = binding.fileName || ("Asset #" + binding.assetId);
                meta.append(name);
                const sizeText = formatAssetPixelSize(binding.width, binding.height);
                if (sizeText) {
                    const size = document.createElement("span");
                    size.className = "cloud-wizard-asset-pick-note";
                    size.textContent = sizeText;
                    meta.append(size);
                }
                main.append(meta);
            } else {
                wrap.classList.remove("is-picked");
                main.className = "cloud-wizard-asset-main";
                libraryBtn.textContent = "Select from assets";
                main.append(buildCloudWizardScalarField(keptValue, (next) => {
                    keptValue = next == null ? "" : String(next);
                    assign(keptValue);
                }, { readOnly: false }));
            }
        };

        libraryBtn.addEventListener("click", () => {
            openCloudAssetPicker({
                nodeId: nodeId,
                inputKey: inputKey,
                classType: classType,
                onPick: (asset) => {
                    cloudWizardInputBindings.set(bindKey, {
                        nodeId: nodeId,
                        input: inputKey,
                        assetId: Number(asset.id),
                        fileName: asset.fileName || ("Asset #" + asset.id),
                        thumbnail: asset.thumbnail || "",
                        isVideo: Boolean(asset.isVideo),
                        width: Number(asset.width) || 0,
                        height: Number(asset.height) || 0
                    });
                    // Keep Prompt widget as a readable name until server binds core/ASSET.
                    keptValue = asset.fileName || keptValue;
                    assign(keptValue);
                    paint();
                }
            });
        });

        // Filename field above; Select/Change CTA bottom-left under it.
        wrap.append(main, actions);
        host.append(wrap);
        paint();
    }

    function closeCloudAssetPicker() {
        if (!cloudAssetPicker || cloudAssetPicker.hidden) {
            cloudAssetPickerTarget = null;
            setAssetOverCloudPicker(false);
            return;
        }
        cloudAssetPicker.hidden = true;
        cloudAssetPickerTarget = null;
        cloudAssetPickerBusy = false;
        setAssetOverCloudPicker(false);
        if (cloudAssetPickerGrid) {
            cloudAssetPickerGrid.replaceChildren();
        }
        if (cloudAssetPickerSearch) {
            cloudAssetPickerSearch.value = "";
        }
        cloudAssetPickerSearchValue = "";
        if (cloudAssetPickerMore) {
            cloudAssetPickerMore.hidden = true;
        }
        if (cloudAssetPickerEmpty) {
            cloudAssetPickerEmpty.hidden = true;
        }
    }

    function openCloudAssetPicker(target) {
        if (!cloudAssetPicker || !target) {
            return;
        }
        cloudAssetPickerTarget = target;
        cloudAssetPickerPage = 1;
        cloudAssetPickerSearchValue = cloudAssetPickerSearch
            ? String(cloudAssetPickerSearch.value || "").trim()
            : "";
        cloudAssetPicker.hidden = false;
        if (cloudAssetPickerSearch) {
            cloudAssetPickerSearch.focus();
        }
        void loadCloudAssetPickerPage(1, false);
    }

    async function loadCloudAssetPickerPage(page, append) {
        if (!cloudAssetPickerGrid || !cloudAssetPickerTarget || cloudAssetPickerBusy) {
            return;
        }
        cloudAssetPickerBusy = true;
        const ticket = ++cloudAssetPickerTicket;
        const mediaKind = cloudAssetPickerMediaKind(
            cloudAssetPickerTarget.classType,
            cloudAssetPickerTarget.inputKey
        );
        const params = new URLSearchParams();
        params.set("PageNumber", String(Math.max(1, page)));
        params.set("PageSize", "24");
        if (cloudAssetPickerSearchValue) {
            params.set("Search", cloudAssetPickerSearchValue);
        }
        if (nsfwHideInput && nsfwHideInput.checked) {
            params.set("Filter.HideNSFW", "true");
        }
        if (mediaKind) {
            params.set("Filter.MediaKind", mediaKind);
        }

        try {
            const response = await fetch("/api/assets?" + params.toString());
            if (!response.ok) {
                if (ticket === cloudAssetPickerTicket) {
                    showErrorToast(await errorMessage(response, "Could not load library assets."), {
                        title: "Library"
                    });
                }
                return;
            }
            const data = await response.json();
            if (ticket !== cloudAssetPickerTicket) {
                return;
            }
            const rawItems = Array.isArray(data.items)
                ? data.items
                : (Array.isArray(data.Items) ? data.Items : []);
            const total = Number(data.totalCount ?? data.TotalCount ?? rawItems.length) || 0;
            const items = rawItems.map((entry) => {
                const short = normalizeShort(entry);
                return {
                    id: short.id,
                    fileName: short.fileName || ("#" + short.id),
                    thumbnail: short.thumbnail,
                    isVideo: short.isVideo,
                    nsfw: short.nsfw
                };
            });

            if (!append) {
                cloudAssetPickerGrid.replaceChildren();
            }
            for (const asset of items) {
                cloudAssetPickerGrid.append(buildCloudAssetPickerCard(asset));
            }
            cloudAssetPickerPage = Math.max(1, page);
            cloudAssetPickerHasMore = cloudAssetPickerPage * 24 < total;
            if (cloudAssetPickerMore) {
                cloudAssetPickerMore.hidden = !cloudAssetPickerHasMore;
            }
            if (cloudAssetPickerEmpty) {
                const empty = cloudAssetPickerGrid.children.length === 0;
                cloudAssetPickerEmpty.hidden = !empty;
                cloudAssetPickerEmpty.textContent = cloudAssetPickerSearchValue
                    ? "No assets match."
                    : "Library is empty.";
            }
            applyBlur();
        } catch (error) {
            if (ticket === cloudAssetPickerTicket) {
                showErrorToast("Could not load library assets.", { title: "Library" });
            }
        } finally {
            if (ticket === cloudAssetPickerTicket) {
                cloudAssetPickerBusy = false;
            }
        }
    }

    function buildCloudAssetPickerCard(asset) {
        const card = document.createElement("div");
        card.className = "cloud-asset-picker-card";
        card.dataset.id = String(asset.id);
        const displayName = String(asset.fileName || "").trim() || ("#" + asset.id);
        card.title = displayName;

        // Div host so the NSFW eye button is not nested inside another <button>.
        const pick = document.createElement("div");
        pick.className = "cloud-asset-picker-pick";
        pick.setAttribute("role", "button");
        pick.tabIndex = 0;
        pick.setAttribute("aria-label", "Use " + displayName);

        const thumb = document.createElement("div");
        thumb.className = "cloud-asset-picker-thumb";
        const censor = Boolean(asset.nsfw);
        if (asset.thumbnail) {
            const img = document.createElement("img");
            img.alt = "";
            img.src = asset.thumbnail;
            img.dataset.nsfw = censor ? "true" : "false";
            if (censor && nsfwBlurInput && nsfwBlurInput.checked) {
                img.classList.add("is-blurred");
            }
            thumb.append(img);
        } else {
            const fallback = document.createElement("div");
            fallback.className = "cloud-asset-picker-fallback";
            fallback.textContent = asset.isVideo ? "Video" : "Image";
            thumb.append(fallback);
        }
        pick.append(thumb);

        const label = document.createElement("span");
        label.className = "cloud-asset-picker-name";
        label.textContent = displayName;
        pick.append(label);

        const selectAsset = async () => {
            const target = cloudAssetPickerTarget;
            let picked = asset;
            // Short list has no fileName/size — enrich once on pick for the Runner binding label.
            try {
                const response = await fetch("/api/assets/" + asset.id);
                if (response.ok) {
                    const detail = normalizeDetail(await response.json());
                    picked = {
                        id: detail.id,
                        fileName: detail.fileName || asset.fileName || ("Asset #" + asset.id),
                        thumbnail: detail.thumbnail || asset.thumbnail || "",
                        isVideo: detail.isVideo,
                        nsfw: detail.nsfw,
                        width: detail.width || 0,
                        height: detail.height || 0
                    };
                }
            } catch (error) {
                // Keep the short-list card payload.
            }
            closeCloudAssetPicker();
            if (target && typeof target.onPick === "function") {
                target.onPick(picked);
            }
        };
        pick.addEventListener("click", () => {
            void selectAsset();
        });
        pick.addEventListener("keydown", (event) => {
            if (event.key !== "Enter" && event.key !== " ") {
                return;
            }
            event.preventDefault();
            void selectAsset();
        });

        const view = window.ScribeControls && ctaButton({
                label: "View",
                tone: "gold",
                className: "cloud-asset-picker-view"
            });
        view.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            setAssetOverCloudPicker(true);
            void openAsset({ id: asset.id });
        });

        card.append(pick, view);
        return card;
    }

    function appendCloudWizardValue(host, value, assign, options) {
        const readOnly = Boolean(options && options.readOnly);
        if (isCloudLinkRef(value)) {
            const row = document.createElement("div");
            row.className = "cloud-wizard-link";
            const nodeInput = textInput({
                type: "text",
                value: value[0],
                readOnly: readOnly,
                disabled: readOnly,
                ariaLabel: "Linked node id"
            });
            const slotInput = textInput({
                type: "number",
                className: "cloud-wizard-link-slot",
                value: value[1],
                readOnly: readOnly,
                disabled: readOnly,
                ariaLabel: "Linked output slot"
            });
            if (!readOnly) {
                const sync = () => {
                    const nodeId = nodeInput.value;
                    const slot = Number(slotInput.value);
                    assign([
                        /^\d+$/.test(nodeId) ? Number(nodeId) : nodeId,
                        Number.isFinite(slot) ? slot : 0
                    ]);
                };
                nodeInput.addEventListener("input", sync);
                slotInput.addEventListener("input", sync);
            }
            row.append(nodeInput, slotInput);
            host.append(row);
            return;
        }

        if (Array.isArray(value)) {
            const list = document.createElement("div");
            list.className = "node-array";
            value.forEach((entry, index) => {
                if (isCloudLinkRef(entry)) {
                    if (cloudWizardHidesAdditional()) {
                        return;
                    }
                    const nest = document.createElement("div");
                    nest.className = "node-nested";
                    const idx = document.createElement("span");
                    idx.className = "recipe-key";
                    idx.textContent = String(index);
                    nest.append(idx);
                    appendCloudWizardValue(nest, entry, (next) => {
                        value[index] = next;
                    }, { readOnly: true });
                    list.append(nest);
                    return;
                }
                if (entry !== null && typeof entry === "object") {
                    const nest = document.createElement("div");
                    nest.className = "node-nested";
                    const idx = document.createElement("span");
                    idx.className = "recipe-key";
                    idx.textContent = String(index);
                    nest.append(idx);
                    appendCloudWizardValue(nest, entry, (next) => {
                        value[index] = next;
                    }, { readOnly: readOnly });
                    list.append(nest);
                } else {
                    const field = buildCloudWizardScalarField(entry, (next) => {
                        value[index] = next;
                    }, { readOnly: readOnly });
                    field.classList.add("node-array-item");
                    list.append(field);
                }
            });
            host.append(list);
            return;
        }

        if (value !== null && typeof value === "object") {
            const nest = document.createElement("ul");
            nest.className = "recipe-grid node-object cloud-wizard-grid";
            for (const [key, entry] of Object.entries(value)) {
                const additional = isCloudWizardAdditionalKey(key) || isCloudWizardAdditionalValue(entry);
                if (additional && cloudWizardHidesAdditional()) {
                    continue;
                }
                nest.append(buildCloudWizardInputRow(key, entry, (next) => {
                    value[key] = next;
                }, { readOnly: readOnly || additional }));
            }
            host.append(nest);
            return;
        }

        host.append(buildCloudWizardScalarField(value, assign, { readOnly: readOnly }));
    }

    function buildCloudWizardScalarField(value, assign, options) {
        const readOnly = Boolean(options && options.readOnly);
        const field = document.createElement("div");
        field.className = "cloud-wizard-field";
        if (readOnly) {
            field.classList.add("is-readonly");
        }
        if (typeof value === "boolean") {
            const input = checkbox({
                checked: value,
                disabled: readOnly,
                onChange: readOnly ? undefined : (checked) => assign(checked)
            });
            field.append(input);
            return field;
        }
        if (typeof value === "number") {
            const input = textInput({
                type: "number",
                step: "any",
                value: value,
                readOnly: readOnly,
                onInput: readOnly
                    ? undefined
                    : (raw) => {
                        const next = raw === "" ? 0 : Number(raw);
                        assign(Number.isFinite(next) ? next : value);
                    }
            });
            field.append(input);
            return field;
        }
        const text = value == null ? "" : String(value);
        // Textarea only for real multi-line / long prompt text. Single-line paths
        // (UNET_NAME, ckpt, etc.) stay <input> — never a multi-line void.
        const useTextarea = text.includes("\n") || text.length > 160;
        if (useTextarea) {
            const area = typeof Controls.createNodeEditTextarea === "function"
                ? Controls.createNodeEditTextarea({
                    value: text,
                    readOnly: readOnly,
                    onInput: readOnly ? null : (next) => assign(next)
                })
                : (() => {
                    const el = document.createElement("textarea");
                    el.className = "cloud-wizard-textarea node-edit-textarea";
                    el.rows = 1;
                    el.value = text;
                    el.readOnly = readOnly;
                    const fit = () => {
                        el.style.height = "0px";
                        el.style.height = Math.min(420, el.scrollHeight) + "px";
                    };
                    if (!readOnly) {
                        el.addEventListener("input", () => {
                            assign(el.value);
                            fit();
                        });
                    }
                    queueMicrotask(fit);
                    return el;
                })();
            field.append(area);
        } else {
            const input = textInput({
                type: "text",
                value: text,
                readOnly: readOnly,
                onInput: readOnly ? undefined : (raw) => assign(raw)
            });
            field.append(input);
        }
        return field;
    }

    async function submitCloudWizard(options) {
        if (cloudWizardMode === "pipeline") {
            await submitPipelineWizard(options);
            return;
        }

        const item = cloudWizardAsset;
        const prompt = cloudWizardPrompt;
        // Capture before closeCloudWizardForced() resets source to "asset".
        const source = cloudWizardSource === "workflow" ? "workflow" : "asset";
        if (!item || !prompt || cloudRunBusy || cloudWizardLoading) {
            return;
        }

        const skipIngest = Boolean(options && options.skipIngest);
        const ingestMeta = {
            tags: skipIngest ? [] : tagsOf(cloudWizardIngestForm),
            isNsfw: skipIngest ? false : Boolean(cloudWizardNsfw && cloudWizardNsfw.checked),
            comment: skipIngest
                ? null
                : (cloudWizardComment ? String(cloudWizardComment.value || "").trim() : null) || null
        };
        const inputs = collectWizardInputBindings();
        const body = {
            workflow: prompt,
            inputs: inputs,
            tags: ingestMeta.tags,
            isNsfw: ingestMeta.isNsfw,
            comment: ingestMeta.comment
        };
        // Unfinished Project Mode: pin the new job to this project (link only).
        if (activeProject && activeProject.id > 0 && !activeProject.isFinished) {
            body.projectId = activeProject.id;
        }
        const uploadCount = inputs.length;

        cloudRunBusy = true;
        cloudWizardLoading = true;
        stopCloudPoll();
        // Close source asset sidebar when the final Run (or Skip) submits.
        closeSidebar();
        closeCloudWizardForced();

        const startUrl = source === "workflow"
            ? ("/api/workflows/" + item.id + "/cloud-jobs")
            : ("/api/assets/" + item.id + "/cloud-jobs");

        try {
            const startResponse = await fetch(startUrl, {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (!startResponse.ok) {
                showErrorToast(await errorMessage(startResponse, "Could not queue the Cloud job."), {
                    title: "Run on Cloud"
                });
                return;
            }

            let job = normalizeCloudJob(await startResponse.json());
            upsertJobsSheetItem(job);
            // Stay on the current dashboard tab after Run; never auto-open outputs / auto-retry.
            openJobsSheet();
            showInfoToast(
                uploadCount
                    ? ("Queued with " + uploadCount + " library input" + (uploadCount === 1 ? "" : "s") + ".")
                    : "Job queued.",
                { title: "Run on Cloud", success: true }
            );

            await pollCloudJob(job);
        } catch (error) {
            showErrorToast("Could not queue the Cloud job.", { title: "Run on Cloud" });
        } finally {
            cloudRunBusy = false;
            cloudWizardLoading = false;
            setComfySidebarActions(!sidebar.hidden);
        }
    }

    async function submitPipelineWizard(options) {
        if (!(pipelineWizardId > 0) || !pipelineWizardStages.length || cloudRunBusy || cloudWizardLoading) {
            return;
        }

        const skipIngest = Boolean(options && options.skipIngest);
        const drafts = snapshotPipelineWizardDrafts();
        const stage0 = drafts[0];
        if (!stage0 || !stage0.prompt) {
            showErrorToast("Stage 1 has no Prompt.", { title: "Pipelines" });
            return;
        }

        const ingestMeta = {
            tags: skipIngest ? [] : tagsOf(cloudWizardIngestForm),
            isNsfw: skipIngest ? false : Boolean(cloudWizardNsfw && cloudWizardNsfw.checked),
            comment: skipIngest
                ? null
                : (cloudWizardComment ? String(cloudWizardComment.value || "").trim() : null) || null
        };

        // Capture before closeCloudWizardForced() clears pipelineWizardPause.
        const pauseAfterEachStage = Boolean(pipelineWizardPause);
        const body = {
            pauseAfterEachStage: pauseAfterEachStage,
            workflow: stage0.prompt,
            inputs: stage0.inputs || [],
            tags: ingestMeta.tags,
            isNsfw: ingestMeta.isNsfw,
            comment: ingestMeta.comment
        };
        if (isProjectModeActive() && activeProject && activeProject.id > 0 && !activeProject.isFinished) {
            body.projectId = activeProject.id;
        }

        const pipelineId = pipelineWizardId;
        pipelineRunStageDrafts = drafts;

        cloudRunBusy = true;
        cloudWizardLoading = true;
        closeCloudWizardForced();

        try {
            showInfoToast("Starting pipeline…", { title: "Pipelines" });
            const response = await fetch("/api/pipelines/" + pipelineId + "/run", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                pipelineRunStageDrafts = null;
                showErrorToast(await errorMessage(response, "Could not start pipeline."), {
                    title: "Pipelines"
                });
                return;
            }
            const run = await response.json();
            const job = run.currentJob ?? run.CurrentJob;
            // New run: clear any prior-run Progress rows, then land on Progress.
            clearPipelineProgressRun();
            activePipelineRunId = pipelineId;
            activePipelineRunJobId = Number(job && (job.id ?? job.Id)) || 0;
            activePipelineRunPause = pauseAfterEachStage
                || Boolean(run.pauseAfterEachStage ?? run.PauseAfterEachStage);
            if (!openPipelineView || Number(openPipelineView.id) !== pipelineId) {
                await openPipelineViewDialog(pipelineId);
            }
            selectPipelinePanel("progress");
            applyPipelineRunUi(run);
            if (activePipelineRunJobId > 0) {
                pollPipelineProgress(pipelineId, activePipelineRunJobId);
            }
            showInfoToast("Pipeline stage started.", { title: "Pipelines", success: true });
        } catch (error) {
            pipelineRunStageDrafts = null;
            showErrorToast("Could not start pipeline.", { title: "Pipelines" });
        } finally {
            cloudRunBusy = false;
            cloudWizardLoading = false;
            setComfySidebarActions(!sidebar.hidden);
        }
    }

    function pollCloudJob(job) {
        return new Promise((resolve) => {
            cloudPollJobId = Number(job && job.id) || 0;
            let transientFailures = 0;
            let emptyOutputsSince = 0;
            const tick = async () => {
                if (document.hidden) {
                    cloudPollPaused = true;
                    cloudPollResume = { tick };
                    return;
                }
                try {
                    const response = await fetch("/api/cloud-jobs/" + job.id);
                    if (!response.ok) {
                        transientFailures += 1;
                        if (transientFailures >= 3) {
                            stopCloudPoll();
                            openJobsSheet();
                            showErrorToast(await errorMessage(response, "Cloud job status failed."), {
                                title: "Run on Cloud"
                            });
                            resolve();
                            return;
                        }
                        cloudPollResume = { tick };
                        cloudPollTimer = window.setTimeout(tick, 2000);
                        return;
                    }

                    transientFailures = 0;
                    const previous = job;
                    job = normalizeCloudJob(await response.json());
                    upsertJobsSheetItem(job);
                    const status = String(job.status || "").toLowerCase();

                    if (status === "succeeded") {
                        // Stay on Jobs — toast offers View. Do not auto-retry or auto-open outputs.
                        // Keep polling briefly if outputs are still empty (server recovery window).
                        const hasOutputs = Array.isArray(job.outputs)
                            && job.outputs.some((o) => o && o.id);
                        if (!hasOutputs) {
                            if (!emptyOutputsSince) {
                                emptyOutputsSince = Date.now();
                            }
                            if (Date.now() - emptyOutputsSince < 10 * 60 * 1000) {
                                cloudPollResume = { tick };
                                cloudPollTimer = window.setTimeout(tick, 2000);
                                return;
                            }
                        }
                        stopCloudPoll();
                        openJobsSheet();
                        maybeToastJobCompletion(previous, job);
                        resolve();
                        return;
                    }

                    if (isCloudJobTerminalFailure(status)) {
                        // Terminal failure: stop polling permanently. Never resubmit / auto-retry.
                        stopCloudPoll();
                        openJobsSheet();
                        maybeToastJobCompletion(previous, job);
                        resolve();
                        return;
                    }

                    // Live progress stays on the Jobs dashboard item — no run-progress toast.
                    cloudPollResume = { tick };
                    cloudPollTimer = window.setTimeout(tick, 2000);
                } catch (error) {
                    transientFailures += 1;
                    if (transientFailures >= 3) {
                        stopCloudPoll();
                        openJobsSheet();
                        showErrorToast("Cloud job status failed.", { title: "Run on Cloud" });
                        resolve();
                        return;
                    }
                    cloudPollResume = { tick };
                    cloudPollTimer = window.setTimeout(tick, 2000);
                }
            };
            cloudPollResume = { tick };
            cloudPollTimer = window.setTimeout(tick, 1500);
        });
    }

    function contentDispositionFileName(response) {
        const header = response.headers.get("Content-Disposition") || "";
        const utf = /filename\*=UTF-8''([^;]+)/i.exec(header);
        if (utf && utf[1]) {
            try {
                return decodeURIComponent(utf[1]);
            } catch (error) {
                return utf[1];
            }
        }
        const plain = /filename=\"?([^\";]+)\"?/i.exec(header);
        return plain && plain[1] ? plain[1] : "";
    }

    async function markCloudJobIngested(jobId, assetId) {
        const localJobId = Number(jobId);
        const libraryId = Number(assetId);
        if (!Number.isFinite(localJobId) || localJobId <= 0
            || !Number.isFinite(libraryId) || libraryId <= 0) {
            return null;
        }
        try {
            const payload = { assetIds: [libraryId] };
            // Unfinished Project Mode: also pin Output links to this project.
            if (activeProject && activeProject.id > 0 && !activeProject.isFinished) {
                payload.projectId = activeProject.id;
            }
            const response = await fetch("/api/cloud-jobs/" + localJobId + "/ingested", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(payload)
            });
            if (!response.ok) {
                return null;
            }
            const job = normalizeCloudJob(await response.json());
            upsertJobsSheetItem(job);
            return job;
        } catch (error) {
            return null;
        }
    }

    async function downloadCloudJobOutputFile(job) {
        const outputs = Array.isArray(job && job.outputs)
            ? job.outputs.filter((o) => o && o.id)
            : [];
        if (!outputs.length) {
            throw new Error("Job succeeded with no saveable outputs.");
        }
        const output = outputs[0];
        const contentResponse = await fetch(
            "/api/cloud-jobs/" + job.id + "/outputs/"
                + encodeURIComponent(output.id) + "/content"
        );
        if (!contentResponse.ok) {
            throw new Error(await errorMessage(contentResponse, "Could not download Cloud output."));
        }
        const blob = await contentResponse.blob();
        const fileName = output.name
            || contentDispositionFileName(contentResponse)
            || ("cloud-" + output.id);
        const mime = output.contentType || blob.type || "application/octet-stream";
        return new File([blob], fileName, { type: mime });
    }

    async function saveJobOutputFromAssets(jobId) {
        if (cloudSaveBusy || jobsActionBusy || cloudRunBusy) {
            return;
        }
        const id = Number(jobId);
        jobsActionBusy = true;
        clearJobAssetOutputActions();
        showBatchToast({
            kind: "cloud-save",
            title: "Saving to library…",
            detail: "Preparing Cloud output",
            indeterminate: true
        });
        try {
            let job = (openJobModalJob && openJobModalJob.id === id)
                ? openJobModalJob
                : jobsSheetItems.find((row) => row.id === id) || null;
            if (!job) {
                const response = await fetch("/api/cloud-jobs/" + id);
                if (!response.ok) {
                    hideBatchToastIf("cloud-save");
                    showErrorToast(await errorMessage(response, "Could not load job."), {
                        title: "Save failed"
                    });
                    return;
                }
                job = normalizeCloudJob(await response.json());
                upsertJobsSheetItem(job);
            }
            if (!cloudJobCanSaveOutput(job)) {
                hideBatchToastIf("cloud-save");
                showInfoToast(
                    cloudJobSavedAssetId(job)
                        ? "This output is already in the library."
                        : "This job has no saveable output yet.",
                    { title: "Save Output To Library" }
                );
                return;
            }
            const ingestMeta = {
                tags: (job.ingestMeta && job.ingestMeta.tags) || [],
                isNsfw: Boolean(job.ingestMeta && job.ingestMeta.isNsfw),
                comment: (job.ingestMeta && job.ingestMeta.comment) || null
            };
            const file = await downloadCloudJobOutputFile(job);
            await saveCloudOutputToLibrary(file, ingestMeta, Number(job.id) || 0, {
                keepJobSheet: true
            });
        } catch (error) {
            hideBatchToastIf("cloud-save");
            showErrorToast(
                error && error.message ? error.message : "Could not save the asset.",
                { title: "Save failed" }
            );
            if (openJobModalJob && openJobModalPanel === "assets") {
                renderJobAssetOutputActions(openJobModalJob);
            }
        } finally {
            jobsActionBusy = false;
        }
    }

    async function saveCloudOutputToLibrary(file, ingestMeta, jobId, options) {
        if (!file || cloudSaveBusy) {
            return;
        }
        cloudSaveBusy = true;
        const linkedJobId = Number(jobId) || 0;
        const keepJobSheet = Boolean(options && options.keepJobSheet);
        const meta = ingestMeta || { tags: [], isNsfw: false, comment: null };
        showBatchToast({
            kind: "cloud-save",
            title: "Saving to library…",
            detail: file.name || "Cloud output",
            indeterminate: true
        });
        try {
            const data = new FormData();
            data.append("File", file);
            data.append("Comment", meta.comment || "");
            data.append("IsNSFW", meta.isNsfw ? "true" : "false");
            data.append("IgnoreDuplicates", "true");
            for (const tag of meta.tags || []) {
                data.append("Tags", tag);
            }
            const response = await fetch("/api/assets", { method: "POST", body: data });
            if (!response.ok) {
                hideBatchToastIf("cloud-save");
                showErrorToast(await errorMessage(response, "Could not save the asset."), {
                    title: "Save failed"
                });
                return;
            }
            const result = await response.json();
            if (result && result.skippedDuplicate) {
                const existingId = Number(result.existingAssetId) || 0;
                if (existingId) {
                    await markCloudJobIngested(linkedJobId, existingId);
                    if (typeof autoLinkNewMembersToActiveProject === "function") {
                        await autoLinkNewMembersToActiveProject("asset", [existingId], {
                            role: "Output"
                        });
                    }
                }
                settleBatchToast({
                    kind: "cloud-save",
                    state: "success",
                    title: "Already in library",
                    detail: "Duplicate skipped.",
                    ratio: 1,
                    pctText: "100%"
                });
                if (keepJobSheet && linkedJobId > 0
                    && openJobModalJob && openJobModalJob.id === linkedJobId) {
                    const refreshed = jobsSheetItems.find((row) => row.id === linkedJobId);
                    if (refreshed) {
                        openJobModalJob = refreshed;
                        renderJobSheet(refreshed);
                    }
                }
                void refresh({ keepPick: true });
                return;
            }
            const savedId = result && result.asset && result.asset.id;
            if (savedId) {
                await markCloudJobIngested(linkedJobId, savedId);
                if (typeof autoLinkNewMembersToActiveProject === "function") {
                    await autoLinkNewMembersToActiveProject("asset", [savedId], {
                        role: "Output"
                    });
                }
            }
            settleBatchToast({
                kind: "cloud-save",
                state: "success",
                title: "Saved to library",
                detail: "Asset added.",
                ratio: 1,
                pctText: "100%"
            });
            await refresh({ keepPick: true });
            if (keepJobSheet && linkedJobId > 0
                && openJobModalJob && openJobModalJob.id === linkedJobId) {
                const refreshed = jobsSheetItems.find((row) => row.id === linkedJobId);
                if (refreshed) {
                    openJobModalJob = refreshed;
                    renderJobSheet(refreshed);
                }
                return;
            }
            if (savedId) {
                void openAsset({ id: savedId });
            }
        } catch (error) {
            hideBatchToastIf("cloud-save");
            showErrorToast("Could not save the asset.", { title: "Save failed" });
        } finally {
            cloudSaveBusy = false;
        }
    }


    // —— Projects feature ——
    function normalizeProject(row) {
        return {
            id: Number(row && (row.id ?? row.Id)) || 0,
            name: String((row && (row.name ?? row.Name)) || "").trim(),
            description: (row && (row.description ?? row.Description)) || null,
            isFinished: Boolean(row && (row.isFinished ?? row.IsFinished)),
            createdAt: Number(row && (row.createdAt ?? row.CreatedAt)) || 0,
            updatedAt: Number(row && (row.updatedAt ?? row.UpdatedAt)) || 0,
            assetCount: Number(row && (row.assetCount ?? row.AssetCount)) || 0,
            sourceAssetCount: Number(row && (row.sourceAssetCount ?? row.SourceAssetCount)) || 0,
            outputAssetCount: Number(row && (row.outputAssetCount ?? row.OutputAssetCount)) || 0,
            workflowCount: Number(row && (row.workflowCount ?? row.WorkflowCount)) || 0,
            pipelineCount: Number(row && (row.pipelineCount ?? row.PipelineCount)) || 0,
            jobCount: Number(row && (row.jobCount ?? row.JobCount)) || 0
        };
    }

    function isProjectModeActive() {
        return Boolean(activeProject && activeProject.id > 0);
    }

    function readStoredProjectMode() {
        try {
            const raw = sessionStorage.getItem(PROJECT_MODE_STORAGE_KEY);
            if (!raw) {
                return null;
            }
            const parsed = JSON.parse(raw);
            const id = Number(parsed && parsed.id) || 0;
            if (!(id > 0)) {
                return null;
            }
            const role = parsed.role === "Output"
                ? "Output"
                : (parsed.role === "All" ? "All" : "Source");
            return { id: id, role: role };
        } catch (error) {
            return null;
        }
    }

    function writeStoredProjectMode() {
        try {
            if (!activeProject || !(activeProject.id > 0)) {
                sessionStorage.removeItem(PROJECT_MODE_STORAGE_KEY);
                return;
            }
            sessionStorage.setItem(PROJECT_MODE_STORAGE_KEY, JSON.stringify({
                id: activeProject.id,
                role: projectAssetRole === "Output"
                    ? "Output"
                    : (projectAssetRole === "All" ? "All" : "Source")
            }));
        } catch (error) {
            // Private mode / quota — Project Mode still works for this page life.
        }
    }

    function clearStoredProjectMode() {
        try {
            sessionStorage.removeItem(PROJECT_MODE_STORAGE_KEY);
        } catch (error) {
            // Ignore storage failures.
        }
    }

    async function restoreProjectModeFromSession() {
        const stored = readStoredProjectMode();
        if (!stored) {
            return;
        }
        try {
            const response = await fetch("/api/projects/" + stored.id);
            if (!response.ok) {
                clearStoredProjectMode();
                return;
            }
            activeProject = normalizeProject(await response.json());
            if (!(activeProject.id > 0)) {
                activeProject = null;
                clearStoredProjectMode();
                return;
            }
            projectAssetRole = stored.role;
            syncProjectModeChrome();
            writeStoredProjectMode();
        } catch (error) {
            clearStoredProjectMode();
            activeProject = null;
            projectAssetRole = "Source";
        }
    }

    async function unlinkMemberFromActiveProject(kind, id) {
        const projectId = activeProject && activeProject.id;
        const memberId = Number(id) || 0;
        if (!(projectId > 0) || !(memberId > 0)) {
            return false;
        }
        try {
            let url;
            if (kind === "workflow") {
                url = "/api/projects/" + projectId + "/workflows/" + memberId;
            } else if (kind === "pipeline") {
                url = "/api/projects/" + projectId + "/pipelines/" + memberId;
            } else {
                url = "/api/projects/" + projectId + "/assets/" + memberId;
                // All → unlink every role for this asset; Source/Output keep the role filter.
                if (projectAssetRole === "Output" || projectAssetRole === "Source") {
                    url += "?role=" + encodeURIComponent(projectAssetRole);
                }
            }
            const response = await fetch(url, { method: "DELETE" });
            return response.ok || response.status === 404;
        } catch (error) {
            return false;
        }
    }

    function projectModeBlocksAdd() {
        if (!activeProject || !(activeProject.id > 0) || !activeProject.isFinished) {
            return false;
        }
        showInfoToast("Finished projects cannot accept new members. Unfreeze first.", {
            title: "Project Mode"
        });
        return true;
    }

    async function autoLinkNewMembersToActiveProject(kind, ids, options) {
        if (!activeProject || !(activeProject.id > 0) || activeProject.isFinished) {
            return;
        }
        const projectId = activeProject.id;
        const unique = Array.from(new Set((ids || []).map(Number).filter((id) => id > 0)));
        if (!unique.length) {
            return;
        }
        const role = options && options.role === "Output" ? "Output" : "Source";
        // Link-only: POST junction rows; never mutate asset/workflow fields.
        // Assets: one batch POST when linking 2+ ids (Add multi-file Project Mode).
        if (kind === "asset" && unique.length > 1) {
            try {
                const response = await fetch("/api/projects/" + projectId + "/assets/batch", {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify({ assetIds: unique, role: role })
                });
                if (!response.ok && response.status !== 409) {
                    console.warn("Project auto-link batch failed", response.status);
                }
            } catch (error) {
                console.warn("Project auto-link batch error", error);
            }
            return;
        }
        for (const id of unique) {
            try {
                let response;
                if (kind === "workflow") {
                    response = await fetch("/api/projects/" + projectId + "/workflows", {
                        method: "POST",
                        headers: { "Content-Type": "application/json" },
                        body: JSON.stringify({ workflowId: id })
                    });
                } else if (kind === "pipeline") {
                    response = await fetch("/api/projects/" + projectId + "/pipelines", {
                        method: "POST",
                        headers: { "Content-Type": "application/json" },
                        body: JSON.stringify({ pipelineId: id })
                    });
                } else {
                    response = await fetch("/api/projects/" + projectId + "/assets", {
                        method: "POST",
                        headers: { "Content-Type": "application/json" },
                        body: JSON.stringify({ assetId: id, role: role })
                    });
                }
                if (!response.ok && response.status !== 409) {
                    // Soft-fail individual links; Add itself already succeeded.
                    console.warn("Project auto-link failed", kind, id, response.status);
                }
            } catch (error) {
                console.warn("Project auto-link error", kind, id, error);
            }
        }
    }

    function syncProjectModeTagsOnlyEdit() {
        const tagsOnly = isProjectModeActive();
        if (editForm) {
            editForm.classList.toggle("is-tags-only", tagsOnly && editing);
            for (const section of editForm.querySelectorAll(".edit-section")) {
                const heading = section.querySelector(".recipe-heading");
                const label = heading ? String(heading.textContent || "").trim().toLowerCase() : "";
                // Keep Tags; hide Comment / NSFW while Project Mode Edit is tags-only.
                section.hidden = Boolean(tagsOnly && editing && label && label !== "tags");
            }
        }
        if (workflowEditForm) {
            workflowEditForm.classList.toggle("is-tags-only", tagsOnly && workflowEditing);
        }
        if (workflowEditName) {
            const nameLabel = workflowEditName.closest("label");
            if (nameLabel) {
                nameLabel.hidden = Boolean(tagsOnly && workflowEditing);
            }
            workflowEditName.disabled = Boolean(tagsOnly && workflowEditing);
        }
    }

    function applyProjectModeAssetChrome() {
        // Edit stays available for tags-only saves; Delete (unlink) stays too.
        if (tagsToggle) {
            tagsToggle.hidden = false;
        }
    }

    function syncProjectModeChrome() {
        const on = Boolean(activeProject && activeProject.id > 0);
        // Root class so CSS vars cascade into overlays / sheets / dialogs / toasts
        // (those sit outside #viewer in the DOM).
        document.documentElement.classList.toggle("is-project-mode", on);
        viewer.classList.toggle("is-project-mode", on);
        if (projectModeBar) {
            projectModeBar.hidden = !on;
        }
        if (projectModeName) {
            projectModeName.textContent = on ? activeProject.name : "";
            projectModeName.title = on ? activeProject.name : "";
        }
        // Source|Output lives under sidebar Projects (mock C); only for Assets tab.
        if (projectAssetRolePanel) {
            projectAssetRolePanel.hidden = !(on && dashboardMode === "assets");
        }
        syncProjectAssetRoleTabs();
        // Refresh open member chrome (tags-only Edit + create CTA rules).
        if (!sidebar.hidden) {
            setToolEditing(editing);
            setComfySidebarActions(true);
        } else {
            applyProjectModeAssetChrome();
        }
        syncWorkflowEditChrome();
        syncProjectModeTagsOnlyEdit();
        if (openJobModalJob) {
            renderJobInfoActions(openJobModalJob);
            if (openJobModalPanel === "assets") {
                renderJobAssetOutputActions(openJobModalJob);
            }
        }
        if (dashboardMode === "jobs" && jobsSheetItems && jobsSheetItems.length) {
            renderJobsSheet();
        }
    }

    function syncProjectAssetRoleTabs() {
        const role = projectAssetRole === "Output"
            ? "Output"
            : (projectAssetRole === "All" ? "All" : "Source");
        const index = role === "Output" ? 2 : (role === "All" ? 1 : 0);
        const apply = (button, tab, on) => {
            if (button) {
                button.classList.toggle("is-selected", on);
                button.setAttribute("aria-selected", on ? "true" : "false");
            }
            if (tab) {
                tab.classList.toggle("is-selected", on);
            }
        };
        apply(projectRoleSource, projectRoleSourceTab, role === "Source");
        apply(projectRoleAll, projectRoleAllTab, role === "All");
        apply(projectRoleOutput, projectRoleOutputTab, role === "Output");
        if (projectAssetRoleTabs) {
            projectAssetRoleTabs.dataset.index = String(index);
        }
    }

    function setProjectAssetRole(role, options) {
        const next = role === "Output" ? "Output" : (role === "All" ? "All" : "Source");
        const changed = next !== projectAssetRole;
        projectAssetRole = next;
        syncProjectAssetRoleTabs();
        if (activeProject) {
            writeStoredProjectMode();
        }
        if (changed || (options && options.force)) {
            if (dashboardMode === "assets" && activeProject) {
                assetPage = 1;
                void refresh();
            }
        }
    }

    function refreshProjectModeScopedLists() {
        // Sticky dashboard tab: only refresh the active surface under the new scope.
        if (dashboardMode === "workflows") {
            void loadWorkflowsSheet();
        } else if (dashboardMode === "jobs") {
            void loadJobsSheet();
        } else {
            assetPage = 1;
            void refresh();
        }
    }

    function enterProjectMode(project) {
        const normalized = normalizeProject(project);
        if (!(normalized.id > 0)) {
            return;
        }
        activeProject = normalized;
        projectAssetRole = "Source";
        // Drop in-progress edits; Project Mode re-entry is tags-only for Edit.
        if (editing) {
            exitEdit();
        }
        if (workflowEditing) {
            discardWorkflowEdit();
        }
        if (selectMode) {
            leaveSelectMode();
        }
        syncProjectModeChrome();
        writeStoredProjectMode();
        closeProjectSheet();
        closeProjectView();
        closeProjectEdit();
        refreshProjectModeScopedLists();
        showInfoToast("Scoped to " + normalized.name + ".", {
            title: "Project Mode",
            success: true
        });
    }

    function exitProjectMode() {
        if (!activeProject) {
            clearStoredProjectMode();
            syncProjectModeChrome();
            return;
        }
        activeProject = null;
        projectAssetRole = "Source";
        clearStoredProjectMode();
        syncProjectModeChrome();
        refreshProjectModeScopedLists();
        showInfoToast("Back to the full library.", { title: "Project Mode" });
    }

    function closeProjectSheet() {
        if (projectSheet) {
            projectSheet.hidden = true;
        }
    }

    function closeProjectEdit() {
        if (projectEditDialog) {
            projectEditDialog.hidden = true;
        }
        projectEditId = 0;
    }

    function closeProjectView() {
        if (projectViewDialog) {
            projectViewDialog.hidden = true;
        }
    }

    function closeProjectDelete() {
        if (projectDeleteDialog) {
            projectDeleteDialog.hidden = true;
        }
        projectDeleteId = 0;
        if (projectDeleteSourceAssets) projectDeleteSourceAssets.checked = false;
        if (projectDeleteOutputAssets) projectDeleteOutputAssets.checked = false;
        if (projectDeleteWorkflows) projectDeleteWorkflows.checked = false;
        if (projectDeletePipelines) projectDeletePipelines.checked = false;
    }

    function closeProjectPicker() {
        if (projectPicker) {
            projectPicker.hidden = true;
        }
        projectPickerTarget = null;
        if (projectPickerList) {
            projectPickerList.replaceChildren();
        }
    }

    async function openProjectSheet() {
        if (!projectSheet) {
            return;
        }
        collapseLibraryMenuPanels();
        projectSheet.hidden = false;
        if (projectSheetSearch) {
            projectSheetSearch.value = "";
        }
        await loadProjectSheet();
    }

    async function loadProjectSheet() {
        if (!projectSheetList) {
            return;
        }
        const ticket = ++projectSheetTicket;
        const params = new URLSearchParams();
        params.set("pageNumber", "1");
        params.set("pageSize", "200");
        const q = projectSheetSearch ? projectSheetSearch.value.trim() : "";
        if (q) {
            params.set("search", q);
        }
        try {
            const response = await fetch("/api/projects?" + params.toString());
            if (ticket !== projectSheetTicket) {
                return;
            }
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not load projects."), {
                    title: "Projects"
                });
                return;
            }
            const payload = await response.json();
            if (ticket !== projectSheetTicket) {
                return;
            }
            const rows = Array.isArray(payload && payload.items)
                ? payload.items
                : (Array.isArray(payload && payload.Items) ? payload.Items : []);
            projectSheetItems = rows.map(normalizeProject);
            renderProjectSheet();
            if (projectSheetCount) {
                const total = Number(payload && (payload.totalCount ?? payload.TotalCount)) || rows.length;
                projectSheetCount.hidden = !q;
                projectSheetCount.textContent = q ? String(total) : "";
            }
        } catch (error) {
            if (ticket !== projectSheetTicket) {
                return;
            }
            showErrorToast("Could not load projects.", { title: "Projects" });
        }
    }

    function renderProjectSheet() {
        if (!projectSheetList) {
            return;
        }
        projectSheetList.replaceChildren();
        if (!projectSheetItems.length) {
            if (projectSheetEmpty) {
                projectSheetEmpty.hidden = false;
            }
            return;
        }
        if (projectSheetEmpty) {
            projectSheetEmpty.hidden = true;
        }
        for (const project of projectSheetItems) {
            projectSheetList.append(buildProjectSheetItem(project));
        }
    }

    function buildProjectSheetItem(project) {
        const bits = [
            project.isFinished ? "Finished" : "Active",
            project.assetCount + " assets",
            project.workflowCount + " workflows",
            project.pipelineCount + " pipelines",
            project.jobCount + " jobs"
        ];
        return Controls.createSheetListItem({
            name: project.name,
            dataset: { projectId: project.id },
            meta: bits.join(" · "),
            actions: [
                {
                    label: "Open",
                    tone: "green",
                    onClick: () => enterProjectMode(project)
                },
                {
                    label: "View",
                    tone: "gold",
                    onClick: () => openProjectView(project.id)
                }
            ]
        });
    }

    function openProjectCreate() {
        projectEditId = 0;
        if (projectEditHeading) {
            projectEditHeading.textContent = "New project";
        }
        if (projectEditName) {
            projectEditName.value = "";
        }
        if (projectEditDescription) {
            projectEditDescription.value = "";
        }
        if (projectEditDialog) {
            projectEditDialog.hidden = false;
        }
        if (projectEditName) {
            projectEditName.focus();
        }
    }

    function openProjectEditFromView(detail) {
        const project = normalizeProject(detail);
        projectEditId = project.id;
        if (projectEditHeading) {
            projectEditHeading.textContent = "Edit project";
        }
        if (projectEditName) {
            projectEditName.value = project.name;
        }
        if (projectEditDescription) {
            projectEditDescription.value = project.description || "";
        }
        if (projectEditDialog) {
            projectEditDialog.hidden = false;
        }
        if (projectEditName) {
            projectEditName.focus();
        }
    }

    async function submitProjectEdit(event) {
        if (event) {
            event.preventDefault();
        }
        const name = projectEditName ? projectEditName.value.trim() : "";
        const description = projectEditDescription ? projectEditDescription.value : "";
        if (name.length < 5 || name.length > 50) {
            showErrorToast("Project name must be 5–50 characters.", { title: "Projects" });
            return;
        }
        const body = JSON.stringify({ name, description });
        const editing = projectEditId > 0;
        try {
            const response = await fetch(
                editing ? "/api/projects/" + projectEditId : "/api/projects",
                {
                    method: editing ? "PUT" : "POST",
                    headers: { "Content-Type": "application/json" },
                    body
                }
            );
            if (!response.ok) {
                showErrorToast(await errorMessage(response, editing ? "Could not update project." : "Could not create project."), {
                    title: "Projects"
                });
                return;
            }
            let detail = null;
            if (editing) {
                const get = await fetch("/api/projects/" + projectEditId);
                if (get.ok) {
                    detail = normalizeProject(await get.json());
                }
            } else {
                detail = normalizeProject(await response.json());
            }
            closeProjectEdit();
            showInfoToast(editing ? "Project updated." : "Project created.", {
                title: "Projects",
                success: true
            });
            if (!projectSheet.hidden) {
                await loadProjectSheet();
            }
            if (detail && !projectViewDialog.hidden) {
                fillProjectView(detail);
            }
            if (activeProject && detail && activeProject.id === detail.id) {
                activeProject = detail;
                syncProjectModeChrome();
                writeStoredProjectMode();
            }
        } catch (error) {
            showErrorToast(editing ? "Could not update project." : "Could not create project.", {
                title: "Projects"
            });
        }
    }

    async function openProjectView(id) {
        if (!(id > 0) || !projectViewDialog) {
            return;
        }
        try {
            const response = await fetch("/api/projects/" + id);
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not open project."), {
                    title: "Projects"
                });
                return;
            }
            fillProjectView(normalizeProject(await response.json()));
            projectViewDialog.hidden = false;
        } catch (error) {
            showErrorToast("Could not open project.", { title: "Projects" });
        }
    }

    function fillProjectView(project) {
        if (projectViewName) {
            projectViewName.textContent = project.name || "—";
            projectViewName.hidden = false;
        }
        if (projectViewDescription) {
            const text = String(project.description || "").trim();
            projectViewDescription.hidden = !text;
            projectViewDescription.textContent = text || "";
        }
        if (projectInfoFields) {
            projectInfoFields.replaceChildren();
            projectInfoFields.hidden = false;
            appendInfoSection(projectInfoFields, "Project", "recipe-file", (grid) => {
                appendInfoFieldRow(grid, "Status", project.isFinished ? "Finished" : "Active");
                appendInfoFieldRow(grid, "Jobs", String(project.jobCount));
                appendInfoFieldRow(grid, "Workflows", String(project.workflowCount));
                appendInfoFieldRow(grid, "Pipelines", String(project.pipelineCount));
                appendInfoFieldRow(grid, "Source assets", String(project.sourceAssetCount));
                appendInfoFieldRow(grid, "Output assets", String(project.outputAssetCount));
            });
        }
        if (projectViewFinish) {
            projectViewFinish.hidden = project.isFinished;
        }
        if (projectViewUnfreeze) {
            projectViewUnfreeze.hidden = !project.isFinished;
        }
        if (projectViewOpen) {
            projectViewOpen.dataset.projectId = String(project.id);
        }
        if (projectViewEdit) {
            projectViewEdit.dataset.projectId = String(project.id);
        }
        if (projectViewDelete) {
            projectViewDelete.dataset.projectId = String(project.id);
        }
        if (projectViewFinish) {
            projectViewFinish.dataset.projectId = String(project.id);
        }
        if (projectViewUnfreeze) {
            projectViewUnfreeze.dataset.projectId = String(project.id);
        }
        projectViewDialog._project = project;
    }

    async function finishOrUnfreezeProject(finished) {
        const project = projectViewDialog && projectViewDialog._project;
        const id = project && project.id;
        if (!(id > 0)) {
            return;
        }
        const path = finished ? "/finish" : "/unfreeze";
        try {
            const response = await fetch("/api/projects/" + id + path, { method: "POST" });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not update project."), {
                    title: "Projects"
                });
                return;
            }
            const detail = normalizeProject(await response.json());
            fillProjectView(detail);
            if (activeProject && activeProject.id === detail.id) {
                activeProject = detail;
                syncProjectModeChrome();
                writeStoredProjectMode();
            }
            if (!projectSheet.hidden) {
                await loadProjectSheet();
            }
            showInfoToast(finished ? "Project finished." : "Project unfrozen.", {
                title: "Projects",
                success: true
            });
        } catch (error) {
            showErrorToast("Could not update project.", { title: "Projects" });
        }
    }

    function openProjectDelete(id) {
        projectDeleteId = Number(id) || 0;
        if (!(projectDeleteId > 0) || !projectDeleteDialog) {
            return;
        }
        if (projectDeleteSourceAssets) projectDeleteSourceAssets.checked = false;
        if (projectDeleteOutputAssets) projectDeleteOutputAssets.checked = false;
        if (projectDeleteWorkflows) projectDeleteWorkflows.checked = false;
        if (projectDeletePipelines) projectDeletePipelines.checked = false;
        projectDeleteDialog.hidden = false;
    }

    async function confirmProjectDelete() {
        const id = projectDeleteId;
        if (!(id > 0)) {
            closeProjectDelete();
            return;
        }
        const body = {
            deleteSourceAssets: Boolean(projectDeleteSourceAssets && projectDeleteSourceAssets.checked),
            deleteOutputAssets: Boolean(projectDeleteOutputAssets && projectDeleteOutputAssets.checked),
            deleteWorkflows: Boolean(projectDeleteWorkflows && projectDeleteWorkflows.checked),
            deletePipelines: Boolean(projectDeletePipelines && projectDeletePipelines.checked)
        };
        if (projectDeleteConfirm) {
            projectDeleteConfirm.disabled = true;
        }
        try {
            const response = await fetch("/api/projects/" + id, {
                method: "DELETE",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not delete project."), {
                    title: "Projects"
                });
                return;
            }
            closeProjectDelete();
            closeProjectView();
            if (activeProject && activeProject.id === id) {
                exitProjectMode();
            }
            showInfoToast("Project deleted.", { title: "Deleted", success: true });
            if (!projectSheet.hidden) {
                await loadProjectSheet();
            }
            if (dashboardMode === "assets") {
                void refresh();
            } else if (dashboardMode === "workflows") {
                void loadWorkflowsSheet();
            } else if (dashboardMode === "jobs") {
                void loadJobsSheet();
            }
        } catch (error) {
            showErrorToast("Could not delete project.", { title: "Projects" });
        } finally {
            if (projectDeleteConfirm) {
                projectDeleteConfirm.disabled = false;
            }
        }
    }

    async function openProjectPicker(kind, id) {
        projectPickerTarget = { kind: kind, id: Number(id) || 0 };
        if (!(projectPickerTarget.id > 0) || !projectPicker) {
            return;
        }
        if (projectPickerList) {
            projectPickerList.replaceChildren();
        }
        if (projectPickerEmpty) {
            projectPickerEmpty.hidden = true;
        }
        projectPicker.hidden = false;
        try {
            const response = await fetch("/api/projects?finished=false&pageSize=200&pageNumber=1");
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not load projects."), {
                    title: "Projects"
                });
                closeProjectPicker();
                return;
            }
            const payload = await response.json();
            const rows = Array.isArray(payload && payload.items)
                ? payload.items
                : (Array.isArray(payload && payload.Items) ? payload.Items : []);
            const items = rows.map(normalizeProject).filter((p) => !p.isFinished);
            if (!items.length) {
                if (projectPickerEmpty) {
                    projectPickerEmpty.hidden = false;
                }
                return;
            }
            for (const project of items) {
                const button = document.createElement("button");
                button.type = "button";
                button.className = "project-picker-item";
                button.textContent = project.name;
                button.addEventListener("click", () => linkToProject(project));
                projectPickerList.append(button);
            }
        } catch (error) {
            showErrorToast("Could not load projects.", { title: "Projects" });
            closeProjectPicker();
        }
    }

    async function linkToProject(project) {
        const target = projectPickerTarget;
        const projectId = project && project.id;
        if (!(projectId > 0) || !target || !(target.id > 0)) {
            closeProjectPicker();
            return;
        }
        try {
            let response;
            if (target.kind === "workflow") {
                response = await fetch("/api/projects/" + projectId + "/workflows", {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify({ workflowId: target.id })
                });
            } else {
                response = await fetch("/api/projects/" + projectId + "/assets", {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify({ assetId: target.id, role: "Source" })
                });
            }
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not add to project."), {
                    title: "Projects"
                });
                return;
            }
            closeProjectPicker();
            showInfoToast("Added to " + project.name + ".", {
                title: "Projects",
                success: true
            });
            if (activeProject && activeProject.id === projectId) {
                if (dashboardMode === "assets" && target.kind === "asset") {
                    void refresh({ keepOpen: true, keepId: true });
                } else if (dashboardMode === "workflows" && target.kind === "workflow") {
                    void loadWorkflowsSheet();
                }
            }
        } catch (error) {
            showErrorToast("Could not add to project.", { title: "Projects" });
        }
    }

    // Project UI event wiring
    if (projectsOpen) {
        projectsOpen.addEventListener("click", () => {
            void openProjectSheet();
        });
    }
    if (projectSheetClose) {
        projectSheetClose.addEventListener("click", () => closeProjectSheet());
    }
    if (projectSheet && typeof Controls.bindOverlayDismiss === "function") {
        Controls.bindOverlayDismiss(projectSheet, closeProjectSheet);
    } else if (projectSheet) {
        projectSheet.addEventListener("click", (event) => {
            if (event.target === projectSheet) {
                closeProjectSheet();
            }
        });
    }
    if (projectSheetCreate) {
        projectSheetCreate.addEventListener("click", () => openProjectCreate());
    }
    if (projectSheetSearch) {
        projectSheetSearch.addEventListener("keydown", (event) => {
            if (event.key === "Enter") {
                event.preventDefault();
                void loadProjectSheet();
            }
        });
        const clear = projectSheetSearch.closest(".search-field");
        const clearBtn = clear ? clear.querySelector(".search-clear") : null;
        if (clearBtn) {
            clearBtn.addEventListener("click", () => {
                projectSheetSearch.value = "";
                void loadProjectSheet();
            });
        }
    }
    if (projectEditForm) {
        projectEditForm.addEventListener("submit", submitProjectEdit);
    }
    if (projectEditCancel) {
        projectEditCancel.addEventListener("click", () => closeProjectEdit());
    }
    if (projectEditDialog) {
        projectEditDialog.addEventListener("click", (event) => {
            if (event.target === projectEditDialog) {
                closeProjectEdit();
            }
        });
    }
    if (projectViewClose) {
        projectViewClose.addEventListener("click", () => closeProjectView());
    }
    if (projectViewDialog) {
        projectViewDialog.addEventListener("click", (event) => {
            if (event.target === projectViewDialog) {
                closeProjectView();
            }
        });
    }
    if (projectViewOpen) {
        projectViewOpen.addEventListener("click", () => {
            const project = projectViewDialog && projectViewDialog._project;
            if (project) {
                enterProjectMode(project);
            }
        });
    }
    if (projectViewEdit) {
        projectViewEdit.addEventListener("click", () => {
            const project = projectViewDialog && projectViewDialog._project;
            if (project) {
                openProjectEditFromView(project);
            }
        });
    }
    if (projectViewFinish) {
        projectViewFinish.addEventListener("click", () => finishOrUnfreezeProject(true));
    }
    if (projectViewUnfreeze) {
        projectViewUnfreeze.addEventListener("click", () => finishOrUnfreezeProject(false));
    }
    if (projectViewDelete) {
        projectViewDelete.addEventListener("click", () => {
            const project = projectViewDialog && projectViewDialog._project;
            if (project) {
                openProjectDelete(project.id);
            }
        });
    }
    if (projectServerStatusOpen) {
        projectServerStatusOpen.addEventListener("click", () => openSettingsSheet("server"));
    }
    if (projectModeExit) {
        projectModeExit.addEventListener("click", () => exitProjectMode());
    }
    if (projectRoleSource) {
        projectRoleSource.addEventListener("click", () => setProjectAssetRole("Source"));
    }
    if (projectRoleAll) {
        projectRoleAll.addEventListener("click", () => setProjectAssetRole("All"));
    }
    if (projectRoleOutput) {
        projectRoleOutput.addEventListener("click", () => setProjectAssetRole("Output"));
    }
    if (projectDeleteCancel) {
        projectDeleteCancel.addEventListener("click", () => closeProjectDelete());
    }
    if (projectDeleteConfirm) {
        projectDeleteConfirm.addEventListener("click", () => confirmProjectDelete());
    }
    if (projectDeleteDialog) {
        projectDeleteDialog.addEventListener("click", (event) => {
            if (event.target === projectDeleteDialog) {
                closeProjectDelete();
            }
        });
    }
    if (projectPickerCancel) {
        projectPickerCancel.addEventListener("click", () => closeProjectPicker());
    }
    if (projectPicker) {
        projectPicker.addEventListener("click", (event) => {
            if (event.target === projectPicker) {
                closeProjectPicker();
            }
        });
    }
    if (sidebarAddToProject) {
        sidebarAddToProject.addEventListener("click", () => {
            if (isProjectModeActive() || !activeItem || !(activeItem.id > 0)) {
                return;
            }
            closeSidebarActions();
            void openProjectPicker("asset", activeItem.id);
        });
    }
    if (workflowViewAddProject) {
        workflowViewAddProject.addEventListener("click", () => {
            if (isProjectModeActive() || !openWorkflowView || !(openWorkflowView.id > 0)) {
                return;
            }
            void openProjectPicker("workflow", openWorkflowView.id);
        });
    }

    syncProjectModeChrome();

    // —— Pipelines feature ——
    // Setup wizard configures stages / HandoffJson pins and never starts jobs.
    // PauseAfterEachStage is per Run (toggle beside Run); stored on stage jobs.
    // Continue/Cancel uses afterJobId (no PipelineRuns table).
    let pipelineSheetItems = [];
    let pipelineSheetTicket = 0;
    let pipelineSetupId = 0;
    let pipelineSetupStep = 1;
    let pipelineSetupStageDrafts = [];
    let pipelineWorkflowChoices = [];
    let openPipelineView = null;
    let openPipelineViewPanel = "info";
    /** @type {Set<number>} Pipelines waiting on Continue (pause-after-each-stage). */
    const pipelinePausedIds = new Set();
    /** @type {Map<number, object>} Cached stage jobs for the active Progress panel (this run only). */
    const pipelineProgressJobCache = new Map();
    let pipelineProgressTicket = 0;
    let activePipelineRunJobId = 0;
    let activePipelineRunId = 0;
    /** Per-active-run: Pause after each stage (from Run toggle / server). */
    let activePipelineRunPause = false;
    let pipelinePollTimer = 0;
    let pipelineContinueBusy = false;
    /** Poll cadence for pipeline progress (ms). */
    const PIPELINE_POLL_MS_FIRST = 800;
    const PIPELINE_POLL_MS_LIVE = 1500;
    const PIPELINE_POLL_MS_HTTP_RETRY = 2000;
    const PIPELINE_POLL_MS_ERROR = 2500;
    const PIPELINE_RUN_STATUS = Object.freeze({
        running: "running",
        paused: "paused",
        completed: "completed",
        failed: "failed",
        cancelled: "cancelled"
    });

    function pipelineRunPauseFlag(run, job) {
        return Boolean(run && (run.pauseAfterEachStage ?? run.PauseAfterEachStage))
            || Boolean(job && (job.pipelinePauseAfterEachStage ?? job.PipelinePauseAfterEachStage))
            || activePipelineRunPause
            || pipelineWizardPause;
    }

    function normalizePipeline(row) {
        const stagesRaw = (row && (row.stages ?? row.Stages)) || [];
        const stages = Array.isArray(stagesRaw)
            ? stagesRaw.map((s) => ({
                stageOrder: Number(s && (s.stageOrder ?? s.StageOrder)) || 0,
                workflowId: Number(s && (s.workflowId ?? s.WorkflowId)) || 0,
                workflowName: String((s && (s.workflowName ?? s.WorkflowName)) || "").trim(),
                workflowHasPrompt: Boolean(s && (s.workflowHasPrompt ?? s.WorkflowHasPrompt)),
                handoffPins: normalizeHandoffPins(s && (s.handoffPins ?? s.HandoffPins))
            }))
            : [];
        return {
            id: Number(row && (row.id ?? row.Id)) || 0,
            name: String((row && (row.name ?? row.Name)) || "").trim(),
            description: (row && (row.description ?? row.Description)) || null,
            createdAt: Number(row && (row.createdAt ?? row.CreatedAt)) || 0,
            updatedAt: Number(row && (row.updatedAt ?? row.UpdatedAt)) || 0,
            stageCount: Number(row && (row.stageCount ?? row.StageCount)) || stages.length,
            stageWorkflowNames: (() => {
                const raw = (row && (row.stageWorkflowNames ?? row.StageWorkflowNames)) || [];
                if (!Array.isArray(raw)) {
                    return [];
                }
                return raw.map((name) => String(name || "").trim());
            })(),
            stages: stages
        };
    }

    function normalizeHandoffPins(raw) {
        if (!Array.isArray(raw)) {
            return [];
        }
        return raw.map((pin) => {
            const from = (pin && (pin.from ?? pin.From)) || {};
            const to = (pin && (pin.to ?? pin.To)) || {};
            return {
                from: {
                    nodeId: String(from.nodeId ?? from.NodeId ?? "").trim(),
                    slot: Number(from.slot ?? from.Slot) || 0
                },
                to: {
                    nodeId: String(to.nodeId ?? to.NodeId ?? "").trim(),
                    slot: Number(to.slot ?? to.Slot) || 0
                }
            };
        }).filter((p) => p.from.nodeId && p.to.nodeId);
    }

    function closePipelineSheet() {
        if (pipelineSheet) {
            pipelineSheet.hidden = true;
        }
    }

    function closePipelineSetup() {
        if (pipelineSetup) {
            pipelineSetup.hidden = true;
        }
        pipelineSetupId = 0;
        pipelineSetupStep = 1;
        pipelineSetupStageDrafts = [];
    }

    function closePipelineView() {
        if (pipelineViewDialog) {
            pipelineViewDialog.hidden = true;
        }
        const closedId = openPipelineView && Number(openPipelineView.id) || 0;
        openPipelineView = null;
        // Keep poll + this-run Progress while still running/paused so reopen can restore.
        if (!pipelineHasLiveProgress(closedId)) {
            stopPipelinePoll();
            clearPipelineProgressRun();
        }
        selectPipelinePanel("info");
    }

    /** Idle Progress: empty list, no run bar. Progress nav stays available. */
    function clearPipelineProgressRun() {
        pipelineProgressJobCache.clear();
        pipelineProgressTicket += 1;
        activePipelineRunId = 0;
        activePipelineRunJobId = 0;
        activePipelineRunPause = false;
        if (pipelineRunBar) {
            pipelineRunBar.hidden = true;
        }
        if (pipelineRunContinue) {
            pipelineRunContinue.hidden = true;
        }
        if (pipelineRunCancel) {
            pipelineRunCancel.hidden = true;
        }
        if (pipelineProgressList) {
            pipelineProgressList.replaceChildren();
        }
        if (pipelineProgressEmpty) {
            pipelineProgressEmpty.hidden = false;
        }
        syncPipelineInfoActionsVisibility();
    }

    /** True while this pipeline's run is active (job id / poll) or paused for Continue. */
    function pipelineHasLiveProgress(pipelineId) {
        const id = Number(pipelineId) || 0;
        if (!(id > 0)) {
            return false;
        }
        if (pipelinePausedIds.has(id)) {
            return true;
        }
        if (Number(activePipelineRunId) !== id) {
            return false;
        }
        return Boolean(pipelinePollTimer) || activePipelineRunJobId > 0;
    }

    /**
     * Rehydrate Progress + Continue after reopening View during a live/paused run.
     * Idle opens leave Progress empty.
     */
    async function restorePipelineProgressOnOpen(pipelineId) {
        const id = Number(pipelineId) || 0;
        if (!(id > 0) || !pipelineHasLiveProgress(id)) {
            // Idle for this pipeline — leave another pipeline's live run alone.
            if (!activePipelineRunId || Number(activePipelineRunId) === id) {
                clearPipelineProgressRun();
            }
            return;
        }
        const jobId = Number(activePipelineRunJobId) || 0;
        if (!(jobId > 0)) {
            if (pipelinePausedIds.has(id)) {
                selectPipelinePanel("progress");
            }
            return;
        }
        try {
            const response = await fetch(
                "/api/pipelines/" + id + "/progress?jobId=" + encodeURIComponent(jobId)
            );
            if (!response.ok) {
                if (pipelinePausedIds.has(id)) {
                    selectPipelinePanel("progress");
                }
                return;
            }
            const run = await response.json();
            applyPipelineRunUi(run);
            if (pipelinePausedIds.has(id) || String(run.status ?? run.Status) === "paused") {
                selectPipelinePanel("progress");
            } else if (!pipelinePollTimer) {
                pollPipelineProgress(id, jobId);
            }
        } catch (error) {
            if (pipelinePausedIds.has(id)) {
                selectPipelinePanel("progress");
            }
        }
    }

    function syncPipelineInfoActionsVisibility() {
        if (!pipelineInfoActions) {
            return;
        }
        // Info chrome (Pause/Run/Edit/Delete) only on Info; Progress focuses on jobs + Continue.
        pipelineInfoActions.hidden = openPipelineViewPanel === "progress";
    }

    function selectPipelinePanel(panelId) {
        const selected = panelId === "progress" ? "progress" : "info";
        openPipelineViewPanel = selected;
        for (const button of pipelineNavButtons) {
            button.setAttribute(
                "aria-pressed",
                (button.dataset.pipelinePanel || "") === selected ? "true" : "false"
            );
        }
        for (const panel of pipelinePanels) {
            panel.hidden = (panel.dataset.pipelinePanel || "") !== selected;
        }
        syncPipelineInfoActionsVisibility();
        if (selected === "progress") {
            renderPipelineProgressList();
        }
    }

    function setPipelinePaused(pipelineId, paused) {
        const id = Number(pipelineId) || 0;
        if (!(id > 0)) {
            return;
        }
        const before = pipelinePausedIds.has(id);
        if (paused) {
            pipelinePausedIds.add(id);
        } else {
            pipelinePausedIds.delete(id);
        }
        if (before === paused) {
            return;
        }
        if (pipelineSheet && !pipelineSheet.hidden) {
            renderPipelineSheet();
        }
    }

    function normalizeCloudJobRow(row) {
        if (!row || typeof row !== "object") {
            return null;
        }
        return {
            id: Number(row.id ?? row.Id) || 0,
            cloudJobId: String((row.cloudJobId ?? row.CloudJobId) || ""),
            status: String((row.status ?? row.Status) || "unknown"),
            progress: row.progress ?? row.Progress,
            progressMessage: (row.progressMessage ?? row.ProgressMessage) || null,
            progressStep: row.progressStep ?? row.ProgressStep,
            progressSteps: row.progressSteps ?? row.ProgressSteps,
            progressNodesDone: row.progressNodesDone ?? row.ProgressNodesDone,
            progressNodesTotal: row.progressNodesTotal ?? row.ProgressNodesTotal,
            progressCurrentNodeClass: (row.progressCurrentNodeClass ?? row.ProgressCurrentNodeClass) || null,
            errorMessage: (row.errorMessage ?? row.ErrorMessage) || null,
            createdAt: Number(row.createdAt ?? row.CreatedAt) || 0,
            creditsUsed: row.creditsUsed ?? row.CreditsUsed,
            ingestedAssetIds: row.ingestedAssetIds ?? row.IngestedAssetIds,
            pipelineId: row.pipelineId ?? row.PipelineId,
            pipelineStageOrder: row.pipelineStageOrder ?? row.PipelineStageOrder,
            outputs: row.outputs ?? row.Outputs,
            sourceWorkflowName: (row.sourceWorkflowName ?? row.SourceWorkflowName) || ""
        };
    }

    function renderPipelineProgressList() {
        if (!pipelineProgressList) {
            return;
        }
        const jobs = Array.from(pipelineProgressJobCache.values())
            .filter((job) => job && job.id > 0)
            .sort((a, b) => {
                const ao = Number(a.pipelineStageOrder);
                const bo = Number(b.pipelineStageOrder);
                if (Number.isFinite(ao) && Number.isFinite(bo) && ao !== bo) {
                    return ao - bo;
                }
                return (a.id || 0) - (b.id || 0);
            });
        pipelineProgressList.replaceChildren();
        if (!jobs.length) {
            if (pipelineProgressEmpty) {
                pipelineProgressEmpty.hidden = false;
            }
            return;
        }
        if (pipelineProgressEmpty) {
            pipelineProgressEmpty.hidden = true;
        }
        for (const job of jobs) {
            // Reuse Jobs tab row chrome (status, live progress, View → job sheet).
            pipelineProgressList.append(buildJobsSheetItem(job));
        }
    }

    async function syncPipelineProgressJobs(run) {
        if (!run) {
            return;
        }
        const ticket = ++pipelineProgressTicket;
        const stages = Array.isArray(run.stages)
            ? run.stages
            : (Array.isArray(run.Stages) ? run.Stages : []);
        const currentJob = normalizeCloudJobRow(run.currentJob ?? run.CurrentJob);
        if (currentJob && currentJob.id > 0) {
            pipelineProgressJobCache.set(currentJob.id, currentJob);
        }
        const ids = [];
        for (const stage of stages) {
            const jobId = Number(stage && (stage.jobId ?? stage.JobId)) || 0;
            if (jobId > 0) {
                ids.push(jobId);
            }
        }
        const uniqueIds = Array.from(new Set(ids));
        await Promise.all(uniqueIds.map(async (jobId) => {
            if (currentJob && currentJob.id === jobId) {
                return;
            }
            if (pipelineProgressJobCache.has(jobId)
                && !isCloudJobLive(pipelineProgressJobCache.get(jobId))) {
                return;
            }
            try {
                const response = await fetch("/api/cloud-jobs/" + jobId);
                if (!response.ok) {
                    return;
                }
                const job = normalizeCloudJobRow(await response.json());
                if (job && job.id > 0) {
                    pipelineProgressJobCache.set(job.id, job);
                }
            } catch (error) {
                // Keep cached row if refresh fails.
            }
        }));
        if (ticket !== pipelineProgressTicket) {
            return;
        }
        // Drop jobs not in this run (stale from a prior run).
        const keep = new Set(uniqueIds);
        if (currentJob && currentJob.id > 0) {
            keep.add(currentJob.id);
        }
        for (const id of Array.from(pipelineProgressJobCache.keys())) {
            if (!keep.has(id)) {
                pipelineProgressJobCache.delete(id);
            }
        }
        if (openPipelineViewPanel === "progress") {
            renderPipelineProgressList();
        }
    }

    function stopPipelinePoll() {
        if (pipelinePollTimer) {
            window.clearTimeout(pipelinePollTimer);
            pipelinePollTimer = 0;
        }
    }

    async function openPipelineSheet() {
        if (!pipelineSheet) {
            return;
        }
        collapseLibraryMenuPanels();
        pipelineSheet.hidden = false;
        if (pipelineSheetSearch) {
            pipelineSheetSearch.value = "";
        }
        await loadPipelineSheet();
    }

    async function loadPipelineSheet() {
        if (!pipelineSheetList) {
            return;
        }
        const ticket = ++pipelineSheetTicket;
        const params = new URLSearchParams();
        params.set("pageNumber", "1");
        params.set("pageSize", "200");
        const q = pipelineSheetSearch ? pipelineSheetSearch.value.trim() : "";
        if (q) {
            params.set("search", q);
        }
        if (isProjectModeActive() && activeProject && activeProject.id > 0) {
            params.set("projectId", String(activeProject.id));
        }
        try {
            const response = await fetch("/api/pipelines?" + params.toString());
            if (ticket !== pipelineSheetTicket) {
                return;
            }
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not load pipelines."), {
                    title: "Pipelines"
                });
                return;
            }
            const payload = await response.json();
            if (ticket !== pipelineSheetTicket) {
                return;
            }
            const rows = Array.isArray(payload && payload.items)
                ? payload.items
                : (Array.isArray(payload && payload.Items) ? payload.Items : []);
            pipelineSheetItems = rows.map(normalizePipeline);
            renderPipelineSheet();
            if (pipelineSheetCount) {
                const total = Number(payload && (payload.totalCount ?? payload.TotalCount)) || rows.length;
                pipelineSheetCount.hidden = !q;
                pipelineSheetCount.textContent = q ? String(total) : "";
            }
        } catch (error) {
            if (ticket !== pipelineSheetTicket) {
                return;
            }
            showErrorToast("Could not load pipelines.", { title: "Pipelines" });
        }
    }

    function renderPipelineSheet() {
        if (!pipelineSheetList) {
            return;
        }
        pipelineSheetList.replaceChildren();
        if (!pipelineSheetItems.length) {
            if (pipelineSheetEmpty) {
                pipelineSheetEmpty.hidden = false;
            }
            return;
        }
        if (pipelineSheetEmpty) {
            pipelineSheetEmpty.hidden = true;
        }
        for (const pipeline of pipelineSheetItems) {
            pipelineSheetList.append(buildPipelineSheetItem(pipeline));
        }
    }

    function pipelineStageChainLabel(pipeline) {
        const names = Array.isArray(pipeline.stageWorkflowNames)
            ? pipeline.stageWorkflowNames.map((n) => String(n || "").trim()).filter(Boolean)
            : [];
        if (names.length) {
            return names.join(" → ");
        }
        const fromStages = Array.isArray(pipeline.stages)
            ? pipeline.stages
                .slice()
                .sort((a, b) => (a.stageOrder || 0) - (b.stageOrder || 0))
                .map((s) => String(s.workflowName || "").trim())
                .filter(Boolean)
            : [];
        return fromStages.length ? fromStages.join(" → ") : "";
    }

    function buildPipelineSheetItem(pipeline) {
        const stageCount = Number(pipeline.stageCount) || 0;
        const chain = pipelineStageChainLabel(pipeline);
        const isPaused = pipelinePausedIds.has(Number(pipeline.id));
        const meta = [
            {
                text: stageCount === 1 ? "1 stage" : (stageCount + " stages"),
                className: "jobs-sheet-status"
            }
        ];
        if (chain) {
            meta.push({
                text: chain,
                className: "jobs-sheet-stage-chain"
            });
        }
        const pausedPill = isPaused
            ? (() => {
                const mark = document.createElement("span");
                mark.className = "pipeline-paused-pill";
                mark.title = "Waiting for Continue";
                mark.textContent = "Paused";
                return mark;
            })()
            : null;
        return Controls.createSheetListItem({
            name: pipeline.name,
            dataset: { pipelineId: pipeline.id },
            className: isPaused ? "is-pipeline-paused" : "",
            nameExtras: pausedPill ? [pausedPill] : [],
            meta: meta,
            actions: [
                {
                    label: "View",
                    tone: "gold",
                    onClick: () => openPipelineViewDialog(pipeline.id)
                }
            ]
        });
    }

    async function ensureWorkflowChoices() {
        if (pipelineWorkflowChoices.length) {
            return pipelineWorkflowChoices;
        }
        try {
            const response = await fetch("/api/workflows?pageNumber=1&pageSize=200");
            if (!response.ok) {
                return [];
            }
            const payload = await response.json();
            const rows = Array.isArray(payload && payload.items)
                ? payload.items
                : (Array.isArray(payload && payload.Items) ? payload.Items : []);
            pipelineWorkflowChoices = rows.map((row) => ({
                id: Number(row && (row.id ?? row.Id)) || 0,
                name: String((row && (row.name ?? row.Name)) || "").trim(),
                hasPrompt: Boolean(row && (row.hasPrompt ?? row.HasPrompt))
            })).filter((w) => w.id > 0);
        } catch (error) {
            pipelineWorkflowChoices = [];
        }
        return pipelineWorkflowChoices;
    }

    async function openPipelineSetup(editId) {
        if (typeof projectModeBlocksAdd === "function" && projectModeBlocksAdd()) {
            return;
        }
        pipelineSetupId = Number(editId) || 0;
        pipelineSetupStep = 1;
        await ensureWorkflowChoices();
        if (pipelineSetupTitle) {
            pipelineSetupTitle.textContent = pipelineSetupId > 0 ? "Edit pipeline" : "New pipeline";
        }
        if (pipelineSetupId > 0) {
            try {
                const response = await fetch("/api/pipelines/" + pipelineSetupId);
                if (!response.ok) {
                    showErrorToast(await errorMessage(response, "Could not load pipeline."), {
                        title: "Pipelines"
                    });
                    return;
                }
                const detail = normalizePipeline(await response.json());
                if (pipelineSetupName) {
                    pipelineSetupName.value = detail.name;
                }
                if (pipelineSetupDescription) {
                    pipelineSetupDescription.value = detail.description || "";
                }
                pipelineSetupStageDrafts = detail.stages.map((s) => ({
                    workflowId: s.workflowId,
                    handoffPins: s.handoffPins.slice()
                }));
            } catch (error) {
                showErrorToast("Could not load pipeline.", { title: "Pipelines" });
                return;
            }
        } else {
            if (pipelineSetupName) {
                pipelineSetupName.value = "";
            }
            if (pipelineSetupDescription) {
                pipelineSetupDescription.value = "";
            }
            pipelineSetupStageDrafts = [
                { workflowId: 0, handoffPins: [] },
                { workflowId: 0, handoffPins: [] }
            ];
        }
        showPipelineSetupStep(1);
        renderPipelineSetupStages();
        if (pipelineSetup) {
            pipelineSetup.hidden = false;
        }
        if (pipelineSetupName) {
            pipelineSetupName.focus();
        }
    }

    function showPipelineSetupStep(step) {
        pipelineSetupStep = step;
        if (pipelineSetupStep1) {
            pipelineSetupStep1.hidden = step !== 1;
        }
        if (pipelineSetupStep2) {
            pipelineSetupStep2.hidden = step !== 2;
        }
        if (pipelineSetupStepLabel1) {
            pipelineSetupStepLabel1.classList.toggle("is-active", step === 1);
            pipelineSetupStepLabel1.classList.toggle("is-done", step > 1);
            if (step === 1) {
                pipelineSetupStepLabel1.setAttribute("aria-current", "step");
            } else {
                pipelineSetupStepLabel1.removeAttribute("aria-current");
            }
        }
        if (pipelineSetupStepLabel2) {
            pipelineSetupStepLabel2.classList.toggle("is-active", step === 2);
            pipelineSetupStepLabel2.classList.toggle("is-done", false);
            if (step === 2) {
                pipelineSetupStepLabel2.setAttribute("aria-current", "step");
            } else {
                pipelineSetupStepLabel2.removeAttribute("aria-current");
            }
        }
        if (pipelineSetupBack) {
            pipelineSetupBack.hidden = step === 1;
        }
        if (pipelineSetupNext) {
            pipelineSetupNext.hidden = step !== 1;
        }
        if (pipelineSetupSave) {
            pipelineSetupSave.hidden = step !== 2;
        }
    }

    /** Prompt nodes for pin pickers — title / class_type primary, id secondary. */
    function listPipelinePromptNodes(prompt) {
        if (!prompt || typeof prompt !== "object" || Array.isArray(prompt)) {
            return [];
        }
        const nodes = [];
        for (const [nodeId, node] of Object.entries(prompt)) {
            if (!node || typeof node !== "object" || Array.isArray(node)) {
                continue;
            }
            const meta = node._meta && typeof node._meta === "object" && !Array.isArray(node._meta)
                ? node._meta
                : null;
            const title = String((meta && (meta.title || meta.Title)) || node.title || "").trim();
            const classType = String(node.class_type || node.classType || "").trim();
            nodes.push({
                nodeId: String(nodeId),
                title: title,
                classType: classType,
                label: formatPipelineNodeLabel(title, classType, nodeId)
            });
        }
        return nodes;
    }

    function formatPipelineNodeLabel(title, classType, nodeId) {
        const primary = title || classType || ("Node #" + nodeId);
        if (title && classType) {
            return primary + " · " + classType;
        }
        if (!title && classType) {
            return classType + "  #" + nodeId;
        }
        return primary + "  #" + nodeId;
    }

    function fillPipelineNodeSelect(select, nodes, selectedId, blankLabel) {
        if (typeof Controls.applySelectChrome === "function") {
            Controls.applySelectChrome(select, "pipeline-setup-select");
        } else {
            select.classList.add("app-select", "pipeline-setup-select");
        }
        select.replaceChildren();
        const blank = document.createElement("option");
        blank.value = "";
        blank.textContent = blankLabel;
        select.append(blank);
        const seen = new Set();
        for (const node of nodes) {
            const opt = document.createElement("option");
            opt.value = node.nodeId;
            opt.textContent = node.label;
            if (node.classType) {
                opt.title = node.classType + " #" + node.nodeId;
            }
            if (node.nodeId === selectedId) {
                opt.selected = true;
            }
            select.append(opt);
            seen.add(node.nodeId);
        }
        if (selectedId && !seen.has(selectedId)) {
            const opt = document.createElement("option");
            opt.value = selectedId;
            opt.textContent = "Missing node #" + selectedId;
            opt.selected = true;
            select.append(opt);
        }
    }

    function buildPipelinePinColumn(options) {
        const col = document.createElement("div");
        col.className = "pipeline-setup-pin-col";
        const role = document.createElement("span");
        role.className = "pipeline-setup-pin-col-label";
        role.textContent = options.role;
        const stage = document.createElement("span");
        stage.className = "pipeline-setup-pin-col-stage";
        stage.textContent = options.stageLabel;
        const fields = document.createElement("div");
        fields.className = "pipeline-setup-pin-col-fields";
        fields.append(options.select, options.slot);
        col.append(role, stage, fields);
        return col;
    }

    function renderPipelineSetupStages() {
        if (!pipelineSetupStages) {
            return;
        }
        pipelineSetupStages.replaceChildren();
        pipelineSetupStageDrafts.forEach((draft, index) => {
            const row = document.createElement("div");
            row.className = "pipeline-setup-stage";
            const label = document.createElement("span");
            label.className = "pipeline-setup-stage-label";
            label.textContent = "Stage " + index;
            const select = typeof Controls.createSelect === "function"
                ? Controls.createSelect({
                    className: "pipeline-setup-select",
                    ariaLabel: "Workflow for stage " + index
                })
                : (() => {
                    const el = document.createElement("select");
                    el.className = "app-select pipeline-setup-select";
                    el.setAttribute("aria-label", "Workflow for stage " + index);
                    return el;
                })();
            const blank = document.createElement("option");
            blank.value = "";
            blank.textContent = "Select workflow…";
            select.append(blank);
            for (const wf of pipelineWorkflowChoices) {
                const opt = document.createElement("option");
                opt.value = String(wf.id);
                opt.textContent = wf.name + (wf.hasPrompt ? "" : " (no Prompt)");
                opt.disabled = !wf.hasPrompt;
                if (wf.id === draft.workflowId) {
                    opt.selected = true;
                }
                select.append(opt);
            }
            select.addEventListener("change", () => {
                draft.workflowId = Number(select.value) || 0;
                if (index > 0 && (!draft.handoffPins || !draft.handoffPins.length)) {
                    draft.handoffPins = [{
                        from: { nodeId: "", slot: 0 },
                        to: { nodeId: "", slot: 0 }
                    }];
                }
            });
            const remove = ctaButton({
                label: "Remove",
                tone: "red",
                disabled: pipelineSetupStageDrafts.length <= 1,
                onClick: () => {
                    if (pipelineSetupStageDrafts.length <= 1) {
                        return;
                    }
                    pipelineSetupStageDrafts.splice(index, 1);
                    renderPipelineSetupStages();
                }
            });
            row.append(label, select, remove);
            pipelineSetupStages.append(row);
        });
    }

    async function renderPipelineSetupPins() {
        if (!pipelineSetupPins) {
            return;
        }
        pipelineSetupPins.replaceChildren();
        if (pipelineSetupStageDrafts.length < 2) {
            if (pipelineSetupPinsEmpty) {
                pipelineSetupPinsEmpty.hidden = false;
            }
            return;
        }
        if (pipelineSetupPinsEmpty) {
            pipelineSetupPinsEmpty.hidden = true;
        }

        for (let i = 1; i < pipelineSetupStageDrafts.length; i++) {
            const prevId = pipelineSetupStageDrafts[i - 1].workflowId;
            const currId = pipelineSetupStageDrafts[i].workflowId;
            const prevWf = pipelineWorkflowChoices.find((w) => w.id === prevId);
            const currWf = pipelineWorkflowChoices.find((w) => w.id === currId);
            const section = document.createElement("div");
            section.className = "pipeline-setup-pin-block";
            const blockHead = document.createElement("div");
            blockHead.className = "pipeline-setup-pin-block-head";
            const heading = document.createElement("h4");
            heading.className = "recipe-heading";
            heading.textContent = "Stage " + (i - 1) + " → Stage " + i;
            const meta = document.createElement("span");
            meta.className = "pipeline-setup-pin-block-meta";
            meta.textContent = [
                (prevWf && prevWf.name) || (prevId > 0 ? ("#" + prevId) : "pick workflow"),
                "→",
                (currWf && currWf.name) || (currId > 0 ? ("#" + currId) : "pick workflow")
            ].join(" ");
            blockHead.append(heading, meta);
            section.append(blockHead);

            let giverNodes = [];
            let receiverNodes = [];
            try {
                if (prevId > 0) {
                    const prevPrompt = await fetch("/api/workflows/" + prevId + "/prompt");
                    if (prevPrompt.ok) {
                        const body = await prevPrompt.json();
                        giverNodes = listPipelinePromptNodes(body.prompt ?? body.Prompt);
                    }
                }
                if (currId > 0) {
                    const currPrompt = await fetch("/api/workflows/" + currId + "/prompt");
                    if (currPrompt.ok) {
                        const body = await currPrompt.json();
                        receiverNodes = listPipelinePromptNodes(body.prompt ?? body.Prompt);
                    }
                }
            } catch (error) {
                // Soft-fail — dropdowns stay empty until workflows resolve.
            }

            if (!pipelineSetupStageDrafts[i].handoffPins.length) {
                pipelineSetupStageDrafts[i].handoffPins = [{
                    from: { nodeId: "", slot: 0 },
                    to: { nodeId: "", slot: 0 }
                }];
            }

            pipelineSetupStageDrafts[i].handoffPins.forEach((pin, pinIndex) => {
                const card = document.createElement("article");
                card.className = "pipeline-setup-pin-card";
                const cardHead = document.createElement("div");
                cardHead.className = "pipeline-setup-pin-card-head";
                const cardTitle = document.createElement("h5");
                cardTitle.className = "pipeline-setup-pin-card-title";
                cardTitle.textContent = "Link " + (pinIndex + 1);
                const removePin = ctaButton({
                    label: "Remove",
                    tone: "red",
                    onClick: () => {
                        pipelineSetupStageDrafts[i].handoffPins.splice(pinIndex, 1);
                        void renderPipelineSetupPins();
                    }
                });
                cardHead.append(cardTitle, removePin);

                const link = document.createElement("div");
                link.className = "pipeline-setup-pin-link";

                const fromSelect = typeof Controls.createSelect === "function"
                    ? Controls.createSelect({
                        className: "pipeline-setup-select",
                        ariaLabel: "Giver node stage " + (i - 1)
                    })
                    : document.createElement("select");
                if (!fromSelect.getAttribute("aria-label")) {
                    fromSelect.setAttribute("aria-label", "Giver node stage " + (i - 1));
                }
                fillPipelineNodeSelect(fromSelect, giverNodes, pin.from.nodeId, "Select giver node…");
                fromSelect.addEventListener("change", () => {
                    pin.from.nodeId = fromSelect.value.trim();
                });
                const fromSlot = textInput({
                    type: "number",
                    className: "pipeline-setup-slot",
                    min: 0,
                    value: pin.from.slot || 0,
                    ariaLabel: "Giver output slot",
                    title: "Output slot",
                    onChange: (value) => {
                        pin.from.slot = Math.max(0, Number(value) || 0);
                    }
                });

                const arrow = document.createElement("div");
                arrow.className = "pipeline-setup-pin-arrow";
                arrow.setAttribute("aria-hidden", "true");
                arrow.textContent = "→";

                const toSelect = typeof Controls.createSelect === "function"
                    ? Controls.createSelect({
                        className: "pipeline-setup-select",
                        ariaLabel: "Receiver node stage " + i
                    })
                    : document.createElement("select");
                if (!toSelect.getAttribute("aria-label")) {
                    toSelect.setAttribute("aria-label", "Receiver node stage " + i);
                }
                fillPipelineNodeSelect(toSelect, receiverNodes, pin.to.nodeId, "Select receiver node…");
                toSelect.addEventListener("change", () => {
                    pin.to.nodeId = toSelect.value.trim();
                });
                const toSlot = textInput({
                    type: "number",
                    className: "pipeline-setup-slot",
                    min: 0,
                    value: pin.to.slot || 0,
                    ariaLabel: "Receiver input slot",
                    title: "Input slot",
                    onChange: (value) => {
                        pin.to.slot = Math.max(0, Number(value) || 0);
                    }
                });

                link.append(
                    buildPipelinePinColumn({
                        role: "Giver",
                        stageLabel: "Stage " + (i - 1) + " output",
                        select: fromSelect,
                        slot: fromSlot
                    }),
                    arrow,
                    buildPipelinePinColumn({
                        role: "Receiver",
                        stageLabel: "Stage " + i + " input",
                        select: toSelect,
                        slot: toSlot
                    })
                );
                card.append(cardHead, link);
                section.append(card);
            });

            const addPin = ctaButton({
                label: "Add link",
                tone: "gold",
                onClick: () => {
                    pipelineSetupStageDrafts[i].handoffPins.push({
                        from: { nodeId: "", slot: 0 },
                        to: { nodeId: "", slot: 0 }
                    });
                    void renderPipelineSetupPins();
                }
            });
            section.append(addPin);
            pipelineSetupPins.append(section);
        }
    }

    function collectPipelineSetupBody() {
        const name = pipelineSetupName ? pipelineSetupName.value.trim() : "";
        const description = pipelineSetupDescription ? pipelineSetupDescription.value : "";
        const stages = pipelineSetupStageDrafts.map((draft, index) => ({
            workflowId: draft.workflowId,
            handoffPins: index === 0
                ? []
                : (draft.handoffPins || []).map((pin) => ({
                    from: { nodeId: pin.from.nodeId, slot: pin.from.slot || 0 },
                    to: { nodeId: pin.to.nodeId, slot: pin.to.slot || 0 }
                }))
        }));
        return { name, description, stages };
    }

    async function savePipelineSetup() {
        const body = collectPipelineSetupBody();
        if (body.name.length < 5 || body.name.length > 50) {
            showErrorToast("Pipeline name must be 5–50 characters.", { title: "Pipelines" });
            return;
        }
        if (!body.stages.length || body.stages.some((s) => !(s.workflowId > 0))) {
            showErrorToast("Each stage needs a workflow with a Prompt.", { title: "Pipelines" });
            return;
        }
        const editing = pipelineSetupId > 0;
        try {
            const response = await fetch(
                editing ? "/api/pipelines/" + pipelineSetupId : "/api/pipelines",
                {
                    method: editing ? "PUT" : "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(body)
                }
            );
            if (!response.ok) {
                showErrorToast(await errorMessage(response, editing ? "Could not update pipeline." : "Could not create pipeline."), {
                    title: "Pipelines"
                });
                return;
            }
            let createdId = pipelineSetupId;
            if (!editing) {
                const created = normalizePipeline(await response.json());
                createdId = created.id;
                if (typeof autoLinkNewMembersToActiveProject === "function") {
                    await autoLinkNewMembersToActiveProject("pipeline", [createdId]);
                }
            }
            closePipelineSetup();
            showInfoToast(editing ? "Pipeline updated." : "Pipeline saved. Run when ready.", {
                title: "Pipelines",
                success: true
            });
            if (pipelineSheet && !pipelineSheet.hidden) {
                await loadPipelineSheet();
            }
            if (createdId > 0) {
                await openPipelineViewDialog(createdId);
            }
        } catch (error) {
            showErrorToast("Could not save pipeline.", { title: "Pipelines" });
        }
    }

    function ensurePipelineRunPauseSwitch() {
        if (!pipelineRunPauseHost || pipelineRunPauseWired) {
            if (pipelineRunPauseHost && !pipelineRunPause) {
                pipelineRunPause = pipelineRunPauseHost.querySelector("input[type='checkbox']");
            }
            return;
        }
        const opts = {
            id: "pipeline-run-pause",
            checked: false,
            labelHtml: "Pause after<br>each stage",
            ariaLabel: "Pause after each stage",
            className: "pipeline-run-pause-switch"
        };
        if (typeof Controls.mountSwitch === "function") {
            pipelineRunPause = Controls.mountSwitch(pipelineRunPauseHost, opts);
        } else if (typeof Controls.createSwitch === "function") {
            pipelineRunPauseHost.replaceChildren();
            const switchEl = Controls.createSwitch(opts);
            pipelineRunPauseHost.append(switchEl);
            pipelineRunPause = switchEl._input || switchEl.querySelector("input[type='checkbox']");
        } else {
            return;
        }
        pipelineRunPauseWired = true;
    }

    async function openPipelineViewDialog(id) {
        try {
            const response = await fetch("/api/pipelines/" + id);
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not open pipeline."), {
                    title: "Pipelines"
                });
                return;
            }
            fillPipelineView(normalizePipeline(await response.json()));
            if (pipelineViewDialog) {
                pipelineViewDialog.hidden = false;
            }
            // Paused / mid-run: restore Progress nav + Continue (or resume poll).
            await restorePipelineProgressOnOpen(id);
        } catch (error) {
            showErrorToast("Could not open pipeline.", { title: "Pipelines" });
        }
    }

    function fillPipelineView(pipeline) {
        openPipelineView = pipeline;
        // Progress nav is always available. Idle / other pipeline → empty panel.
        // Do not wipe another pipeline's in-memory live run when opening this one.
        const viewId = Number(pipeline && pipeline.id) || 0;
        if (pipelineHasLiveProgress(viewId)) {
            // Keep this-run Progress cache.
        } else if (!activePipelineRunId || Number(activePipelineRunId) === viewId) {
            clearPipelineProgressRun();
        } else {
            if (pipelineProgressList) {
                pipelineProgressList.replaceChildren();
            }
            if (pipelineProgressEmpty) {
                pipelineProgressEmpty.hidden = false;
            }
            if (pipelineRunBar) {
                pipelineRunBar.hidden = true;
            }
        }
        if (pipelineViewName) {
            pipelineViewName.textContent = pipeline.name || "—";
        }
        if (pipelineViewDescription) {
            const text = String(pipeline.description || "").trim();
            pipelineViewDescription.hidden = !text;
            pipelineViewDescription.textContent = text || "";
        }
        if (pipelineInfoFields) {
            pipelineInfoFields.replaceChildren();
            appendInfoSection(pipelineInfoFields, "Pipeline", "recipe-file", (grid) => {
                appendInfoFieldRow(grid, "Stages", String(pipeline.stageCount || pipeline.stages.length));
            });
        }
        ensurePipelineRunPauseSwitch();
        if (pipelineRunPause && !pipelineHasLiveProgress(pipeline && pipeline.id)) {
            pipelineRunPause.checked = false;
        }
        if (pipelineViewStages) {
            pipelineViewStages.replaceChildren();
            const stages = Array.isArray(pipeline.stages)
                ? pipeline.stages.slice().sort(
                    (a, b) => (a.stageOrder || 0) - (b.stageOrder || 0)
                )
                : [];
            if (stages.length) {
                const heading = document.createElement("h3");
                heading.className = "pipeline-view-stages-heading recipe-heading recipe-file";
                heading.textContent = "Stages";
                pipelineViewStages.append(heading);
            }
            stages.forEach((stage, index) => {
                const order = Number(stage.stageOrder);
                const displayOrder = Number.isFinite(order) ? order + 1 : (index + 1);
                const workflowName = String(
                    stage.workflowName || ("Workflow #" + (stage.workflowId || "?"))
                ).trim();
                const pinCount = Array.isArray(stage.handoffPins) ? stage.handoffPins.length : 0;

                const row = document.createElement("article");
                row.className = "pipeline-view-stage";
                row.dataset.stageOrder = String(Number.isFinite(order) ? order : index);

                const badge = document.createElement("span");
                badge.className = "pipeline-view-stage-index";
                badge.textContent = String(displayOrder);
                badge.setAttribute("aria-hidden", "true");

                const main = document.createElement("div");
                main.className = "pipeline-view-stage-main";

                const title = document.createElement("p");
                title.className = "pipeline-view-stage-name";
                title.textContent = workflowName;

                const meta = document.createElement("div");
                meta.className = "pipeline-view-stage-meta";
                const stageLabel = document.createElement("span");
                stageLabel.textContent = "Stage " + displayOrder;
                meta.append(stageLabel);
                if (index === 0) {
                    const start = document.createElement("span");
                    start.textContent = "Starts the chain";
                    meta.append(start);
                } else {
                    const pins = document.createElement("span");
                    pins.textContent = pinCount === 1
                        ? "1 handoff pin"
                        : (pinCount + " handoff pins");
                    meta.append(pins);
                }

                main.append(title, meta);
                row.append(badge, main);
                pipelineViewStages.append(row);
            });
        }
    }

    function applyPipelineRunUi(run) {
        if (!run) {
            return;
        }
        const status = String((run.status ?? run.Status) || "");
        const canContinue = Boolean(run.canContinue ?? run.CanContinue);
        const currentJob = run.currentJob ?? run.CurrentJob;
        const pause = pipelineRunPauseFlag(run, currentJob);
        if (pause) {
            activePipelineRunPause = true;
        }
        const pipelineId = Number(run.pipelineId ?? run.PipelineId)
            || (openPipelineView && openPipelineView.id)
            || activePipelineRunId
            || 0;
        activePipelineRunJobId = Number(currentJob && (currentJob.id ?? currentJob.Id)) || activePipelineRunJobId;
        if (pipelineId > 0) {
            activePipelineRunId = pipelineId;
        }

        const terminal = status === PIPELINE_RUN_STATUS.completed
            || status === PIPELINE_RUN_STATUS.failed
            || status === PIPELINE_RUN_STATUS.cancelled;

        if (terminal) {
            if (pipelineId > 0) {
                setPipelinePaused(pipelineId, false);
            }
            activePipelineRunPause = false;
            // Idle Progress: empty panel (nav stays).
            clearPipelineProgressRun();
            return;
        }

        if (pipelineId > 0) {
            activePipelineRunId = pipelineId;
        }

        if (pipelineRunBar) {
            pipelineRunBar.hidden = false;
        }
        if (pipelineRunStatus) {
            const order = Number(run.currentStageOrder ?? run.CurrentStageOrder) || 0;
            const count = Number(run.stageCount ?? run.StageCount) || 0;
            pipelineRunStatus.textContent = "Stage " + (order + 1) + " / " + count + " · " + status;
        }
        if (pipelineRunContinue) {
            pipelineRunContinue.hidden = !canContinue;
        }
        if (pipelineRunCancel) {
            pipelineRunCancel.hidden = false;
        }

        // Paused pill on Pipelines list while waiting for Continue.
        if (pipelineId > 0) {
            setPipelinePaused(
                pipelineId,
                canContinue && (status === PIPELINE_RUN_STATUS.paused || pause)
            );
        }

        void syncPipelineProgressJobs(run);
    }

    async function startPipelineRun() {
        // Run opens the multi-stage wizard — jobs start only after the final step.
        await openPipelineRunWizard();
    }

    async function openPipelineRunWizard() {
        if (!openPipelineView || !(openPipelineView.id > 0) || !cloudWizard || cloudRunBusy || cloudWizardLoading) {
            return;
        }
        if (!Array.isArray(openPipelineView.stages) || openPipelineView.stages.length === 0) {
            showErrorToast("Pipeline has no stages.", { title: "Pipelines" });
            return;
        }
        if (!comfyCloudConfigured) {
            showErrorToast("Add a Comfy API key or local base URL in Settings first.", {
                title: "Pipelines"
            });
            return;
        }

        ensurePipelineRunPauseSwitch();
        const pause = Boolean(pipelineRunPause && pipelineRunPause.checked);
        const stages = openPipelineView.stages.slice().sort(
            (a, b) => (a.stageOrder || 0) - (b.stageOrder || 0)
        );

        cloudWizardLoading = true;
        showBatchToast({
            kind: "cloud-prompt",
            title: "Loading pipeline…",
            detail: openPipelineView.name || "Preparing runner",
            indeterminate: true
        });

        try {
            const loaded = [];
            for (const stage of stages) {
                const workflowId = Number(stage.workflowId) || 0;
                if (!(workflowId > 0)) {
                    hideBatchToastIf("cloud-prompt");
                    showErrorToast("Each stage needs a workflow.", { title: "Pipelines" });
                    return;
                }
                const response = await fetch("/api/workflows/" + workflowId + "/prompt");
                if (!response.ok) {
                    hideBatchToastIf("cloud-prompt");
                    showErrorToast(await errorMessage(response, "Could not load stage Prompt."), {
                        title: "Pipelines"
                    });
                    return;
                }
                const data = await response.json();
                const prompt = data && data.prompt && typeof data.prompt === "object"
                    ? structuredClone(data.prompt)
                    : (data && data.Prompt && typeof data.Prompt === "object"
                        ? structuredClone(data.Prompt)
                        : null);
                if (!prompt) {
                    hideBatchToastIf("cloud-prompt");
                    showErrorToast(
                        "Stage " + ((stage.stageOrder || 0) + 1) + " has no Prompt.",
                        { title: "Pipelines" }
                    );
                    return;
                }
                loaded.push({
                    workflowId: workflowId,
                    name: String(stage.workflowName || ("workflow #" + workflowId)).trim(),
                    prompt: prompt,
                    bindings: new Map()
                });
            }

            cloudWizardAsset = { id: openPipelineView.id, name: openPipelineView.name };
            cloudWizardSource = "pipeline";
            cloudWizardMode = "pipeline";
            pipelineRunStageDrafts = null;
            pipelineWizardId = openPipelineView.id;
            pipelineWizardName = openPipelineView.name || "";
            pipelineWizardStages = loaded;
            pipelineWizardStageIndex = 0;
            pipelineWizardPause = pause;
            cloudWizardInputBindings = new Map();
            cloudWizardPrompt = loaded[0].prompt
                ? structuredClone(loaded[0].prompt)
                : null;

            if (cloudWizardTitle) {
                cloudWizardTitle.textContent = "Run pipeline"
                    + (pipelineWizardName ? (" · " + pipelineWizardName) : "");
            }
            if (cloudWizardComment) {
                cloudWizardComment.value = "";
            }
            if (cloudWizardNsfw) {
                cloudWizardNsfw.checked = false;
            }
            clearEditorTags(cloudWizardIngestForm);
            rebuildPipelineWizardSteps();
            renderCloudWizardNodes();
            cloudWizardStep = 1;
            syncCloudWizardChrome();
            hideBatchToastIf("cloud-prompt");
            cloudWizard.hidden = false;
        } catch (error) {
            hideBatchToastIf("cloud-prompt");
            showErrorToast("Could not open pipeline Run wizard.", { title: "Pipelines" });
            resetCloudWizardPipelineState();
        } finally {
            cloudWizardLoading = false;
            setComfySidebarActions(!sidebar.hidden);
        }
    }

    function pollPipelineProgress(pipelineId, jobId) {
        stopPipelinePoll();
        if (!(pipelineId > 0) || !(jobId > 0)) {
            return;
        }
        const tick = async () => {
            try {
                const response = await fetch(
                    "/api/pipelines/" + pipelineId + "/progress?jobId=" + encodeURIComponent(jobId)
                );
                if (!response.ok) {
                    pipelinePollTimer = window.setTimeout(tick, PIPELINE_POLL_MS_HTTP_RETRY);
                    return;
                }
                const run = await response.json();
                applyPipelineRunUi(run);
                const status = String(run.status ?? run.Status ?? "");
                const canContinue = Boolean(run.canContinue ?? run.CanContinue);
                const job = run.currentJob ?? run.CurrentJob;
                const pause = pipelineRunPauseFlag(run, job);
                if (pause) {
                    activePipelineRunPause = true;
                }
                const jobStatus = String(job && (job.status ?? job.Status) || "");

                // Paused gate: wait for Continue — never auto-advance or auto-open outputs.
                if (status === PIPELINE_RUN_STATUS.paused
                    || (jobStatus === "succeeded" && canContinue && pause)) {
                    stopPipelinePoll();
                    setPipelinePaused(pipelineId, true);
                    activePipelineRunPause = true;
                    showInfoToast("Stage ready — Continue or Cancel pipeline.", {
                        title: "Pipelines"
                    });
                    return;
                }
                if (jobStatus === "succeeded" && canContinue && !pause && !pipelineContinueBusy) {
                    await continuePipelineRun();
                    return;
                }
                if (status === PIPELINE_RUN_STATUS.completed
                    || status === PIPELINE_RUN_STATUS.failed
                    || status === PIPELINE_RUN_STATUS.cancelled) {
                    stopPipelinePoll();
                    pipelineRunStageDrafts = null;
                    setPipelinePaused(pipelineId, false);
                    activePipelineRunPause = false;
                    clearPipelineProgressRun();
                    if (status === PIPELINE_RUN_STATUS.completed) {
                        // User opens job View themselves — no auto sidebar.
                        showInfoToast("Pipeline completed.", { title: "Pipelines", success: true });
                    }
                    return;
                }
                if (job && !ComfyCloudJobLogicIsTerminal(jobStatus)) {
                    pipelinePollTimer = window.setTimeout(tick, PIPELINE_POLL_MS_LIVE);
                }
            } catch (error) {
                pipelinePollTimer = window.setTimeout(tick, PIPELINE_POLL_MS_ERROR);
            }
        };
        pipelinePollTimer = window.setTimeout(tick, PIPELINE_POLL_MS_FIRST);
    }

    function ComfyCloudJobLogicIsTerminal(status) {
        const s = String(status || "").toLowerCase();
        return s === "succeeded" || s === "failed" || s === "canceled" || s === "cancelled"
            || s === "expired" || s === "error";
    }

    function normalizeJob(job) {
        if (!job) {
            return job;
        }
        // Job View / Save Output expect camelCase outputs/id.
        if (!job.outputs && job.Outputs) {
            job.outputs = job.Outputs;
        }
        if (!job.id && job.Id) {
            job.id = job.Id;
        }
        return job;
    }

    function applyContinuedPipelineRun(pipelineId, run) {
        applyPipelineRunUi(run);
        const job = run && (run.currentJob ?? run.CurrentJob);
        const nextJobId = Number(job && (job.id ?? job.Id)) || 0;
        if (nextJobId > 0) {
            activePipelineRunJobId = nextJobId;
        }
        if (pipelineId > 0 && activePipelineRunJobId > 0) {
            pollPipelineProgress(pipelineId, activePipelineRunJobId);
        }
        return nextJobId > 0;
    }

    /**
     * After Continue, progress keyed by the prior stage still reports canContinue.
     * Detect an already-created next-stage job via run.stages[].jobId and adopt it
     * so a raced/retried Continue that already succeeded does not toast failure.
     */
    async function recoverContinuedPipelineRun(pipelineId, afterJobId) {
        if (!(pipelineId > 0) || !(afterJobId > 0)) {
            return false;
        }
        try {
            const progress = await fetch(
                "/api/pipelines/" + pipelineId
                    + "/progress?jobId=" + encodeURIComponent(afterJobId)
            );
            if (!progress.ok) {
                return false;
            }
            const run = await progress.json();
            const currentOrder = Number(run.currentStageOrder ?? run.CurrentStageOrder);
            if (!Number.isFinite(currentOrder)) {
                return false;
            }
            const stages = Array.isArray(run.stages)
                ? run.stages
                : (Array.isArray(run.Stages) ? run.Stages : []);
            let nextJobId = 0;
            for (const stage of stages) {
                const order = Number(stage && (stage.stageOrder ?? stage.StageOrder));
                const jobId = Number(stage && (stage.jobId ?? stage.JobId)) || 0;
                if (order === currentOrder + 1 && jobId > 0) {
                    nextJobId = jobId;
                    break;
                }
            }
            if (!(nextJobId > 0) || nextJobId === afterJobId) {
                return false;
            }
            const nextProgress = await fetch(
                "/api/pipelines/" + pipelineId
                    + "/progress?jobId=" + encodeURIComponent(nextJobId)
            );
            if (!nextProgress.ok) {
                activePipelineRunJobId = nextJobId;
                pollPipelineProgress(pipelineId, nextJobId);
                return true;
            }
            return applyContinuedPipelineRun(pipelineId, await nextProgress.json());
        } catch (recoverError) {
            return false;
        }
    }

    async function continuePipelineRun() {
        // Prefer open View; fall back to active run so auto-Continue works if View was closed.
        const pipelineId = (openPipelineView && openPipelineView.id)
            || activePipelineRunId
            || 0;
        const afterJobId = activePipelineRunJobId;
        if (!(pipelineId > 0) || !(afterJobId > 0) || pipelineContinueBusy) {
            return;
        }
        pipelineContinueBusy = true;
        setPipelinePaused(pipelineId, false);
        const pipeName = (openPipelineView && openPipelineView.name) || "Pipeline";
        showBatchToast({
            kind: "pipeline-continue",
            title: "Starting next stage…",
            detail: pipeName,
            indeterminate: true
        });
        const body = { afterJobId: afterJobId };
        if (isProjectModeActive() && activeProject && activeProject.id > 0 && !activeProject.isFinished) {
            body.projectId = activeProject.id;
        }
        const settleContinueOk = () => {
            settleBatchToast({
                kind: "pipeline-continue",
                state: "success",
                title: "Next stage started",
                detail: pipeName,
                ratio: 1,
                pctText: "100%"
            });
        };
        const failContinueToast = async (message) => {
            hideBatchToastIf("pipeline-continue");
            showErrorToast(message || "Could not continue pipeline.", { title: "Pipelines" });
        };
        try {
            // Attach next stage’s wizard Prompt/bindings when still in memory.
            let nextStageOrder = -1;
            try {
                const progress = await fetch(
                    "/api/pipelines/" + pipelineId
                        + "/progress?jobId=" + encodeURIComponent(afterJobId)
                );
                if (progress.ok) {
                    const run = await progress.json();
                    const order = Number(run.currentStageOrder ?? run.CurrentStageOrder);
                    if (Number.isFinite(order)) {
                        nextStageOrder = order + 1;
                    }
                }
            } catch (progressError) {
                // Continue still works with workflow Prompt defaults.
            }
            if (nextStageOrder >= 0
                && Array.isArray(pipelineRunStageDrafts)
                && pipelineRunStageDrafts[nextStageOrder]) {
                const draft = pipelineRunStageDrafts[nextStageOrder];
                if (draft.prompt) {
                    body.workflow = draft.prompt;
                }
                if (Array.isArray(draft.inputs) && draft.inputs.length) {
                    body.inputs = draft.inputs;
                }
            }

            const response = await fetch("/api/pipelines/" + pipelineId + "/continue", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                // Duplicate Continue / race: next stage may already exist — adopt it.
                if (await recoverContinuedPipelineRun(pipelineId, afterJobId)) {
                    settleContinueOk();
                    return;
                }
                await failContinueToast(await errorMessage(response, "Could not continue pipeline."));
                return;
            }
            let run;
            try {
                run = await response.json();
            } catch (parseError) {
                if (await recoverContinuedPipelineRun(pipelineId, afterJobId)) {
                    settleContinueOk();
                    return;
                }
                await failContinueToast("Could not continue pipeline.");
                return;
            }
            if (!applyContinuedPipelineRun(pipelineId, run)) {
                if (await recoverContinuedPipelineRun(pipelineId, afterJobId)) {
                    settleContinueOk();
                    return;
                }
                await failContinueToast("Could not continue pipeline.");
                return;
            }
            settleContinueOk();
        } catch (error) {
            // Request may have succeeded server-side (handoff is slow) while the client
            // saw a network/parse failure — recover before toasting.
            if (await recoverContinuedPipelineRun(pipelineId, afterJobId)) {
                settleContinueOk();
                return;
            }
            await failContinueToast("Could not continue pipeline.");
        } finally {
            pipelineContinueBusy = false;
        }
    }

    async function cancelPipelineRun() {
        const pipelineId = (openPipelineView && openPipelineView.id)
            || activePipelineRunId
            || 0;
        if (!(pipelineId > 0) || !(activePipelineRunJobId > 0)) {
            return;
        }
        try {
            const response = await fetch("/api/pipelines/" + pipelineId + "/cancel", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ jobId: activePipelineRunJobId })
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not cancel pipeline."), {
                    title: "Pipelines"
                });
                return;
            }
            const run = await response.json();
            applyPipelineRunUi(run);
            stopPipelinePoll();
            pipelineRunStageDrafts = null;
            setPipelinePaused(pipelineId, false);
            activePipelineRunPause = false;
            clearPipelineProgressRun();
            showInfoToast("Pipeline cancelled. Completed stages remain in Jobs.", {
                title: "Pipelines"
            });
        } catch (error) {
            showErrorToast("Could not cancel pipeline.", { title: "Pipelines" });
        }
    }

    function confirmDeleteOpenPipeline() {
        if (!openPipelineView || !(openPipelineView.id > 0)) {
            return;
        }
        pipelineRemovalId = Number(openPipelineView.id) || 0;
        if (isProjectModeActive() && activeProject && activeProject.id > 0) {
            showConfirm(
                "pipeline",
                "Remove from project?",
                "This pipeline will be removed from the project (not deleted from the library).",
                "Remove"
            );
            return;
        }
        const name = String(openPipelineView.name || "").trim();
        showConfirm(
            "pipeline",
            "Delete this pipeline?",
            name
                ? ("\u201c" + name + "\u201d will be deleted. Stage workflows stay in the library.")
                : "This pipeline will be deleted. Stage workflows stay in the library.",
            "Delete"
        );
    }

    if (pipelinesOpen) {
        pipelinesOpen.addEventListener("click", () => openPipelineSheet());
    }
    if (pipelineSheetClose) {
        pipelineSheetClose.addEventListener("click", () => closePipelineSheet());
    }
    if (pipelineSheetCreate) {
        pipelineSheetCreate.addEventListener("click", () => openPipelineSetup(0));
    }
    if (pipelineSheetSearch) {
        pipelineSheetSearch.addEventListener("keydown", (event) => {
            if (event.key === "Enter") {
                event.preventDefault();
                void loadPipelineSheet();
            }
        });
        const clear = pipelineSheetSearch.closest(".search-field");
        if (clear) {
            const btn = clear.querySelector(".search-clear");
            if (btn) {
                btn.addEventListener("click", () => {
                    pipelineSheetSearch.value = "";
                    void loadPipelineSheet();
                });
            }
        }
    }
    if (pipelineSheet) {
        pipelineSheet.addEventListener("click", (event) => {
            if (event.target === pipelineSheet) {
                closePipelineSheet();
            }
        });
    }
    if (pipelineSetupClose) {
        pipelineSetupClose.addEventListener("click", () => closePipelineSetup());
    }
    if (pipelineSetupCancel) {
        pipelineSetupCancel.addEventListener("click", () => closePipelineSetup());
    }
    if (pipelineSetupAddStage) {
        pipelineSetupAddStage.addEventListener("click", () => {
            pipelineSetupStageDrafts.push({
                workflowId: 0,
                handoffPins: [{ from: { nodeId: "", slot: 0 }, to: { nodeId: "", slot: 0 } }]
            });
            renderPipelineSetupStages();
        });
    }
    if (pipelineSetupNext) {
        pipelineSetupNext.addEventListener("click", async () => {
            const body = collectPipelineSetupBody();
            if (body.name.length < 5 || body.name.length > 50) {
                showErrorToast("Pipeline name must be 5–50 characters.", { title: "Pipelines" });
                return;
            }
            if (!body.stages.length || body.stages.some((s) => !(s.workflowId > 0))) {
                showErrorToast("Each stage needs a workflow with a Prompt.", { title: "Pipelines" });
                return;
            }
            showPipelineSetupStep(2);
            await renderPipelineSetupPins();
        });
    }
    if (pipelineSetupBack) {
        pipelineSetupBack.addEventListener("click", () => {
            showPipelineSetupStep(1);
            renderPipelineSetupStages();
        });
    }
    if (pipelineSetupSave) {
        pipelineSetupSave.addEventListener("click", () => savePipelineSetup());
    }
    if (pipelineSetup) {
        pipelineSetup.addEventListener("click", (event) => {
            if (event.target === pipelineSetup) {
                closePipelineSetup();
            }
        });
    }
    if (pipelineViewClose) {
        pipelineViewClose.addEventListener("click", () => closePipelineView());
    }
    if (pipelineViewMenu) {
        pipelineViewMenu.addEventListener("click", (event) => {
            const button = event.target.closest("[data-pipeline-panel].job-nav");
            if (!button || !pipelineViewMenu.contains(button)) {
                return;
            }
            selectPipelinePanel(button.dataset.pipelinePanel || "info");
        });
    }
    if (pipelineViewRun) {
        pipelineViewRun.addEventListener("click", () => startPipelineRun());
    }
    if (pipelineViewEdit) {
        pipelineViewEdit.addEventListener("click", () => {
            if (openPipelineView && openPipelineView.id > 0) {
                void openPipelineSetup(openPipelineView.id);
            }
        });
    }
    if (pipelineViewDelete) {
        pipelineViewDelete.addEventListener("click", () => confirmDeleteOpenPipeline());
    }
    if (pipelineRunContinue) {
        pipelineRunContinue.addEventListener("click", () => continuePipelineRun());
    }
    if (pipelineRunCancel) {
        pipelineRunCancel.addEventListener("click", () => cancelPipelineRun());
    }
    if (pipelineViewDialog) {
        pipelineViewDialog.addEventListener("click", (event) => {
            if (event.target === pipelineViewDialog) {
                closePipelineView();
            }
        });
    }

    async function errorMessage(response, fallback) {
        try {
            const body = await response.json();
            if (Array.isArray(body) && body.length) {
                const first = body[0];
                if (first && typeof first.message === "string" && first.message) {
                    return first.message;
                }
            }
            if (body && typeof body.message === "string" && body.message) {
                return body.message;
            }
            if (body && typeof body.error === "string" && body.error) {
                return body.error;
            }
            return fallback;
        } catch (error) {
            return fallback;
        }
    }

    // --- Models library (optimal-models) ---------------------------------
    const modeModels = document.querySelector("#mode-models");
    const modeModelsTab = modeModels ? modeModels.closest(".mode-tab") : null;
    const modelsDashboard = document.querySelector("#models-dashboard");
    const modelCards = document.querySelector("#model-cards");
    const modelsEmpty = document.querySelector("#models-empty");
    const modelsCivitaiUrl = document.querySelector("#models-civitai-url");
    const modelsCivitaiUpload = document.querySelector("#models-civitai-upload");
    const modelCreateDialog = document.querySelector("#model-create-dialog");
    const modelCreateForm = document.querySelector("#model-create-form");
    const modelCreateName = document.querySelector("#model-create-name");
    const modelCreateDescription = document.querySelector("#model-create-description");
    const modelCreateCancel = document.querySelector("#model-create-cancel");
    const modelCreateNsfwInput = mountAppSwitch("#model-create-nsfw-host", {
        id: "model-create-nsfw",
        label: "NSFW",
        nsfw: true,
        checked: false
    });
    const modelEditForm = document.querySelector("#model-edit-form");
    const modelEditFields = document.querySelector("#model-edit-fields");
    const modelEditName = document.querySelector("#model-edit-name");
    const modelEditDescription = document.querySelector("#model-edit-description");
    const modelEditCivitaiId = document.querySelector("#model-edit-civitai-id");
    const modelEditCivitaiUrl = document.querySelector("#model-edit-civitai-url");
    const modelEditNsfwInput = mountAppSwitch("#model-edit-nsfw-host", {
        id: "model-edit-nsfw",
        label: "NSFW",
        nsfw: true,
        checked: false
    });
    const sidebarVersions = document.querySelector("#sidebar-versions");
    const sidebarVersionPills = document.querySelector("#sidebar-version-pills");
    const sidebarVersionDetail = document.querySelector("#sidebar-version-detail");
    const sidebarCivitaiLink = document.querySelector("#sidebar-civitai-link");
    const sidebarModelDownload = document.querySelector("#sidebar-model-download");
    const modelVersionAdd = document.querySelector("#model-version-add");
    const modelVersionDialog = document.querySelector("#model-version-dialog");
    const modelVersionForm = document.querySelector("#model-version-form");
    const modelVersionHeading = document.querySelector("#model-version-heading");
    const modelVersionName = document.querySelector("#model-version-name");
    const modelVersionType = document.querySelector("#model-version-type");
    const modelVersionFilename = document.querySelector("#model-version-filename");
    const modelVersionTriggers = document.querySelector("#model-version-triggers");
    const modelVersionRelease = document.querySelector("#model-version-release");
    const modelVersionCivitaiId = document.querySelector("#model-version-civitai-id");
    const modelVersionCivitaiUrl = document.querySelector("#model-version-civitai-url");
    const modelVersionThumb = document.querySelector("#model-version-thumb");
    const modelVersionClearThumbRow = document.querySelector("#model-version-clear-thumb-row");
    const modelVersionClearThumbInput = mountAppSwitch("#model-version-clear-thumb-host", {
        id: "model-version-clear-thumb",
        label: "Clear preview image",
        checked: false
    });
    const modelVersionCancel = document.querySelector("#model-version-cancel");
    const civitaiStatus = document.querySelector("#civitai-status");
    const civitaiKeyInput = document.querySelector("#civitai-key");
    const civitaiSave = document.querySelector("#civitai-save");
    const civitaiClear = document.querySelector("#civitai-clear");

    let modelPage = 1;
    let modelGalleryItems = [];
    let modelGalleryTotal = 0;
    let modelListTicket = 0;
    let modelListRequest = null;
    let activeModel = null;
    let selectedModelVersionId = null;
    let modelEditVersionId = null;
    let modelTypesCache = null;
    let modelLoadTicket = 0;
    let modelSidebarEditing = false;
    let civitAiFetchBusy = false;

    if (typeof Controls.applySelectChrome === "function" && modelVersionType) {
        Controls.applySelectChrome(modelVersionType);
    }
    if (typeof Controls.wireCtaButtons === "function") {
        Controls.wireCtaButtons([
            [modelsCivitaiUpload, "gold"],
            [document.querySelector("#model-create-submit"), "green"],
            [modelCreateCancel, "red"],
            [document.querySelector("#model-version-submit"), "green"],
            [modelVersionCancel, "red"],
            [modelVersionAdd, "green"],
            [sidebarCivitaiLink, "gold"],
            [sidebarModelDownload, "gold"],
            [civitaiSave, "gold"],
            [civitaiClear, "red"]
        ].filter((pair) => pair[0]));
    }

    function isModelsDashboardActive() {
        return dashboardMode === "models";
    }

    function isCivitAiLockedModel(detail) {
        return Boolean(detail && detail.civitAIId != null);
    }

    function resolveLatestModelVersionId(detail) {
        if (!detail) {
            return null;
        }
        if (detail.latestVersionId != null) {
            return detail.latestVersionId;
        }
        const versions = detail.versions || [];
        return versions.length ? versions[0].id : null;
    }

    function normalizeModelShort(item) {
        return {
            id: Number(item.id),
            name: String(item.name || "").trim(),
            nsfw: Boolean(item.isNSFW),
            thumbnail: filerUrl(item.thumbnailStorageKey),
            thumbnailStorageKey: item.thumbnailStorageKey || "",
            latestVersionName: item.latestVersionName || "",
            latestModelType: item.latestModelType || "",
            latestVersionId: item.latestVersionId == null ? null : Number(item.latestVersionId),
            type: "image",
            isVideo: false
        };
    }

    function normalizeModelDetail(item) {
        const versions = Array.isArray(item.versions)
            ? item.versions.map((version) => ({
                id: Number(version.id),
                modelId: Number(version.modelId),
                name: String(version.name || "").trim(),
                image: filerUrl(version.imageStorageKey),
                imageStorageKey: version.imageStorageKey || "",
                thumbnail: filerUrl(version.thumbnailStorageKey),
                thumbnailStorageKey: version.thumbnailStorageKey || "",
                modelType: String(version.modelType || ""),
                triggerWords: version.triggerWords || "",
                filename: String(version.filename || ""),
                civitAIId: version.civitAIId == null ? null : Number(version.civitAIId),
                civitAIURL: version.civitAIURL || "",
                releaseDate: version.releaseDate || "",
                civitAIPayload: version.civitAIPayload || ""
            }))
            : [];
        return {
            id: Number(item.id),
            name: String(item.name || "").trim(),
            nsfw: Boolean(item.isNSFW),
            description: item.description || "",
            civitAIId: item.civitAIId == null ? null : Number(item.civitAIId),
            civitAIURL: item.civitAIURL || "",
            civitAIPayload: item.civitAIPayload || "",
            tags: Array.isArray(item.tags)
                ? item.tags.map((tag) => ({
                    id: tag && tag.id != null ? Number(tag.id) : null,
                    name: String(tag && tag.name || "").trim(),
                    color: tag && tag.color || ""
                })).filter((tag) => tag.name)
                : [],
            versions: versions,
            image: filerUrl(item.imageStorageKey),
            imageStorageKey: item.imageStorageKey || "",
            thumbnail: filerUrl(item.thumbnailStorageKey),
            thumbnailStorageKey: item.thumbnailStorageKey || "",
            latestVersionId: item.latestVersionId == null ? null : Number(item.latestVersionId)
        };
    }

    function sanitizeModelHtml(html) {
        const raw = String(html || "").trim();
        if (!raw) {
            return "";
        }
        const template = document.createElement("template");
        template.innerHTML = raw;
        const allowed = new Set([
            "A", "B", "BR", "CODE", "DIV", "EM", "H1", "H2", "H3", "H4", "H5", "H6",
            "I", "LI", "OL", "P", "PRE", "SPAN", "STRONG", "UL", "BLOCKQUOTE"
        ]);
        const walk = (node) => {
            const children = Array.from(node.childNodes);
            for (const child of children) {
                if (child.nodeType === Node.ELEMENT_NODE) {
                    if (!allowed.has(child.tagName)) {
                        while (child.firstChild) {
                            node.insertBefore(child.firstChild, child);
                        }
                        child.remove();
                        continue;
                    }
                    for (const attr of Array.from(child.attributes)) {
                        const name = attr.name.toLowerCase();
                        if (name.startsWith("on") || name === "style") {
                            child.removeAttribute(attr.name);
                            continue;
                        }
                        if (child.tagName === "A" && name === "href") {
                            const href = String(attr.value || "").trim();
                            if (!/^(https?:|mailto:|#)/i.test(href)) {
                                child.removeAttribute(attr.name);
                            } else {
                                child.setAttribute("target", "_blank");
                                child.setAttribute("rel", "noopener noreferrer");
                            }
                            continue;
                        }
                        if (!(child.tagName === "A" && (name === "href" || name === "title" || name === "target" || name === "rel"))) {
                            child.removeAttribute(attr.name);
                        }
                    }
                    walk(child);
                } else if (child.nodeType !== Node.TEXT_NODE) {
                    child.remove();
                }
            }
        };
        walk(template.content);
        return template.innerHTML;
    }

    function selectedModelVersion(detail) {
        const versions = (detail && detail.versions) || [];
        return versions.find((entry) => String(entry.id) === String(selectedModelVersionId))
            || versions[0]
            || null;
    }

    function resolveVersionDownloadFile(version) {
        const payload = parseModelJson(version && version.civitAIPayload);
        if (!payload || typeof payload !== "object") {
            return null;
        }
        const files = Array.isArray(payload.files) ? payload.files : [];
        const primary = files.find((file) => file && file.primary && /^https?:\/\//i.test(String(file.downloadUrl || "").trim()));
        if (primary) {
            return primary;
        }
        const any = files.find((file) => file && /^https?:\/\//i.test(String(file.downloadUrl || "").trim()));
        if (any) {
            return any;
        }
        return files.find((file) => file && file.sizeKB != null) || null;
    }

    function resolveVersionDownloadUrl(version) {
        if (!version) {
            return "";
        }
        const payload = parseModelJson(version.civitAIPayload);
        if (!payload || typeof payload !== "object") {
            return "";
        }
        const top = String(payload.downloadUrl || "").trim();
        if (/^https?:\/\//i.test(top)) {
            return top;
        }
        const file = resolveVersionDownloadFile(version);
        const href = file ? String(file.downloadUrl || "").trim() : "";
        return /^https?:\/\//i.test(href) ? href : "";
    }

    function formatVersionSizeGb(version) {
        const file = resolveVersionDownloadFile(version);
        const sizeKB = file && file.sizeKB != null ? Number(file.sizeKB) : Number.NaN;
        if (!Number.isFinite(sizeKB) || sizeKB <= 0) {
            return "";
        }
        const gb = sizeKB / (1024 * 1024);
        if (gb >= 10) {
            return gb.toFixed(1) + " GB";
        }
        if (gb >= 1) {
            return gb.toFixed(2) + " GB";
        }
        // Sub-GB weights still shown in GB as requested (trim trailing zeros without regex).
        let trimmed = gb.toFixed(3);
        while (trimmed.includes(".") && trimmed.endsWith("0")) {
            trimmed = trimmed.slice(0, -1);
        }
        if (trimmed.endsWith(".")) {
            trimmed = trimmed.slice(0, -1);
        }
        return trimmed + " GB";
    }

    function setModelDownloadLabel(sizeLabel) {
        if (!sidebarModelDownload) {
            return;
        }
        let label = sidebarModelDownload.querySelector("span");
        if (!label) {
            label = document.createElement("span");
            sidebarModelDownload.prepend(label);
        }
        const text = sizeLabel ? ("Download · " + sizeLabel) : "Download";
        label.textContent = text;
        sidebarModelDownload.setAttribute(
            "aria-label",
            sizeLabel ? ("Download model version, " + sizeLabel) : "Download model version"
        );
    }

    function syncSidebarModelLinks(detail) {
        const onModel = Boolean(detail) && isModelsDashboardActive();
        const version = selectedModelVersion(detail);

        if (sidebarCivitaiLink) {
            const pageHref = String(
                (version && version.civitAIURL)
                || (detail && detail.civitAIURL)
                || ""
            ).trim();
            if (!onModel || !pageHref) {
                sidebarCivitaiLink.hidden = true;
                sidebarCivitaiLink.removeAttribute("href");
            } else {
                sidebarCivitaiLink.hidden = false;
                sidebarCivitaiLink.href = pageHref;
                sidebarCivitaiLink.title = "Open on CivitAI";
            }
        }

        if (sidebarModelDownload) {
            const downloadHref = resolveVersionDownloadUrl(version);
            const sizeLabel = formatVersionSizeGb(version);
            if (!onModel || !downloadHref) {
                sidebarModelDownload.hidden = true;
                sidebarModelDownload.removeAttribute("href");
                sidebarModelDownload.removeAttribute("download");
                setModelDownloadLabel("");
            } else {
                sidebarModelDownload.hidden = false;
                sidebarModelDownload.href = downloadHref;
                sidebarModelDownload.title = sizeLabel
                    ? ("Download selected version (" + sizeLabel + ")")
                    : "Download selected version";
                // CivitAI download endpoints usually redirect; open in a new tab.
                sidebarModelDownload.target = "_blank";
                sidebarModelDownload.rel = "noopener noreferrer";
                setModelDownloadLabel(sizeLabel);
            }
        }
    }

    function syncSidebarCivitaiLink(detail) {
        syncSidebarModelLinks(detail);
    }

    function modelQuery() {
        const params = new URLSearchParams();
        if (appliedSearch) {
            params.set("search", appliedSearch);
        }
        // No Models pager UI — always load page 1 at API max page size.
        params.set("pageNumber", "1");
        params.set("pageSize", "200");
        if (nsfwHideInput && nsfwHideInput.checked) {
            params.set("hideNSFW", "true");
        }
        if (tagFilter && tagFilter.value) {
            params.set("tagId", tagFilter.value);
        }
        return "?" + params.toString();
    }

    function syncModelGalleryChrome(total) {
        const count = Math.max(0, Number(total) || 0);
        if (modelsEmpty) {
            modelsEmpty.hidden = count !== 0;
            if (count === 0) {
                const filtered = Boolean(appliedSearch || (tagFilter && tagFilter.value));
                modelsEmpty.textContent = filtered
                    ? "No models match."
                    : "No models yet. Add one with the Add button.";
            }
        }
        if (modelsDashboard) {
            modelsDashboard.classList.toggle("is-empty", count === 0);
        }
        showLibraryCount(count);
    }

    function renderModelCard(item) {
        const card = document.createElement("article");
        card.className = "card";
        card.dataset.id = String(item.id);
        const open = () => {
            if (batchPickBusy) {
                togglePick(card);
                return;
            }
            if (selectMode) {
                toggleSelection(card);
                return;
            }
            void openModel(item, card);
        };
        const preview = thumbnail(item, open);
        if (preview) {
            card.append(preview);
        } else {
            const frame = document.createElement("div");
            frame.className = "thumb-frame is-thumb-missing is-openable";
            frame.addEventListener("click", open);
            frame.append(cardInfoLine(item));
            card.append(frame);
        }
        const name = document.createElement("p");
        name.className = "recipe-heading recipe-title recipe-model";
        name.textContent = item.name || ("Model #" + item.id);
        name.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            open();
        });
        card.append(name);
        card.append(checkButton(card));
        const picked = (selectMode && selectedIds.has(card.dataset.id))
            || (batchPickBusy && batchPicked.has(card.dataset.id));
        if (picked) {
            card.classList.add("is-picked");
        }
        const check = card.querySelector(".card-check");
        if (check) {
            check.hidden = !(selectMode || batchPickBusy);
            syncCardCheck(card, picked);
        }
        return card;
    }

    async function refreshModels(options) {
        if (!(options && options.keepPick)) {
            leaveBatchPick();
        }
        if (!(options && options.keepSelect)) {
            leaveSelectMode();
        }
        const keepId = options && options.keepId;
        const keepOpen = Boolean(options && options.keepOpen);
        const quiet = Boolean(options && options.quiet);
        const ticket = ++modelListTicket;
        if (modelListRequest) {
            modelListRequest.abort();
        }
        if (!keepId && !keepOpen) {
            closeSidebar();
        }
        // Keep existing cards visible until the new list arrives (no blank gallery flash).
        modelListRequest = new AbortController();
        if (!quiet) {
            showBatchToast({
                kind: "models-list",
                title: "Loading models",
                detail: "Refreshing the Models gallery…",
                indeterminate: true
            });
        }
        try {
            const response = await fetch("/api/models" + modelQuery(), { signal: modelListRequest.signal });
            if (ticket !== modelListTicket) {
                return;
            }
            if (!response.ok) {
                modelGalleryItems = [];
                modelGalleryTotal = 0;
                if (modelCards) {
                    modelCards.replaceChildren();
                }
                settleBatchToast({
                    kind: "models-list",
                    state: "error",
                    title: "Load failed",
                    detail: "The model list could not be loaded.",
                    ratio: 0
                });
                syncModelGalleryChrome(0);
                return;
            }
            const body = await response.json();
            if (ticket !== modelListTicket) {
                return;
            }
            const items = (body.items || []).map(normalizeModelShort);
            modelGalleryItems = items;
            modelGalleryTotal = Math.max(0, Number(body.totalCount) || 0);
            modelPage = 1;
            syncModelGalleryChrome(modelGalleryTotal);
            if (modelCards) {
                const fragment = document.createDocumentFragment();
                for (const item of items) {
                    fragment.append(renderModelCard(item));
                }
                modelCards.replaceChildren(fragment);
            }
            settleBatchPick();
            settleSelectMode();
            applyBlur();
            if (!quiet) {
                hideBatchToastIf("models-list");
            }
            if (keepOpen && keepId) {
                markOpenModelCard(keepId);
                if (activeModel && String(activeModel.id) === String(keepId)) {
                    // keep sidebar
                }
            } else if (keepId) {
                const match = items.find((entry) => entry.id === keepId);
                if (!match) {
                    closeSidebar();
                } else {
                    void openModel(match);
                }
            }
        } catch (error) {
            if (error.name === "AbortError" || ticket !== modelListTicket) {
                return;
            }
            modelGalleryItems = [];
            modelGalleryTotal = 0;
            settleBatchToast({
                kind: "models-list",
                state: "error",
                title: "Load failed",
                detail: "The model list could not be loaded.",
                ratio: 0
            });
            syncModelGalleryChrome(0);
        }
    }

    function markOpenModelCard(id) {
        if (!modelCards) {
            return;
        }
        for (const card of modelCards.querySelectorAll(".card")) {
            card.classList.toggle("is-open", card.dataset.id === String(id));
        }
    }

    function presentModelMedia(detail) {
        if (!sidebarMedia) {
            return;
        }
        sidebarMedia.replaceChildren();
        delete sidebarMedia.dataset.placeholder;
        const version = selectedModelVersion(detail);
        const fullUrl = (version && version.image) || detail.image || "";
        const thumbUrl = (version && version.thumbnail) || detail.thumbnail || "";
        const url = fullUrl || thumbUrl;
        if (!url) {
            return;
        }
        const image = document.createElement("img");
        image.alt = detail.name || "Model";
        image.src = url;
        image.addEventListener("click", () => openLightbox(fullUrl || url, image.alt));
        sidebarMedia.append(image);
    }

    function modelTagEntries(detail) {
        const entries = [];
        if (detail && detail.nsfw) {
            entries.push({ text: "NSFW", kind: "nsfw" });
        }
        for (const tag of (detail && detail.tags) || []) {
            const name = String(tag && tag.name || "").trim();
            if (!name) {
                continue;
            }
            entries.push({ text: name, kind: "custom", color: tag.color || "", id: tag.id });
        }
        return entries;
    }

    function parseModelJson(raw) {
        if (!raw || typeof raw !== "string") {
            return null;
        }
        try {
            return JSON.parse(raw);
        } catch (error) {
            return null;
        }
    }

    function formatModelJsonValue(value) {
        if (value == null) {
            return "";
        }
        if (typeof value === "boolean") {
            return value ? "Yes" : "No";
        }
        if (typeof value === "number") {
            return String(value);
        }
        if (typeof value === "string") {
            return value.trim();
        }
        if (Array.isArray(value)) {
            if (!value.length) {
                return "";
            }
            if (value.every((entry) => typeof entry === "string" || typeof entry === "number")) {
                return value.map((entry) => String(entry).trim()).filter(Boolean).join(", ");
            }
            return value.map((entry) => formatModelJsonValue(entry)).filter(Boolean).join(" · ");
        }
        if (typeof value === "object") {
            if (value.username) {
                return String(value.username);
            }
            if (value.name && value.type) {
                return String(value.name) + " (" + String(value.type) + ")";
            }
            try {
                return JSON.stringify(value);
            } catch (error) {
                return "";
            }
        }
        return String(value);
    }

    function formatCivitAiStats(stats) {
        if (!stats || typeof stats !== "object") {
            return "";
        }
        const bits = [];
        if (stats.downloadCount != null) {
            bits.push(Number(stats.downloadCount).toLocaleString() + " downloads");
        }
        if (stats.thumbsUpCount != null) {
            bits.push(Number(stats.thumbsUpCount).toLocaleString() + " up");
        }
        if (stats.thumbsDownCount != null) {
            bits.push(Number(stats.thumbsDownCount).toLocaleString() + " down");
        }
        if (stats.commentCount != null) {
            bits.push(Number(stats.commentCount).toLocaleString() + " comments");
        }
        if (stats.tippedAmountCount != null) {
            bits.push(Number(stats.tippedAmountCount).toLocaleString() + " tips");
        }
        return bits.join(" · ");
    }

    function collectPayloadFieldRows(payload, fields) {
        const rows = [];
        if (!payload || typeof payload !== "object") {
            return rows;
        }
        for (const [label, key, transform] of fields) {
            let value = payload[key];
            if (typeof transform === "function") {
                value = transform(value, payload);
            } else {
                value = formatModelJsonValue(value);
            }
            if (value == null || value === "") {
                continue;
            }
            rows.push({ label: label, value: value });
        }
        return rows;
    }

    function appendModelSection(title, rows) {
        if (!sidebarPanelMetadata || !rows || !rows.length) {
            return;
        }
        const usable = rows.filter((row) => row && row.value != null && row.value !== "");
        if (!usable.length) {
            return;
        }
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-model";
        term.dataset.searchText = String(title || "");
        term.textContent = title;
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-model";
        const grid = document.createElement("ul");
        grid.className = "recipe-grid";
        for (const row of usable) {
            grid.append(buildNodeInputRow(row.label, row.value));
        }
        detail.append(grid);
        sidebarPanelMetadata.append(term, detail);
    }

    function appendModelHtmlSection(title, htmlSource) {
        if (!sidebarPanelMetadata) {
            return;
        }
        const html = sanitizeModelHtml(htmlSource || "");
        if (!html) {
            return;
        }
        const term = document.createElement("dt");
        term.className = "recipe-heading recipe-model";
        term.dataset.searchText = String(title || "");
        term.textContent = title;
        const detail = document.createElement("dd");
        detail.className = "recipe-card recipe-model model-description-html";
        const stripHost = document.createElement("div");
        stripHost.innerHTML = html;
        const plain = String(stripHost.textContent || "").replace(/\s+/g, " ").trim();
        detail.dataset.searchText = plain;
        detail.dataset.searchHtml = html;
        detail.innerHTML = html;
        sidebarPanelMetadata.append(term, detail);
    }

    function formatFileSizeFromKb(sizeKB) {
        const kb = Number(sizeKB);
        if (!Number.isFinite(kb) || kb < 0) {
            return "";
        }
        const mb = kb / 1024;
        if (mb >= 1024) {
            return (mb / 1024).toFixed(2) + " GB";
        }
        if (mb >= 1) {
            return mb.toFixed(1) + " MB";
        }
        return kb.toFixed(0) + " KB";
    }

    function fileToDisplayValue(file) {
        if (!file || typeof file !== "object") {
            return null;
        }
        const value = {};
        if (file.name) {
            value.name = String(file.name);
        }
        if (file.type) {
            value.type = String(file.type);
        }
        if (file.sizeKB != null) {
            const size = formatFileSizeFromKb(file.sizeKB);
            if (size) {
                value.size = size;
            }
        }
        if (file.primary) {
            value.primary = "Yes";
        }
        if (file.downloadUrl) {
            value.downloadUrl = String(file.downloadUrl);
        }
        // Hashes / Metadata omitted from Files display.
        return Object.keys(value).length ? value : null;
    }

    function appendModelFilesSection(files) {
        if (!sidebarPanelMetadata || !Array.isArray(files) || !files.length) {
            return;
        }
        const displayFiles = [];
        files.forEach((file) => {
            if (!file || typeof file !== "object") {
                return;
            }
            const value = fileToDisplayValue(file);
            if (value) {
                displayFiles.push(value);
            }
        });
        if (!displayFiles.length) {
            return;
        }
        // One structured object row per file (nested recipe-grid), not a JSON dump.
        const rows = displayFiles.map((value, index) => ({
            label: value.name || ("File " + (index + 1)),
            value: value
        }));
        appendModelSection("Files", rows);
    }

    function collectRemainingVersionPayloadRows(payload, usedKeys) {
        const rows = [];
        if (!payload || typeof payload !== "object") {
            return rows;
        }
        const skip = new Set();
        for (const key of usedKeys instanceof Set ? usedKeys : (usedKeys || [])) {
            skip.add(String(key).toLowerCase());
        }
        // Dedicated sections / intentionally omitted from Version display.
        for (const key of [
            "description",
            "files",
            "stats",
            "index",
            "publishedat",
            "flags",
            "covered",
            "coverednext",
            "images"
        ]) {
            skip.add(key);
        }
        for (const [key, value] of Object.entries(payload)) {
            if (skip.has(String(key).toLowerCase())) {
                continue;
            }
            if (key === "model" && value && typeof value === "object" && !Array.isArray(value)) {
                for (const [subKey, subValue] of Object.entries(value)) {
                    const formatted = formatModelJsonValue(subValue);
                    if (formatted) {
                        rows.push({ label: "model." + subKey, value: formatted });
                    }
                }
                continue;
            }
            const formatted = formatModelJsonValue(value);
            if (formatted) {
                rows.push({ label: key, value: formatted });
            }
        }
        return rows;
    }

    function fillModelPayload(detail) {
        clearSidebarPayloadPanels();
        showSidebarModelTitle(detail.name || ("Model #" + detail.id));
        fillTagRow(sidebarTags, modelTagEntries(detail));
        requestAnimationFrame(() => layoutTagRows(sidebar));
        if (sidebar) {
            sidebar.dataset.sidebarSearchMode = "model-version";
        }
        if (!sidebarPanelMetadata) {
            return;
        }
        const version = selectedModelVersion(detail);
        const modelPayload = parseModelJson(detail.civitAIPayload);
        const versionPayload = parseModelJson(version && version.civitAIPayload);

        appendModelHtmlSection("Description", detail.description || "");

        const modelRows = [
            { label: "NSFW", value: detail.nsfw ? "Yes" : "No" },
            { label: "CivitAI id", value: detail.civitAIId == null ? "" : String(detail.civitAIId) },
            { label: "CivitAI URL", value: detail.civitAIURL || "" },
            { label: "Versions", value: String((detail.versions || []).length) }
        ];
        if (modelPayload) {
            modelRows.push(...collectPayloadFieldRows(modelPayload, [
                ["Type", "type"],
                ["Creator", "creator"],
                ["Tags", "tags"],
                ["NSFW level", "nsfwLevel"],
                ["Availability", "availability"],
                ["Mode", "mode"],
                ["Supports generation", "supportsGeneration"],
                ["Base model(s)", "modelVersions", (list) => {
                    if (!Array.isArray(list)) {
                        return "";
                    }
                    const bases = [];
                    for (const entry of list) {
                        const base = entry && entry.baseModel;
                        if (base && !bases.includes(base)) {
                            bases.push(base);
                        }
                    }
                    return bases.join(", ");
                }]
            ]));
        }
        appendModelSection("Model", modelRows);

        if (version) {
            const versionRows = [
                { label: "Name", value: version.name || "" },
                { label: "Model type", value: version.modelType || "" },
                { label: "Filename", value: version.filename || "" },
                { label: "Trigger words", value: version.triggerWords || "" },
                {
                    label: "Release date",
                    value: version.releaseDate ? formatModelRelease(version.releaseDate) : ""
                },
                {
                    label: "CivitAI id",
                    value: version.civitAIId == null ? "" : String(version.civitAIId)
                },
                { label: "CivitAI URL", value: version.civitAIURL || "" }
            ];
            const usedPayloadKeys = new Set();
            if (versionPayload) {
                const preferredFields = [
                    ["Base model", "baseModel"],
                    ["Base model type", "baseModelType"],
                    ["AIR", "air"],
                    ["Status", "status"],
                    ["Availability", "availability"],
                    ["NSFW level", "nsfwLevel"],
                    ["Download URL", "downloadUrl"],
                    ["Trained words", "trainedWords"]
                ];
                for (const entry of preferredFields) {
                    usedPayloadKeys.add(entry[1]);
                }
                versionRows.push(...collectPayloadFieldRows(versionPayload, preferredFields));
                // Remaining CivitAIPayload keys (minus Stats/Index/Images/…).
                versionRows.push(...collectRemainingVersionPayloadRows(versionPayload, usedPayloadKeys));
            }
            appendModelSection("Version", versionRows);
            if (versionPayload) {
                appendModelHtmlSection(
                    "Version description",
                    typeof versionPayload.description === "string" ? versionPayload.description : ""
                );
                appendModelFilesSection(versionPayload.files);
            }
        }

        setSidebarPayloadTab("metadata");
        if (sidebarPayloadTabs) {
            sidebarPayloadTabs.hidden = true;
        }
        if (sidebarFind) {
            applyPromptSearch(sidebarPayload, sidebarFind.value, sidebarFind);
        }
    }

    function renderSidebarVersionDetail(detail, version) {
        if (!sidebarVersionDetail) {
            return;
        }
        sidebarVersionDetail.replaceChildren();
        // Status line (type · filename · date) removed — version pills + image carry context.
        // Keep Edit/Delete for manual models only; hide the detail chrome when empty.
        if (!version || isCivitAiLockedModel(detail)) {
            sidebarVersionDetail.hidden = true;
            return;
        }
        sidebarVersionDetail.hidden = false;
        const actions = document.createElement("div");
        actions.className = "sidebar-version-actions";
        actions.append(
            ctaButton({
                label: "Edit",
                tone: "gold",
                onClick: () => openModelVersionDialog(detail, version)
            }),
            ctaButton({
                label: "Delete",
                tone: "red",
                onClick: () => confirmDeleteModelVersion(detail, version)
            })
        );
        sidebarVersionDetail.append(actions);
    }

    function renderSidebarVersions(detail) {
        if (!sidebarVersions) {
            return;
        }
        sidebarVersions.hidden = false;
        const versions = detail.versions || [];
        const locked = isCivitAiLockedModel(detail);
        if (modelVersionAdd) {
            modelVersionAdd.hidden = locked;
        }
        if (!sidebarVersionPills) {
            renderSidebarVersionDetail(detail, selectedModelVersion(detail));
            syncSidebarCivitaiLink(detail);
            return;
        }
        sidebarVersionPills.replaceChildren();
        if (!versions.length) {
            selectedModelVersionId = null;
            const empty = document.createElement("span");
            empty.className = "settings-hint";
            empty.textContent = "No versions yet.";
            sidebarVersionPills.append(empty);
            renderSidebarVersionDetail(detail, null);
            syncSidebarCivitaiLink(detail);
            return;
        }
        if (
            selectedModelVersionId == null
            || !versions.some((entry) => String(entry.id) === String(selectedModelVersionId))
        ) {
            selectedModelVersionId = resolveLatestModelVersionId(detail);
        }
        for (const version of versions) {
            const pill = document.createElement("button");
            pill.type = "button";
            pill.className = "version-chip"
                + (String(version.id) === String(selectedModelVersionId) ? " is-selected" : "");
            pill.setAttribute("role", "option");
            pill.setAttribute(
                "aria-selected",
                String(version.id) === String(selectedModelVersionId) ? "true" : "false"
            );
            pill.textContent = version.name || ("Version #" + version.id);
            pill.addEventListener("click", () => {
                selectedModelVersionId = version.id;
                presentModelMedia(detail);
                fillModelPayload(detail);
                renderSidebarVersions(detail);
                applyBlur();
            });
            sidebarVersionPills.append(pill);
        }
        const selected = selectedModelVersion(detail);
        selectedModelVersionId = selected ? selected.id : null;
        renderSidebarVersionDetail(detail, selected || null);
        syncSidebarCivitaiLink(detail);
    }

    function formatModelRelease(value) {
        if (!value) {
            return "";
        }
        const date = new Date(value);
        if (Number.isNaN(date.getTime())) {
            return String(value);
        }
        return date.toLocaleString();
    }

    function releaseToLocalInput(value) {
        if (!value) {
            return "";
        }
        const date = new Date(value);
        if (Number.isNaN(date.getTime())) {
            return "";
        }
        const pad = (n) => String(n).padStart(2, "0");
        return date.getFullYear()
            + "-" + pad(date.getMonth() + 1)
            + "-" + pad(date.getDate())
            + "T" + pad(date.getHours())
            + ":" + pad(date.getMinutes());
    }

    function localInputToIso(value) {
        const raw = String(value || "").trim();
        if (!raw) {
            return null;
        }
        const date = new Date(raw);
        if (Number.isNaN(date.getTime())) {
            return null;
        }
        return date.toISOString();
    }

    async function openModel(item, card) {
        const ticket = ++modelLoadTicket;
        exitModelEdit();
        activeItem = null;
        activeModel = null;
        const preferredVersionId = item.versionId || item.latestVersionId || null;
        selectedModelVersionId = preferredVersionId;
        renderPlace(null);
        setSidebarOpen(true);
        if (place) {
            place.hidden = true;
        }
        markOpenModelCard(item.id);
        showBatchToast({
            kind: "model-open",
            title: "Opening model",
            detail: item.name || ("Model #" + item.id),
            indeterminate: true
        });
        try {
            const response = await fetch("/api/models/" + item.id);
            if (ticket !== modelLoadTicket) {
                return;
            }
            if (!response.ok) {
                settleBatchToast({
                    kind: "model-open",
                    state: "error",
                    title: "Open failed",
                    detail: "The model could not be loaded.",
                    ratio: 0
                });
                return;
            }
            const detail = normalizeModelDetail(await response.json());
            if (ticket !== modelLoadTicket) {
                return;
            }
            activeModel = detail;
            revealed = revealedIds.has(revealKey(detail.id));
            if (
                preferredVersionId != null
                && (detail.versions || []).some((entry) => String(entry.id) === String(preferredVersionId))
            ) {
                selectedModelVersionId = preferredVersionId;
            } else {
                selectedModelVersionId = resolveLatestModelVersionId(detail);
            }
            presentModelMedia(detail);
            // Mirror top-bar search into sidebar find (same as Assets openAsset).
            if (appliedSearch && sidebarFind) {
                sidebarFind.value = appliedSearch;
            }
            fillModelPayload(detail);
            renderSidebarVersions(detail);
            syncModelSidebarChrome(false);
            applyBlur();
            setSidebarOpen(true);
            hideBatchToastIf("model-open");
        } catch (error) {
            if (ticket !== modelLoadTicket) {
                return;
            }
            settleBatchToast({
                kind: "model-open",
                state: "error",
                title: "Open failed",
                detail: "The model could not be loaded.",
                ratio: 0
            });
        }
    }

    function syncModelSidebarChrome(editing) {
        modelSidebarEditing = Boolean(editing);
        const onModel = Boolean(activeModel) && isModelsDashboardActive();
        if (sidebar) {
            sidebar.classList.toggle("is-model-mode", onModel);
        }
        if (place && onModel) {
            place.hidden = true;
        }
        if (sidebarVersions) {
            sidebarVersions.hidden = !onModel || editing;
        }
        if (modelEditForm) {
            modelEditForm.hidden = !(onModel && editing);
        }
        if (editForm) {
            editForm.hidden = true;
        }
        if (sidebarPayload) {
            sidebarPayload.hidden = !onModel || editing;
        }
        if (sidebarPayloadTabs) {
            sidebarPayloadTabs.hidden = true;
        }
        if (sidebarActionsToggle) {
            sidebarActionsToggle.hidden = onModel;
        }
        if (sidebar) {
            if (onModel) {
                sidebar.dataset.sidebarSearchMode = "model-version";
            } else {
                delete sidebar.dataset.sidebarSearchMode;
            }
        }
        if (sidebarFind) {
            // Models keep the find bar; scope is selected-version fields only.
            sidebarFind.hidden = onModel ? editing : false;
            sidebarFind.placeholder = onModel ? "Search model…" : "Search...";
            sidebarFind.setAttribute("aria-label", onModel ? "Search selected version" : "Search");
            if (onModel && !editing) {
                applyPromptSearch(sidebarPayload, sidebarFind.value, sidebarFind);
            }
        }
        if (cloudRunButton) {
            cloudRunButton.hidden = true;
        }
        if (editButton) {
            editButton.hidden = !onModel || editing;
        }
        if (deleteButton) {
            deleteButton.hidden = !onModel || editing;
        }
        if (saveButton) {
            saveButton.hidden = !(onModel && editing);
            if (onModel && editing) {
                saveButton.setAttribute("form", "model-edit-form");
            } else {
                saveButton.setAttribute("form", "edit-form");
            }
        }
        if (discardButton) {
            discardButton.hidden = !(onModel && editing);
        }
        sidebar.classList.toggle("is-editing", onModel && editing);
        if (onModel && activeModel) {
            if (modelVersionAdd) {
                modelVersionAdd.hidden = editing || isCivitAiLockedModel(activeModel);
            }
            if (!editing) {
                syncSidebarModelLinks(activeModel);
            } else {
                if (sidebarCivitaiLink) {
                    sidebarCivitaiLink.hidden = true;
                }
                if (sidebarModelDownload) {
                    sidebarModelDownload.hidden = true;
                }
            }
        } else {
            if (sidebarCivitaiLink) {
                sidebarCivitaiLink.hidden = true;
                sidebarCivitaiLink.removeAttribute("href");
            }
            if (sidebarModelDownload) {
                sidebarModelDownload.hidden = true;
                sidebarModelDownload.removeAttribute("href");
            }
        }
    }

    function enterModelEdit() {
        if (!activeModel) {
            return;
        }
        const locked = isCivitAiLockedModel(activeModel);
        if (modelEditFields) {
            modelEditFields.hidden = locked;
        }
        if (modelEditName) {
            modelEditName.value = activeModel.name || "";
            modelEditName.disabled = locked;
        }
        if (modelEditDescription) {
            modelEditDescription.value = activeModel.description || "";
            modelEditDescription.disabled = locked;
        }
        if (modelEditCivitaiId) {
            modelEditCivitaiId.value = activeModel.civitAIId == null ? "" : String(activeModel.civitAIId);
            modelEditCivitaiId.disabled = locked;
        }
        if (modelEditCivitaiUrl) {
            modelEditCivitaiUrl.value = activeModel.civitAIURL || "";
            modelEditCivitaiUrl.disabled = locked;
        }
        if (modelEditNsfwInput) {
            modelEditNsfwInput.checked = Boolean(activeModel.nsfw);
        }
        loadEditorTags(document.querySelector("#model-edit-form"), activeModel);
        syncModelSidebarChrome(true);
    }

    function exitModelEdit() {
        modelSidebarEditing = false;
        if (modelEditForm) {
            modelEditForm.hidden = true;
        }
        if (modelEditFields) {
            modelEditFields.hidden = false;
        }
        if (modelEditName) {
            modelEditName.disabled = false;
        }
        if (modelEditDescription) {
            modelEditDescription.disabled = false;
        }
        if (modelEditCivitaiId) {
            modelEditCivitaiId.disabled = false;
        }
        if (modelEditCivitaiUrl) {
            modelEditCivitaiUrl.disabled = false;
        }
        if (saveButton) {
            saveButton.setAttribute("form", "edit-form");
        }
        if (activeModel && isModelsDashboardActive()) {
            syncModelSidebarChrome(false);
            fillModelPayload(activeModel);
            renderSidebarVersions(activeModel);
        } else if (sidebarVersions) {
            sidebarVersions.hidden = true;
        }
    }

    async function saveModelEdit(event) {
        if (event) {
            event.preventDefault();
        }
        if (!activeModel) {
            return;
        }
        const locked = isCivitAiLockedModel(activeModel);
        const name = locked
            ? (activeModel.name || "")
            : (modelEditName ? modelEditName.value.trim() : "");
        if (!name) {
            showErrorToast("Model name is required.", { title: "Save" });
            return;
        }
        const civitRaw = locked
            ? ""
            : (modelEditCivitaiId ? modelEditCivitaiId.value.trim() : "");
        const body = {
            name: name,
            isNSFW: Boolean(modelEditNsfwInput && modelEditNsfwInput.checked),
            description: locked
                ? (activeModel.description || "")
                : (modelEditDescription ? modelEditDescription.value.trim() : ""),
            civitAIId: locked
                ? activeModel.civitAIId
                : (civitRaw ? Number(civitRaw) : null),
            civitAIURL: locked
                ? (activeModel.civitAIURL || "")
                : (modelEditCivitaiUrl ? modelEditCivitaiUrl.value.trim() : ""),
            tags: tagsOf(document.querySelector("#model-edit-form"))
        };
        try {
            const response = await fetch("/api/models/" + activeModel.id, {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not save model."), { title: "Save failed" });
                return;
            }
            showInfoToast("Model saved.", { title: "Saved", success: true });
            await refreshModels({ keepOpen: true, keepId: activeModel.id, quiet: true });
            const reload = await fetch("/api/models/" + activeModel.id);
            if (reload.ok) {
                activeModel = normalizeModelDetail(await reload.json());
                exitModelEdit();
                presentModelMedia(activeModel);
                applyBlur();
            }
        } catch (error) {
            showErrorToast("Could not save model.", { title: "Save failed" });
        }
    }

    function openModelCreate() {
        if (!modelCreateDialog) {
            return;
        }
        if (modelCreateName) {
            modelCreateName.value = "";
        }
        if (modelCreateDescription) {
            modelCreateDescription.value = "";
        }
        if (modelCreateNsfwInput) {
            modelCreateNsfwInput.checked = false;
        }
        if (modelsCivitaiUrl) {
            modelsCivitaiUrl.value = "";
            modelsCivitaiUrl.disabled = false;
        }
        if (modelsCivitaiUpload) {
            modelsCivitaiUpload.disabled = false;
        }
        clearEditorTags(document.querySelector("#model-create-form"));
        overlayOpen(modelCreateDialog, true);
        if (modelCreateName) {
            modelCreateName.focus();
        }
    }

    function closeModelCreate() {
        if (modelCreateDialog) {
            overlayOpen(modelCreateDialog, false);
        }
    }

    async function submitModelCreate(event) {
        event.preventDefault();
        const civitUrl = modelsCivitaiUrl ? modelsCivitaiUrl.value.trim() : "";
        // CivitAI path is fetch-only — ignore manual fields when a URL is present.
        if (civitUrl) {
            await uploadFromCivitAiUrl();
            return;
        }
        const name = modelCreateName ? modelCreateName.value.trim() : "";
        if (!name) {
            showErrorToast("Model name is required.", { title: "Add model" });
            return;
        }
        const body = {
            name: name,
            isNSFW: Boolean(modelCreateNsfwInput && modelCreateNsfwInput.checked),
            description: modelCreateDescription ? modelCreateDescription.value.trim() : "",
            tags: tagsOf(document.querySelector("#model-create-form"))
        };
        try {
            const response = await fetch("/api/models", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not create model."), { title: "Add failed" });
                return;
            }
            const created = normalizeModelDetail(await response.json());
            closeModelCreate();
            showInfoToast("Model added.", { title: "Added", success: true });
            modelPage = 1;
            await refreshModels({ keepId: created.id, quiet: true });
        } catch (error) {
            showErrorToast("Could not create model.", { title: "Add failed" });
        }
    }

    async function ensureModelTypes() {
        if (modelTypesCache) {
            return modelTypesCache;
        }
        const response = await fetch("/api/models/model-types");
        if (!response.ok) {
            throw new Error("types");
        }
        modelTypesCache = await response.json();
        if (modelVersionType) {
            modelVersionType.replaceChildren();
            for (const type of modelTypesCache) {
                const opt = document.createElement("option");
                opt.value = type;
                opt.textContent = type;
                modelVersionType.append(opt);
            }
        }
        return modelTypesCache;
    }

    async function openModelVersionDialog(model, version) {
        if (isCivitAiLockedModel(model)) {
            showInfoToast("CivitAI imports lock version edits.", { title: "Versions" });
            return;
        }
        try {
            await ensureModelTypes();
        } catch (error) {
            showErrorToast("Could not load ModelType values.", { title: "Versions" });
            return;
        }
        modelEditVersionId = version ? version.id : null;
        if (modelVersionHeading) {
            modelVersionHeading.textContent = version ? "Edit version" : "Add version";
        }
        if (modelVersionName) {
            modelVersionName.value = version ? version.name : "";
        }
        if (modelVersionType) {
            modelVersionType.value = version && version.modelType
                ? version.modelType
                : (modelTypesCache && modelTypesCache[0]) || "Checkpoint";
        }
        if (modelVersionFilename) {
            modelVersionFilename.value = version ? version.filename : "";
        }
        if (modelVersionTriggers) {
            modelVersionTriggers.value = version ? (version.triggerWords || "") : "";
        }
        if (modelVersionRelease) {
            modelVersionRelease.value = version ? releaseToLocalInput(version.releaseDate) : "";
        }
        if (modelVersionCivitaiId) {
            modelVersionCivitaiId.value = version && version.civitAIId != null
                ? String(version.civitAIId)
                : "";
        }
        if (modelVersionCivitaiUrl) {
            modelVersionCivitaiUrl.value = version ? (version.civitAIURL || "") : "";
        }
        if (modelVersionThumb) {
            modelVersionThumb.value = "";
        }
        if (modelVersionClearThumbRow) {
            modelVersionClearThumbRow.hidden = !(version
                && (version.imageStorageKey || version.thumbnailStorageKey));
        }
        if (modelVersionClearThumbInput) {
            modelVersionClearThumbInput.checked = false;
        }
        overlayOpen(modelVersionDialog, true);
        if (modelVersionName) {
            modelVersionName.focus();
        }
    }

    function closeModelVersionDialog() {
        modelEditVersionId = null;
        if (modelVersionDialog) {
            overlayOpen(modelVersionDialog, false);
        }
    }

    async function submitModelVersion(event) {
        event.preventDefault();
        if (!activeModel) {
            return;
        }
        const name = modelVersionName ? modelVersionName.value.trim() : "";
        const filename = modelVersionFilename ? modelVersionFilename.value.trim() : "";
        const modelType = modelVersionType ? modelVersionType.value : "";
        if (!name || !filename || !modelType) {
            showErrorToast("Name, Model type, and Filename are required.", { title: "Version" });
            return;
        }
        const civitRaw = modelVersionCivitaiId ? modelVersionCivitaiId.value.trim() : "";
        const releaseIso = localInputToIso(modelVersionRelease && modelVersionRelease.value);
        if (modelVersionRelease && modelVersionRelease.value && !releaseIso) {
            showErrorToast("Release date is invalid.", { title: "Version" });
            return;
        }
        const body = {
            name: name,
            modelType: modelType,
            filename: filename,
            triggerWords: modelVersionTriggers ? modelVersionTriggers.value.trim() : "",
            civitAIId: civitRaw ? Number(civitRaw) : null,
            civitAIURL: modelVersionCivitaiUrl ? modelVersionCivitaiUrl.value.trim() : "",
            releaseDate: releaseIso,
            clearImage: Boolean(modelVersionClearThumbInput && modelVersionClearThumbInput.checked)
        };
        try {
            let versionId = modelEditVersionId;
            let response;
            if (versionId) {
                response = await fetch(
                    "/api/models/" + activeModel.id + "/versions/" + versionId,
                    {
                        method: "PUT",
                        headers: { "Content-Type": "application/json" },
                        body: JSON.stringify(body)
                    }
                );
            } else {
                response = await fetch("/api/models/" + activeModel.id + "/versions", {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(body)
                });
            }
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not save version."), { title: "Version" });
                return;
            }
            if (!versionId) {
                const created = await response.json();
                versionId = Number(created.id);
            }
            const file = modelVersionThumb && modelVersionThumb.files && modelVersionThumb.files[0];
            if (file) {
                const form = new FormData();
                form.append("file", file);
                const imageResponse = await fetch(
                    "/api/models/" + activeModel.id + "/versions/" + versionId + "/image",
                    { method: "POST", body: form }
                );
                if (!imageResponse.ok) {
                    showErrorToast(
                        await errorMessage(imageResponse, "Version saved, but image upload failed."),
                        { title: "Image" }
                    );
                }
            }
            closeModelVersionDialog();
            showInfoToast(modelEditVersionId ? "Version saved." : "Version added.", { title: "Saved", success: true });
            selectedModelVersionId = versionId;
            await refreshModels({ keepOpen: true, keepId: activeModel.id, quiet: true });
            const reload = await fetch("/api/models/" + activeModel.id);
            if (reload.ok) {
                activeModel = normalizeModelDetail(await reload.json());
                presentModelMedia(activeModel);
                fillModelPayload(activeModel);
                renderSidebarVersions(activeModel);
                applyBlur();
            }
        } catch (error) {
            showErrorToast("Could not save version.", { title: "Version" });
        }
    }

    function confirmDeleteModelVersion(model, version) {
        if (isCivitAiLockedModel(model)) {
            showInfoToast("CivitAI imports lock version deletes.", { title: "Versions" });
            return;
        }
        showConfirm(
            "model-version",
            "Delete this version?",
            (version.name || "Version") + " will be removed from " + (model.name || "this model") + ".",
            "Delete"
        );
        window.__pendingModelVersionDelete = { modelId: model.id, versionId: version.id };
    }

    async function runDeleteModelVersion() {
        const pending = window.__pendingModelVersionDelete;
        window.__pendingModelVersionDelete = null;
        if (!pending) {
            return;
        }
        try {
            const response = await fetch(
                "/api/models/" + pending.modelId + "/versions/" + pending.versionId,
                { method: "DELETE" }
            );
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not delete version."), { title: "Delete failed" });
                return;
            }
            showInfoToast("Version deleted.", { title: "Deleted", success: true });
            if (selectedModelVersionId === pending.versionId) {
                selectedModelVersionId = null;
            }
            await refreshModels({ keepOpen: true, keepId: pending.modelId, quiet: true });
            const reload = await fetch("/api/models/" + pending.modelId);
            if (reload.ok) {
                activeModel = normalizeModelDetail(await reload.json());
                presentModelMedia(activeModel);
                fillModelPayload(activeModel);
                renderSidebarVersions(activeModel);
                applyBlur();
            }
        } catch (error) {
            showErrorToast("Could not delete version.", { title: "Delete failed" });
        }
    }

    function confirmDeleteActiveModel() {
        if (!activeModel) {
            return;
        }
        showConfirm(
            "model",
            "Delete this model?",
            (activeModel.name || "Model") + " and all of its versions will be removed.",
            "Delete"
        );
    }

    async function runDeleteActiveModel() {
        if (!activeModel) {
            return;
        }
        const id = activeModel.id;
        try {
            const response = await fetch("/api/models/" + id, { method: "DELETE" });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not delete model."), { title: "Delete failed" });
                return;
            }
            closeSidebar();
            showInfoToast("Model deleted.", { title: "Deleted", success: true });
            await refreshModels({ quiet: true });
        } catch (error) {
            showErrorToast("Could not delete model.", { title: "Delete failed" });
        }
    }

    function setCivitAiStatusText(text) {
        if (civitaiStatus) {
            civitaiStatus.textContent = text || "";
        }
    }

    async function refreshCivitAiSettings() {
        setCivitAiStatusText("Checking…");
        try {
            const response = await fetch("/api/settings/civitai");
            if (!response.ok) {
                setCivitAiStatusText("Could not load settings.");
                return;
            }
            const data = await response.json();
            if (civitaiKeyInput) {
                civitaiKeyInput.value = "";
                civitaiKeyInput.placeholder = data.maskedKey
                    ? data.maskedKey
                    : "CivitAI API key";
            }
            setCivitAiStatusText(data.configured
                ? ("Key stored · " + (data.maskedKey || "****"))
                : "No key stored.");
        } catch (error) {
            setCivitAiStatusText("Could not load settings.");
        }
    }

    async function saveCivitAiKey() {
        const key = civitaiKeyInput ? civitaiKeyInput.value.trim() : "";
        if (!key) {
            showErrorToast("Paste a CivitAI API key to save.", { title: "CivitAI" });
            return;
        }
        try {
            const response = await fetch("/api/settings/civitai", {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ apiKey: key })
            });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not save key."), { title: "CivitAI" });
                return;
            }
            showInfoToast("CivitAI key saved.", { title: "Saved", success: true });
            await refreshCivitAiSettings();
        } catch (error) {
            showErrorToast("Could not save key.", { title: "CivitAI" });
        }
    }

    async function clearCivitAiKey() {
        try {
            const response = await fetch("/api/settings/civitai", { method: "DELETE" });
            if (!response.ok) {
                showErrorToast(await errorMessage(response, "Could not clear key."), { title: "CivitAI" });
                return;
            }
            showInfoToast("CivitAI key cleared.", { title: "Cleared", success: true });
            await refreshCivitAiSettings();
        } catch (error) {
            showErrorToast("Could not clear key.", { title: "CivitAI" });
        }
    }

    async function uploadFromCivitAiUrl() {
        if (civitAiFetchBusy) {
            return;
        }
        const url = modelsCivitaiUrl ? modelsCivitaiUrl.value.trim() : "";
        if (!url) {
            showErrorToast("Paste a CivitAI model or version URL.", { title: "CivitAI" });
            return;
        }
        civitAiFetchBusy = true;
        if (modelsCivitaiUpload) {
            modelsCivitaiUpload.disabled = true;
        }
        if (modelsCivitaiUrl) {
            modelsCivitaiUrl.disabled = true;
        }
        showBatchToast({
            kind: "civitai-fetch",
            title: "Fetching from CivitAI",
            detail: "Importing model and versions…",
            indeterminate: true
        });
        try {
            const response = await fetch("/api/models/from-civitai", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ url: url })
            });
            if (!response.ok) {
                const message = await errorMessage(response, "Could not import from CivitAI.");
                settleBatchToast({
                    kind: "civitai-fetch",
                    state: "error",
                    title: response.status === 409 ? "Duplicate" : "CivitAI",
                    detail: message,
                    ratio: 0
                });
                return;
            }
            const created = normalizeModelDetail(await response.json());
            settleBatchToast({
                kind: "civitai-fetch",
                state: "success",
                title: "Imported",
                detail: (created.name || "Model") + " added with "
                    + ((created.versions && created.versions.length) || 0)
                    + " version(s).",
                ratio: 1,
                pctText: "100%"
            });
            if (modelsCivitaiUrl) {
                modelsCivitaiUrl.value = "";
            }
            closeModelCreate();
            modelPage = 1;
            await refreshModels({ keepId: created.id, quiet: true });
        } catch (error) {
            settleBatchToast({
                kind: "civitai-fetch",
                state: "error",
                title: "CivitAI",
                detail: "Could not import from CivitAI.",
                ratio: 0
            });
        } finally {
            civitAiFetchBusy = false;
            if (modelsCivitaiUpload) {
                modelsCivitaiUpload.disabled = false;
            }
            if (modelsCivitaiUrl) {
                modelsCivitaiUrl.disabled = false;
            }
        }
    }

    if (modeModels) {
        modeModels.addEventListener("click", () => setDashboardMode("models", { manual: true }));
    }
    if (modelsCivitaiUpload) {
        modelsCivitaiUpload.addEventListener("click", () => uploadFromCivitAiUrl());
    }
    if (modelsCivitaiUrl) {
        modelsCivitaiUrl.addEventListener("keydown", (event) => {
            if (event.key === "Enter") {
                event.preventDefault();
                void uploadFromCivitAiUrl();
            }
        });
    }
    if (modelCreateCancel) {
        modelCreateCancel.addEventListener("click", () => closeModelCreate());
    }
    if (modelCreateForm) {
        modelCreateForm.addEventListener("submit", (event) => submitModelCreate(event));
    }
    bindOverlayBackdropClose(modelCreateDialog, closeModelCreate);
    if (modelVersionCancel) {
        modelVersionCancel.addEventListener("click", () => closeModelVersionDialog());
    }
    if (modelVersionForm) {
        modelVersionForm.addEventListener("submit", (event) => submitModelVersion(event));
    }
    bindOverlayBackdropClose(modelVersionDialog, closeModelVersionDialog);
    if (modelVersionAdd) {
        modelVersionAdd.addEventListener("click", () => {
            if (activeModel) {
                void openModelVersionDialog(activeModel, null);
            }
        });
    }
    if (modelEditForm) {
        modelEditForm.addEventListener("submit", (event) => saveModelEdit(event));
    }
    if (civitaiSave) {
        civitaiSave.addEventListener("click", () => saveCivitAiKey());
    }
    if (civitaiClear) {
        civitaiClear.addEventListener("click", () => clearCivitAiKey());
    }
    if (civitaiKeyInput) {
        civitaiKeyInput.addEventListener("keydown", (event) => {
            if (event.key === "Enter") {
                event.preventDefault();
                void saveCivitAiKey();
            }
        });
    }

    // Expose helpers used by patched core handlers below.
    window.__scribeModels = {
        isActive: isModelsDashboardActive,
        refresh: refreshModels,
        resetPage: function () { modelPage = 1; },
        open: openModel,
        openCreate: openModelCreate,
        enterEdit: enterModelEdit,
        exitEdit: exitModelEdit,
        confirmDelete: confirmDeleteActiveModel,
        runDelete: runDeleteActiveModel,
        runDeleteVersion: runDeleteModelVersion,
        refreshSettings: refreshCivitAiSettings,
        get active() { return activeModel; },
        set active(value) { activeModel = value; },
        syncChrome: syncModelSidebarChrome
    };

})();
