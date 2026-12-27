// Motion: scroll reveal and pointer-following card tilt and glare. Purely decorative; every page works without it.
(function () {
    "use strict";

    if (typeof window === "undefined" || typeof document === "undefined") return;

    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

    // ---- Floating "Back to Top" paw pill (works with reduced motion too, scrolling without animation).
    const topBtn = document.getElementById("back-to-top");
    if (topBtn) {
        let hideTimer = 0;
        const syncTopBtn = () => {
            const show = window.scrollY > 420;
            if (show) {
                clearTimeout(hideTimer);
                topBtn.hidden = false;
                requestAnimationFrame(() => topBtn.classList.add("is-visible"));
            } else if (!topBtn.hidden) {
                topBtn.classList.remove("is-visible");
                clearTimeout(hideTimer);
                hideTimer = setTimeout(() => {
                    if (window.scrollY <= 420) topBtn.hidden = true;
                }, 220);
            }
        };
        window.addEventListener("scroll", syncTopBtn, { passive: true });
        topBtn.addEventListener("click", () => {
            window.scrollTo({ top: 0, behavior: reduceMotion.matches ? "auto" : "smooth" });
        });
        syncTopBtn();
    }

    if (reduceMotion.matches) return;

    // ---- Smooth fade-in for lazy-loaded pet card photos that have not finished decoding yet.
    document.querySelectorAll(".pet-card .card-img-top[loading='lazy']").forEach(img => {
        if (img.complete) return;
        img.classList.add("pet-img-loading");
        const revealImg = () => {
            img.classList.remove("pet-img-loading");
            img.classList.add("pet-img-loaded");
        };
        img.addEventListener("load", revealImg, { once: true });
        img.addEventListener("error", revealImg, { once: true });
    });

    // ---- Scroll reveal: elements rise into place just before they scroll into view.
    // Nothing is hidden up front: the class is only added as an element approaches the viewport, and removed when
    // its animation ends, so content always shows, with or without JavaScript.
    const revealSelector = [
        ".pet-grid > .col",
        ".how-steps > li",
        ".stat-card",
        ".band-card",
        ".profile-card",
        ".details-panel",
        "#questions .card",
        "#updates .card",
        ".saved-card",
        ".offset-card",
    ].join(",");

    if ("IntersectionObserver" in window) {
        let batch = 0;
        let batchTimer = 0;

        const observer = new IntersectionObserver(entries => {
            entries.forEach(entry => {
                if (!entry.isIntersecting) return;
                const el = entry.target;
                observer.unobserve(el);

                // Elements entering together are staggered a little, up to a short cap.
                el.style.setProperty("--reveal-delay", `${Math.min(batch, 6) * 70}ms`);
                batch += 1;
                el.classList.add("is-revealing");
                el.addEventListener("animationend", function done(event) {
                    if (event.target !== el) return;
                    el.classList.remove("is-revealing");
                    el.style.removeProperty("--reveal-delay");
                    el.removeEventListener("animationend", done);
                });
            });

            clearTimeout(batchTimer);
            batchTimer = setTimeout(() => { batch = 0; }, 120);
        }, { rootMargin: "0px 0px 80px 0px", threshold: 0 });

        const seen = new WeakSet();
        const watch = root => {
            root.querySelectorAll(revealSelector).forEach(el => {
                // Nested matches (a card inside a revealed column) would animate twice.
                if (seen.has(el) || el.parentElement?.closest(revealSelector)) return;
                seen.add(el);
                observer.observe(el);
            });
        };

        watch(document);

        // Cards added later (Load more, live updates) are revealed too.
        new MutationObserver(records => {
            records.forEach(record => record.addedNodes.forEach(node => {
                if (node instanceof Element) watch(node.parentElement ?? node);
            }));
        }).observe(document.body, { childList: true, subtree: true });
    }

    // ---- Card tilt and glare: only for a real mouse or trackpad, never on touch.
    const finePointer = window.matchMedia("(hover: hover) and (pointer: fine)");
    if (!finePointer.matches) return;

    const MaxTilt = 3.5; // degrees
    const tiltSelector = ".pet-card, .band-card";
    let frame = 0;

    document.addEventListener("pointermove", event => {
        const card = event.target instanceof Element ? event.target.closest(tiltSelector) : null;
        if (!card) return;

        cancelAnimationFrame(frame);
        frame = requestAnimationFrame(() => {
            const rect = card.getBoundingClientRect();
            const x = (event.clientX - rect.left) / rect.width;  // 0 … 1
            const y = (event.clientY - rect.top) / rect.height;  // 0 … 1
            card.classList.add("is-tilting");
            card.style.setProperty("--tilt-x", `${((0.5 - y) * MaxTilt * 2).toFixed(2)}deg`);
            card.style.setProperty("--tilt-y", `${((x - 0.5) * MaxTilt * 2).toFixed(2)}deg`);
            card.style.setProperty("--glare-x", `${(x * 100).toFixed(1)}%`);
            card.style.setProperty("--glare-y", `${(y * 100).toFixed(1)}%`);
        });
    }, { passive: true });

    document.addEventListener("pointerout", event => {
        const card = event.target instanceof Element ? event.target.closest(tiltSelector) : null;
        if (!card || (event.relatedTarget instanceof Node && card.contains(event.relatedTarget))) return;

        cancelAnimationFrame(frame);
        card.classList.remove("is-tilting");
        card.style.removeProperty("--tilt-x");
        card.style.removeProperty("--tilt-y");
        card.style.removeProperty("--glare-x");
        card.style.removeProperty("--glare-y");
    }, { passive: true });
})();
