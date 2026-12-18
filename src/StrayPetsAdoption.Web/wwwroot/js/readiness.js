// "Am I ready to adopt?": a private checklist. Nothing is sent or stored; the result updates as boxes are ticked.
(function (root) {
    "use strict";

    /** The verdict for a number of ticked items out of a total. */
    function readiness(checked, total) {
        if (total <= 0 || checked <= 0) return { level: "start", message: "Tick each statement that is true for you." };
        if (checked >= total) return { level: "ready", message: "You look ready to adopt. Browse pets and apply for the one that fits your home." };
        if (checked / total >= 0.75) return { level: "almost", message: `Almost there: ${total - checked} to go. Read why each unticked item matters before you apply.` };
        return { level: "prepare", message: `${checked} of ${total}. Take some time to prepare; the notes under each item explain why it matters.` };
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { readiness };
        return;
    }

    const form = document.getElementById("readiness");
    if (!form) return;
    const boxes = [...form.querySelectorAll("input[type=checkbox]")];
    const result = document.getElementById("readiness-result");
    const classes = { start: "alert-light", prepare: "alert-warning", almost: "alert-info", ready: "alert-success" };
    const update = () => {
        const checked = boxes.filter(b => b.checked).length;
        const verdict = readiness(checked, boxes.length);
        result.className = "alert " + classes[verdict.level];
        result.textContent = verdict.message;
        // Other scripts on the page (the How to Adopt meter and mascots) follow along without re-counting.
        form.dispatchEvent(new CustomEvent("readiness:change", { detail: { level: verdict.level, checked, total: boxes.length } }));
    };
    boxes.forEach(box => box.addEventListener("change", update));
    form.hidden = false;
    update();
})(typeof window !== "undefined" ? window : globalThis);
