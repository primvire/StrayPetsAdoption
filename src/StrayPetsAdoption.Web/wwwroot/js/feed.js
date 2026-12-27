// Page extras: paw placeholders for missing pet photos, the Home carousel's buttons and dots, and the tags in the
// "List a pet" box. Everything here is an extra: without JavaScript the pages still work.
(function (root) {
    "use strict";

    /** Which photo a stack layer shows: the one that many places after the photo on show, wrapping round. */
    function nextIndex(current, offset, count) {
        return (current + offset) % count;
    }

    function shouldShowFivFelv(speciesLabel) {
        const text = (speciesLabel || "").trim().toLowerCase();
        return text === "" || text === "choose..." || text === "cat";
    }

    function readSelectedSpeciesLabel(picker, select) {
        if (picker) {
            const checked = picker.querySelector('input[type="radio"]:checked');
            return checked ? (checked.dataset.speciesLabel || checked.value || "") : "";
        }

        if (select) {
            return select.options?.[select.selectedIndex]?.text || "";
        }

        return "";
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { nextIndex, shouldShowFivFelv, readSelectedSpeciesLabel };
    }

    if (typeof document === "undefined") return;

    // ---- Pet photos whose file is missing: a paw placeholder of the same size instead of a broken image

    const PAW = '<svg viewBox="0 0 24 24" width="48" height="48" aria-hidden="true"><g fill="currentColor"><circle cx="5.5" cy="10" r="2.2"/><circle cx="9.5" cy="5.5" r="2.2"/><circle cx="14.5" cy="5.5" r="2.2"/><circle cx="18.5" cy="10" r="2.2"/><path d="M12 11.5c-3 0-6.2 4-6.2 6.6 0 1.6 1.2 2.6 2.8 2.6 1.3 0 2.1-.7 3.4-.7s2.1.7 3.4.7c1.6 0 2.8-1 2.8-2.6 0-2.6-3.2-6.6-6.2-6.6z"/></g></svg>';
    function replaceMissing(img) {
        const box = document.createElement("div");
        box.className = `${img.className} photo-missing`;
        box.innerHTML = PAW; // a constant, never page text
        if (img.alt) {
            box.setAttribute("role", "img");
            box.setAttribute("aria-label", `${img.alt} (photo unavailable)`);
        }
        img.replaceWith(box);
    }
    document.querySelectorAll("img[src*='/uploads/pets/']").forEach(img => {
        if (img.complete && img.naturalWidth === 0) replaceMissing(img);
        else img.addEventListener("error", () => replaceMissing(img), { once: true });
    });

    // ---- Home carousel: previous/next buttons and position dots. Without JavaScript the row still scrolls.

    document.querySelectorAll("[data-carousel]").forEach(shell => {
        const track = shell.querySelector("[data-carousel-track]");
        const prev = shell.querySelector("[data-carousel-prev]");
        const next = shell.querySelector("[data-carousel-next]");
        const dotsBox = shell.parentElement.querySelector("[data-carousel-dots]");
        const cards = [...track.children];
        if (cards.length === 0) return;

        const step = () => (cards[1] ? cards[1].offsetLeft - cards[0].offsetLeft : track.clientWidth);
        const dots = cards.map((_, i) => {
            const dot = document.createElement("button");
            dot.type = "button";
            dot.setAttribute("aria-label", `Show pet ${i + 1}`);
            dot.addEventListener("click", () => track.scrollTo({ left: i * step() }));
            dotsBox?.appendChild(dot);
            return dot;
        });
        const update = () => {
            const max = track.scrollWidth - track.clientWidth;
            const index = Math.min(Math.round(track.scrollLeft / step()), dots.length - 1);
            dots.forEach((dot, i) => {
                const active = i === index;
                dot.classList.toggle("is-active", active);
                dot.setAttribute("aria-current", active ? "true" : "false");
            });
            prev.disabled = track.scrollLeft <= 1;
            next.disabled = track.scrollLeft >= max - 1;
            if (dotsBox) dotsBox.hidden = max <= 1;
        };

        prev.hidden = next.hidden = false;
        prev.addEventListener("click", () => track.scrollBy({ left: -step() }));
        next.addEventListener("click", () => track.scrollBy({ left: step() }));
        if (!track.hasAttribute("tabindex")) track.setAttribute("tabindex", "0");
        track.addEventListener("keydown", event => {
            if (event.key === "ArrowLeft") {
                event.preventDefault();
                track.scrollBy({ left: -step(), behavior: "smooth" });
            } else if (event.key === "ArrowRight") {
                event.preventDefault();
                track.scrollBy({ left: step(), behavior: "smooth" });
            }
        });
        track.addEventListener("scroll", () => requestAnimationFrame(update), { passive: true });
        root.addEventListener("resize", update);
        update();
    });

    // ---- Photo galleries: mark the thumbnail of the photo on show

    document.querySelectorAll(".pet-gallery").forEach(gallery => {
        const thumbs = [...document.querySelectorAll(`[data-bs-target="#${gallery.id}"][data-bs-slide-to]`)];
        const stack = document.querySelector(`[data-gallery-stack="${gallery.id}"]`);
        const layers = stack ? [...stack.querySelectorAll("[data-stack-layer]")] : [];
        const urls = [...gallery.querySelectorAll(".carousel-item img")].map(img => img.getAttribute("src"));
        const index = gallery.querySelector("[data-gallery-index]");

        gallery.addEventListener("slide.bs.carousel", () => stack?.classList.add("is-turning"));
        gallery.addEventListener("slid.bs.carousel", event => {
            stack?.classList.remove("is-turning");
            thumbs.forEach((thumb, i) => {
                const active = i === event.to;
                thumb.classList.toggle("active", active);
                thumb.setAttribute("aria-current", String(active));
            });
            // The layers under the front card show the photos that come next.
            layers.forEach(img => { img.src = urls[nextIndex(event.to, Number(img.dataset.stackLayer), urls.length)]; });
            if (index) index.textContent = String(event.to + 1);
        });
    });

    // ---- Composer: a species tag can be turned off again, and the story box grows as you type

    document.querySelectorAll(".composer input[type=radio]").forEach(radio => {
        let wasChecked = false;
        radio.addEventListener("pointerdown", () => { wasChecked = radio.checked; });
        radio.addEventListener("click", () => {
            if (wasChecked) radio.checked = false;
            wasChecked = false;
        });
    });

    document.querySelectorAll(".composer-input").forEach(input => {
        const grow = () => {
            input.style.height = "auto";
            input.style.height = `${Math.min(input.scrollHeight, 240)}px`;
        };
        input.addEventListener("input", grow);
    });

    // ---- Pet forms: hide cat-only FIV/FeLV field when another species is chosen

    const speciesPicker = document.querySelector("[data-species-picker]");
    const speciesSelect = document.getElementById("Species");
    const fivFelvField = document.querySelector("[data-fiv-felv-field]");
    if (fivFelvField && (speciesPicker || speciesSelect)) {
        const syncFivFelv = () => {
            const label = readSelectedSpeciesLabel(speciesPicker, speciesSelect);
            fivFelvField.hidden = !shouldShowFivFelv(label);
        };
        (speciesPicker || speciesSelect).addEventListener("change", syncFivFelv);
        syncFivFelv();
    }
})(typeof window !== "undefined" ? window : globalThis);
