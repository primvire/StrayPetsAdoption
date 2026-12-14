// Saved pets: heart buttons on every page, and the Saved pets page's tags, notes, removal with Undo, comparing and
// copying. Every form also works without JavaScript; this script only makes it instant. Text from the server is
// always set with textContent, never as HTML.
(function (root) {
    "use strict";

    const SEND_DELAY_MS = 350;
    const UNDO_MS = 5000;

    /** The heart's look and label for a state. */
    function heartView(saved, name) {
        return {
            text: saved ? "♥" : "♡",
            pressed: saved ? "true" : "false",
            label: saved ? `Remove ${name} from saved pets` : `Save ${name}`,
        };
    }

    /** What the badge shows: nothing at 0, the count otherwise. */
    function badgeText(count) {
        return count > 0 ? String(count) : "";
    }

    /** A request is needed only when the state the member wants differs from what the server last confirmed. */
    function needsSend(desired, confirmed, inFlight) {
        return !inFlight && desired !== confirmed;
    }

    /** Comparing needs 2 or 3 pets. */
    function compareError(selected) {
        return selected >= 2 && selected <= 3 ? null : "Choose 2 or 3 pets to compare.";
    }

    /**
     * Where a form submits. A button's formAction property is the page's own address when the button has no
     * formaction attribute, so only the attribute may override the form's action.
     */
    function submitUrl(formAction, submitterFormActionAttribute) {
        return submitterFormActionAttribute || formAction;
    }

    /** The removed pets and the new count from a Remove or Clear Adopted Pets answer. */
    function readRemoved(data) {
        if (!data || !Array.isArray(data.removed) || typeof data.count !== "number") {
            throw new Error("Unexpected answer from the server.");
        }

        return { removed: data.removed, petIds: data.removed.map(s => s.petId), count: data.count };
    }

    function errorMessage(status, body) {
        if (status === 429) return "You're doing that too quickly. Wait a moment and try again.";
        return (body && body.error) || "That didn't work. Check your connection and try again.";
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { heartView, badgeText, needsSend, compareError, errorMessage, submitUrl, readRemoved, SEND_DELAY_MS, UNDO_MS };
        return;
    }

    const tokenInput = document.querySelector("input[name='__RequestVerificationToken']");
    const token = tokenInput ? tokenInput.value : null;

    // ---- Shared: toast messages and the navbar badge

    let toastArea = null;
    function toast(message, action) {
        if (!toastArea) {
            toastArea = document.createElement("div");
            toastArea.className = "toast-area";
            toastArea.setAttribute("role", "status");
            toastArea.setAttribute("aria-live", "polite");
            document.body.appendChild(toastArea);
        }

        const box = document.createElement("div");
        box.className = "toast show align-items-center text-bg-dark border-0 mb-2";
        const row = document.createElement("div");
        row.className = "d-flex align-items-center gap-2 p-2";
        const text = document.createElement("div");
        text.className = "me-auto";
        text.textContent = message;
        row.appendChild(text);
        if (action) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "btn btn-sm btn-light";
            button.textContent = action.label;
            button.addEventListener("click", () => { box.remove(); action.run(); });
            row.appendChild(button);
        }

        const close = document.createElement("button");
        close.type = "button";
        close.className = "btn-close btn-close-white";
        close.setAttribute("aria-label", "Close");
        close.addEventListener("click", () => box.remove());
        row.appendChild(close);
        box.appendChild(row);
        toastArea.appendChild(box);
        setTimeout(() => box.remove(), action ? UNDO_MS : 4000);
    }

    const badge = document.querySelector("[data-saved-count]");
    const link = document.querySelector("[data-saved-link]");
    let serverCount = badge ? Number(badge.textContent) || 0 : 0;
    function showCount(count) {
        if (!badge) return;
        badge.textContent = badgeText(count);
        badge.hidden = count <= 0;
        if (link) link.setAttribute("aria-label", `Saved pets, ${Math.max(count, 0)} saved`);
    }

    async function post(url, body, json) {
        const headers = { Accept: "application/json" };
        if (token) headers.RequestVerificationToken = token;
        if (json) headers["Content-Type"] = "application/json";
        const response = await fetch(url, { method: "POST", headers, body: json ? JSON.stringify(body) : body });
        const data = await response.json().catch(() => ({}));
        if (!response.ok) throw new Error(errorMessage(response.status, data));
        return data;
    }

    // ---- Hearts: change at once, send after a short pause so quick double taps cancel out

    const hearts = new Map(); // petId -> state
    document.querySelectorAll("[data-heart]").forEach(button => {
        const petId = button.dataset.petId;
        const saved = button.getAttribute("aria-pressed") === "true";
        const state = hearts.get(petId) || { confirmed: saved, desired: saved, inFlight: false, timer: null, buttons: [] };
        state.buttons.push(button);
        hearts.set(petId, state);
        button.form.addEventListener("submit", event => {
            event.preventDefault();
            state.desired = !state.desired;
            render(state);
            showCount(serverCount + pendingDelta());
            clearTimeout(state.timer);
            state.timer = setTimeout(() => flush(petId, state), SEND_DELAY_MS);
        });
    });

    function pendingDelta() {
        let delta = 0;
        hearts.forEach(s => { if (s.desired !== s.confirmed) delta += s.desired ? 1 : -1; });
        return delta;
    }

    function render(state) {
        state.buttons.forEach(button => {
            const view = heartView(state.desired, button.dataset.petName);
            button.textContent = view.text;
            button.setAttribute("aria-pressed", view.pressed);
            button.setAttribute("aria-label", view.label);
            button.title = state.desired ? "Saved" : "Save";
            button.classList.toggle("is-saved", state.desired);
            const field = button.form.querySelector("input[name='save']");
            if (field) field.value = state.desired ? "false" : "true";
        });
    }

    async function flush(petId, state) {
        if (!needsSend(state.desired, state.confirmed, state.inFlight)) return;
        state.inFlight = true;
        const wanted = state.desired;
        try {
            const body = new URLSearchParams({ save: String(wanted) });
            const data = await post(`/SavedPets/Set/${petId}`, body, false);
            state.confirmed = data.saved;
            serverCount = data.count;
        } catch (error) {
            // Back to what the server has, with the reason.
            state.desired = state.confirmed;
            render(state);
            toast(error.message);
        } finally {
            state.inFlight = false;
            showCount(serverCount + pendingDelta());
            if (state.desired !== state.confirmed) flush(petId, state);
        }
    }

    // ---- The Saved pets page

    document.querySelectorAll("[data-auto-submit]").forEach(input =>
        input.addEventListener("change", () => input.form.submit()));

    document.querySelectorAll("[data-tag-form]").forEach(form => form.addEventListener("submit", async event => {
        event.preventDefault();
        const group = form.closest("[data-tag-group]");
        const field = form.querySelector("input[name='tag']");
        try {
            await post(form.action, new URLSearchParams({ tag: field.value }), false);
            const chosen = field.value;
            group.querySelectorAll("[data-tag-form]").forEach(other => {
                const input = other.querySelector("input[name='tag']");
                const active = input.dataset.tagValue === chosen;
                const button = other.querySelector("button");
                button.classList.toggle("btn-warning", active);
                button.classList.toggle("btn-outline-warning", !active);
                button.setAttribute("aria-pressed", active ? "true" : "false");
                input.value = active ? "None" : input.dataset.tagValue;
            });
        } catch (error) {
            toast(error.message);
        }
    }));

    document.querySelectorAll("[data-note-form]").forEach(form => form.addEventListener("submit", async event => {
        event.preventDefault();
        const status = form.querySelector("[data-note-status]");
        try {
            await post(form.action, new URLSearchParams({ note: form.querySelector("textarea").value }), false);
            status.textContent = "Note saved.";
            setTimeout(() => { status.textContent = ""; }, 2500);
        } catch (error) {
            toast(error.message);
        }
    }));

    document.querySelectorAll("[data-remove-form]").forEach(form => form.addEventListener("submit", async event => {
        const submitter = event.submitter;
        if (submitter && submitter.hasAttribute("data-compare")) {
            const problem = compareError(form.querySelectorAll ? document.querySelectorAll("input[name='petIds'][form='bulk-form']:checked").length : 0);
            if (problem) { event.preventDefault(); toast(problem); }
            return; // comparing is a normal page load
        }

        event.preventDefault();
        const body = new URLSearchParams();
        if (form.id === "bulk-form") {
            const checked = [...document.querySelectorAll("input[name='petIds'][form='bulk-form']:checked")];
            if (checked.length === 0) { toast("Select the pets to remove first."); return; }
            checked.forEach(box => body.append("petIds", box.value));
        } else {
            form.querySelectorAll("input[name='petIds']").forEach(input => body.append("petIds", input.value));
        }

        try {
            const data = await post(submitUrl(form.action, submitter && submitter.getAttribute("formaction")), body, false);
            const { removed, petIds, count } = readRemoved(data);
            petIds.forEach(id => document.querySelector(`[data-saved-card][data-pet-id='${id}']`)?.remove());
            serverCount = count;
            showCount(serverCount);
            const summary = document.querySelector("[data-saved-summary]");
            if (summary) summary.textContent = `${count} of ${summary.dataset.maxSaved || 50} saved`;
            if (count <= 0) {
                const empty = document.getElementById("saved-empty");
                const controls = document.getElementById("saved-controls");
                if (empty) empty.hidden = false;
                if (controls) controls.hidden = true;
            }
            if (removed.length === 0) { toast("Nothing to remove."); return; }
            toast(removed.length === 1 ? "Removed 1 pet." : `Removed ${removed.length} pets.`, {
                label: "Undo Remove",
                run: async () => {
                    try {
                        await post("/SavedPets/Restore", removed, true);
                        location.reload();
                    } catch (error) {
                        toast(error.message);
                    }
                },
            });
        } catch (error) {
            toast(error.message);
        }
    }));

    async function copy(text, done) {
        try {
            await navigator.clipboard.writeText(text);
            toast(done);
        } catch {
            window.prompt("Copy this:", text);
        }
    }

    document.querySelectorAll("[data-copy-pet-link]").forEach(button =>
        button.addEventListener("click", () => copy(button.dataset.copyPetLink, "Pet link copied.")));
    document.querySelectorAll("[data-copy-summary]").forEach(button =>
        button.addEventListener("click", () => copy(document.getElementById("summary-text").value, "Summary copied. Paste it into Messenger or Viber.")));
})(typeof window !== "undefined" ? window : globalThis);
