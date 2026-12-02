// Turns the four address text boxes (data-address-level="region|province|city|barangay") into cascading
// dropdowns filled from /Address/*. Without JavaScript, or if a lookup fails, the text boxes stay as they are.
(function () {
    "use strict";

    const levels = ["region", "province", "city", "barangay"];
    const urls = { province: "/Address/Provinces/", city: "/Address/Cities/", barangay: "/Address/Barangays/" };
    const inputs = Object.fromEntries(levels.map(level => [level, document.querySelector(`[data-address-level="${level}"]`)]));
    if (levels.some(level => !inputs[level])) {
        return;
    }

    // Same idea as the server's matching: case, accents and "City of" do not matter.
    const key = text => (text || "")
        .normalize("NFD").replace(/[̀-ͯ]/g, "")
        .toLowerCase().trim()
        .replace(/^city of /, "").replace(/ city$/, "")
        .replace(/\s+/g, " ");

    async function fetchJson(url) {
        const response = await fetch(url, { headers: { Accept: "application/json" } });
        if (!response.ok) {
            throw new Error(`${url}: ${response.status}`);
        }
        return response.json();
    }

    function toSelect(input) {
        const select = document.createElement("select");
        select.id = input.id;
        select.name = input.name;
        select.className = "form-select";
        select.required = input.required;
        for (const attribute of input.getAttributeNames().filter(name => name.startsWith("data-") || name.startsWith("aria-"))) {
            select.setAttribute(attribute, input.getAttribute(attribute));
        }
        input.replaceWith(select);
        return select;
    }

    function fill(select, options, wanted, placeholder) {
        select.replaceChildren(new Option(placeholder, ""));
        for (const option of options) {
            // Lookups return { code, name } objects, except barangays, which are names.
            const name = typeof option === "string" ? option : option.name;
            const item = new Option(name, name);
            if (typeof option !== "string") {
                item.dataset.code = option.code;
            }
            select.add(item);
        }
        select.disabled = options.length === 0;
        const exact = [...select.options].find(o => o.value && o.value === wanted);
        const loose = [...select.options].filter(o => o.value && key(o.value) === key(wanted));
        const match = exact || (loose.length === 1 ? loose[0] : null);
        select.value = match ? match.value : "";
    }

    async function start() {
        const wanted = Object.fromEntries(levels.map(level => [level, inputs[level].value]));
        const regions = await fetchJson("/Address/Regions");
        const selects = Object.fromEntries(levels.map(level => [level, toSelect(inputs[level])]));
        const placeholders = { region: "Choose a region", province: "Choose a province or NCR district", city: "Choose a city or municipality", barangay: "Choose a barangay" };

        async function load(index, keep) {
            const level = levels[index];
            const parent = selects[levels[index - 1]];
            const code = parent.selectedOptions[0]?.dataset.code;
            for (const lower of levels.slice(index)) {
                fill(selects[lower], [], "", placeholders[lower]);
            }
            if (!code) {
                return;
            }
            fill(selects[level], await fetchJson(urls[level] + encodeURIComponent(code)), keep ? wanted[level] : "", placeholders[level]);
            if (index < levels.length - 1 && selects[level].value) {
                await load(index + 1, keep);
            }
        }

        fill(selects.region, regions, wanted.region, placeholders.region);
        await load(1, true);
        levels.slice(0, -1).forEach((level, index) =>
            selects[level].addEventListener("change", () => load(index + 1, false).catch(console.error)));
    }

    start().catch(error => console.error("Address lists are unavailable; the text boxes stay.", error));
})();
