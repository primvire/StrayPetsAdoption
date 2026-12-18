// Two-minute countdown timer for OTP "Resend code" buttons on email verification and password reset pages.
(function (root, factory) {
    const api = factory();
    if (typeof module === "object" && module.exports) {
        module.exports = api;
    }
    if (typeof document !== "undefined") {
        api.init();
    }
})(typeof globalThis !== "undefined" ? globalThis : this, function () {
    "use strict";

    const RESEND_COOLDOWN_SECONDS = 120;

    function formatCountdown(totalSeconds) {
        const clamped = Math.max(0, Math.floor(Number(totalSeconds) || 0));
        const minutes = Math.floor(clamped / 60);
        const seconds = clamped % 60;
        return `${String(minutes).padStart(2, "0")}:${String(seconds).padStart(2, "0")}`;
    }

    function remainingSeconds(deadlineMs, nowMs) {
        if (!Number.isFinite(deadlineMs) || !Number.isFinite(nowMs) || deadlineMs <= nowMs) {
            return 0;
        }
        return Math.ceil((deadlineMs - nowMs) / 1000);
    }

    function storageKey(scope, email) {
        const normalizedEmail = (email || "").trim().toLowerCase();
        return `furever:otp-resend:${scope}:${normalizedEmail || "_"}`;
    }

    function readStoredDeadline(key) {
        try {
            const raw = sessionStorage.getItem(key);
            const parsed = raw ? Number(raw) : NaN;
            return Number.isFinite(parsed) ? parsed : 0;
        } catch {
            return 0;
        }
    }

    function writeStoredDeadline(key, deadlineMs) {
        try {
            if (deadlineMs > 0) {
                sessionStorage.setItem(key, String(deadlineMs));
            } else {
                sessionStorage.removeItem(key);
            }
        } catch {
            // Ignore storage errors (e.g., private browsing quota).
        }
    }

    function attach(container) {
        const button = container.querySelector("[data-resend-button]");
        const wrapper = container.querySelector("[data-resend-countdown]");
        const clock = container.querySelector("[data-resend-clock]");
        const statusText = container.querySelector("[data-resend-label]");
        if (!button || !wrapper || !clock) return;

        const scope = container.dataset.resendScope || "otp";
        const emailInput = document.getElementById("Email");
        const key = storageKey(scope, emailInput ? emailInput.value : "");
        const initialSeconds = Number(container.dataset.resendSeconds || "0");

        let deadlineMs = 0;
        if (initialSeconds > 0) {
            deadlineMs = Date.now() + initialSeconds * 1000;
            writeStoredDeadline(key, deadlineMs);
        } else {
            const stored = readStoredDeadline(key);
            if (stored > Date.now()) {
                deadlineMs = stored;
            }
        }

        if (!deadlineMs || deadlineMs <= Date.now()) {
            button.disabled = false;
            return;
        }

        let timerId = 0;

        const tick = () => {
            const rem = remainingSeconds(deadlineMs, Date.now());
            if (rem > 0) {
                button.disabled = true;
                wrapper.hidden = false;
                if (statusText) statusText.textContent = "Resend OTP in ";
                clock.textContent = formatCountdown(rem);
                return;
            }

            button.disabled = false;
            wrapper.hidden = false;
            if (statusText) statusText.textContent = "You can resend a code now ";
            clock.textContent = "00:00";
            writeStoredDeadline(key, 0);
            if (timerId) {
                clearInterval(timerId);
                timerId = 0;
            }
        };

        tick();
        timerId = setInterval(tick, 250);
    }

    function init() {
        document.querySelectorAll("[data-resend-container]").forEach(attach);
    }

    return {
        RESEND_COOLDOWN_SECONDS,
        formatCountdown,
        remainingSeconds,
        storageKey,
        init,
    };
});
