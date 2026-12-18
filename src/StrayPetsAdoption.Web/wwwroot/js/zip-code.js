// ZIP code fields ([data-zip-code]): when the field is left, spaces are removed and full-width digits become ASCII,
// exactly as the server does before it checks and stores the code (Services/Addresses/PhilippineZipCode.cs). The
// server stays the judge; this only shows the member the value that will be saved.
(function (root) {
    "use strict";

    const LENGTH = 4;
    // The range PHLPost assigns, as PhilippineZipCode.MinValue/MaxValue on the server (0000 and 9999 are not codes).
    const MIN_VALUE = 400;
    const MAX_VALUE = 9899;

    /** Spaces removed and full-width digits (０-９) made ASCII; "" when nothing is left. */
    function normalizeZip(value) {
        return String(value ?? "")
            .replace(/[０-９]/g, d => String.fromCharCode(d.charCodeAt(0) - 0xFF10 + 0x30))
            .replace(/\s+/g, "");
    }

    /** Four ASCII digits once normalized, within the range PHLPost assigns. */
    function isValidZip(value) {
        const normalized = normalizeZip(value);
        if (!new RegExp(`^[0-9]{${LENGTH}}$`).test(normalized)) return false;
        const number = Number(normalized);
        return number >= MIN_VALUE && number <= MAX_VALUE;
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { normalizeZip, isValidZip, LENGTH, MIN_VALUE, MAX_VALUE };
    }

    if (typeof document === "undefined") return;

    document.querySelectorAll("[data-zip-code]").forEach(input => {
        const tidy = () => {
            const normalized = normalizeZip(input.value);
            if (normalized !== input.value) input.value = normalized;
        };
        input.addEventListener("blur", tidy);
        input.form?.addEventListener("submit", tidy);
    });
})(typeof window !== "undefined" ? window : globalThis);
