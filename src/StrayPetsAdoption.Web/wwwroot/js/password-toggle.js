// Show/hide password buttons (Views/Shared/_PasswordToggle.cshtml): each switches the password box before it between
// hidden and shown text, swaps the eye icon and keeps the button's label and pressed state in step.
(function (root) {
    "use strict";

    /** The field type, label and pressed state for "shown" or not. */
    function toggleState(shown) {
        return {
            type: shown ? "text" : "password",
            label: shown ? "Hide password" : "Show password",
            pressed: shown ? "true" : "false",
        };
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { toggleState };
    }

    if (typeof document === "undefined") return;

    document.querySelectorAll("[data-password-toggle]").forEach(button => {
        const input = button.parentElement.querySelector("input");
        if (!input) return;
        const icons = {
            hidden: button.querySelector("[data-when='hidden']"),
            shown: button.querySelector("[data-when='shown']"),
        };
        const apply = shown => {
            const state = toggleState(shown);
            input.type = state.type;
            button.setAttribute("aria-label", state.label);
            button.setAttribute("aria-pressed", state.pressed);
            button.title = state.label;
            icons.hidden.hidden = shown;
            icons.shown.hidden = !shown;
        };

        button.hidden = false;
        apply(false);
        button.addEventListener("click", () => {
            apply(input.type === "password");
            input.focus();
        });
        // Never submit a readable password field, so the browser treats it as a password when saving it.
        input.form?.addEventListener("submit", () => apply(false));
    });
})(typeof window !== "undefined" ? window : globalThis);
