// Staged-focus Spotlight preview for Browse Pets.
(function (root) {
    "use strict";

    const FOCUS_STEPS = [
        { key: "story", label: "Story", nextLabel: "Next: Health →" },
        { key: "health", label: "Health", nextLabel: "Next: Rescuer →" },
        { key: "rescuer", label: "Rescuer", nextLabel: "Back to Story ↺" },
    ];

    /** Wraps an index smoothly around [0, length - 1]. */
    function wrapIndex(index, length) {
        if (!length || length <= 0) return 0;
        return ((index % length) + length) % length;
    }

    /** Returns the next focus chapter metadata in the 3-step reading flow. */
    function nextFocusStep(currentKey) {
        const idx = FOCUS_STEPS.findIndex(s => s.key === currentKey);
        return FOCUS_STEPS[wrapIndex((idx === -1 ? 0 : idx) + 1, FOCUS_STEPS.length)];
    }

    /** Truncates long stories cleanly for the spotlight preview while keeping full text on Details. */
    function truncateStory(text, maxChars = 320) {
        const clean = String(text || "").trim();
        if (clean.length <= maxChars) return clean;
        const cut = clean.slice(0, maxChars).replace(/\s+\S*$/, "");
        return `${cut || clean.slice(0, maxChars)}…`;
    }

    /** Safely normalizes JSON preview payload from a pet card. */
    function normalizePreviewData(raw) {
        if (!raw || typeof raw !== "object") return null;
        const photos = Array.isArray(raw.photos)
            ? raw.photos.filter(p => p && typeof p.url === "string" && p.url.trim().length > 0)
            : [];
        return {
            id: Number(raw.id) || 0,
            name: String(raw.name || "Pet"),
            statusLabel: String(raw.statusLabel || ""),
            statusClass: String(raw.statusClass || "bg-secondary"),
            ageLine: String(raw.ageLine || ""),
            metaLine: String(raw.metaLine || ""),
            location: String(raw.location || ""),
            story: String(raw.story || ""),
            healthStatus: String(raw.healthStatus || "Not specified"),
            vaccination: String(raw.vaccination || "Unknown"),
            spayedNeutered: String(raw.spayedNeutered || "Unknown"),
            medicalNotes: String(raw.medicalNotes || ""),
            traits: Array.isArray(raw.traits) ? raw.traits.map(String) : [],
            rescuerName: String(raw.rescuerName || "Verified Member"),
            rescuerBadge: String(raw.rescuerBadge || ""),
            rescuerUrl: typeof raw.rescuerUrl === "string" && raw.rescuerUrl ? raw.rescuerUrl : null,
            detailsUrl: typeof raw.detailsUrl === "string" && raw.detailsUrl ? raw.detailsUrl : "#",
            applyUrl: typeof raw.applyUrl === "string" && raw.applyUrl ? raw.applyUrl : null,
            editUrl: typeof raw.editUrl === "string" && raw.editUrl ? raw.editUrl : null,
            photos,
        };
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { FOCUS_STEPS, wrapIndex, nextFocusStep, truncateStory, normalizePreviewData };
        return;
    }

    const backdrop = document.getElementById("pet-preview-backdrop");
    const dialog = document.getElementById("pet-preview-dialog");
    if (!backdrop || !dialog) return;

    const closeBtn = document.getElementById("pet-preview-close");
    const photoFrame = dialog.querySelector(".pet-preview-photo-frame");
    const imgEl = document.getElementById("pet-preview-img");
    const fallbackEl = document.getElementById("pet-preview-photo-fallback");
    const photoPrevBtn = document.getElementById("pet-preview-photo-prev");
    const photoNextBtn = document.getElementById("pet-preview-photo-next");
    const photoCounterEl = document.getElementById("pet-preview-photo-counter");
    const captionEl = document.getElementById("pet-preview-caption");

    const nameEl = document.getElementById("pet-preview-name");
    const statusEl = document.getElementById("pet-preview-status");
    const ageEl = document.getElementById("pet-preview-age");
    const metaEl = document.getElementById("pet-preview-meta");

    const storyEl = document.getElementById("pet-preview-story");
    const traitsEl = document.getElementById("pet-preview-traits");
    const healthEl = document.getElementById("pet-preview-health");
    const vaccinationEl = document.getElementById("pet-preview-vaccination");
    const spayedEl = document.getElementById("pet-preview-spayed");
    const medicalRowEl = document.getElementById("pet-preview-medical-row");
    const medicalEl = document.getElementById("pet-preview-medical");
    const rescuerNameEl = document.getElementById("pet-preview-rescuer-name");
    const rescuerBadgeWrap = document.getElementById("pet-preview-rescuer-badge-wrap");
    const rescuerBadgeEl = document.getElementById("pet-preview-rescuer-badge");
    const rescuerLocEl = document.getElementById("pet-preview-rescuer-location");
    const rescuerLinkEl = document.getElementById("pet-preview-rescuer-link");

    const tabBtns = Array.from(dialog.querySelectorAll("[data-focus-tab]"));
    const panels = Array.from(dialog.querySelectorAll("[data-focus-panel]"));
    const panelViewport = dialog.querySelector(".pet-preview-panel-viewport");
    const stepIndicatorEl = document.getElementById("pet-preview-step-indicator");
    const nextFocusBtn = document.getElementById("pet-preview-next-focus");

    const primaryCtaEl = document.getElementById("pet-preview-primary-cta");
    const detailsLinkEl = document.getElementById("pet-preview-details-link");
    const copyLinkBtn = document.getElementById("pet-preview-copy-link");
    const copyLinkLabel = document.getElementById("pet-preview-copy-label");
    const prevPetBtn = document.getElementById("pet-preview-prev-pet");
    const nextPetBtn = document.getElementById("pet-preview-next-pet");
    const petPosEl = document.getElementById("pet-preview-pet-pos");

    let items = [];
    let currentIndex = 0;
    let currentPhotoIndex = 0;
    let currentFocusKey = "story";
    let lastTriggerEl = null;
    let stageRaf = null;
    let copyResetTimer = null;

    function collectPets() {
        const cards = Array.from(document.querySelectorAll(".pet-grid [data-pet-card-id]"));
        const list = [];
        for (const card of cards) {
            const script = card.querySelector("script[data-pet-preview-json]");
            const trigger = card.querySelector("[data-pet-preview-trigger]");
            if (!script || !trigger) continue;
            try {
                const parsed = normalizePreviewData(JSON.parse(script.textContent || "{}"));
                if (parsed) {
                    list.push({ data: parsed, trigger });
                }
            } catch {
                // Skip malformed card JSON.
            }
        }
        return list;
    }

    function setFocusTab(key, animateHeight = true) {
        currentFocusKey = FOCUS_STEPS.some(s => s.key === key) ? key : "story";
        const stepIdx = FOCUS_STEPS.findIndex(s => s.key === currentFocusKey);
        const step = FOCUS_STEPS[stepIdx];
        const prevHeight = animateHeight && panelViewport && !backdrop.hidden ? panelViewport.offsetHeight : 0;

        for (const btn of tabBtns) {
            const active = btn.dataset.focusTab === currentFocusKey;
            btn.classList.toggle("is-active", active);
            btn.setAttribute("aria-selected", active ? "true" : "false");
        }
        for (const panel of panels) {
            const active = panel.dataset.focusPanel === currentFocusKey;
            panel.hidden = !active;
            panel.classList.toggle("is-active", active);
        }
        if (panelViewport && prevHeight > 0) {
            panelViewport.style.height = "auto";
            const nextHeight = panelViewport.offsetHeight;
            if (Math.abs(nextHeight - prevHeight) > 2) {
                panelViewport.style.height = `${prevHeight}px`;
                void panelViewport.offsetHeight;
                panelViewport.style.height = `${nextHeight}px`;
                const onEnd = () => {
                    panelViewport.style.height = "";
                    panelViewport.removeEventListener("transitionend", onEnd);
                };
                panelViewport.addEventListener("transitionend", onEnd);
            } else {
                panelViewport.style.height = "";
            }
        }
        if (stepIndicatorEl) {
            stepIndicatorEl.textContent = `Focus ${stepIdx + 1} of ${FOCUS_STEPS.length} · ${step.label}`;
        }
        if (nextFocusBtn) {
            nextFocusBtn.textContent = step.nextLabel;
        }
    }

    function renderPhoto(pet) {
        const photos = pet.photos;
        const hasPhotos = photos.length > 0;
        const hasMultiple = photos.length > 1;

        if (hasPhotos) {
            currentPhotoIndex = wrapIndex(currentPhotoIndex, photos.length);
            const photo = photos[currentPhotoIndex];
            if (imgEl) {
                imgEl.src = photo.url;
                imgEl.alt = `Photo of ${pet.name}`;
                imgEl.hidden = false;
            }
            if (fallbackEl) fallbackEl.hidden = true;
            if (captionEl) {
                captionEl.textContent = photo.caption || "";
                captionEl.hidden = !photo.caption;
            }
            if (photoCounterEl) {
                photoCounterEl.textContent = `${currentPhotoIndex + 1} / ${photos.length}`;
                photoCounterEl.hidden = !hasMultiple;
            }
        } else {
            if (imgEl) { imgEl.hidden = true; imgEl.removeAttribute("src"); }
            if (fallbackEl) fallbackEl.hidden = false;
            if (captionEl) captionEl.hidden = true;
            if (photoCounterEl) photoCounterEl.hidden = true;
        }

        if (photoPrevBtn) photoPrevBtn.hidden = !hasMultiple;
        if (photoNextBtn) photoNextBtn.hidden = !hasMultiple;
    }

    function replayStaging() {
        dialog.classList.remove("is-staged");
        if (stageRaf) cancelAnimationFrame(stageRaf);
        stageRaf = requestAnimationFrame(() => {
            // Force layout before re-adding .is-staged so each beat replays cleanly.
            void dialog.offsetWidth;
            dialog.classList.add("is-staged");
        });
    }

    function renderPet(index) {
        if (!items.length) return;
        currentIndex = wrapIndex(index, items.length);
        currentPhotoIndex = 0;
        const pet = items[currentIndex].data;

        renderPhoto(pet);

        if (nameEl) nameEl.textContent = pet.name;
        if (statusEl) {
            statusEl.textContent = pet.statusLabel;
            statusEl.className = `badge ${pet.statusClass}`;
        }
        if (ageEl) ageEl.textContent = pet.ageLine;
        if (metaEl) metaEl.textContent = pet.metaLine;

        if (storyEl) storyEl.textContent = truncateStory(pet.story);
        if (traitsEl) {
            traitsEl.innerHTML = "";
            for (const trait of pet.traits) {
                const li = document.createElement("li");
                li.textContent = trait;
                traitsEl.appendChild(li);
            }
            traitsEl.hidden = pet.traits.length === 0;
        }

        if (healthEl) healthEl.textContent = pet.healthStatus;
        if (vaccinationEl) vaccinationEl.textContent = pet.vaccination;
        if (spayedEl) spayedEl.textContent = pet.spayedNeutered;
        if (medicalRowEl && medicalEl) {
            medicalEl.textContent = pet.medicalNotes;
            medicalRowEl.hidden = !pet.medicalNotes;
        }

        if (rescuerNameEl) rescuerNameEl.textContent = pet.rescuerName;
        if (rescuerBadgeWrap && rescuerBadgeEl) {
            rescuerBadgeEl.textContent = pet.rescuerBadge ? `✓ ${pet.rescuerBadge}` : "";
            rescuerBadgeWrap.hidden = !pet.rescuerBadge;
        }
        if (rescuerLocEl) rescuerLocEl.textContent = pet.location ? `Located in ${pet.location}` : "";
        if (rescuerLinkEl) {
            rescuerLinkEl.href = pet.rescuerUrl || "#";
            rescuerLinkEl.hidden = !pet.rescuerUrl;
        }

        if (primaryCtaEl) {
            if (pet.applyUrl) {
                primaryCtaEl.href = pet.applyUrl;
                primaryCtaEl.textContent = `Adopt ${pet.name}`;
                primaryCtaEl.className = "btn btn-primary rounded-pill px-4";
                primaryCtaEl.hidden = false;
            } else if (pet.editUrl) {
                primaryCtaEl.href = pet.editUrl;
                primaryCtaEl.textContent = `Edit ${pet.name}`;
                primaryCtaEl.className = "btn btn-butter rounded-pill px-4";
                primaryCtaEl.hidden = false;
            } else {
                primaryCtaEl.hidden = true;
            }
        }
        if (detailsLinkEl) {
            detailsLinkEl.href = pet.detailsUrl;
        }
        if (copyLinkBtn) {
            if (copyResetTimer) {
                clearTimeout(copyResetTimer);
                copyResetTimer = null;
            }
            copyLinkBtn.classList.remove("is-copied");
            if (copyLinkLabel) copyLinkLabel.textContent = "Copy link";
            else copyLinkBtn.textContent = "Copy link";
        }

        const multiplePets = items.length > 1;
        if (prevPetBtn) prevPetBtn.disabled = !multiplePets;
        if (nextPetBtn) nextPetBtn.disabled = !multiplePets;
        if (petPosEl) petPosEl.textContent = `${currentIndex + 1} / ${items.length}`;

        setFocusTab("story", false);
        replayStaging();
    }

    function openPreview(petId, triggerEl) {
        items = collectPets();
        if (!items.length) return;
        const foundIdx = items.findIndex(item => item.data.id === Number(petId));
        lastTriggerEl = triggerEl || null;

        // Origin-aware animation: spring the Spotlight modal from the clicked card's screen position.
        if (triggerEl && typeof triggerEl.getBoundingClientRect === "function" && window.innerWidth > 0 && window.innerHeight > 0) {
            const rect = triggerEl.getBoundingClientRect();
            const ox = Math.min(88, Math.max(12, Math.round(((rect.left + rect.width / 2) / window.innerWidth) * 100)));
            const oy = Math.min(88, Math.max(12, Math.round(((rect.top + rect.height / 2) / window.innerHeight) * 100)));
            dialog.style.setProperty("--origin-x", `${ox}%`);
            dialog.style.setProperty("--origin-y", `${oy}%`);
        } else {
            dialog.style.removeProperty("--origin-x");
            dialog.style.removeProperty("--origin-y");
        }

        backdrop.hidden = false;
        document.body.classList.add("pet-preview-open");
        renderPet(foundIdx >= 0 ? foundIdx : 0);

        requestAnimationFrame(() => {
            backdrop.classList.add("is-open");
            dialog.focus({ preventScroll: true });
        });
    }

    function closePreview() {
        if (backdrop.hidden) return;
        backdrop.classList.remove("is-open");
        dialog.classList.remove("is-staged");
        document.body.classList.remove("pet-preview-open");
        backdrop.hidden = true;
        if (lastTriggerEl && typeof lastTriggerEl.focus === "function") {
            lastTriggerEl.focus({ preventScroll: true });
        }
        lastTriggerEl = null;
    }

    document.addEventListener("click", event => {
        const trigger = event.target.closest("[data-pet-preview-trigger]");
        if (!trigger) return;
        event.preventDefault();
        openPreview(trigger.dataset.petPreviewTrigger, trigger);
    });

    closeBtn?.addEventListener("click", closePreview);
    backdrop.addEventListener("click", event => {
        if (event.target === backdrop) closePreview();
    });

    for (const btn of tabBtns) {
        btn.addEventListener("click", () => setFocusTab(btn.dataset.focusTab));
    }

    nextFocusBtn?.addEventListener("click", () => {
        setFocusTab(nextFocusStep(currentFocusKey).key);
    });

    photoPrevBtn?.addEventListener("click", () => {
        if (!items.length) return;
        currentPhotoIndex -= 1;
        renderPhoto(items[currentIndex].data);
    });

    photoNextBtn?.addEventListener("click", () => {
        if (!items.length) return;
        currentPhotoIndex += 1;
        renderPhoto(items[currentIndex].data);
    });

    prevPetBtn?.addEventListener("click", () => renderPet(currentIndex - 1));
    nextPetBtn?.addEventListener("click", () => renderPet(currentIndex + 1));

    copyLinkBtn?.addEventListener("click", () => {
        if (!items.length) return;
        const pet = items[currentIndex].data;
        const url = new URL(pet.detailsUrl, root.location?.origin || window.location.origin).href;
        const markCopied = () => {
            copyLinkBtn.classList.add("is-copied");
            if (copyLinkLabel) copyLinkLabel.textContent = "Copied!";
            else copyLinkBtn.textContent = "Copied! ✓";
            if (copyResetTimer) clearTimeout(copyResetTimer);
            copyResetTimer = setTimeout(() => {
                copyLinkBtn.classList.remove("is-copied");
                if (copyLinkLabel) copyLinkLabel.textContent = "Copy link";
                else copyLinkBtn.textContent = "Copy link";
                copyResetTimer = null;
            }, 1600);
        };
        if (navigator.clipboard && typeof navigator.clipboard.writeText === "function") {
            navigator.clipboard.writeText(url).then(markCopied).catch(() => {});
        }
    });

    if (photoFrame) {
        let touchStartX = 0;
        let touchStartY = 0;
        photoFrame.addEventListener("touchstart", event => {
            if (event.touches.length !== 1) return;
            touchStartX = event.touches[0].clientX;
            touchStartY = event.touches[0].clientY;
        }, { passive: true });
        photoFrame.addEventListener("touchend", event => {
            if (!items.length || event.changedTouches.length !== 1) return;
            const dx = event.changedTouches[0].clientX - touchStartX;
            const dy = event.changedTouches[0].clientY - touchStartY;
            if (Math.abs(dx) < 45 || Math.abs(dy) >= 60) return;
            const direction = dx < 0 ? 1 : -1;
            const pet = items[currentIndex].data;
            if (pet.photos.length > 1) {
                currentPhotoIndex += direction;
                renderPhoto(pet);
            } else {
                renderPet(currentIndex + direction);
            }
        }, { passive: true });
    }

    document.addEventListener("keydown", event => {
        if (backdrop.hidden) return;
        if (event.key === "Escape") {
            event.preventDefault();
            closePreview();
        } else if (event.key === "ArrowRight") {
            event.preventDefault();
            renderPet(currentIndex + 1);
        } else if (event.key === "ArrowLeft") {
            event.preventDefault();
            renderPet(currentIndex - 1);
        }
    });
})(typeof window !== "undefined" ? window : globalThis);
