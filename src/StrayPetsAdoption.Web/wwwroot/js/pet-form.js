// Listing form (Views/Shared/_PetFormBasics.cshtml): the Species pills, the species-dependent Age group list, the
// Age information choice that shows, relabels or hides the months box, and a preview of the age line adopters see.
// The age rules mirror Services/Pets/PetAge.cs; keep the two in step.
(function (root) {
    "use strict";

    const AGE_GROUPS = {
        Dog: ["Puppy", "Young", "Adult", "Senior", "Unknown"],
        Cat: ["Kitten", "Young", "Adult", "Senior", "Unknown"],
        Other: ["Baby", "Young", "Adult", "Senior", "Unknown"],
    };
    const BABY_STAGES = ["Puppy", "Kitten", "Baby"];

    /** The age groups that fit a species; any species but Dog and Cat gets the general list. */
    function ageGroupsFor(species) {
        return (Object.prototype.hasOwnProperty.call(AGE_GROUPS, species) ? AGE_GROUPS[species] : AGE_GROUPS.Other).slice();
    }

    /**
     * The age group to keep when the species changes: the same one if it fits, the new species' baby stage for a
     * baby stage (Puppy becomes Kitten), otherwise none.
     */
    function carryAgeGroup(current, species) {
        const groups = ageGroupsFor(species);
        if (!current) return "";
        if (groups.includes(current)) return current;
        return BABY_STAGES.includes(current) ? groups[0] : "";
    }

    /** Whether the months box shows and is required, and its label, for an Age information value. */
    function monthsField(ageInformation) {
        const needed = ageInformation === "Known" || ageInformation === "Estimated";
        return {
            visible: needed,
            required: needed,
            label: ageInformation === "Estimated" ? "Estimated age (months)" : "Age (months)",
        };
    }

    /** The pressed state of one pill when `selected` is the chosen value. */
    function pillState(value, selected) {
        const on = value === selected;
        return { selected: on, pressed: on ? "true" : "false" };
    }

    /** Arrow keys move between pills, wrapping; Home and End jump to the ends. -1 for any other key. */
    function nextPillIndex(index, key, count) {
        if (count <= 0) return -1;
        switch (key) {
            case "ArrowRight": case "ArrowDown": return (index + 1) % count;
            case "ArrowLeft": case "ArrowUp": return (index - 1 + count) % count;
            case "Home": return 0;
            case "End": return count - 1;
            default: return -1;
        }
    }

    /** "2 months", "1 month", "1 year 3 months": PetDisplay.Age. */
    function ageSpan(months) {
        const years = Math.floor(months / 12);
        const rest = months % 12;
        const parts = [];
        if (years > 0) parts.push(years === 1 ? "1 year" : `${years} years`);
        if (rest > 0 || years === 0) parts.push(rest === 1 ? "1 month" : `${rest} months`);
        return parts.join(" ");
    }

    function parseMonths(value) {
        if (value === null || value === undefined || String(value).trim() === "") return null;
        const n = Number(value);
        return Number.isInteger(n) && n >= 0 ? n : null;
    }

    /** The age part adopters see: "Puppy · 2 months old", "Puppy · Exact age unknown", "Age unknown". */
    function ageText(group, ageInformation, months) {
        const parts = [];
        if (group && group !== "Unknown") parts.push(group);
        const m = parseMonths(months);
        if ((ageInformation === "Known" || ageInformation === "Estimated") && m !== null) {
            parts.push(ageInformation === "Estimated" ? `Approximately ${ageSpan(m)} old` : `${ageSpan(m)} old`);
        } else {
            parts.push(parts.length === 0 && ageInformation === "Unknown" ? "Age unknown" : "Exact age unknown");
        }
        return parts.join(" · ");
    }

    /** The full line: "Dog · Puppy · 2 months old", or "Dog · Exact age unknown" when nothing is known. */
    function describeAge(species, group, ageInformation, months) {
        if (!species) return "";
        const age = ageText(group, ageInformation, months);
        return `${species} · ${age === "Age unknown" ? "Exact age unknown" : age}`;
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { ageGroupsFor, carryAgeGroup, monthsField, pillState, nextPillIndex, ageText, describeAge };
    }

    if (typeof document === "undefined") return;

    document.querySelectorAll("[data-pet-age]").forEach(section => {
        const speciesInput = section.querySelector("[data-species-input]");
        const pills = Array.from(section.querySelectorAll("[data-species-pill]"));
        const groupSelect = section.querySelector("[data-age-group-select]");
        const infoRadios = Array.from(section.querySelectorAll("[data-age-info]"));
        const monthsWrap = section.querySelector("[data-months-field]");
        const monthsInput = monthsWrap?.querySelector("input");
        const monthsLabel = monthsWrap?.querySelector("label");
        const preview = section.querySelector("[data-age-preview]");
        const previewText = preview?.querySelector("[data-age-preview-text]");
        if (!speciesInput || pills.length === 0 || !groupSelect) return;

        const currentInfo = () => infoRadios.find(r => r.checked)?.value || "";

        const renderPills = () => {
            pills.forEach(pill => {
                const state = pillState(pill.dataset.speciesPill, speciesInput.value);
                pill.setAttribute("aria-pressed", state.pressed);
                pill.classList.toggle("is-selected", state.selected);
            });
        };

        const renderGroups = () => {
            const keep = carryAgeGroup(groupSelect.value, speciesInput.value);
            const placeholder = groupSelect.querySelector("option[value='']");
            groupSelect.replaceChildren();
            if (placeholder) groupSelect.appendChild(placeholder);
            ageGroupsFor(speciesInput.value).forEach(group => {
                const option = document.createElement("option");
                option.value = group;
                option.textContent = group;
                groupSelect.appendChild(option);
            });
            groupSelect.value = keep;
        };

        const renderMonths = () => {
            if (!monthsWrap || !monthsInput) return;
            const field = monthsField(currentInfo());
            monthsWrap.hidden = !field.visible;
            monthsInput.required = field.required;
            if (monthsLabel) monthsLabel.textContent = field.label;
            if (!field.visible) monthsInput.value = ""; // an unknown age has no months to send
        };

        const renderPreview = () => {
            if (!preview || !previewText) return;
            const line = describeAge(speciesInput.value, groupSelect.value, currentInfo(), monthsInput?.value);
            previewText.textContent = line;
            preview.hidden = line === "";
        };

        const choose = value => {
            if (speciesInput.value === value) return;
            speciesInput.value = value;
            renderPills();
            renderGroups();
            renderPreview();
            // Other scripts (the cat-only FIV/FeLV field in feed.js) listen for the change.
            speciesInput.dispatchEvent(new Event("change", { bubbles: true }));
        };

        pills.forEach((pill, index) => {
            pill.addEventListener("click", () => choose(pill.dataset.speciesPill));
            pill.addEventListener("keydown", event => {
                const next = nextPillIndex(index, event.key, pills.length);
                if (next < 0) return;
                event.preventDefault();
                pills[next].focus();
            });
        });
        infoRadios.forEach(radio => radio.addEventListener("change", () => { renderMonths(); renderPreview(); }));
        groupSelect.addEventListener("change", renderPreview);
        monthsInput?.addEventListener("input", renderPreview);

        // The server already rendered the state of a returned form; this only keeps everything consistent.
        renderPills();
        renderMonths();
        renderPreview();
    });
})(typeof window !== "undefined" ? window : globalThis);
