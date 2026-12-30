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

    // ---- 3D Tilt & Glare + Dot-Field Cursor Reveal: only for a real mouse or trackpad, never on touch.
    const finePointer = window.matchMedia("(hover: hover) and (pointer: fine)");
    if (!finePointer.matches) return;

    const tiltSelector = ".pet-card, .band-card, .hero-photo, .offset-card, .pet-preview-photo-frame, .paw-card:not(.is-flipped):not(.is-matched)";
    const dotFieldSelector = ".hero, .paw-game-hero";
    const magneticSelector = [
        ".hero-actions .btn",
        ".offset-card .btn",
        "#qm-go",
        "#back-to-top",
        "#pet-preview-primary-cta",
        ".pet-preview-close",
        ".carousel-step:not(:disabled)",
        ".gallery-nav",
        ".chat-icon-btn:not(:disabled)",
    ].join(", ");
    let frame = 0;

    function maxTiltFor(el) {
        if (el.matches(".hero-photo, .paw-card")) return 5;
        if (el.matches(".offset-card, .pet-preview-photo-frame")) return 3;
        return 3.8;
    }

    function maxPullFor(el) {
        if (el.matches(".carousel-step, .gallery-nav, .chat-icon-btn, .pet-preview-close")) return 4.5;
        return 6.5;
    }

    document.addEventListener("pointermove", event => {
        const target = event.target instanceof Element ? event.target : null;
        if (!target) return;
        const card = target.closest(tiltSelector);
        const dotField = target.closest(dotFieldSelector);
        const mag = target.closest(magneticSelector);
        if (!card && !dotField && !mag) return;

        cancelAnimationFrame(frame);
        frame = requestAnimationFrame(() => {
            if (card) {
                const rect = card.getBoundingClientRect();
                if (rect.width > 0 && rect.height > 0) {
                    const x = (event.clientX - rect.left) / rect.width;
                    const y = (event.clientY - rect.top) / rect.height;
                    const max = maxTiltFor(card);
                    card.classList.add("is-tilting");
                    card.style.setProperty("--tilt-x", `${((0.5 - y) * max * 2).toFixed(2)}deg`);
                    card.style.setProperty("--tilt-y", `${((x - 0.5) * max * 2).toFixed(2)}deg`);
                    card.style.setProperty("--glare-x", `${(x * 100).toFixed(1)}%`);
                    card.style.setProperty("--glare-y", `${(y * 100).toFixed(1)}%`);
                }
            }
            if (dotField) {
                const rect = dotField.getBoundingClientRect();
                dotField.classList.add("is-dot-active");
                dotField.style.setProperty("--dot-x", `${(event.clientX - rect.left).toFixed(1)}px`);
                dotField.style.setProperty("--dot-y", `${(event.clientY - rect.top).toFixed(1)}px`);
            }
            if (mag) {
                const rect = mag.getBoundingClientRect();
                if (rect.width > 0 && rect.height > 0) {
                    const nx = Math.max(-1, Math.min(1, ((event.clientX - rect.left) / rect.width - 0.5) * 2));
                    const ny = Math.max(-1, Math.min(1, ((event.clientY - rect.top) / rect.height - 0.5) * 2));
                    const pull = maxPullFor(mag);
                    mag.classList.add("is-magnetic");
                    mag.style.setProperty("--mag-x", `${(nx * pull).toFixed(2)}px`);
                    mag.style.setProperty("--mag-y", `${(ny * pull).toFixed(2)}px`);
                }
            }
        });
    }, { passive: true });

    document.addEventListener("pointerout", event => {
        const target = event.target instanceof Element ? event.target : null;
        if (!target) return;

        const card = target.closest(tiltSelector);
        if (card && !(event.relatedTarget instanceof Node && card.contains(event.relatedTarget))) {
            cancelAnimationFrame(frame);
            card.classList.remove("is-tilting");
            card.style.removeProperty("--tilt-x");
            card.style.removeProperty("--tilt-y");
            card.style.removeProperty("--glare-x");
            card.style.removeProperty("--glare-y");
        }

        const dotField = target.closest(dotFieldSelector);
        if (dotField && !(event.relatedTarget instanceof Node && dotField.contains(event.relatedTarget))) {
            dotField.classList.remove("is-dot-active");
        }

        const mag = target.closest(magneticSelector);
        if (mag && !(event.relatedTarget instanceof Node && mag.contains(event.relatedTarget))) {
            mag.classList.remove("is-magnetic");
            mag.style.removeProperty("--mag-x");
            mag.style.removeProperty("--mag-y");
        }
    }, { passive: true });
})();
