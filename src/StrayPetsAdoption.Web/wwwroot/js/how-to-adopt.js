// How to Adopt: turns the six <details> steps into a one-at-a-time stepper with Back/Next and a progress bar, and
// keeps the dog and cat mascots in step with it (pose and speech line per step, a cheer when the readiness checklist
// is complete). Without JavaScript every step simply stays open. Motion itself lives in how-to-adopt.css, which
// switches it off under prefers-reduced-motion; this script only avoids smooth scrolling in that case.
(function (root) {
    "use strict";

    /** The step to show after an action, kept within 0..total-1. */
    function nextStep(current, total, action) {
        if (total <= 0) return 0;
        const clamp = i => Math.min(Math.max(i, 0), total - 1);
        switch (action) {
            case "next": return clamp(current + 1);
            case "prev": return clamp(current - 1);
            case "first": return 0;
            case "last": return total - 1;
            default: return clamp(Number.isInteger(action) ? action : current);
        }
    }

    /** What the page shows for a step: label, progress, button states, mascot pose and line. */
    function stepView(index, steps) {
        const total = steps.length;
        const i = nextStep(index, total, index);
        const step = steps[i] || {};
        return {
            index: i,
            label: `Step ${i + 1} of ${total}`,
            progress: total > 0 ? Math.round(((i + 1) / total) * 100) : 0,
            isFirst: i === 0,
            isLast: i === total - 1,
            nextLabel: i === total - 1 ? "Start again" : "Next step",
            pose: step.pose || "wave",
            cue: step.cue || "",
        };
    }

    /** The mascots' mood for a readiness level from readiness.js. */
    function moodFor(level) {
        return level === "ready" ? "ready" : level === "almost" ? "hopeful" : "calm";
    }

    /** The line the mascots say when the checklist changes. */
    function readinessCue(level, checked, total) {
        if (level === "ready") return "All ticked! You look ready. Let's find your match.";
        if (level === "almost") return `Almost there: ${total - checked} to go.`;
        if (checked > 0) return `${checked} of ${total} so far. No rush.`;
        return "";
    }

    /**
     * What each pat does, in turn: the reaction name (set as data-reaction on the animal, which the CSS animates), the
     * keyframe that leads it (its animationend clears the reaction), and the line announced in the live region.
     */
    const PET_REACTIONS = {
        dog: [
            { name: "wag", lead: "hta-react-wag", line: "Bantay's tail goes into overdrive!" },
            { name: "perk", lead: "hta-react-perk", line: "Bantay's ears perk right up." },
            { name: "tilt", lead: "hta-react-tilt", line: "Bantay tilts that head: who's a good dog?" },
            { name: "bounce", lead: "hta-react-bounce", line: "Bantay does a happy bounce!" },
        ],
        cat: [
            { name: "purr", lead: "hta-react-squint", line: "Mingming squints and purrs." },
            { name: "perk", lead: "hta-react-perk", line: "Mingming's ears swivel toward you." },
            { name: "tilt", lead: "hta-react-tilt", line: "Mingming tilts that head, curious." },
            { name: "bounce", lead: "hta-react-bounce", line: "Mingming does a happy little hop!" },
        ],
    };

    /** The longest reaction runs about 1.2 s; the state is cleared by then even if no animation ends (reduced motion). */
    const REACTION_MS = 1400;

    /** The reaction for the nth pat (0-based) of an animal: they take turns, so each pat looks different. */
    function petReaction(animal, count) {
        const list = PET_REACTIONS[animal] || PET_REACTIONS.dog;
        return list[((count % list.length) + list.length) % list.length];
    }

    /** True for the keys that press a button: Enter and Space. */
    function isPressKey(key) {
        return key === "Enter" || key === " " || key === "Spacebar";
    }

    /** "auto" when the visitor asked for reduced motion, otherwise "smooth". */
    function scrollBehavior(win) {
        const query = win && typeof win.matchMedia === "function" ? win.matchMedia("(prefers-reduced-motion: reduce)") : null;
        return query && query.matches ? "auto" : "smooth";
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { nextStep, stepView, moodFor, readinessCue, scrollBehavior, petReaction, isPressKey, PET_REACTIONS, REACTION_MS };
    }

    if (typeof document === "undefined") return;

    const section = document.querySelector("[data-stepper]");
    const stage = document.querySelector("[data-mascot-stage]");
    const cueText = stage && stage.querySelector("[data-mascot-cue]");

    const say = (pose, cue) => {
        if (!stage) return;
        if (pose) stage.dataset.pose = pose;
        if (cue && cueText) {
            cueText.textContent = cue;
            // Restart the bubble's pop; under reduced motion the CSS has no animation to restart.
            cueText.classList.remove("is-new");
            void cueText.offsetWidth;
            cueText.classList.add("is-new");
        }
    };

    if (section) {
        const items = [...section.querySelectorAll(".hta-step")];
        const details = items.map(item => item.querySelector("details"));
        const steps = items.map(item => ({ pose: item.dataset.pose, cue: item.dataset.cue }));
        const fill = section.querySelector("[data-stepper-fill]");
        const label = section.querySelector("[data-stepper-label]");
        const prev = section.querySelector("[data-step-prev]");
        const next = section.querySelector("[data-step-next]");
        let current = 0;
        let syncing = false;

        const show = (index, { focus = false } = {}) => {
            const view = stepView(index, steps);
            current = view.index;
            syncing = true;
            items.forEach((item, i) => {
                details[i].open = i === current;
                item.classList.toggle("is-active", i === current);
                item.classList.toggle("is-done", i < current);
                const summary = details[i].querySelector("summary");
                if (i === current) summary.setAttribute("aria-current", "step");
                else summary.removeAttribute("aria-current");
            });
            syncing = false;
            if (fill) fill.style.width = `${view.progress}%`;
            if (label) label.textContent = view.label;
            if (prev) prev.disabled = view.isFirst;
            if (next) next.textContent = view.nextLabel;
            say(view.pose, view.cue);
            if (focus) {
                const summary = details[current].querySelector("summary");
                summary.focus({ preventScroll: true });
                items[current].scrollIntoView({ behavior: scrollBehavior(root), block: "nearest" });
            }
        };

        details.forEach((d, i) => d.addEventListener("toggle", () => {
            if (syncing) return;
            if (d.open) show(i);
            else if (i === current) { syncing = true; d.open = true; syncing = false; } // one step always stays open
        }));
        if (prev) prev.addEventListener("click", () => show(nextStep(current, steps.length, "prev"), { focus: true }));
        if (next) next.addEventListener("click", () => show(
            current === steps.length - 1 ? 0 : nextStep(current, steps.length, "next"), { focus: true }));

        section.querySelectorAll("[data-stepper-progress], [data-stepper-nav], [data-stepper-hint]").forEach(el => { el.hidden = false; });
        section.classList.add("is-enhanced");
        show(0);
    }

    // Petting: each animal is its own button (role="button" in the SVG). Click and tap arrive as click; Enter and Space
    // are handled here, as a <g> has no built-in button keys.
    // Each pat sets data-reaction on the animal for its CSS animation; the reaction's lead keyframe ending (or, when
    // nothing animates, a timer) removes it, so the animal returns to its idle motion. A new pat restarts cleanly.
    const petLineEl = document.querySelector("[data-pet-line]");
    const pet = target => {
        const animal = target.dataset.pet;
        const count = Number(target.dataset.pets || 0);
        const reaction = petReaction(animal, count);
        target.dataset.pets = String(count + 1);
        clearTimeout(target.petTimer);
        delete target.dataset.reaction;
        void target.getBoundingClientRect(); // restart the animation even if the same reaction comes round again
        target.dataset.reaction = reaction.name;
        target.dataset.reactionLead = reaction.lead;
        target.petTimer = setTimeout(() => settle(target), REACTION_MS);
        if (petLineEl) petLineEl.textContent = reaction.line;
    };
    const settle = target => {
        clearTimeout(target.petTimer);
        delete target.dataset.reaction;
        delete target.dataset.reactionLead;
    };
    document.querySelectorAll("[data-pet]").forEach(target => {
        target.addEventListener("click", () => pet(target));
        target.addEventListener("keydown", event => {
            if (!isPressKey(event.key)) return;
            event.preventDefault(); // Space would otherwise scroll the page
            if (!event.repeat) pet(target);
        });
        target.addEventListener("animationend", event => {
            if (event.animationName === target.dataset.reactionLead) settle(target);
        });
    });
    if (petLineEl) petLineEl.hidden = false;

    // The readiness checklist (readiness.js) announces each change; the meter and mascots follow it.
    const form = document.getElementById("readiness");
    const meter = document.querySelector("[data-readiness-meter]");
    if (form) {
        const meterFill = meter && meter.querySelector("[data-readiness-fill]");
        const meterCount = meter && meter.querySelector("[data-readiness-count]");
        if (meter) meter.hidden = false;
        form.addEventListener("readiness:change", event => {
            const { level, checked, total } = event.detail;
            if (meterFill) meterFill.style.width = `${total > 0 ? Math.round((checked / total) * 100) : 0}%`;
            if (meterCount) meterCount.textContent = `${checked} of ${total}`;
            if (meter) meter.classList.toggle("is-complete", level === "ready");
            if (stage) stage.dataset.mood = moodFor(level);
            const cue = readinessCue(level, checked, total);
            if (cue) say(level === "ready" ? "cheer" : null, cue);
        });
    }
})(typeof window !== "undefined" ? window : globalThis);
