// ZIP code fields ([data-zip-code]): when the field is left, spaces are removed and full-width digits become ASCII,
// exactly as the server does before it checks and stores the code (Services/Addresses/PhilippineZipCode.cs). The
// server stays the judge; this only shows the member the value that will be saved.
(function (root) {
    "use strict";

    const LENGTH = 4;

    /** Spaces removed and full-width digits (０-９) made ASCII; "" when nothing is left. */
    function normalizeZip(value) {
        return String(value ?? "")
            .replace(/[０-９]/g, d => String.fromCharCode(d.charCodeAt(0) - 0xFF10 + 0x30))
            .replace(/\s+/g, "");
    }

    /** Four ASCII digits once normalized, as PHLPost ZIP codes are. */
    function isValidZip(value) {
        return new RegExp(`^[0-9]{${LENGTH}}$`).test(normalizeZip(value));
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { normalizeZip, isValidZip, LENGTH };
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
