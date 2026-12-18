// Checks the pure countdown helpers in wwwroot/js/otp-resend.js, with no packages to install.
// Usage, from the repository folder: node tests/js/otp-resend.test.js
"use strict";
const path = require("path");
const {
    RESEND_COOLDOWN_SECONDS,
    formatCountdown,
    remainingSeconds,
    storageKey,
} = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/otp-resend.js"));

let failures = 0;
const check = (name, ok, detail) => {
    console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail));
    if (!ok) failures++;
};

check("cooldown constant is 2 minutes (120 seconds)", RESEND_COOLDOWN_SECONDS === 120, RESEND_COOLDOWN_SECONDS);
check("formats 120s as 02:00", formatCountdown(120) === "02:00", formatCountdown(120));
check("formats 65s as 01:05", formatCountdown(65) === "01:05", formatCountdown(65));
check("formats 9s as 00:09", formatCountdown(9) === "00:09", formatCountdown(9));
check("formats 0s and negatives as 00:00", formatCountdown(0) === "00:00" && formatCountdown(-5) === "00:00");

const base = 1_700_000_000_000;
check("remainingSeconds rounds up partial seconds", remainingSeconds(base + 119_200, base) === 120);
check("remainingSeconds returns 0 at or past deadline", remainingSeconds(base, base) === 0 && remainingSeconds(base - 500, base) === 0);

check(
    "storageKey normalizes email casing and whitespace",
    storageKey("verify-email", "  User@Example.COM ") === "furever:otp-resend:verify-email:user@example.com");

// End-to-end DOM lifecycle simulation with fake clock and storage
{
    const { init } = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/otp-resend.js"));
    const store = new Map();
    let now = 1_700_000_000_000;
    const origNow = Date.now;
    const origSetInterval = global.setInterval;
    const origClearInterval = global.clearInterval;
    const origDoc = global.document;
    const origStorage = global.sessionStorage;

    let intervalCb = null;
    let cleared = false;
    Date.now = () => now;
    global.setInterval = cb => { intervalCb = cb; return 42; };
    global.clearInterval = id => { if (id === 42) cleared = true; };
    global.sessionStorage = {
        getItem: k => store.has(k) ? store.get(k) : null,
        setItem: (k, v) => store.set(k, String(v)),
        removeItem: k => store.delete(k),
    };

    const button = { disabled: false };
    const wrapper = { hidden: true };
    const clock = { textContent: "" };
    const label = { textContent: "" };
    const container = {
        dataset: { resendScope: "verify-email", resendSeconds: "120" },
        querySelector: sel => ({
            "[data-resend-button]": button,
            "[data-resend-countdown]": wrapper,
            "[data-resend-clock]": clock,
            "[data-resend-label]": label,
        })[sel] || null,
    };

    global.document = {
        getElementById: id => id === "Email" ? { value: "adopter@example.com" } : null,
        querySelectorAll: sel => sel === "[data-resend-container]" ? [container] : [],
    };

    try {
        init();
        check("button starts disabled at 02:00", button.disabled === true && clock.textContent === "02:00" && wrapper.hidden === false);

        // Advance 30s -> 01:30, button still disabled
        now += 30_000;
        intervalCb();
        check("button stays disabled at 01:30", button.disabled === true && clock.textContent === "01:30");

        // Simulate reload with 90s left (server sends resendSeconds="0")
        container.dataset.resendSeconds = "0";
        init();
        check("reload keeps remaining 01:30 and disabled button", button.disabled === true && clock.textContent === "01:30");

        // Advance past 00:00 -> button re-enables at 00:00
        now += 90_000;
        intervalCb();
        check("button re-enables when countdown reaches 00:00", button.disabled === false && clock.textContent === "00:00" && cleared);
        check("storage key cleared after reaching 00:00", !store.has("furever:otp-resend:verify-email:adopter@example.com"));
    } finally {
        Date.now = origNow;
        global.setInterval = origSetInterval;
        global.clearInterval = origClearInterval;
        global.document = origDoc;
        global.sessionStorage = origStorage;
    }
}

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
