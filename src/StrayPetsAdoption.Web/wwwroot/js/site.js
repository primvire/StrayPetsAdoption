// Site-wide progressive enhancements: styled confirmation dialog for irreversible actions.
(function () {
    "use strict";

    if (typeof document === "undefined") return;

    const modalEl = document.getElementById("confirm-action-modal");
    const bodyEl = document.getElementById("confirm-action-body");
    const submitEl = document.getElementById("confirm-action-submit");
    if (!modalEl || !bodyEl || !submitEl || typeof bootstrap === "undefined") return;

    let pending = null;

    document.addEventListener("submit", event => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement)) return;

        if (form.dataset.confirmed === "1") {
            delete form.dataset.confirmed;
            return;
        }

        const submitter = event.submitter;
        const message = submitter?.dataset?.confirm || form.dataset.confirm;
        if (!message) return;

        event.preventDefault();
        pending = { form, submitter };
        bodyEl.textContent = message;
        submitEl.textContent = submitter?.dataset?.confirmLabel || form.dataset.confirmLabel || "Confirm";
        const style = submitter?.dataset?.confirmStyle || form.dataset.confirmStyle || "btn-danger";
        submitEl.className = `btn ${style}`;
        bootstrap.Modal.getOrCreateInstance(modalEl).show();
    });

    submitEl.addEventListener("click", () => {
        if (!pending) return;
        const { form, submitter } = pending;
        pending = null;
        bootstrap.Modal.getOrCreateInstance(modalEl).hide();
        form.dataset.confirmed = "1";
        if (submitter && typeof form.requestSubmit === "function") {
            form.requestSubmit(submitter);
        } else {
            form.submit();
        }
    });

    modalEl.addEventListener("hidden.bs.modal", () => {
        pending = null;
    });

    document.querySelectorAll("[data-char-count]").forEach(input => {
        const target = document.getElementById(input.dataset.charCount);
        if (!target) return;
        const sync = () => { target.textContent = input.value.length; };
        input.addEventListener("input", sync);
        sync();
    });

    // Postel's Law: gracefully clean pasted OTP codes, trailing email whitespace, and scheme-less profile URLs.
    document.querySelectorAll('input[autocomplete="one-time-code"]').forEach(input => {
        const cleanOtp = () => {
            const max = Number(input.getAttribute("maxlength")) || 6;
            const cleaned = input.value.replace(/\D+/g, "").slice(0, max);
            if (input.value !== cleaned) input.value = cleaned;
        };
        input.addEventListener("input", cleanOtp);
        input.addEventListener("paste", () => setTimeout(cleanOtp, 0));
    });

    const normalizeLooseInputs = root => {
        root.querySelectorAll('input[type="email"]').forEach(input => {
            const trimmed = input.value.trim();
            if (input.value !== trimmed) input.value = trimmed;
        });
        root.querySelectorAll('input[type="url"]').forEach(input => {
            const trimmed = input.value.trim();
            if (!trimmed) return;
            if (!/^[a-zA-Z][a-zA-Z\d+\-.]*:\/\//.test(trimmed) && /^[^\s]+\.[^\s]+$/.test(trimmed)) {
                input.value = `https://${trimmed}`;
            } else if (input.value !== trimmed) {
                input.value = trimmed;
            }
        });
    };

    document.addEventListener("blur", event => {
        const target = event.target;
        if (target instanceof HTMLInputElement && (target.type === "email" || target.type === "url")) {
            normalizeLooseInputs(target.parentElement || document);
        }
    }, true);

    document.addEventListener("submit", event => {
        if (event.target instanceof HTMLFormElement) {
            normalizeLooseInputs(event.target);
        }
    }, true);
})();
