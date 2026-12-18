// ZIP code hints on address forms (Views/Shared/_PostalCodeHint.cshtml): when the city or municipality changes, asks
// /Address/PostalCode for the PHLPost code and decides what to do with the ZIP field exactly as the server does
// (PostalCodeAdvice in Services/Addresses/PostalCodeHints.cs). The member's own code always wins: a hint fills only
// an empty field or one still holding an earlier hint, and the hidden PostalCodeFromHint field records which it is.
(function (root) {
    "use strict";

    /** Spaces removed and full-width digits made ASCII, as PhilippineZipCode.Normalize does. */
    function normalize(value) {
        return String(value ?? "")
            .replace(/[０-９]/g, d => String.fromCharCode(d.charCodeAt(0) - 0xFF10 + 0x30))
            .replace(/\s+/g, "");
    }

    /**
     * What to do with the field: "none" (no hint), "clear" (no hint, and the field holds an earlier hint, not the
     * member's code), "fill", "matches", "suggest" (keep the member's code, offer the hint) or "choose" (several codes).
     */
    function advise(current, fromHint, hint) {
        const typed = normalize(current);
        const codes = hint && hint.found ? (hint.zipCodes || []) : [];
        if (codes.length === 0) return { kind: typed !== "" && fromHint ? "clear" : "none" };
        if (typed !== "" && codes.includes(typed)) return { kind: "matches" };
        if (!hint.zipCode) return { kind: "choose" };
        return { kind: typed === "" || fromHint ? "fill" : "suggest", value: hint.zipCode };
    }

    /** The help text and the codes offered as "Use ..." buttons, matching the server's partial. */
    function describe(kind, hint, fromHint) {
        const place = hint && hint.cityOrMunicipality;
        switch (kind) {
            case "matches": return { text: fromHint ? `Filled in from PHLPost for ${place}. Change it if your area has its own code.` : `Matches PHLPost's code for ${place}.`, apply: [] };
            case "suggest": return { text: `PHLPost lists ${hint.zipCode} for ${place}. Keep yours if your area has its own code.`, apply: [hint.zipCode] };
            case "fill": return { text: `PHLPost lists ${hint.zipCode} for ${place}.`, apply: [hint.zipCode] };
            case "choose": return { text: `PHLPost lists several codes for ${place}. Choose yours:`, apply: hint.zipCodes.slice() };
            default: return { text: "4 digits.", apply: [] };
        }
    }

    /** The hint endpoint's address for the names chosen; null until a city or municipality is chosen. */
    function hintUrl(base, region, province, city) {
        if (!base || !city) return null;
        const query = new URLSearchParams({ region: region || "", province: province || "", city });
        return `${base}${base.includes("?") ? "&" : "?"}${query}`;
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { normalize, advise, describe, hintUrl };
    }

    if (typeof document === "undefined") return;

    // Every address form renders the shared _PostalCodeHint partial: its help block carries the endpoint and the
    // form's barangay rule, so a form needs no attributes of its own to get the same fill-in behaviour.
    document.querySelectorAll("[data-postal-hint]").forEach(help => {
        const form = help.closest("form");
        const zip = form?.querySelector("[data-zip-code]");
        const state = form?.querySelector("[data-postal-hint-state]");
        const text = help.querySelector("[data-postal-hint-text]");
        const actions = help.querySelector("[data-postal-hint-actions]");
        if (!form || !zip || !state || !text || !actions || !help.dataset.postalHintUrl) return;

        const level = name => form.querySelector(`[data-address-level="${name}"]`);
        const fromHint = () => String(state.value).toLowerCase() === "true";
        const setFromHint = value => { state.value = value ? "true" : "false"; };
        let hint = null;
        let request = 0;

        const render = () => {
            const advice = advise(zip.value, fromHint(), hint);
            const shown = describe(advice.kind === "clear" ? "none" : advice.kind, hint, fromHint());
            text.textContent = shown.text;
            actions.replaceChildren(...shown.apply.map(code => {
                const button = document.createElement("button");
                button.type = "button";
                button.className = "btn btn-link btn-sm p-0 me-2 align-baseline";
                button.dataset.postalHintApply = code;
                button.textContent = `Use ${code}`;
                return button;
            }));
        };

        // The profile saves a ZIP code only with a barangay, so there a hint fills nothing until one is chosen.
        const mayFill = () => help.dataset.postalHintNeedsBarangay !== "true" || Boolean(level("barangay")?.value);

        const decide = () => {
            const advice = advise(zip.value, fromHint(), hint);
            if (advice.kind === "fill" && mayFill()) {
                zip.value = advice.value;
                setFromHint(true);
            } else if (advice.kind === "clear") {
                zip.value = ""; // an earlier hint for another place, never a code the member typed
                setFromHint(false);
            }
            render();
        };

        const lookUp = async () => {
            const url = hintUrl(help.dataset.postalHintUrl, level("region")?.value, level("province")?.value, level("city")?.value);
            const mine = ++request;
            if (!url) { hint = null; decide(); return; }
            try {
                const response = await fetch(url, { headers: { Accept: "application/json" } });
                const body = response.ok ? await response.json() : null;
                if (mine !== request) return; // a newer choice was made meanwhile
                hint = body;
                decide();
            } catch {
                // No hint is fine: the field works as before.
            }
        };

        form.addEventListener("change", event => {
            if (event.target.matches?.('[data-address-level="city"], [data-address-level="province"], [data-address-level="region"]')) {
                lookUp();
            } else if (event.target.matches?.('[data-address-level="barangay"]') && hint) {
                decide(); // a barangay was just chosen: an empty field may take the hint now
            }
        });
        zip.addEventListener("input", () => { setFromHint(false); render(); }); // typed: the member's code from now on
        actions.addEventListener("click", event => {
            const code = event.target.closest?.("[data-postal-hint-apply]")?.dataset.postalHintApply;
            if (!code) return;
            zip.value = code;
            setFromHint(true);
            render();
        });

        if (level("city")?.value) lookUp();
    });
})(typeof window !== "undefined" ? window : globalThis);
