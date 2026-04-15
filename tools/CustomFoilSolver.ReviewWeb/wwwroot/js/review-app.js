const MESH_ONLY = "__mesh_only__";
const STEPS = ["profile", "mesh", "flow", "results"];

const MESH_CONTROL_DEFS = [
    { id: "upstreamExtent", label: "Upstream Extent", value: 0.5, min: 0.1, max: 10.0, step: 0.1, hint: "Distance from the airfoil leading edge to the inlet boundary, in chord lengths. Lower values reduce the domain size quickly; raise it if inlet blockage becomes a concern." },
    { id: "downstreamExtent", label: "Downstream Extent", value: 3.0, min: 1.0, max: 20.0, step: 0.1, hint: "Distance from the trailing edge to the outlet boundary, in chord lengths. This controls how much wake can develop before leaving the domain." },
    { id: "lateralExtent", label: "Lateral Extent", value: 2.5, min: 0.5, max: 12.0, step: 0.1, hint: "Half-height of the outer box around the profile, in chord lengths. Increase it to reduce top and bottom boundary interference." },
    { id: "farfieldRadius", label: "Farfield Radius", value: 6.0, min: 2.0, max: 30.0, step: 0.1, hint: "Reference farfield radius used by the solver-side recipe. This acts like a global size guard for the domain around the section." },
    { id: "surfacePoints", label: "Surface Points", value: 300, min: 24, max: 600, step: 1, integer: true, hint: "Target number of surface points per body. More points improve curvature capture and local clipping accuracy, but also increase total cell count." },
    { id: "cellsPerChord", label: "Cells Per Chord", value: 20, min: 10, max: 1000, step: 1, integer: true, hint: "Approximate background cells across one chord. The actual spacing is chord/(N+0.5) so the main vertical grid lines do not hit the leading and trailing edges directly." },
    { id: "maximumLocalRefinementDepth", label: "Max Refinement Depth", value: 5, min: 1, max: 10, step: 1, integer: true, hint: "Maximum number of local split levels allowed in the adaptive Cartesian tree. Higher values allow finer cut cells and wake bands." },
    { id: "boundaryBand1Distance", label: "Boundary Band 1 Distance", value: 0.015, min: 0.001, max: 0.2, step: 0.001, hint: "Thickness of the finest near-body refinement band, in chord lengths. This is the tightest mesh region hugging the body." },
    { id: "boundaryBand1Level", label: "Boundary Band 1 Level", value: 5, min: 1, max: 10, step: 1, integer: true, hint: "Refinement level of the first body band. Larger numbers make cells smaller closer to the body." },
    { id: "boundaryBand2Distance", label: "Boundary Band 2 Distance", value: 0.05, min: 0.002, max: 0.5, step: 0.002, hint: "Thickness of the second body refinement band, in chord lengths. This bridges the very fine near-wall region into the outer mesh." },
    { id: "boundaryBand2Level", label: "Boundary Band 2 Level", value: 4, min: 1, max: 10, step: 1, integer: true, hint: "Refinement level of the second body band." },
    { id: "boundaryBand3Distance", label: "Boundary Band 3 Distance", value: 0.12, min: 0.01, max: 1.0, step: 0.01, hint: "Thickness of the third body refinement band, in chord lengths. This controls how gently the near-body mesh transitions into the background mesh." },
    { id: "boundaryBand3Level", label: "Boundary Band 3 Level", value: 3, min: 1, max: 10, step: 1, integer: true, hint: "Refinement level of the third body band." },
    { id: "bodyIntersectRatio", label: "Body-Cut Ratio", value: 1.25, min: 0.5, max: 4.0, step: 0.05, hint: "Maximum allowed size ratio for cells intersecting the body. Lower values force tighter cut cells around the geometry." },
    { id: "leadingEdgeRadius", label: "Leading-Edge Radius", value: 0.055, min: 0.001, max: 0.5, step: 0.001, hint: "Radius of the dedicated leading-edge refinement zone, in chord lengths. Increase it for thicker or more curved noses." },
    { id: "trailingEdgeRadius", label: "Trailing-Edge Radius", value: 0.03, min: 0.001, max: 0.5, step: 0.001, hint: "Radius of the dedicated trailing-edge refinement zone, in chord lengths. Increase it if the trailing edge needs tighter capture." },
    { id: "wakeLength", label: "Wake Length", value: 4.5, min: 0.5, max: 30.0, step: 0.1, hint: "Length of the explicit wake refinement corridor, in chord lengths. Longer wakes preserve downstream gradients farther behind the airfoil." },
    { id: "wakeHalfWidth", label: "Wake Half-Width", value: 0.12, min: 0.01, max: 2.0, step: 0.01, hint: "Half-width of the wake corridor near its origin, in chord lengths. Wider corridors preserve more of the wake spread." },
    { id: "wakeSpreadAngle", label: "Wake Spread Angle", value: 6.0, min: 0.0, max: 30.0, step: 0.5, hint: "Angular widening of the wake corridor as it travels downstream. Higher values allow the wake strip to fan out faster." },
    { id: "wakeBand1Distance", label: "Wake Band 1 Distance", value: 1.3, min: 0.05, max: 10.0, step: 0.05, hint: "Length of the finest wake band measured downstream from the wake origin." },
    { id: "wakeBand1Level", label: "Wake Band 1 Level", value: 4, min: 1, max: 10, step: 1, integer: true, hint: "Refinement level in the first wake band." },
    { id: "wakeBand2Distance", label: "Wake Band 2 Distance", value: 2.0, min: 0.1, max: 15.0, step: 0.1, hint: "Length of the second wake band." },
    { id: "wakeBand2Level", label: "Wake Band 2 Level", value: 3, min: 1, max: 10, step: 1, integer: true, hint: "Refinement level in the second wake band." },
    { id: "wakeBand3Distance", label: "Wake Band 3 Distance", value: 4.5, min: 0.2, max: 30.0, step: 0.1, hint: "Length of the third wake band." },
    { id: "wakeBand3Level", label: "Wake Band 3 Level", value: 2, min: 1, max: 10, step: 1, integer: true, hint: "Refinement level in the third wake band." },
];

const FLOW_CONTROL_DEFS = [
    { id: "speed", label: "Speed (m/s)", value: 35, min: 0.1, max: 400, step: 0.1, hint: "Freestream magnitude used for Reynolds and Mach estimates and for the CFD solve." },
    { id: "staticPressure", label: "Static Pressure (Pa)", value: 101325, min: 1000, max: 300000, step: 100, hint: "Ambient static pressure. Use this directly if you already know the working pressure." },
    { id: "altitude", label: "Altitude Above MSL (m)", value: 0, min: 0, max: 20000, step: 10, hint: "Alternative way to define pressure for gas cases using a standard-atmosphere estimate." },
    { id: "staticTemperature", label: "Static Temperature (C)", value: 15, min: -80, max: 400, step: 1, hint: "Ambient temperature used to estimate density, viscosity, and sound speed." },
    { id: "alpha", label: "AoA Start (deg)", value: 4.06, min: -30, max: 30, step: 0.1, hint: "Starting angle of attack for the solve or sweep." },
    { id: "alphaEnd", label: "AoA End (deg)", value: 4.06, min: -30, max: 30, step: 0.1, hint: "Ending angle of attack for the solve or sweep." },
    { id: "alphaStepCount", label: "AoA Step Count", value: 1, min: 1, max: 181, step: 1, integer: true, hint: "Number of points to solve between start and end angle, inclusive." },
];

const RESULT_CONTROL_DEFS = [
    { id: "iterationCap", label: "Solver Iterations", value: 96, min: 1, max: 1000, step: 1, integer: true, hint: "Maximum turbulent-solver iterations allowed for a single run. More iterations give the solver more time to settle, but increase runtime." },
];

const AUTO_NAME_BY_SOURCE = {
    library: "Library Profile",
    text: "Custom Profile",
    formula: "Formula Profile",
};

const state = {
    activeStep: "profile",
    catalog: null,
    bundle: null,
    bundleItems: [],
    bundleSummaryCache: new Map(),
    profilePreview: null,
    profilePreviewError: "",
    localFormulaDiagnostics: [],
    profilePreviewRequestId: 0,
    previewTimer: 0,
    displayNameTouched: false,
    jobId: "",
    librarySearchText: "",
    libraryThumbnailCache: new Map(),
    libraryThumbnailRequests: new Set(),
    libraryDropdownOpen: false,
};

const elements = {};
let renderer;

boot().catch(error => {
    console.error(error);
    const status = document.getElementById("generateStatus");
    if (status) {
        status.textContent = error?.message ?? String(error);
    }
});

async function boot() {
    installLayout();
    captureElements();
    renderer = createRenderer(elements.canvas, elements.empty, elements.colorbar);
    bindStaticEvents();
    await loadCatalog();
    populateCatalog();
    await refreshProfilePreview();
    await refreshBundles();
    applyStep("profile");
}

function installLayout() {
    const profileDrawer = document.getElementById("profileDrawer");
    const meshDrawer = document.getElementById("meshDrawer");
    const flowDrawer = document.getElementById("flowDrawer");
    const resultsDrawer = document.getElementById("resultsDrawer");

    profileDrawer.innerHTML = `
        <div class="panel-header">
            <div>
                <h2>Profile</h2>
                <p class="panel-subtitle">Pick a library section, paste point data, or define the profile from formulas. The profile preview updates automatically.</p>
            </div>
            <span class="status-chip">Step 1</span>
        </div>

        <div class="form-section">
            <h3>Source</h3>
            <label>
                Source
                <select id="profileSourceKindInput">
                    <option value="library">Library</option>
                    <option value="text">Paste Point Data</option>
                    <option value="formula">Formula</option>
                </select>
            </label>
            <div id="profileLibrarySection">
                <input id="caseIdInput" type="hidden" value="" />
                <div class="library-combobox">
                    <label>
                        Library Profile
                        <div class="combobox-shell">
                            <button id="libraryComboboxButton" class="combobox-button" type="button" aria-haspopup="listbox" aria-expanded="false">
                                <span id="libraryComboboxValue" class="combobox-value">Select a profile</span>
                                <span class="combobox-arrow" aria-hidden="true"></span>
                            </button>
                            <div id="libraryComboboxMenu" class="combobox-menu hidden">
                                <input id="libraryProfileSearchInput" class="combobox-search" type="text" value="" spellcheck="false" placeholder="Search the Selig database..." autocomplete="off" />
                                <div id="libraryPickerResults" class="combobox-results" role="listbox"></div>
                            </div>
                        </div>
                    </label>
                </div>
            </div>
            <div id="profileTextSection" class="hidden">
                <label>
                    Point Data
                    <textarea id="geometryTextInput" rows="12" spellcheck="false" placeholder="Paste Selig or compatible point data here."></textarea>
                </label>
            </div>
            <div id="profileFormulaSection" class="hidden">
                <label>
                    Formula Mode
                    <select id="formulaModeInput">
                        <option value="upper-lower">y_upper(x) / y_lower(x)</option>
                        <option value="camber-thickness">mid_camber(x) / thickness(x)</option>
                    </select>
                </label>
                <div id="formulaUpperLowerGroup" class="formula-grid">
                    ${textField("y_upper(x)", "upperFormulaInput", "0.06*Math.sqrt(Math.max(x,0))*(1-x)")}
                    ${textField("y_lower(x)", "lowerFormulaInput", "-0.06*Math.sqrt(Math.max(x,0))*(1-x)")}
                </div>
                <div id="formulaCamberGroup" class="formula-grid hidden">
                    ${textField("mid_camber(x)", "midCamberFormulaInput", "0")}
                    ${textField("thickness(x)", "thicknessFormulaInput", "0.12*(0.2969*Math.sqrt(Math.max(x,0))-0.126*x-0.3516*x*x+0.2843*x*x*x-0.1015*x*x*x*x)")}
                </div>
                ${doubleTrackInput({ id: "formulaResolution", label: "Formula Samples", value: 121, min: 41, max: 401, step: 2, integer: true, hint: "Number of cosine-spaced samples used to convert the formula into a profile loop." })}
            </div>
        </div>

        <div class="form-section">
            <h3>Identity And Scale</h3>
            ${textField("Display Name", "geometryDisplayNameInput", "NACA 0012")}
            ${textField("Element Id", "geometryElementIdInput", "main")}
            ${doubleTrackInput({ id: "physicalChordMillimeters", label: "Chord Length (mm)", value: 1000, min: 10, max: 10000, step: 10, hint: "Real physical chord used for Reynolds-number and dimensional force calculations." })}
        </div>

        <div class="form-section">
            <h3>Profile Preview Diagnostics</h3>
            <div id="profilePreviewMeta" class="derived-grid"></div>
            <div id="profilePreviewDiagnostics" class="warnings"></div>
        </div>
    `;

    meshDrawer.innerHTML = `
        <div class="panel-header">
            <div>
                <h2>Mesh</h2>
                <p class="panel-subtitle">Tune the domain, the body refinement bands, and the wake corridor. The right-hand canvas shows the current mesh.</p>
            </div>
            <span class="status-chip">Step 2</span>
        </div>
        <div class="form-section">
            <h3>Domain</h3>
            <div class="double-track-grid">
                ${MESH_CONTROL_DEFS.slice(0, 7).map(doubleTrackInput).join("")}
            </div>
        </div>
        <div class="form-section">
            <h3>Boundary Refinement</h3>
            <div class="double-track-grid">
                ${MESH_CONTROL_DEFS.slice(7, 16).map(doubleTrackInput).join("")}
            </div>
        </div>
        <div class="form-section">
            <h3>Wake Refinement</h3>
            <div class="double-track-grid">
                ${doubleTrackInput({ id: "meshAlpha", label: "AoA Start (deg)", value: 4.06, min: -30, max: 30, step: 0.1, hint: "Start angle of attack for the wake orientation preview and the solve or sweep." })}
                ${doubleTrackInput({ id: "meshAlphaEnd", label: "AoA End (deg)", value: 4.06, min: -30, max: 30, step: 0.1, hint: "End angle of attack for the wake orientation preview and the solve or sweep." })}
                ${MESH_CONTROL_DEFS.slice(16).map(doubleTrackInput).join("")}
            </div>
        </div>
    `;

    flowDrawer.innerHTML = `
        <div class="panel-header">
            <div>
                <h2>Flow</h2>
                <p class="panel-subtitle">Select the working medium and operating point. The canvas keeps the mesh visible and shows the current AoA direction range.</p>
            </div>
            <span class="status-chip">Step 3</span>
        </div>
        <div class="form-section">
            <h3>Medium</h3>
            ${textField("Quick Search", "mediumSearchInput", "")}
            <label>
                Medium
                <select id="mediumKindInput" size="8"></select>
            </label>
        </div>
        <div class="form-section">
            <h3>Operating Point</h3>
            <div class="double-track-grid">
                ${FLOW_CONTROL_DEFS.slice(0, 1).map(doubleTrackInput).join("")}
                ${FLOW_CONTROL_DEFS.slice(3).map(doubleTrackInput).join("")}
            </div>
            <label>
                Pressure Definition
                <select id="pressureInputKindInput">
                    <option value="static-pressure">Static Pressure</option>
                    <option value="altitude">Altitude Above MSL</option>
                </select>
            </label>
            <div id="pressureStaticGroup">
                ${doubleTrackInput(FLOW_CONTROL_DEFS[1])}
            </div>
            <div id="pressureAltitudeGroup" class="hidden">
                ${doubleTrackInput(FLOW_CONTROL_DEFS[2])}
            </div>
        </div>
        <div class="form-section">
            <h3>Derived State</h3>
            <div id="operatingSummary" class="derived-grid"></div>
        </div>
    `;

    resultsDrawer.innerHTML = `
        <div class="panel-header">
            <div>
                <h2>Results</h2>
                <p class="panel-subtitle">Choose the turbulence model, launch the solve, inspect scalar fields, and save the current solution bundle.</p>
            </div>
            <span class="status-chip">Step 4</span>
        </div>
        <div class="form-section">
            <h3>Solver</h3>
            <label>
                Solver Model
                <select id="solverModelKindInput"></select>
            </label>
            <div class="double-track-grid">
                ${RESULT_CONTROL_DEFS.map(doubleTrackInput).join("")}
            </div>
        </div>
        <div class="form-section">
            <h3>Load Existing Bundle</h3>
            <label>
                Available Bundles
                <select id="bundleSelect"></select>
            </label>
            <div class="action-row compact-action-row">
                <button id="loadBundleButton" type="button">Load Selected Bundle</button>
            </div>
            <label>
                Local Review Bundle
                <input id="localFileInput" type="file" accept=".json,application/json" />
            </label>
        </div>
        <div class="form-section">
            <h3>Field Display</h3>
            <label>
                Scalar Field
                <select id="fieldSelect"></select>
            </label>
            <label>
                Surface Series
                <select id="surfaceSelect"></select>
            </label>
            <label>
                Surface Quantity
                <select id="surfaceQuantitySelect">
                    <option value="cp">Cp</option>
                    <option value="wall-shear">Wall Shear</option>
                </select>
            </label>
            <label>
                Range Mode
                <select id="rangeModeSelect">
                    <option value="full">Full Range</option>
                    <option value="percentile">2-98 Percentile</option>
                </select>
            </label>
            <label class="checkbox">
                <input id="showMeshInput" type="checkbox" checked />
                Show mesh lines
            </label>
            <label class="checkbox">
                <input id="showWallsInput" type="checkbox" checked />
                Show wall lines
            </label>
            ${doubleTrackInput({ id: "cellOpacity", label: "Cell Opacity", value: 0.95, min: 0.1, max: 1.0, step: 0.05, hint: "Opacity of the filled scalar field." })}
            ${doubleTrackInput({ id: "meshOpacity", label: "Mesh Opacity", value: 0.25, min: 0.05, max: 1.0, step: 0.05, hint: "Opacity of interior and boundary mesh lines." })}
        </div>
        <div class="form-section">
            <h3>Run Summary</h3>
            <div id="runSummaryGrid" class="summary-grid"></div>
        </div>
        <div class="form-section">
            <h3>Reference Point</h3>
            <div id="referencePointGrid" class="derived-grid"></div>
        </div>
        <div class="form-section">
            <h3>Metadata</h3>
            <dl id="metadataList"></dl>
        </div>
        <div class="form-section">
            <h3>Warnings</h3>
            <div id="warningList" class="warnings"></div>
        </div>
    `;
}

function captureElements() {
    elements.status = document.getElementById("generateStatus");
    elements.toolbarActions = document.getElementById("toolbarActions");
    elements.tabs = Array.from(document.querySelectorAll(".toolbar-tab"));
    elements.profileDrawer = document.getElementById("profileDrawer");
    elements.meshDrawer = document.getElementById("meshDrawer");
    elements.flowDrawer = document.getElementById("flowDrawer");
    elements.resultsDrawer = document.getElementById("resultsDrawer");
    elements.previewPanel = document.getElementById("previewModePanel");
    elements.previewStats = document.getElementById("previewStatsList");
    elements.charts = document.getElementById("solverCharts");
    elements.canvas = document.getElementById("reviewCanvas");
    elements.empty = document.getElementById("canvasEmptyState");
    elements.colorbar = document.getElementById("colorbar");
    elements.configFile = document.getElementById("configFileInput");
    elements.residualChart = document.getElementById("residualChart");
    elements.forceChart = document.getElementById("forceChart");
    elements.surfaceChart = document.getElementById("surfaceChart");
    elements.polarChart = document.getElementById("polarChart");
}

function bindStaticEvents() {
    elements.tabs.forEach(tab => {
        tab.addEventListener("click", () => applyStep(tab.dataset.step));
    });

    document.addEventListener("input", event => {
        const target = event.target;
        if (!(target instanceof HTMLElement)) {
            return;
        }

        syncLinkedAoaInputs(target);
        syncDoubleTrackPair(target);

        if (target.id === "geometryDisplayNameInput") {
            state.displayNameTouched = true;
        }

        if (isProfilePreviewInput(target.id)) {
            if (target.id !== "geometryDisplayNameInput") {
                maybeAutofillDisplayName();
            }

            scheduleProfilePreview();
        }

        if (isFlowInput(target.id) || target.id === "physicalChordMillimetersInput") {
            updateDerivedOperatingSummary();
        }

        if (isMeshControlInput(target.id) || (isFlowInput(target.id) && target.id !== "mediumSearchInput")) {
            repaintCanvas();
        }

        if (target.id === "libraryProfileSearchInput") {
            renderLibraryPicker();
        }

        if (isDomainControlInput(target.id)) {
            renderer.fitDomainPreview(computeDomainPreviewBounds());
        }

        if (target.id === "mediumSearchInput") {
            populateMediumOptions();
        }

        if (target.id === "fieldSelect"
            || target.id === "rangeModeSelect"
            || target.id === "showMeshInput"
            || target.id === "showWallsInput"
            || target.id === "cellOpacityInput"
            || target.id === "meshOpacityInput") {
            repaintCanvas();
        }

        if (target.id === "surfaceSelect" || target.id === "surfaceQuantitySelect") {
            renderSurfaceChart();
        }
    });

    document.addEventListener("change", event => {
        const target = event.target;
        if (!(target instanceof HTMLElement)) {
            return;
        }

        syncLinkedAoaInputs(target);

        if (target.id === "profileSourceKindInput"
            || target.id === "formulaModeInput"
            || target.id === "pressureInputKindInput") {
            updateConditionalSections();
            repaintCanvas();
        }

        if (target.id === "caseIdInput") {
            state.displayNameTouched = false;
            maybeAutofillDisplayName();
            scheduleProfilePreview();
        }
    });

    byId("libraryComboboxButton").addEventListener("click", event => {
        event.preventDefault();
        state.libraryDropdownOpen = !state.libraryDropdownOpen;
        updateLibraryDropdown();
        if (state.libraryDropdownOpen) {
            byId("libraryProfileSearchInput").focus();
            byId("libraryProfileSearchInput").select();
        }
    });

    document.addEventListener("click", event => {
        const target = event.target;
        if (!(target instanceof Node)) {
            return;
        }

        const combobox = byId("profileLibrarySection");
        if (!combobox?.contains(target) && state.libraryDropdownOpen) {
            state.libraryDropdownOpen = false;
            updateLibraryDropdown();
        }
    });

    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && state.libraryDropdownOpen) {
            state.libraryDropdownOpen = false;
            updateLibraryDropdown();
            byId("libraryComboboxButton").focus();
        }
    });

    const localFileInput = byId("localFileInput");
    localFileInput.addEventListener("change", async event => {
        const file = event.target.files?.[0];
        if (!file) {
            return;
        }

        await withUiErrorHandling(async () => {
            const text = await file.text();
            loadLocalBundle(JSON.parse(text));
            applyStep("results");
        });
    });

    byId("loadBundleButton").addEventListener("click", () => withUiErrorHandling(async () => {
        const path = byId("bundleSelect").value;
        if (!path) {
            return;
        }

        await loadBundle(path);
        applyStep("results");
    }));

    elements.configFile.addEventListener("change", async event => {
        const file = event.target.files?.[0];
        if (!file) {
            return;
        }

        await withUiErrorHandling(async () => {
            const text = await file.text();
            applyWorkflowConfig(JSON.parse(text));
            state.displayNameTouched = false;
            maybeAutofillDisplayName();
            await refreshProfilePreview();
            await refreshBundles();
        });
    });
}

async function loadCatalog() {
    state.catalog = await requestJson("/api/review-catalog");
}

function populateCatalog() {
    initializeLibraryPicker();
    populateMediumOptions();
    populateSelect(byId("solverModelKindInput"), state.catalog.solverModels, "id", item => item.displayName);
    maybeAutofillDisplayName();
    updateConditionalSections();
    updateDerivedOperatingSummary();
    populateFieldSelectors();
    renderToolbar();
}

function initializeLibraryPicker() {
    const libraryProfiles = state.catalog?.libraryProfiles ?? [];
    const preferredId = libraryProfiles.some(item => item.caseId === "selig-clarky")
        ? "selig-clarky"
        : (libraryProfiles[0]?.caseId ?? "");
    const currentId = byId("caseIdInput").value || preferredId;
    byId("caseIdInput").value = currentId;
    byId("libraryProfileSearchInput").value = "";
    state.librarySearchText = "";
    state.libraryDropdownOpen = false;
    renderLibraryPicker();
}

function populateSelect(select, items, valueKey, labelSelector) {
    select.innerHTML = "";
    items.forEach(item => {
        const option = document.createElement("option");
        option.value = item[valueKey];
        option.textContent = labelSelector(item);
        select.appendChild(option);
    });
}

function renderLibraryPicker() {
    const libraryProfiles = state.catalog?.libraryProfiles ?? [];
    const selectedId = byId("caseIdInput").value;
    const selectedProfile = libraryProfiles.find(item => item.caseId === selectedId) ?? null;
    const normalizedSearch = normalizeToken(byId("libraryProfileSearchInput").value);
    const matchedProfiles = libraryProfiles.filter(item => {
        if (!normalizedSearch) {
            return true;
        }

        return `${item.caseId} ${item.displayName} ${item.fileName}`
            .toLowerCase()
            .includes(normalizedSearch);
    });
    const visibleProfiles = matchedProfiles.slice(0, 48);
    const valueHost = byId("libraryComboboxValue");
    valueHost.innerHTML = selectedProfile
        ? `
            <span class="combobox-selection">
                <img class="combobox-selection-icon" data-library-icon-for="${selectedProfile.caseId}" alt="" src="${libraryThumbnailFor(selectedProfile.caseId)}" />
                <span class="combobox-selection-text">${escapeHtml(selectedProfile.displayName)}</span>
            </span>
        `
        : `<span class="combobox-selection-text">Select a profile</span>`;

    const host = byId("libraryPickerResults");
    host.innerHTML = visibleProfiles.length
        ? visibleProfiles.map(profile => `
            <button type="button" role="option" aria-selected="${profile.caseId === selectedId ? "true" : "false"}" class="combobox-option${profile.caseId === selectedId ? " selected" : ""}" data-library-profile-id="${profile.caseId}">
                <img class="combobox-option-icon" data-library-icon-for="${profile.caseId}" alt="" src="${libraryThumbnailFor(profile.caseId)}" />
                <span class="combobox-option-label">${escapeHtml(profile.displayName)}</span>
            </button>
        `).join("")
        : `<div class="combobox-empty">No Selig profiles matched that search.</div>`;

    host.querySelectorAll("[data-library-profile-id]").forEach(button => {
        button.addEventListener("click", () => selectLibraryProfile(button.dataset.libraryProfileId));
    });

    if (selectedProfile) {
        ensureLibraryThumbnailLoaded(selectedProfile.caseId);
    }
    visibleProfiles.forEach(profile => ensureLibraryThumbnailLoaded(profile.caseId));
    updateLibraryDropdown();
}

function selectLibraryProfile(caseId) {
    if (!caseId) {
        return;
    }

    byId("caseIdInput").value = caseId;
    state.displayNameTouched = false;
    maybeAutofillDisplayName();
    state.libraryDropdownOpen = false;
    renderLibraryPicker();
    scheduleProfilePreview();
}

function updateLibraryDropdown() {
    const button = byId("libraryComboboxButton");
    const menu = byId("libraryComboboxMenu");
    button.setAttribute("aria-expanded", state.libraryDropdownOpen ? "true" : "false");
    button.classList.toggle("open", state.libraryDropdownOpen);
    menu.classList.toggle("hidden", !state.libraryDropdownOpen);
}

function libraryThumbnailFor(caseId) {
    return state.libraryThumbnailCache.get(caseId)
        ?? "data:image/svg+xml;utf8,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 92 30'%3E%3Crect x='0.5' y='0.5' width='91' height='29' rx='8' fill='%23fffdfa' stroke='%23d9cfbb'/%3E%3Cpath d='M 8 15 H 84' stroke='%23e4dbcb' stroke-width='1'/%3E%3C/svg%3E";
}

async function ensureLibraryThumbnailLoaded(caseId) {
    if (!caseId || state.libraryThumbnailCache.has(caseId) || state.libraryThumbnailRequests.has(caseId)) {
        return;
    }

    state.libraryThumbnailRequests.add(caseId);
    try {
        const response = await requestJson(`/api/review-airfoil-library/${encodeURIComponent(caseId)}/thumbnail`);
        if (response?.svgDataUrl) {
            state.libraryThumbnailCache.set(caseId, response.svgDataUrl);
            document.querySelectorAll(`[data-library-icon-for="${cssEscape(caseId)}"]`).forEach(node => {
                if (node instanceof HTMLImageElement) {
                    node.src = response.svgDataUrl;
                }
            });
        }
    } catch (error) {
        console.warn("Failed to load library thumbnail", caseId, error);
    } finally {
        state.libraryThumbnailRequests.delete(caseId);
    }
}

function populateMediumOptions() {
    const mediumSelect = byId("mediumKindInput");
    const search = normalizeToken(byId("mediumSearchInput").value);
    const items = (state.catalog?.mediums ?? []).filter(item => {
        if (!search) {
            return true;
        }

        return [item.id, item.displayName, item.description]
            .join(" ")
            .toLowerCase()
            .includes(search);
    });
    const previousValue = mediumSelect.value;
    populateSelect(mediumSelect, items, "id", item => item.displayName);
    if (items.some(item => item.id === previousValue)) {
        mediumSelect.value = previousValue;
    } else if (items.length > 0) {
        mediumSelect.value = items[0].id;
    }

    updateDerivedOperatingSummary();
}

async function refreshBundles() {
    state.bundleItems = await requestJson("/api/review-bundles");
    const select = byId("bundleSelect");
    select.innerHTML = "";
    state.bundleItems.forEach(item => {
        const option = document.createElement("option");
        option.value = item.relativePath;
        option.textContent = item.displayName;
        select.appendChild(option);
    });
}

async function loadBundle(path) {
    if (!path) {
        return;
    }

    const bundle = await requestJson(`/api/review-bundles/content?path=${encodeURIComponent(path)}`);
    bundle.__relativePath = path;
    state.bundle = bundle;
    populateFieldSelectors();
    renderBundleMetadata();
    renderResultsPanels();
    renderer.setBundle(bundle);
    repaintCanvas();
}

function loadLocalBundle(bundle) {
    bundle.__relativePath = "__local__";
    state.bundle = bundle;
    populateFieldSelectors();
    renderBundleMetadata();
    renderResultsPanels();
    renderer.setBundle(bundle);
    repaintCanvas();
}

function populateFieldSelectors() {
    const fieldSelect = byId("fieldSelect");
    const surfaceSelect = byId("surfaceSelect");
    const surfaceFields = state.bundle?.scalarFields ?? [];
    const surfaces = state.bundle?.surfaces ?? [];

    fieldSelect.innerHTML = `<option value="${MESH_ONLY}">Mesh Only</option>`;
    surfaceFields.forEach(field => {
        const option = document.createElement("option");
        option.value = field.id;
        option.textContent = field.displayName;
        fieldSelect.appendChild(option);
    });

    surfaceSelect.innerHTML = "";
    surfaces.forEach((surface, index) => {
        const option = document.createElement("option");
        option.value = `${index}`;
        option.textContent = surface.displayName;
        surfaceSelect.appendChild(option);
    });

    if (!state.bundle) {
        fieldSelect.value = MESH_ONLY;
        return;
    }

    const preferredField = state.bundle.metadata.modelKind === "MeshPreview"
        ? "refinement-level"
        : (surfaceFields.find(field => field.id === "pressure-coefficient")?.id ?? MESH_ONLY);
    if ([...fieldSelect.options].some(option => option.value === preferredField)) {
        fieldSelect.value = preferredField;
    } else {
        fieldSelect.value = MESH_ONLY;
    }
}

function renderBundleMetadata() {
    const metadataList = byId("metadataList");
    const warningList = byId("warningList");
    const runSummaryGrid = byId("runSummaryGrid");
    const referenceGrid = byId("referencePointGrid");

    if (!state.bundle) {
        metadataList.innerHTML = "";
        warningList.innerHTML = `<div class="warning-item">No bundle loaded yet.</div>`;
        runSummaryGrid.innerHTML = "";
        referenceGrid.innerHTML = `<div class="derived-label">Reference</div><div class="derived-value">No bundle loaded.</div>`;
        return;
    }

    const bundle = state.bundle;
    metadataList.innerHTML = [
        ["Case", bundle.metadata.caseId],
        ["Display", bundle.metadata.displayName],
        ["Status", bundle.metadata.status],
        ["Model", bundle.metadata.modelKind],
        ["AoA", `${formatNumber(bundle.metadata.angleOfAttackDegrees)} deg`],
        ["Cells", bundle.metadata.cellCount],
        ["Faces", bundle.metadata.faceCount],
        ["Iterations", bundle.metadata.completedIterations],
    ].map(([key, value]) => `<dt>${key}</dt><dd>${value}</dd>`).join("");

    warningList.innerHTML = (bundle.metadata.warnings?.length
        ? bundle.metadata.warnings
        : ["No warnings."])
        .map(warning => `<div class="warning-item">${warning}</div>`)
        .join("");

    const lift = bundle.runSummary?.lift;
    const drag = bundle.runSummary?.drag;
    const ld = Number.isFinite(lift) && Number.isFinite(drag) && Math.abs(drag) > 1.0e-12
        ? lift / drag
        : null;
    runSummaryGrid.innerHTML = [
        ["Status", bundle.metadata.status],
        ["Lift", formatNumber(bundle.runSummary?.lift)],
        ["Drag", formatNumber(bundle.runSummary?.drag)],
        ["Cx", formatNumber(bundle.runSummary?.cx)],
        ["Cy", formatNumber(bundle.runSummary?.cy)],
        ["L/D", formatNumber(ld)],
        ["Cells", bundle.metadata.cellCount],
        ["Faces", bundle.metadata.faceCount],
    ].map(([key, value]) => `<div class="summary-card"><label>${key}</label><strong>${value}</strong></div>`).join("");

    if (bundle.referencePoint) {
        referenceGrid.innerHTML = [
            ["Alpha", `${formatNumber(bundle.referencePoint.angleOfAttackDegrees)} deg`],
            ["Expected Status", bundle.referencePoint.expectedRuntimeStatus ?? "n/a"],
            ["Lift", formatNumber(bundle.referencePoint.lift)],
            ["Drag", formatNumber(bundle.referencePoint.drag)],
            ["Cx", formatNumber(bundle.referencePoint.cx)],
            ["Cy", formatNumber(bundle.referencePoint.cy)],
        ].map(([key, value]) => `<div class="derived-label">${key}</div><div class="derived-value">${value}</div>`).join("");
    } else {
        referenceGrid.innerHTML = `<div class="derived-label">Reference</div><div class="derived-value">No benchmark reference is attached to this bundle.</div>`;
    }
}

function renderResultsPanels() {
    const isPreview = state.bundle?.metadata?.modelKind === "MeshPreview";
    elements.previewPanel.classList.toggle("hidden", !isPreview || state.activeStep !== "results");
    elements.charts.classList.toggle("hidden", state.activeStep !== "results");

    if (isPreview && state.bundle) {
        elements.previewStats.innerHTML = `
            <dt>Cells</dt><dd>${state.bundle.metadata.cellCount}</dd>
            <dt>Faces</dt><dd>${state.bundle.metadata.faceCount}</dd>
            <dt>Warnings</dt><dd>${state.bundle.metadata.warnings?.length ?? 0}</dd>
        `;
    } else {
        elements.previewStats.innerHTML = "";
    }

    renderResidualChart();
    renderForceChart();
    renderSurfaceChart();
    renderPolarChart();
}

function applyStep(step) {
    state.activeStep = step;
    const stepPanels = {
        profile: elements.profileDrawer,
        mesh: elements.meshDrawer,
        flow: elements.flowDrawer,
        results: elements.resultsDrawer,
    };
    Object.entries(stepPanels).forEach(([panelStep, panel]) => {
        const active = panelStep === step;
        panel.classList.toggle("active", active);
        panel.classList.toggle("hidden", !active);
    });
    elements.tabs.forEach(tab => tab.classList.toggle("active", tab.dataset.step === step));
    renderToolbar();
    renderer.setStep(step);
    updateStatusForStep();
    repaintCanvas();
    renderResultsPanels();
}

function renderToolbar() {
    const actions = [];

    if (state.activeStep === "profile") {
        actions.push(toolbarButton("exportConfigToolbarButton", "Export JSON"));
        actions.push(toolbarButton("importConfigToolbarButton", "Import JSON"));
    }

    if (state.activeStep === "mesh") {
        actions.push(toolbarButton("buildMeshToolbarButton", "Build Mesh", "primary-button"));
        actions.push(toolbarButton("focusFoilToolbarButton", "Focus Profile"));
        actions.push(toolbarButton("showDomainToolbarButton", "Show Domain"));
        actions.push(toolbarButton("exportConfigToolbarButton", "Export JSON"));
        actions.push(toolbarButton("importConfigToolbarButton", "Import JSON"));
    }

    if (state.activeStep === "flow") {
        actions.push(toolbarButton("focusFoilToolbarButton", "Focus Mesh"));
        actions.push(toolbarButton("exportConfigToolbarButton", "Export JSON"));
        actions.push(toolbarButton("importConfigToolbarButton", "Import JSON"));
    }

    if (state.activeStep === "results") {
        actions.push(toolbarButton("solveToolbarButton", "Solve", "primary-button"));
        actions.push(toolbarButton("saveSolutionToolbarButton", "Save Solution"));
        actions.push(toolbarButton("refreshBundlesToolbarButton", "Refresh Bundles"));
        actions.push(toolbarButton("exportConfigToolbarButton", "Export JSON"));
        actions.push(toolbarButton("importConfigToolbarButton", "Import JSON"));
    }

    if (state.jobId) {
        actions.push(toolbarButton("cancelToolbarButton", "Stop", "secondary-button"));
    }

    elements.toolbarActions.innerHTML = actions.join("");

    bindToolbarButton("exportConfigToolbarButton", () => downloadJson(`${currentCaseId()}.workflow.json`, collectWorkflowConfig()));
    bindToolbarButton("importConfigToolbarButton", () => elements.configFile.click());
    bindToolbarButton("buildMeshToolbarButton", () => withUiErrorHandling(() => runGeneration("mesh")));
    bindToolbarButton("solveToolbarButton", () => withUiErrorHandling(() => runGeneration("solve")));
    bindToolbarButton("refreshBundlesToolbarButton", () => withUiErrorHandling(refreshBundles));
    bindToolbarButton("focusFoilToolbarButton", () => renderer.focusFoilView());
    bindToolbarButton("showDomainToolbarButton", () => renderer.fitDomainPreview(computeDomainPreviewBounds()));
    bindToolbarButton("saveSolutionToolbarButton", () => {
        if (!state.bundle) {
            setStatus("Load or solve a bundle first.");
            return;
        }

        downloadJson(`${currentCaseId()}-solution.json`, state.bundle);
    });
    bindToolbarButton("cancelToolbarButton", () => withUiErrorHandling(cancelGeneration));
}

function updateStatusForStep() {
    if (state.jobId) {
        return;
    }

    const messages = {
        profile: "Define or edit the profile. The canvas shows only the section shape on this page.",
        mesh: "Tune the computational domain and refinement controls, then build the mesh.",
        flow: "Set the medium and operating point. The canvas shows the mesh plus the live AoA direction range.",
        results: "Solve the current case, inspect scalar fields, and save the resulting review bundle.",
    };
    setStatus(messages[state.activeStep] ?? "");
}

function updateConditionalSections() {
    const profileSource = byId("profileSourceKindInput").value;
    const formulaMode = byId("formulaModeInput").value;
    const pressureInputKind = byId("pressureInputKindInput").value;

    byId("profileLibrarySection").classList.toggle("hidden", profileSource !== "library");
    byId("profileTextSection").classList.toggle("hidden", profileSource !== "text");
    byId("profileFormulaSection").classList.toggle("hidden", profileSource !== "formula");
    byId("formulaUpperLowerGroup").classList.toggle("hidden", formulaMode !== "upper-lower");
    byId("formulaCamberGroup").classList.toggle("hidden", formulaMode !== "camber-thickness");
    byId("pressureStaticGroup").classList.toggle("hidden", pressureInputKind !== "static-pressure");
    byId("pressureAltitudeGroup").classList.toggle("hidden", pressureInputKind !== "altitude");
}

function maybeAutofillDisplayName() {
    if (state.displayNameTouched) {
        return;
    }

    const input = byId("geometryDisplayNameInput");
    input.value = computeSuggestedDisplayName();
}

function computeSuggestedDisplayName() {
    const source = byId("profileSourceKindInput").value;
    if (source === "library") {
        const selectedId = byId("caseIdInput").value;
        const selectedProfile = (state.catalog?.libraryProfiles ?? []).find(item => item.caseId === selectedId);
        return selectedProfile?.displayName || AUTO_NAME_BY_SOURCE.library;
    }

    if (source === "text") {
        const lines = byId("geometryTextInput").value
            .split(/\r?\n/)
            .map(line => line.trim())
            .filter(Boolean);
        if (lines.length > 0 && /[a-z]/i.test(lines[0])) {
            return lines[0];
        }
    }

    return AUTO_NAME_BY_SOURCE[source] ?? "Custom Profile";
}

function scheduleProfilePreview() {
    clearTimeout(state.previewTimer);
    state.previewTimer = window.setTimeout(() => {
        withUiErrorHandling(refreshProfilePreview);
    }, 220);
}

async function refreshProfilePreview() {
    updateConditionalSections();
    updateDerivedOperatingSummary();

    const localFormulaDiagnostics = [];
    let geometryText = null;
    try {
        geometryText = buildCustomGeometryText();
    } catch (error) {
        localFormulaDiagnostics.push({
            code: "FORMULA_PARSE",
            severity: "Error",
            message: error?.message ?? String(error),
            elementId: byId("geometryElementIdInput").value || "main",
            sourceName: "Formula",
        });
    }

    state.localFormulaDiagnostics = localFormulaDiagnostics;
    const requestId = ++state.profilePreviewRequestId;
    const request = createGenerationRequestPayload({
        generationMode: "preview",
        geometryTextOverride: geometryText,
    });

    if (byId("profileSourceKindInput").value !== "library" && !geometryText && localFormulaDiagnostics.length > 0) {
        state.profilePreview = null;
        state.profilePreviewError = "";
        renderProfileDiagnostics(null, localFormulaDiagnostics);
        repaintCanvas();
        return;
    }

    try {
        const preview = await requestJson("/api/review-profile-preview", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(request),
        });
        if (requestId !== state.profilePreviewRequestId) {
            return;
        }

        state.profilePreview = preview;
        state.profilePreviewError = "";
        renderProfileDiagnostics(preview, localFormulaDiagnostics);
        renderer.setProfilePreview(preview);
        repaintCanvas();
    } catch (error) {
        if (requestId !== state.profilePreviewRequestId) {
            return;
        }

        state.profilePreview = null;
        state.profilePreviewError = error?.message ?? String(error);
        renderProfileDiagnostics(null, [
            ...localFormulaDiagnostics,
            {
                code: "PROFILE_PREVIEW",
                severity: "Error",
                message: state.profilePreviewError,
                elementId: byId("geometryElementIdInput").value || "main",
                sourceName: "Preview Request",
            },
        ]);
        repaintCanvas();
    }
}

function legacyRenderProfileDiagnosticsUnused(preview, localDiagnostics) {
    const meta = byId("profilePreviewMeta");
    const diagnosticsHost = byId("profilePreviewDiagnostics");
    const diagnostics = [
        ...(preview?.diagnostics ?? []),
        ...localDiagnostics,
    ];

    if (preview) {
        meta.innerHTML = [
            ["Display Name", preview.displayName],
            ["Case Id", preview.caseId],
            ["Accepted", preview.accepted ? "Yes" : "No"],
            ["Chord", `${formatNumber(preview.physicalChordMillimeters)} mm`],
            ["Elements", preview.loops.length],
        ].map(([key, value]) => `<div class="derived-label">${key}</div><div class="derived-value">${value}</div>`).join("");
    } else {
        meta.innerHTML = `<div class="derived-label">Preview</div><div class="derived-value">Waiting for valid profile input.</div>`;
    }

    diagnosticsHost.innerHTML = diagnostics.length
        ? diagnostics.map(diagnostic => `
            <div class="warning-item severity-${String(diagnostic.severity).toLowerCase()}">
                <strong>${diagnostic.severity}</strong> · ${diagnostic.message}
            </div>
        `).join("")
        : `<div class="warning-item severity-info">No parsing issues detected.</div>`;
}

function legacyUpdateDerivedOperatingSummaryUnused() {
    const host = byId("operatingSummary");
    if (!host) {
        return;
    }

    const speed = numericValue("speedInput", 35);
    const chordMeters = numericValue("physicalChordMillimetersInput", 1000) / 1000.0;
    const staticTemperatureKelvin = numericValue("staticTemperatureInput", 15) + 273.15;
    const mediumId = byId("mediumKindInput").value || "air";
    const pressure = byId("pressureInputKindInput").value === "altitude"
        ? isaPressure(numericValue("altitudeInput", 0))
        : numericValue("staticPressureInput", 101325);

    let density;
    let viscosity;
    let speedOfSound;

    if (mediumId === "water") {
        density = 997.0;
        viscosity = 8.9e-4;
        speedOfSound = 1480.0;
    } else if (mediumId === "seawater") {
        density = 1025.0;
        viscosity = 1.08e-3;
        speedOfSound = 1530.0;
    } else if (mediumId === "ethanol") {
        density = 789.0;
        viscosity = 1.074e-3;
        speedOfSound = 1160.0;
    } else if (mediumId === "glycerin") {
        density = 1261.0;
        viscosity = 1.49;
        speedOfSound = 1900.0;
    } else if (mediumId === "kerosene") {
        density = 810.0;
        viscosity = 1.64e-3;
        speedOfSound = 1320.0;
    } else {
        const gas = gasDefinition(mediumId);
        density = pressure / (gas.R * staticTemperatureKelvin);
        viscosity = gas.muRef
            * Math.pow(staticTemperatureKelvin / gas.tRef, 1.5)
            * ((gas.tRef + gas.sutherland) / (staticTemperatureKelvin + gas.sutherland));
        speedOfSound = Math.sqrt(gas.gamma * gas.R * staticTemperatureKelvin);
    }

    const reynolds = density * speed * chordMeters / viscosity;
    const mach = speed / speedOfSound;
    host.innerHTML = [
        ["Density", `${formatNumber(density)} kg/m³`],
        ["Viscosity", `${viscosity.toExponential(4)} Pa·s`],
        ["Speed Of Sound", `${formatNumber(speedOfSound)} m/s`],
        ["Mach", formatNumber(mach)],
        ["Reynolds", reynolds.toExponential(4)],
        ["Pressure", `${formatNumber(pressure)} Pa`],
        ["Temperature", `${formatNumber(staticTemperatureKelvin)} K`],
    ].map(([key, value]) => `<div class="derived-label">${key}</div><div class="derived-value">${value}</div>`).join("");
}

async function runGeneration(mode) {
    if (!state.profilePreview?.accepted && byId("profileSourceKindInput").value !== "library") {
        setStatus("Fix the profile parsing issues before building or solving.");
        return;
    }

    const payload = createGenerationRequestPayload({
        generationMode: mode,
    });
    const response = await requestJson("/api/review-bundles/generate-jobs", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(payload),
    });
    state.jobId = response.jobId;
    renderToolbar();
    await pollGenerationJob(mode);
}

async function pollGenerationJob(mode) {
    while (state.jobId) {
        const snapshot = await requestJson(`/api/review-bundles/generate-jobs/${encodeURIComponent(state.jobId)}`);
        const percent = Math.round(100 * Math.max(0, Math.min(1, Number(snapshot.progressFraction ?? 0))));
        setStatus(`${snapshot.stage ?? "Working"} · ${percent}% · ${snapshot.message ?? "Processing..."}`);

        if (snapshot.state === "Completed") {
            state.jobId = "";
            renderToolbar();
            await refreshBundles();
            if (snapshot.result?.relativePath) {
                await loadBundle(snapshot.result.relativePath);
            }

            if (mode === "solve") {
                applyStep("results");
                setStatus("Solve completed. The results page is ready.");
            } else {
                setStatus("Mesh bundle generated. You can inspect it on the mesh and flow pages.");
            }
            return;
        }

        if (snapshot.state === "Failed") {
            state.jobId = "";
            renderToolbar();
            throw new Error(snapshot.error ?? snapshot.message ?? "Generation failed.");
        }

        if (snapshot.state === "Cancelled") {
            state.jobId = "";
            renderToolbar();
            setStatus("Generation cancelled.");
            return;
        }

        await sleep(1000);
    }
}

async function cancelGeneration() {
    if (!state.jobId) {
        return;
    }

    await requestJson(`/api/review-bundles/generate-jobs/${encodeURIComponent(state.jobId)}/cancel`, {
        method: "POST",
    });
}

function createGenerationRequestPayload({ generationMode, geometryTextOverride = undefined }) {
    const geometryText = geometryTextOverride === undefined
        ? buildCustomGeometryText()
        : geometryTextOverride;
    const cellsPerChord = Math.max(10, Math.round(numericValue("cellsPerChordInput", 20)));
    return {
        caseId: currentCaseId(),
        profileSourceKind: byId("profileSourceKindInput").value,
        geometryDisplayName: byId("geometryDisplayNameInput").value || computeSuggestedDisplayName(),
        geometryElementId: byId("geometryElementIdInput").value || "main",
        geometryText,
        physicalChordMillimeters: numericValue("physicalChordMillimetersInput", 1000),
        mediumKind: byId("mediumKindInput").value || "air",
        speedMetersPerSecond: numericValue("speedInput", 35),
        pressureInputKind: byId("pressureInputKindInput").value,
        staticPressurePascal: numericValue("staticPressureInput", 101325),
        altitudeAboveMeanSeaLevelMeters: numericValue("altitudeInput", 0),
        staticTemperatureCelsius: numericValue("staticTemperatureInput", 15),
        solverModelKind: byId("solverModelKindInput").value || "standard-k-omega",
        angleOfAttackDegrees: numericValue("alphaInput", 0),
        angleOfAttackEndDegrees: numericValue("alphaEndInput", numericValue("alphaInput", 0)),
        angleOfAttackStepCount: Math.max(1, Math.round(numericValue("alphaStepCountInput", 1))),
        iterationCap: Math.max(1, Math.round(numericValue("iterationCapInput", 96))),
        targetSurfacePointsPerBody: Math.round(numericValue("surfacePointsInput", 300)),
        globalTargetCellSizeInReferenceChords: 1.0 / (cellsPerChord + 0.5),
        maximumLocalRefinementDepth: Math.round(numericValue("maximumLocalRefinementDepthInput", 5)),
        wakeLengthInReferenceChords: numericValue("wakeLengthInput", 4.5),
        wakeHalfWidthInReferenceChords: numericValue("wakeHalfWidthInput", 0.12),
        wakeSpreadAngleDegrees: numericValue("wakeSpreadAngleInput", 6.0),
        wakeAngleOfAttackMinimumDegrees: numericValue("alphaInput", 0),
        wakeAngleOfAttackMaximumDegrees: numericValue("alphaEndInput", numericValue("alphaInput", 0)),
        farfieldRadiusInReferenceChords: numericValue("farfieldRadiusInput", 6.0),
        upstreamFarfieldExtentInReferenceChords: numericValue("upstreamExtentInput", 0.5),
        downstreamFarfieldExtentInReferenceChords: numericValue("downstreamExtentInput", 3.0),
        lateralFarfieldExtentInReferenceChords: numericValue("lateralExtentInput", 2.5),
        boundaryLayerRefinementBands: refinementBands([
            ["boundaryBand1DistanceInput", "boundaryBand1LevelInput"],
            ["boundaryBand2DistanceInput", "boundaryBand2LevelInput"],
            ["boundaryBand3DistanceInput", "boundaryBand3LevelInput"],
        ]),
        wakeRefinementBands: refinementBands([
            ["wakeBand1DistanceInput", "wakeBand1LevelInput"],
            ["wakeBand2DistanceInput", "wakeBand2LevelInput"],
            ["wakeBand3DistanceInput", "wakeBand3LevelInput"],
        ]),
        bodyIntersectingCellMaximumSizeRatio: numericValue("bodyIntersectRatioInput", 1.25),
        leadingEdgeRefinementRadiusInReferenceChords: numericValue("leadingEdgeRadiusInput", 0.055),
        trailingEdgeRefinementRadiusInReferenceChords: numericValue("trailingEdgeRadiusInput", 0.03),
        meshPreviewOnly: generationMode === "mesh" || generationMode === "preview",
        forceRegenerate: generationMode === "mesh",
    };
}

function refinementBands(ids) {
    return ids.map(([distanceId, levelId]) => ({
        distanceInReferenceChords: numericValue(distanceId, 0),
        refinementLevel: Math.round(numericValue(levelId, 0)),
    }));
}

function collectWorkflowConfig() {
    const values = {};
    document.querySelectorAll("input, select, textarea").forEach(input => {
        if (!input.id || input.type === "file") {
            return;
        }

        values[input.id] = input.type === "checkbox" ? input.checked : input.value;
    });
    values.__displayNameTouched = state.displayNameTouched;
    return { settings: values };
}

function legacyApplyWorkflowConfigUnused(payload) {
    const values = payload.settings ?? payload;
    Object.entries(values).forEach(([key, value]) => {
        if (key === "__displayNameTouched") {
            state.displayNameTouched = Boolean(value);
            return;
        }

        const input = document.getElementById(key);
        if (!(input instanceof HTMLInputElement || input instanceof HTMLSelectElement || input instanceof HTMLTextAreaElement)) {
            return;
        }

        if (input.type === "checkbox") {
            input.checked = Boolean(value);
        } else {
            input.value = `${value}`;
        }
    });
    populateMediumOptions();
    updateConditionalSections();
    updateDerivedOperatingSummary();
    renderToolbar();
}

function repaintCanvas() {
    renderer.setViewOptions({
        scalarFieldId: byId("fieldSelect")?.value ?? MESH_ONLY,
        rangeMode: byId("rangeModeSelect")?.value ?? "full",
        showMesh: byId("showMeshInput")?.checked ?? true,
        showWalls: byId("showWallsInput")?.checked ?? true,
        cellOpacity: numericValue("cellOpacityInput", 0.95),
        meshOpacity: numericValue("meshOpacityInput", 0.25),
        domainPreview: state.activeStep === "mesh" ? computeDomainPreviewBounds() : null,
        liveMeshPreview: state.activeStep === "mesh" ? computeLiveMeshPreview() : null,
        angleGuides: state.activeStep === "mesh" || state.activeStep === "flow" ? createAngleGuideOverlay() : null,
    });
}

function computeDomainPreviewBounds() {
    const loops = state.profilePreview?.loops ?? [];
    const points = loops.flatMap(loop => loop.points ?? []);
    if (!points.length) {
        return null;
    }

    const bounds = computePointBounds(points);
    const centerY = 0.5 * (bounds.minY + bounds.maxY);
    return {
        minX: bounds.minX - numericValue("upstreamExtentInput", 0.5),
        maxX: bounds.maxX + numericValue("downstreamExtentInput", 3.0),
        minY: centerY - numericValue("lateralExtentInput", 2.5),
        maxY: centerY + numericValue("lateralExtentInput", 2.5),
    };
}

function computeLiveMeshPreview() {
    const bounds = computeDomainPreviewBounds();
    if (!bounds) {
        return null;
    }

    const cellsPerChord = Math.max(10, Math.round(numericValue("cellsPerChordInput", 20)));
    const cellSize = 1.0 / (cellsPerChord + 0.5);
    return {
        bounds,
        cellSize,
    };
}

function createAngleGuideOverlay() {
    const bounds = renderer.currentBounds() ?? computeDomainPreviewBounds();
    if (!bounds) {
        return null;
    }

    const foil = state.profilePreview?.loops?.flatMap(loop => loop.points ?? []) ?? [];
    const foilBounds = foil.length ? computePointBounds(foil) : bounds;
    const alphaStart = numericValue("alphaInput", 0);
    const alphaEnd = numericValue("alphaEndInput", alphaStart);
    const span = Math.max(bounds.maxX - bounds.minX, bounds.maxY - bounds.minY, 1.0);
    const origin = {
        x: foilBounds.minX,
        y: 0.5 * (foilBounds.minY + foilBounds.maxY),
    };
    const length = 0.42 * Math.max(bounds.maxX - origin.x, span);
    const items = [];

    items.push(createAngleGuideItem(origin, length, alphaStart, "#0d3b4d", `AoA Start ${formatCompactNumber(alphaStart)} deg`));
    if (Math.abs(alphaEnd - alphaStart) > 1.0e-9) {
        items.push(createAngleGuideItem(origin, length, alphaEnd, "#8d3c1c", `AoA End ${formatCompactNumber(alphaEnd)} deg`));
    }

    return items;
}

function createAngleGuideItem(origin, length, angleDegrees, color, label) {
    const radians = angleDegrees * Math.PI / 180.0;
    return {
        label,
        color,
        dashed: true,
        from: origin,
        to: {
            x: origin.x + (length * Math.cos(radians)),
            y: origin.y + (length * Math.sin(radians)),
        },
    };
}

function renderResidualChart() {
    const history = state.bundle?.residualHistory ?? [];
    if (state.activeStep !== "results") {
        emptyChart(elements.residualChart, "Residual history appears on the results page.");
        return;
    }
    if (!history.length || state.bundle?.metadata?.modelKind === "MeshPreview") {
        emptyChart(elements.residualChart, "Residual history is only available for solved bundles.");
        return;
    }

    lineChart(elements.residualChart, [
        { label: "Max Mass", color: "#1d4cc9", points: history.map(sample => ({ x: sample.iteration, y: Math.log10(Math.max(sample.maximumMassResidual, 1.0e-16)) })) },
        { label: "L2 Mass", color: "#d65108", points: history.map(sample => ({ x: sample.iteration, y: Math.log10(Math.max(sample.l2MassResidual, 1.0e-16)) })) },
        { label: "Max Momentum", color: "#1a7f42", points: history.map(sample => ({ x: sample.iteration, y: Math.log10(Math.max(sample.maximumMomentumXResidual, sample.maximumMomentumYResidual, 1.0e-16)) })) },
    ], "Iteration", "log10 residual");
}

function renderForceChart() {
    const history = state.bundle?.forceHistory ?? [];
    if (state.activeStep !== "results") {
        emptyChart(elements.forceChart, "Force history appears on the results page.");
        return;
    }
    if (!history.length || state.bundle?.metadata?.modelKind === "MeshPreview") {
        emptyChart(elements.forceChart, "Force history is only available for solved bundles.");
        return;
    }

    lineChart(elements.forceChart, [
        { label: "Cy", color: "#1d4cc9", points: history.map(sample => ({ x: sample.iteration, y: sample.cy })) },
        { label: "Cx", color: "#d65108", points: history.map(sample => ({ x: sample.iteration, y: sample.cx })) },
    ], "Iteration", "Coefficient");
}

function renderSurfaceChart() {
    const surfaceIndex = Number.parseInt(byId("surfaceSelect")?.value ?? "0", 10);
    const surface = state.bundle?.surfaces?.[Number.isFinite(surfaceIndex) ? surfaceIndex : 0];
    const quantity = byId("surfaceQuantitySelect")?.value === "wall-shear"
        ? { key: "approximateWallShearStressMagnitudePascal", label: "Wall Shear", color: "#8d3c1c" }
        : { key: "cp", label: "Cp", color: "#1d4cc9" };

    if (state.activeStep !== "results") {
        emptyChart(elements.surfaceChart, "Surface traces appear on the results page.");
        return;
    }
    if (!surface?.samples?.length) {
        emptyChart(elements.surfaceChart, "No surface trace is available.");
        return;
    }

    lineChart(elements.surfaceChart, [{
        label: quantity.label,
        color: quantity.color,
        points: surface.samples.map(sample => ({ x: sample.x, y: sample[quantity.key] })),
    }], "x", quantity.label);
}

async function renderPolarChart() {
    if (state.activeStep !== "results") {
        emptyChart(elements.polarChart, "The drag polar appears on the results page.");
        return;
    }
    if (!state.bundle || state.bundle.metadata.modelKind === "MeshPreview") {
        emptyChart(elements.polarChart, "Solved bundles for the current case will build the drag polar here.");
        return;
    }

    const summaries = await polarSummaries(state.bundle.metadata.caseId);
    const runtime = summaries.filter(item => Number.isFinite(item.cx) && Number.isFinite(item.cy)).map(item => ({ x: item.cx, y: item.cy }));
    const reference = summaries.filter(item => Number.isFinite(item.rcx) && Number.isFinite(item.rcy)).map(item => ({ x: item.rcx, y: item.rcy }));
    if (!runtime.length && !reference.length) {
        emptyChart(elements.polarChart, "No polar points are available for the current case.");
        return;
    }

    scatterChart(elements.polarChart, [
        { label: "Runtime", color: "#1d4cc9", points: runtime },
        { label: "Reference", color: "#d65108", points: reference },
    ], "Cx", "Cy", { x: state.bundle.runSummary.cx, y: state.bundle.runSummary.cy });
}

async function polarSummaries(caseId) {
    const matches = state.bundleItems.filter(item => `${item.relativePath}`.includes(caseId)).slice(0, 18);
    const seen = new Map();
    for (const item of matches) {
        const summary = await bundleSummary(item.relativePath);
        if (!summary || summary.caseId !== caseId || summary.modelKind === "MeshPreview") {
            continue;
        }

        seen.set(summary.alpha, summary);
    }

    if (state.bundle && state.bundle.metadata.caseId === caseId) {
        seen.set(state.bundle.metadata.angleOfAttackDegrees, {
            caseId,
            modelKind: state.bundle.metadata.modelKind,
            alpha: state.bundle.metadata.angleOfAttackDegrees,
            cx: state.bundle.runSummary.cx,
            cy: state.bundle.runSummary.cy,
            rcx: state.bundle.referencePoint?.cx,
            rcy: state.bundle.referencePoint?.cy,
        });
    }

    return Array.from(seen.values()).sort((left, right) => left.alpha - right.alpha);
}

async function bundleSummary(path) {
    if (state.bundleSummaryCache.has(path)) {
        return state.bundleSummaryCache.get(path);
    }

    try {
        const bundle = await requestJson(`/api/review-bundles/content?path=${encodeURIComponent(path)}`);
        const summary = {
            caseId: bundle.metadata.caseId,
            modelKind: bundle.metadata.modelKind,
            alpha: bundle.metadata.angleOfAttackDegrees,
            cx: bundle.runSummary.cx,
            cy: bundle.runSummary.cy,
            rcx: bundle.referencePoint?.cx,
            rcy: bundle.referencePoint?.cy,
        };
        state.bundleSummaryCache.set(path, summary);
        return summary;
    } catch {
        return null;
    }
}

function buildCustomGeometryText() {
    const source = byId("profileSourceKindInput").value;
    if (source === "library") {
        return null;
    }

    if (source === "text") {
        return byId("geometryTextInput").value;
    }

    const samples = Math.max(41, Math.min(401, Math.round(numericValue("formulaResolutionInput", 121))));
    const xs = Array.from({ length: samples }, (_, index) => 0.5 * (1.0 - Math.cos(Math.PI * index / (samples - 1))));
    const upper = [];
    const lower = [];
    for (const x of xs) {
        if (byId("formulaModeInput").value === "upper-lower") {
            upper.push([x, evaluateFormula(byId("upperFormulaInput").value, x)]);
            lower.push([x, evaluateFormula(byId("lowerFormulaInput").value, x)]);
        } else {
            const camber = evaluateFormula(byId("midCamberFormulaInput").value, x);
            const thickness = evaluateFormula(byId("thicknessFormulaInput").value, x);
            upper.push([x, camber + (0.5 * thickness)]);
            lower.push([x, camber - (0.5 * thickness)]);
        }
    }

    const name = byId("geometryDisplayNameInput").value || computeSuggestedDisplayName();
    return [
        name,
        ...upper.slice().reverse().map(([x, y]) => `${x.toFixed(8)} ${y.toFixed(8)}`),
        ...lower.slice(1).map(([x, y]) => `${x.toFixed(8)} ${y.toFixed(8)}`),
    ].join("\n");
}

function evaluateFormula(expression, x) {
    if (!expression.trim()) {
        throw new Error("Formula expressions cannot be empty.");
    }

    const evaluator = new Function("x", "Math", `return (${expression});`);
    const value = evaluator(x, Math);
    if (!Number.isFinite(value)) {
        throw new Error(`Formula '${expression}' produced a non-finite value at x=${x.toFixed(5)}.`);
    }

    return value;
}

function currentCaseId() {
    if (byId("profileSourceKindInput").value === "library") {
        return byId("caseIdInput").value;
    }

    const displayName = byId("geometryDisplayNameInput").value || computeSuggestedDisplayName();
    return slug(displayName);
}

function isProfilePreviewInput(id) {
    return [
        "profileSourceKindInput",
        "caseIdInput",
        "libraryProfileSearchInput",
        "geometryTextInput",
        "formulaModeInput",
        "upperFormulaInput",
        "lowerFormulaInput",
        "midCamberFormulaInput",
        "thicknessFormulaInput",
        "formulaResolutionInput",
        "geometryDisplayNameInput",
        "geometryElementIdInput",
        "physicalChordMillimetersInput",
    ].includes(id);
}

function isFlowInput(id) {
    return [
        "mediumKindInput",
        "mediumSearchInput",
        "pressureInputKindInput",
        "speedInput",
        "staticPressureInput",
        "altitudeInput",
        "staticTemperatureInput",
        "alphaInput",
        "alphaEndInput",
        "alphaStepCountInput",
        "meshAlphaInput",
        "meshAlphaRange",
        "meshAlphaEndInput",
        "meshAlphaEndRange",
    ].includes(id);
}

function isMeshControlInput(id) {
    return MESH_CONTROL_DEFS.some(config => id === `${config.id}Input` || id === `${config.id}Range`);
}

function isDomainControlInput(id) {
    return [
        "upstreamExtentInput",
        "upstreamExtentRange",
        "downstreamExtentInput",
        "downstreamExtentRange",
        "lateralExtentInput",
        "lateralExtentRange",
        "farfieldRadiusInput",
        "farfieldRadiusRange",
    ].includes(id);
}

function numericValue(id, fallback) {
    const input = document.getElementById(id);
    if (!input) {
        return fallback;
    }
    const value = Number.parseFloat(input.value);
    return Number.isFinite(value) ? value : fallback;
}

function syncDoubleTrackPair(target) {
    if (!(target instanceof HTMLInputElement)) {
        return;
    }
    const track = target.closest(".double-track-input");
    if (!track) {
        return;
    }
    const numberInput = track.querySelector('input[type="number"]');
    const rangeInput = track.querySelector('input[type="range"]');
    if (!(numberInput instanceof HTMLInputElement) || !(rangeInput instanceof HTMLInputElement)) {
        return;
    }
    if (target === numberInput) {
        rangeInput.value = numberInput.value;
    } else if (target === rangeInput) {
        numberInput.value = rangeInput.value;
    }
}

function syncLinkedAoaInputs(target) {
    if (!(target instanceof HTMLInputElement)) {
        return;
    }

    const pairs = {
        alphaInput: ["meshAlphaInput", "meshAlphaRange"],
        alphaRange: ["meshAlphaInput", "meshAlphaRange"],
        meshAlphaInput: ["alphaInput", "alphaRange"],
        meshAlphaRange: ["alphaInput", "alphaRange"],
        alphaEndInput: ["meshAlphaEndInput", "meshAlphaEndRange"],
        alphaEndRange: ["meshAlphaEndInput", "meshAlphaEndRange"],
        meshAlphaEndInput: ["alphaEndInput", "alphaEndRange"],
        meshAlphaEndRange: ["alphaEndInput", "alphaEndRange"],
    };
    const linkedIds = pairs[target.id];
    if (!linkedIds) {
        return;
    }

    linkedIds.forEach(id => {
        const input = document.getElementById(id);
        if (input instanceof HTMLInputElement && input.value !== target.value) {
            input.value = target.value;
        }
    });
}

function doubleTrackInput(config) {
    const id = `${config.id}Input`;
    const rangeId = `${config.id}Range`;
    const step = config.integer ? "1" : `${config.step}`;
    const valueText = config.integer ? `${Math.round(config.value)}` : `${config.value}`;
    return `
        <div class="double-track-input" data-hint="${escapeAttribute(config.hint)}">
            <div class="double-track-header">
                <label for="${id}">${config.label}</label>
                <input id="${id}" type="number" value="${valueText}" min="${config.min}" max="${config.max}" step="${step}" />
            </div>
            <input id="${rangeId}" type="range" value="${valueText}" min="${config.min}" max="${config.max}" step="${step}" />
            <div class="double-track-range-labels">
                <span>${config.min}</span>
                <span>${config.max}</span>
            </div>
        </div>
    `;
}

function textField(label, id, value) {
    return `
        <label>
            ${label}
            <input id="${id}" type="text" value="${escapeAttribute(value)}" spellcheck="false" />
        </label>
    `;
}

function toolbarButton(id, label, className = "") {
    return `<button id="${id}" type="button" class="${className}">${label}</button>`;
}

function bindToolbarButton(id, handler) {
    const button = document.getElementById(id);
    if (button) {
        button.addEventListener("click", handler);
    }
}

function computePointBounds(points) {
    const xs = points.map(point => point.x);
    const ys = points.map(point => point.y);
    return { minX: Math.min(...xs), maxX: Math.max(...xs), minY: Math.min(...ys), maxY: Math.max(...ys) };
}

function gasDefinition(mediumId) {
    const gases = {
        air: { R: 287.05287, gamma: 1.4, muRef: 1.716e-5, tRef: 273.15, sutherland: 111.0 },
        oxygen: { R: 259.84, gamma: 1.4, muRef: 2.07e-5, tRef: 300.0, sutherland: 127.0 },
        "carbon-dioxide": { R: 188.92, gamma: 1.289, muRef: 1.37e-5, tRef: 293.15, sutherland: 222.0 },
        nitrogen: { R: 296.8, gamma: 1.4, muRef: 1.663e-5, tRef: 300.0, sutherland: 111.0 },
        helium: { R: 2077.1, gamma: 1.6666666666666667, muRef: 1.865e-5, tRef: 273.15, sutherland: 79.4 },
        argon: { R: 208.13, gamma: 1.667, muRef: 2.23e-5, tRef: 273.15, sutherland: 144.0 },
        hydrogen: { R: 4124.0, gamma: 1.41, muRef: 8.76e-6, tRef: 273.15, sutherland: 72.0 },
        methane: { R: 518.3, gamma: 1.31, muRef: 1.10e-5, tRef: 273.15, sutherland: 170.0 },
        steam: { R: 461.5, gamma: 1.33, muRef: 1.12e-5, tRef: 350.0, sutherland: 1064.0 },
    };
    return gases[mediumId] ?? gases.air;
}

function isaPressure(altitudeMeters) {
    const altitude = Math.max(0, altitudeMeters);
    const seaLevelPressure = 101325.0;
    const seaLevelTemperature = 288.15;
    const lapseRate = 0.0065;
    const gravitationalAcceleration = 9.80665;
    const gasConstant = 287.05287;
    const base = 1.0 - ((lapseRate * altitude) / seaLevelTemperature);
    return seaLevelPressure * Math.pow(base, gravitationalAcceleration / (gasConstant * lapseRate));
}

function slug(text) {
    return `${text}`.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "") || "custom-profile";
}

function normalizeToken(text) {
    return `${text ?? ""}`.trim().toLowerCase();
}

function setStatus(message) {
    elements.status.textContent = message;
}

function downloadJson(filename, payload) {
    const anchor = document.createElement("a");
    anchor.href = URL.createObjectURL(new Blob([JSON.stringify(payload, null, 2)], { type: "application/json" }));
    anchor.download = filename;
    anchor.click();
    URL.revokeObjectURL(anchor.href);
}

async function requestJson(url, options) {
    const response = await fetch(url, options);
    const contentType = response.headers.get("content-type") ?? "";
    const payload = contentType.includes("json") ? await response.json() : await response.text();
    if (!response.ok) {
        throw new Error(payload?.error ?? payload ?? `Request failed: ${response.status}`);
    }
    return payload;
}

async function withUiErrorHandling(work) {
    try {
        await work();
    } catch (error) {
        console.error(error);
        setStatus(error?.message ?? String(error));
    }
}

function sleep(milliseconds) {
    return new Promise(resolve => window.setTimeout(resolve, milliseconds));
}

function byId(id) {
    return document.getElementById(id);
}

function formatNumber(value) {
    return Number.isFinite(value) ? Number(value).toFixed(6) : "n/a";
}

function escapeAttribute(text) {
    return `${text}`.replaceAll("&", "&amp;").replaceAll("\"", "&quot;").replaceAll("<", "&lt;").replaceAll(">", "&gt;");
}

function escapeHtml(text) {
    return `${text}`.replaceAll("&", "&amp;").replaceAll("<", "&lt;").replaceAll(">", "&gt;");
}

function cssEscape(text) {
    if (window.CSS?.escape) {
        return window.CSS.escape(text);
    }

    return `${text}`.replace(/[^a-zA-Z0-9_-]/g, match => `\\${match}`);
}

function percentile(values, ratio) {
    const sorted = [...values].sort((left, right) => left - right);
    const index = Math.min(sorted.length - 1, Math.max(0, Math.floor((sorted.length - 1) * ratio)));
    return sorted[index];
}

function scalarColor(normalized) {
    const t = Math.min(1, Math.max(0, normalized));
    if (t < 0.25) return [0.11, 0.30 + (1.68 * t), 0.79];
    if (t < 0.5) return [0.12 + (1.68 * (t - 0.25)), 0.72 + (0.48 * (t - 0.25)), 0.79 - (0.52 * (t - 0.25))];
    if (t < 0.75) return [0.54 + (1.68 * (t - 0.5)), 0.84 - (1.48 * (t - 0.5)), 0.27 - (0.64 * (t - 0.5))];
    return [0.95 - (1.8 * (t - 0.75)), 0.47 - (1.88 * (t - 0.75)), 0.11 - (0.12 * (t - 0.75))];
}

function ctx2d(canvas) {
    const deviceScale = Math.max(window.devicePixelRatio || 1, 1);
    const rect = canvas.getBoundingClientRect();
    const width = Math.max(320, Math.round(rect.width || canvas.width || 800));
    const height = Math.max(220, Math.round(rect.height || canvas.height || 260));
    canvas.width = Math.round(width * deviceScale);
    canvas.height = Math.round(height * deviceScale);
    const context = canvas.getContext("2d");
    context.setTransform(deviceScale, 0, 0, deviceScale, 0, 0);
    context.clearRect(0, 0, width, height);
    context.fillStyle = "#f8f3e7";
    context.fillRect(0, 0, width, height);
    return { context, width, height };
}

function emptyChart(canvas, message) {
    const { context, width, height } = ctx2d(canvas);
    context.fillStyle = "#6d6456";
    context.font = "14px Segoe UI";
    context.textAlign = "center";
    context.fillText(message, width / 2, height / 2);
}

function lineChart(canvas, series, xLabel, yLabel) {
    drawCartesianChart(canvas, series, xLabel, yLabel, { mode: "line" });
}

function scatterChart(canvas, series, xLabel, yLabel, highlight) {
    drawCartesianChart(canvas, series, xLabel, yLabel, { mode: "scatter", highlight });
}

function drawCartesianChart(canvas, series, xLabel, yLabel, options = {}) {
    const datasets = (series ?? [])
        .map(item => ({
            label: item.label,
            color: item.color ?? "#1d4cc9",
            points: (item.points ?? []).filter(point => Number.isFinite(point.x) && Number.isFinite(point.y)),
        }))
        .filter(item => item.points.length > 0);
    if (!datasets.length) {
        emptyChart(canvas, `No ${yLabel} data available.`);
        return;
    }

    const allPoints = datasets.flatMap(item => item.points);
    const xValues = allPoints.map(point => point.x);
    const yValues = allPoints.map(point => point.y);
    let xMin = Math.min(...xValues);
    let xMax = Math.max(...xValues);
    let yMin = Math.min(...yValues);
    let yMax = Math.max(...yValues);
    if (Math.abs(xMax - xMin) < 1.0e-12) {
        xMin -= 1.0;
        xMax += 1.0;
    }
    if (Math.abs(yMax - yMin) < 1.0e-12) {
        yMin -= 1.0;
        yMax += 1.0;
    }

    const xPad = 0.08 * (xMax - xMin);
    const yPad = 0.12 * (yMax - yMin);
    xMin -= xPad;
    xMax += xPad;
    yMin -= yPad;
    yMax += yPad;

    const { context, width, height } = ctx2d(canvas);
    const margin = { top: 22, right: 18, bottom: 34, left: 54 };
    const plotWidth = Math.max(10, width - margin.left - margin.right);
    const plotHeight = Math.max(10, height - margin.top - margin.bottom);
    const mapX = value => margin.left + ((value - xMin) / (xMax - xMin)) * plotWidth;
    const mapY = value => margin.top + plotHeight - ((value - yMin) / (yMax - yMin)) * plotHeight;

    context.fillStyle = "#fffdfa";
    context.fillRect(margin.left, margin.top, plotWidth, plotHeight);

    context.strokeStyle = "rgba(43, 39, 32, 0.12)";
    context.lineWidth = 1;
    for (let index = 0; index <= 4; index++) {
        const ratio = index / 4;
        const x = margin.left + (ratio * plotWidth);
        const y = margin.top + (ratio * plotHeight);
        context.beginPath();
        context.moveTo(x, margin.top);
        context.lineTo(x, margin.top + plotHeight);
        context.stroke();
        context.beginPath();
        context.moveTo(margin.left, y);
        context.lineTo(margin.left + plotWidth, y);
        context.stroke();
    }

    context.strokeStyle = "#8f8777";
    context.lineWidth = 1.2;
    context.beginPath();
    context.moveTo(margin.left, margin.top);
    context.lineTo(margin.left, margin.top + plotHeight);
    context.lineTo(margin.left + plotWidth, margin.top + plotHeight);
    context.stroke();

    for (const dataset of datasets) {
        context.strokeStyle = dataset.color;
        context.fillStyle = dataset.color;
        context.lineWidth = 2;
        context.beginPath();
        dataset.points.forEach((point, index) => {
            const x = mapX(point.x);
            const y = mapY(point.y);
            if (index === 0) {
                context.moveTo(x, y);
            } else {
                context.lineTo(x, y);
            }
        });
        if (options.mode !== "scatter") {
            context.stroke();
        }

        dataset.points.forEach(point => {
            const x = mapX(point.x);
            const y = mapY(point.y);
            context.beginPath();
            context.arc(x, y, options.mode === "scatter" ? 3.4 : 2.2, 0, Math.PI * 2);
            context.fill();
        });
    }

    if (options.highlight && Number.isFinite(options.highlight.x) && Number.isFinite(options.highlight.y)) {
        const x = mapX(options.highlight.x);
        const y = mapY(options.highlight.y);
        context.fillStyle = "#111111";
        context.strokeStyle = "#ffffff";
        context.lineWidth = 2;
        context.beginPath();
        context.arc(x, y, 4.4, 0, Math.PI * 2);
        context.fill();
        context.stroke();
    }

    context.fillStyle = "#6d6456";
    context.font = "12px Segoe UI";
    context.textAlign = "center";
    context.fillText(xLabel, margin.left + (plotWidth / 2), height - 8);

    context.save();
    context.translate(14, margin.top + (plotHeight / 2));
    context.rotate(-Math.PI / 2);
    context.fillText(yLabel, 0, 0);
    context.restore();

    context.textAlign = "right";
    context.fillText(formatCompactNumber(xMin), margin.left, height - 18);
    context.fillText(formatCompactNumber(xMax), margin.left + plotWidth, height - 18);
    context.save();
    context.textAlign = "left";
    context.fillText(formatCompactNumber(yMax), 6, margin.top + 4);
    context.fillText(formatCompactNumber(yMin), 6, margin.top + plotHeight);
    context.restore();

    const legendX = margin.left + 10;
    let legendY = 12;
    context.textAlign = "left";
    for (const dataset of datasets) {
        context.fillStyle = dataset.color;
        context.fillRect(legendX, legendY - 8, 10, 10);
        context.fillStyle = "#4e463b";
        context.fillText(dataset.label, legendX + 16, legendY);
        legendY += 16;
    }
}

function createRenderer(canvas, emptyState, colorbar) {
    const scene = {
        bundle: null,
        preview: null,
        options: {},
        step: "profile",
        view: null,
        drag: null,
        lastSizeKey: "",
    };

    canvas.addEventListener("pointerdown", event => {
        if (event.button !== 0 || !scene.view) {
            return;
        }

        scene.drag = {
            startX: event.clientX,
            startY: event.clientY,
            centerX: scene.view.centerX,
            centerY: scene.view.centerY,
        };
        canvas.setPointerCapture(event.pointerId);
        canvas.style.cursor = "grabbing";
    });

    canvas.addEventListener("pointermove", event => {
        if (!scene.drag || !scene.view) {
            return;
        }

        const dx = (event.clientX - scene.drag.startX) / scene.view.scale;
        const dy = (event.clientY - scene.drag.startY) / scene.view.scale;
        scene.view.centerX = scene.drag.centerX - dx;
        scene.view.centerY = scene.drag.centerY + dy;
        drawScene();
    });

    const stopDrag = event => {
        if (!scene.drag) {
            return;
        }

        scene.drag = null;
        canvas.style.cursor = "grab";
        if (event && canvas.hasPointerCapture(event.pointerId)) {
            canvas.releasePointerCapture(event.pointerId);
        }
    };
    canvas.addEventListener("pointerup", stopDrag);
    canvas.addEventListener("pointercancel", stopDrag);
    canvas.addEventListener("pointerleave", () => {
        if (!scene.drag) {
            canvas.style.cursor = "default";
        }
    });

    canvas.addEventListener("wheel", event => {
        if (!scene.view) {
            return;
        }

        event.preventDefault();
        const rect = canvas.getBoundingClientRect();
        const pointer = { x: event.clientX - rect.left, y: event.clientY - rect.top };
        const worldBefore = screenToWorld(scene.view, pointer);
        const zoomFactor = Math.exp(-event.deltaY * 0.0015);
        scene.view.scale = Math.min(50000, Math.max(8, scene.view.scale * zoomFactor));
        scene.view.centerX = worldBefore.x - ((pointer.x - (scene.view.width / 2)) / scene.view.scale);
        scene.view.centerY = worldBefore.y + ((pointer.y - (scene.view.height / 2)) / scene.view.scale);
        drawScene();
    }, { passive: false });

    canvas.addEventListener("dblclick", () => {
        fitToBounds(targetBounds());
        drawScene();
    });

    const api = {
        setBundle(bundle) {
            scene.bundle = bundle;
            fitToBounds(targetBounds());
            drawScene();
        },
        setProfilePreview(preview) {
            scene.preview = preview;
            fitToBounds(targetBounds());
            drawScene();
        },
        setViewOptions(options) {
            const nextOptions = options ?? {};
            const previousDomain = scene.options?.domainPreview ?? null;
            const nextDomain = nextOptions.domainPreview ?? null;
            const domainChanged = scene.step === "mesh" && !sameBounds(previousDomain, nextDomain);

            scene.options = nextOptions;
            if (domainChanged && nextDomain) {
                fitToBounds(nextDomain);
            }
            drawScene();
        },
        setStep(step) {
            scene.step = step;
            fitToBounds(targetBounds());
            drawScene();
        },
        focusFoilView() {
            fitToBounds(foilBounds());
            drawScene();
        },
        fitDomainPreview(bounds) {
            fitToBounds(bounds ?? targetBounds());
            drawScene();
        },
        currentBounds() {
            return targetBounds();
        },
    };

    return api;

    function targetBounds() {
        if (scene.step === "profile") {
            return foilBounds() ?? meshBounds() ?? scene.options.domainPreview ?? null;
        }

        if (scene.step === "mesh") {
            return scene.options.domainPreview ?? meshBounds() ?? foilBounds() ?? null;
        }

        return meshBounds() ?? scene.options.domainPreview ?? foilBounds() ?? null;
    }

    function foilBounds() {
        const previewPoints = scene.preview?.loops?.flatMap(loop => loop.points ?? []) ?? [];
        if (previewPoints.length) {
            return computePointBounds(previewPoints);
        }

        const surfacePoints = scene.bundle?.surfaces?.flatMap(surface => surface.samples ?? []) ?? [];
        return surfacePoints.length ? computePointBounds(surfacePoints) : null;
    }

    function meshBounds() {
        const bounds = scene.bundle?.bounds;
        return bounds
            ? { minX: bounds.minX, maxX: bounds.maxX, minY: bounds.minY, maxY: bounds.maxY }
            : null;
    }

    function fitToBounds(bounds) {
        const target = expandBounds(bounds, 0.08);
        if (!target) {
            scene.view = null;
            return;
        }

        const rect = canvas.getBoundingClientRect();
        const width = Math.max(320, Math.round(rect.width || canvas.width || 800));
        const height = Math.max(320, Math.round(rect.height || canvas.height || 720));
        const spanX = Math.max(target.maxX - target.minX, 1.0e-6);
        const spanY = Math.max(target.maxY - target.minY, 1.0e-6);
        scene.view = {
            centerX: 0.5 * (target.minX + target.maxX),
            centerY: 0.5 * (target.minY + target.maxY),
            scale: 0.88 * Math.min(width / spanX, height / spanY),
            width,
            height,
        };
        scene.lastSizeKey = `${width}x${height}`;
        canvas.style.cursor = "grab";
    }

    function drawScene() {
        const { context, width, height } = ctx2d(canvas);
        const bounds = targetBounds();
        if (!bounds) {
            emptyState.textContent = scene.step === "results"
                ? "Load or solve a bundle to inspect the fields."
                : "Define a profile to start previewing the section and mesh.";
            emptyState.classList.remove("hidden");
            colorbar.classList.add("hidden");
            return;
        }

        const sizeKey = `${width}x${height}`;
        if (!scene.view || scene.lastSizeKey !== sizeKey) {
            fitToBounds(bounds);
        }
        if (!scene.view) {
            return;
        }
        scene.view.width = width;
        scene.view.height = height;
        scene.lastSizeKey = sizeKey;

        emptyState.classList.add("hidden");
        drawBackdrop(context, width, height, scene.view, scene.step === "profile");

        const resultField = scene.step === "results"
            ? resolveField(scene.bundle, scene.options.scalarFieldId)
            : null;
        const showScalarField = scene.step === "results" && resultField && scene.options.scalarFieldId !== MESH_ONLY;

        if (scene.step === "mesh" && scene.options.domainPreview) {
            drawBoundsBox(context, scene.view, scene.options.domainPreview, "#8f8777", [8, 6], 1.4);
        }

        if (scene.step === "mesh" && scene.options.liveMeshPreview) {
            drawLiveMeshPreview(context, scene.view, scene.options.liveMeshPreview);
        }

        if (scene.bundle?.cells?.length && scene.step !== "profile") {
            if (showScalarField) {
                drawScalarCells(context, scene.view, scene.bundle.cells, resultField, scene.options.rangeMode, scene.options.cellOpacity ?? 0.95);
            } else {
                drawNeutralCells(context, scene.view, scene.bundle.cells, scene.step === "profile" ? "#f3eee3" : "#e7dece");
            }

            if (scene.step !== "profile" && (scene.options.showMesh ?? true)) {
                drawFaces(context, scene.view, scene.bundle.faces, scene.options.meshOpacity ?? 0.25, false);
            }

            if ((scene.options.showWalls ?? true) || scene.step !== "results") {
                drawFaces(context, scene.view, scene.bundle.faces?.filter(face => face.isWall), 0.92, true);
            }
        }

        if (scene.preview?.loops?.length) {
            const showOnlyPreview = scene.step === "profile" || !scene.bundle?.cells?.length;
            drawLoops(context, scene.view, scene.preview.loops, showOnlyPreview ? "#0d3b4d" : "rgba(13, 59, 77, 0.55)", showOnlyPreview ? 2.2 : 1.4);
        } else if (scene.bundle?.surfaces?.length) {
            drawSurfaceSeries(context, scene.view, scene.bundle.surfaces, scene.step === "profile" ? "#0d3b4d" : "rgba(13, 59, 77, 0.8)");
        }

        if ((scene.step === "mesh" || scene.step === "flow") && scene.options.angleGuides?.length) {
            for (const guide of scene.options.angleGuides) {
                drawArrow(context, scene.view, guide.from, guide.to, guide.color, guide.label, guide.dashed);
            }
        }

        updateColorbar(showScalarField ? resultField : null, scene.options.rangeMode);
    }

    function updateColorbar(field, rangeMode) {
        if (!field) {
            colorbar.classList.add("hidden");
            colorbar.innerHTML = "";
            return;
        }

        const [minimum, maximum] = resolveDisplayRange(field, rangeMode);
        colorbar.classList.remove("hidden");
        colorbar.innerHTML = `
            <span class="colorbar-label colorbar-max">${formatCompactNumber(maximum)}</span>
            <span class="colorbar-title">${field.displayName}</span>
            <span class="colorbar-label colorbar-min">${formatCompactNumber(minimum)}</span>
        `;
        colorbar.title = `${field.displayName} (${field.unit || "dimensionless"})`;
    }
}

function resolveField(bundle, fieldId) {
    if (!bundle || !fieldId || fieldId === MESH_ONLY) {
        return null;
    }

    return bundle.scalarFields?.find(field => field.id === fieldId) ?? null;
}

function resolveDisplayRange(field, rangeMode) {
    if (!field) {
        return [0, 1];
    }

    const finiteValues = (field.values ?? []).filter(value => Number.isFinite(value));
    if (!finiteValues.length) {
        return [field.minimum ?? 0, field.maximum ?? 1];
    }

    if (rangeMode === "percentile" && finiteValues.length > 8) {
        const low = percentile(finiteValues, 0.02);
        const high = percentile(finiteValues, 0.98);
        if (Number.isFinite(low) && Number.isFinite(high) && Math.abs(high - low) > 1.0e-12) {
            return [low, high];
        }
    }

    return [field.minimum, field.maximum];
}

function drawBackdrop(context, width, height, view, showGrid) {
    const gradient = context.createLinearGradient(0, 0, width, height);
    gradient.addColorStop(0, "#f6f2e7");
    gradient.addColorStop(1, "#fffdfa");
    context.fillStyle = gradient;
    context.fillRect(0, 0, width, height);

    if (!showGrid) {
        return;
    }

    const spacing = chooseGridSpacing(view.scale);
    const worldLeft = view.centerX - (width / 2) / view.scale;
    const worldRight = view.centerX + (width / 2) / view.scale;
    const worldBottom = view.centerY - (height / 2) / view.scale;
    const worldTop = view.centerY + (height / 2) / view.scale;

    context.strokeStyle = "rgba(43, 39, 32, 0.08)";
    context.lineWidth = 1;
    context.setLineDash([]);
    for (let x = Math.floor(worldLeft / spacing) * spacing; x <= worldRight; x += spacing) {
        const start = worldToScreen(view, { x, y: worldBottom });
        const end = worldToScreen(view, { x, y: worldTop });
        context.beginPath();
        context.moveTo(start.x, start.y);
        context.lineTo(end.x, end.y);
        context.stroke();
    }
    for (let y = Math.floor(worldBottom / spacing) * spacing; y <= worldTop; y += spacing) {
        const start = worldToScreen(view, { x: worldLeft, y });
        const end = worldToScreen(view, { x: worldRight, y });
        context.beginPath();
        context.moveTo(start.x, start.y);
        context.lineTo(end.x, end.y);
        context.stroke();
    }

    drawAxisLine(context, view, { x: 0, y: worldBottom }, { x: 0, y: worldTop });
    drawAxisLine(context, view, { x: worldLeft, y: 0 }, { x: worldRight, y: 0 });
}

function chooseGridSpacing(scale) {
    const targetPixels = 72;
    const raw = targetPixels / Math.max(scale, 1.0e-9);
    const exponent = Math.pow(10, Math.floor(Math.log10(raw)));
    const mantissa = raw / exponent;
    if (mantissa <= 1.5) return exponent;
    if (mantissa <= 3.5) return 2 * exponent;
    if (mantissa <= 7.5) return 5 * exponent;
    return 10 * exponent;
}

function drawAxisLine(context, view, start, end) {
    const a = worldToScreen(view, start);
    const b = worldToScreen(view, end);
    context.strokeStyle = "rgba(43, 39, 32, 0.16)";
    context.lineWidth = 1.1;
    context.beginPath();
    context.moveTo(a.x, a.y);
    context.lineTo(b.x, b.y);
    context.stroke();
}

function drawBoundsBox(context, view, bounds, color, dash, width) {
    const min = worldToScreen(view, { x: bounds.minX, y: bounds.minY });
    const max = worldToScreen(view, { x: bounds.maxX, y: bounds.maxY });
    context.save();
    context.strokeStyle = color;
    context.lineWidth = width;
    context.setLineDash(dash ?? []);
    context.strokeRect(min.x, max.y, Math.max(1, max.x - min.x), Math.max(1, min.y - max.y));
    context.restore();
}

function drawLiveMeshPreview(context, view, preview) {
    const bounds = preview?.bounds;
    const cellSize = preview?.cellSize;
    if (!bounds || !Number.isFinite(cellSize) || !(cellSize > 0)) {
        return;
    }

    context.save();
    context.strokeStyle = "rgba(26, 95, 122, 0.12)";
    context.lineWidth = 1;
    context.setLineDash([]);

    for (let x = bounds.minX; x <= bounds.maxX + (0.5 * cellSize); x += cellSize) {
        const start = worldToScreen(view, { x, y: bounds.minY });
        const end = worldToScreen(view, { x, y: bounds.maxY });
        context.beginPath();
        context.moveTo(start.x, start.y);
        context.lineTo(end.x, end.y);
        context.stroke();
    }

    for (let y = bounds.minY; y <= bounds.maxY + (0.5 * cellSize); y += cellSize) {
        const start = worldToScreen(view, { x: bounds.minX, y });
        const end = worldToScreen(view, { x: bounds.maxX, y });
        context.beginPath();
        context.moveTo(start.x, start.y);
        context.lineTo(end.x, end.y);
        context.stroke();
    }

    context.restore();
}

function drawNeutralCells(context, view, cells, fillStyle) {
    context.save();
    context.fillStyle = fillStyle;
    for (const cell of cells) {
        fillPolygon(context, view, cell.vertices);
        context.fill();
    }
    context.restore();
}

function drawScalarCells(context, view, cells, field, rangeMode, opacity) {
    const values = field.values ?? [];
    const [minimum, maximum] = resolveDisplayRange(field, rangeMode);
    const span = Math.max(maximum - minimum, 1.0e-12);
    context.save();
    context.globalAlpha = opacity;
    cells.forEach((cell, index) => {
        const value = values[index];
        const normalized = Number.isFinite(value)
            ? Math.min(1, Math.max(0, (value - minimum) / span))
            : 0;
        const [r, g, b] = scalarColor(normalized);
        context.fillStyle = `rgb(${Math.round(255 * r)}, ${Math.round(255 * g)}, ${Math.round(255 * b)})`;
        fillPolygon(context, view, cell.vertices);
        context.fill();
    });
    context.restore();
}

function drawFaces(context, view, faces, opacity, wallsOnly) {
    const items = faces ?? [];
    context.save();
    for (const face of items) {
        if (wallsOnly && !face.isWall) {
            continue;
        }

        const a = worldToScreen(view, { x: face.startX, y: face.startY });
        const b = worldToScreen(view, { x: face.endX, y: face.endY });
        context.strokeStyle = face.isWall ? `rgba(13, 59, 77, ${opacity})` : `rgba(70, 58, 38, ${opacity})`;
        context.lineWidth = face.isWall ? 2.2 : 0.8;
        context.beginPath();
        context.moveTo(a.x, a.y);
        context.lineTo(b.x, b.y);
        context.stroke();
    }
    context.restore();
}

function drawLoops(context, view, loops, color, lineWidth) {
    context.save();
    context.strokeStyle = color;
    context.lineWidth = lineWidth;
    for (const loop of loops) {
        strokePolyline(context, view, loop.points, true);
    }
    context.restore();
}

function drawSurfaceSeries(context, view, surfaces, color) {
    context.save();
    context.strokeStyle = color;
    context.lineWidth = 1.8;
    for (const surface of surfaces) {
        strokePolyline(context, view, surface.samples, false);
    }
    context.restore();
}

function drawArrow(context, view, from, to, color, label, dashed = false) {
    const a = worldToScreen(view, from);
    const b = worldToScreen(view, to);
    const dx = b.x - a.x;
    const dy = b.y - a.y;
    const length = Math.max(Math.sqrt((dx * dx) + (dy * dy)), 1.0e-6);
    const ux = dx / length;
    const uy = dy / length;
    const head = Math.min(16, 0.24 * length);

    context.save();
    context.strokeStyle = color;
    context.fillStyle = color;
    context.lineWidth = 2.2;
    context.setLineDash(dashed ? [8, 6] : []);
    context.beginPath();
    context.moveTo(a.x, a.y);
    context.lineTo(b.x, b.y);
    context.stroke();
    context.setLineDash([]);

    context.beginPath();
    context.moveTo(b.x, b.y);
    context.lineTo(b.x - (head * (ux + 0.35 * uy)), b.y - (head * (uy - 0.35 * ux)));
    context.lineTo(b.x - (head * (ux - 0.35 * uy)), b.y - (head * (uy + 0.35 * ux)));
    context.closePath();
    context.fill();

    context.font = "12px Segoe UI";
    context.fillText(label, b.x + 6, b.y - 6);
    context.restore();
}

function fillPolygon(context, view, vertices) {
    const points = vertices ?? [];
    if (points.length < 3) {
        return;
    }

    context.beginPath();
    points.forEach((point, index) => {
        const mapped = worldToScreen(view, point);
        if (index === 0) {
            context.moveTo(mapped.x, mapped.y);
        } else {
            context.lineTo(mapped.x, mapped.y);
        }
    });
    context.closePath();
}

function strokePolyline(context, view, points, closed) {
    const samples = points ?? [];
    if (!samples.length) {
        return;
    }

    context.beginPath();
    samples.forEach((point, index) => {
        const mapped = worldToScreen(view, point);
        if (index === 0) {
            context.moveTo(mapped.x, mapped.y);
        } else {
            context.lineTo(mapped.x, mapped.y);
        }
    });
    if (closed) {
        context.closePath();
    }
    context.stroke();
}

function worldToScreen(view, point) {
    return {
        x: (view.width / 2) + ((point.x - view.centerX) * view.scale),
        y: (view.height / 2) - ((point.y - view.centerY) * view.scale),
    };
}

function screenToWorld(view, point) {
    return {
        x: view.centerX + ((point.x - (view.width / 2)) / view.scale),
        y: view.centerY - ((point.y - (view.height / 2)) / view.scale),
    };
}

function expandBounds(bounds, ratio) {
    if (!bounds) {
        return null;
    }

    const spanX = Math.max(bounds.maxX - bounds.minX, 1.0e-6);
    const spanY = Math.max(bounds.maxY - bounds.minY, 1.0e-6);
    return {
        minX: bounds.minX - (ratio * spanX),
        maxX: bounds.maxX + (ratio * spanX),
        minY: bounds.minY - (ratio * spanY),
        maxY: bounds.maxY + (ratio * spanY),
    };
}

function sameBounds(left, right) {
    if (!left && !right) {
        return true;
    }
    if (!left || !right) {
        return false;
    }

    return Math.abs(left.minX - right.minX) <= 1.0e-9
        && Math.abs(left.maxX - right.maxX) <= 1.0e-9
        && Math.abs(left.minY - right.minY) <= 1.0e-9
        && Math.abs(left.maxY - right.maxY) <= 1.0e-9;
}

function formatCompactNumber(value) {
    if (!Number.isFinite(value)) {
        return "n/a";
    }
    if (Math.abs(value) >= 1000 || (Math.abs(value) > 0 && Math.abs(value) < 0.001)) {
        return value.toExponential(2);
    }
    return value.toFixed(3);
}

function renderProfileDiagnostics(preview, localDiagnostics) {
    const meta = byId("profilePreviewMeta");
    const diagnosticsHost = byId("profilePreviewDiagnostics");
    const diagnostics = [
        ...(preview?.diagnostics ?? []),
        ...localDiagnostics,
    ];

    if (preview) {
        meta.innerHTML = [
            ["Display Name", preview.displayName],
            ["Case Id", preview.caseId],
            ["Accepted", preview.accepted ? "Yes" : "No"],
            ["Chord", `${formatNumber(preview.physicalChordMillimeters)} mm`],
            ["Elements", preview.loops.length],
        ].map(([key, value]) => `<div class="derived-label">${key}</div><div class="derived-value">${value}</div>`).join("");
    } else {
        meta.innerHTML = `<div class="derived-label">Preview</div><div class="derived-value">Waiting for valid profile input.</div>`;
    }

    diagnosticsHost.innerHTML = diagnostics.length
        ? diagnostics.map(diagnostic => `
            <div class="warning-item severity-${String(diagnostic.severity).toLowerCase()}">
                <strong>${diagnostic.severity}</strong> - ${diagnostic.message}
            </div>
        `).join("")
        : `<div class="warning-item severity-info">No parsing issues detected.</div>`;
}

function updateDerivedOperatingSummary() {
    const host = byId("operatingSummary");
    if (!host) {
        return;
    }

    const speed = numericValue("speedInput", 35);
    const chordMeters = numericValue("physicalChordMillimetersInput", 1000) / 1000.0;
    const staticTemperatureKelvin = numericValue("staticTemperatureInput", 15) + 273.15;
    const mediumId = byId("mediumKindInput").value || "air";
    const pressure = byId("pressureInputKindInput").value === "altitude"
        ? isaPressure(numericValue("altitudeInput", 0))
        : numericValue("staticPressureInput", 101325);

    let density;
    let viscosity;
    let speedOfSound;

    if (mediumId === "water") {
        density = 997.0;
        viscosity = 8.9e-4;
        speedOfSound = 1480.0;
    } else if (mediumId === "seawater") {
        density = 1025.0;
        viscosity = 1.08e-3;
        speedOfSound = 1530.0;
    } else if (mediumId === "ethanol") {
        density = 789.0;
        viscosity = 1.074e-3;
        speedOfSound = 1160.0;
    } else if (mediumId === "glycerin") {
        density = 1261.0;
        viscosity = 1.49;
        speedOfSound = 1900.0;
    } else if (mediumId === "kerosene") {
        density = 810.0;
        viscosity = 1.64e-3;
        speedOfSound = 1320.0;
    } else {
        const gas = gasDefinition(mediumId);
        density = pressure / (gas.R * staticTemperatureKelvin);
        viscosity = gas.muRef
            * Math.pow(staticTemperatureKelvin / gas.tRef, 1.5)
            * ((gas.tRef + gas.sutherland) / (staticTemperatureKelvin + gas.sutherland));
        speedOfSound = Math.sqrt(gas.gamma * gas.R * staticTemperatureKelvin);
    }

    const reynolds = density * speed * chordMeters / viscosity;
    const mach = speed / speedOfSound;
    host.innerHTML = [
        ["Density", `${formatNumber(density)} kg/m^3`],
        ["Viscosity", `${viscosity.toExponential(4)} Pa*s`],
        ["Speed Of Sound", `${formatNumber(speedOfSound)} m/s`],
        ["Mach", formatNumber(mach)],
        ["Reynolds", reynolds.toExponential(4)],
        ["Pressure", `${formatNumber(pressure)} Pa`],
        ["Temperature", `${formatNumber(staticTemperatureKelvin)} K`],
    ].map(([key, value]) => `<div class="derived-label">${key}</div><div class="derived-value">${value}</div>`).join("");
}

function applyWorkflowConfig(payload) {
    const values = payload.settings ?? payload;
    Object.entries(values).forEach(([key, value]) => {
        if (key === "__displayNameTouched") {
            state.displayNameTouched = Boolean(value);
            return;
        }

        const input = document.getElementById(key);
        if (!(input instanceof HTMLInputElement || input instanceof HTMLSelectElement || input instanceof HTMLTextAreaElement)) {
            return;
        }

        if (input.type === "checkbox") {
            input.checked = Boolean(value);
        } else {
            input.value = `${value}`;
        }
    });

    document.querySelectorAll(".double-track-input input[type='number']").forEach(input => syncDoubleTrackPair(input));
    ["alphaInput", "alphaEndInput", "meshAlphaInput", "meshAlphaEndInput"].forEach(id => {
        const input = document.getElementById(id);
        if (input instanceof HTMLInputElement) {
            syncLinkedAoaInputs(input);
        }
    });
    populateMediumOptions();
    updateConditionalSections();
    updateDerivedOperatingSummary();
    renderLibraryPicker();
    renderToolbar();
}
