// Restricts Philippine mobile number inputs ([data-ph-mobile-input]) to digits only and at most 11 digits,
// and validates the 11-digit 09XXXXXXXXX format on the client alongside jQuery unobtrusive validation.
(function (root) {
    "use strict";

    const MAX_LENGTH = 11;
    const PH_MOBILE_PATTERN = /^09\d{9}$/;
    const REQUIRED_MESSAGE = "Enter your telephone number.";
    const INVALID_MESSAGE = "Enter a valid 11-digit Philippine mobile number (e.g. 09171234567).";

    /** Strips non-digits and forgivingly normalizes +639XXXXXXXXX / 639XXXXXXXXX / 9XXXXXXXXX into 09XXXXXXXXX. */
    function sanitizeMobileDigits(value) {
        const digits = String(value ?? "").replace(/\D+/g, "");
        if (digits.startsWith("639") && digits.length >= 12) {
            return `0${digits.slice(2, 12)}`;
        }
        if (digits.startsWith("9") && digits.length === 10) {
            return `0${digits}`;
        }
        return digits.slice(0, MAX_LENGTH);
    }

    /** Returns an empty string when valid, or the validation error message when incomplete or invalid. */
    function validatePhilippineMobile(value, required = true) {
        const cleaned = sanitizeMobileDigits(value);
        if (cleaned.length === 0) {
            return required ? REQUIRED_MESSAGE : "";
        }
        return PH_MOBILE_PATTERN.test(cleaned) ? "" : INVALID_MESSAGE;
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = {
            MAX_LENGTH,
            REQUIRED_MESSAGE,
            INVALID_MESSAGE,
            sanitizeMobileDigits,
            validatePhilippineMobile,
        };
    }

    if (typeof document === "undefined") return;

    const ALLOWED_KEYS = new Set([
        "Backspace", "Delete", "Tab", "Escape", "Enter",
        "ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown", "Home", "End",
    ]);

    document.querySelectorAll("[data-ph-mobile-input]").forEach(input => {
        const isRequired = !input.hasAttribute("data-ph-mobile-optional");
        const errorSpan = input.form?.querySelector(`[data-valmsg-for="${input.name}"]`);

        const showError = message => {
            if (!errorSpan) return;
            errorSpan.textContent = message;
            errorSpan.classList.toggle("field-validation-error", Boolean(message));
            errorSpan.classList.toggle("field-validation-valid", !message);
            input.classList.toggle("input-validation-error", Boolean(message));
            input.setAttribute("aria-invalid", message ? "true" : "false");
        };

        const syncValue = () => {
            const cleaned = sanitizeMobileDigits(input.value);
            if (input.value !== cleaned) {
                input.value = cleaned;
            }
            return cleaned;
        };

        input.addEventListener("keydown", event => {
            if (event.ctrlKey || event.metaKey || event.altKey || ALLOWED_KEYS.has(event.key)) {
                return;
            }
            if (!/^\d$/.test(event.key)) {
                event.preventDefault();
                return;
            }
            const hasSelection = (input.selectionEnd ?? 0) > (input.selectionStart ?? 0);
            if (!hasSelection && sanitizeMobileDigits(input.value).length >= MAX_LENGTH) {
                event.preventDefault();
            }
        });

        input.addEventListener("paste", event => {
            const text = event.clipboardData?.getData("text");
            if (text === undefined) return;
            event.preventDefault();
            const start = input.selectionStart ?? input.value.length;
            const end = input.selectionEnd ?? input.value.length;
            const merged = input.value.slice(0, start) + text + input.value.slice(end);
            const cleaned = sanitizeMobileDigits(merged);
            input.value = cleaned;
            if (cleaned.length === MAX_LENGTH || input.classList.contains("input-validation-error")) {
                showError(validatePhilippineMobile(cleaned, isRequired));
            }
        });

        input.addEventListener("input", () => {
            const cleaned = syncValue();
            if (cleaned.length === MAX_LENGTH || input.classList.contains("input-validation-error")) {
                showError(validatePhilippineMobile(cleaned, isRequired));
            }
        });

        input.addEventListener("blur", () => {
            const cleaned = syncValue();
            if (cleaned.length > 0 || input.classList.contains("input-validation-error")) {
                showError(validatePhilippineMobile(cleaned, isRequired));
            }
        });

        input.form?.addEventListener("submit", event => {
            const cleaned = syncValue();
            const message = validatePhilippineMobile(cleaned, isRequired);
            showError(message);
            if (message) {
                event.preventDefault();
                input.focus();
            }
        });
    });
})(typeof window !== "undefined" ? window : globalThis);
