const pluginId = "CD893C24-B59E-4060-87B2-184070E1BF68";

function generateCheckboxList(page, items, selectedItems, containerId) {
    const container = page.querySelector('#' + containerId);
    const selected = selectedItems || [];
    const fragment = document.createDocumentFragment();
    for (const item of items || []) {
        const label = document.createElement("label");
        label.className = "emby-checkbox-label";

        // Built with properties rather than markup so names containing ", < or &
        // render and round-trip unchanged.
        // The is option is what upgrades native customized built-ins; the attribute
        // keeps the polyfill and [is="emby-checkbox"] CSS selectors working.
        const input = document.createElement("input", { is: "emby-checkbox" });
        input.setAttribute("is", "emby-checkbox");
        input.type = "checkbox";
        input.value = item.Value;
        input.checked = selected.includes(item.Value);

        const span = document.createElement("span");
        span.className = "checkboxLabel";
        span.textContent = item.Text;

        label.appendChild(input);
        label.appendChild(span);
        fragment.appendChild(label);
    }
    container.innerHTML = "";
    container.appendChild(fragment);
}

async function populateLibraries(page, config) {
    const response = await window.ApiClient.getVirtualFolders();
    const tvLibraries = response.filter((item) => item.CollectionType === undefined || item.CollectionType === "tvshows" || item.CollectionType === "movies");
    const libraryNames = tvLibraries.map(lib => ({ Value: lib.Name, Text: lib.Name }));
    generateCheckboxList(page, libraryNames, config.SelectedSubtitlesLibraries, "librarySubtitlesCheckboxes");
    generateCheckboxList(page, libraryNames, config.SelectedAttachmentsLibraries, "libraryAttachmentsCheckboxes");
}

function toggleMode(page, isAdvanced) {
    const easyModeSection = page.querySelector('#easyModeSection');
    const codecsDetails = page.querySelector('#codecsDetails');

    if (isAdvanced) {
        easyModeSection.style.display = 'none';
        codecsDetails.style.display = 'block';
    } else {
        easyModeSection.style.display = 'block';
        codecsDetails.style.display = 'none';
    }
}

function getChecked(root, wrapperId) {
    const nodes = root.querySelector('#' + wrapperId).querySelectorAll('input:checked');
    return Array.from(nodes, node => node.value);
}

function onRequestError(err) {
    console.error('[SubtitleExtract] configuration request failed', err);
    if (err instanceof Response) {
        // processErrorResponse hides the loading spinner itself.
        Dashboard.processErrorResponse(err);
    } else {
        Dashboard.hideLoadingMsg();
        Dashboard.alert(String(err));
    }
}

// The dashboard calls this once per page element it creates; a cached view that
// is shown again only receives another viewshow, so listeners are bound once.
export default function (view) {
    const submitButton = view.querySelector('.extractorConfigurationForm button[type="submit"]');

    // Saving writes every field from the form, so it must only be possible once the
    // form reflects the stored config. Otherwise a failed or unfinished load would
    // overwrite the saved settings with the blank defaults.
    let loaded = false;
    function setLoaded(value) {
        loaded = value;
        submitButton.disabled = !value;
    }

    view.addEventListener('viewshow', function () {
        setLoaded(false);
        Dashboard.showLoadingMsg();

        ApiClient.getPluginConfiguration(pluginId).then(async function (config) {
            view.querySelector('#chkEnableDuringScan').checked = !!config.ExtractionDuringLibraryScan;
            view.querySelector('#chkTextSubtitles').checked = !!config.IncludeTextSubtitles;
            view.querySelector('#chkGraphicalSubtitles').checked = !!config.IncludeGraphicalSubtitles;
            view.querySelector('#chkAdvancedMode').checked = !!config.IsAdvancedMode;

            generateCheckboxList(view, config.AllSubtitleCodecs, config.SelectedCodecs, "includedCodecsCheckboxes");

            const isAdvanced = config.IsAdvancedMode === true;
            toggleMode(view, isAdvanced);

            await populateLibraries(view, config);

            setLoaded(true);
            Dashboard.hideLoadingMsg();
        }).catch(onRequestError);
    });

    view.querySelector('.extractorConfigurationForm').addEventListener('submit', function (e) {
        e.preventDefault();

        if (!loaded) {
            return;
        }

        Dashboard.showLoadingMsg();

        const form = e.currentTarget;

        ApiClient.getPluginConfiguration(pluginId).then(function (config) {
            config.ExtractionDuringLibraryScan = form.querySelector('#chkEnableDuringScan').checked;
            config.IncludeTextSubtitles = form.querySelector('#chkTextSubtitles').checked;
            config.IncludeGraphicalSubtitles = form.querySelector('#chkGraphicalSubtitles').checked;
            config.IsAdvancedMode = form.querySelector('#chkAdvancedMode').checked;
            config.SelectedSubtitlesLibraries = getChecked(form, 'librarySubtitlesCheckboxes');
            config.SelectedAttachmentsLibraries = getChecked(form, 'libraryAttachmentsCheckboxes');
            config.SelectedCodecs = getChecked(form, 'includedCodecsCheckboxes');

            return ApiClient.updatePluginConfiguration(pluginId, config).then(Dashboard.processPluginConfigurationUpdateResult);
        }).catch(onRequestError);
    });

    view.querySelector('#chkAdvancedMode').addEventListener('change', function (e) {
        const isAdvanced = e.target.checked;
        toggleMode(view, isAdvanced);
    });
}
