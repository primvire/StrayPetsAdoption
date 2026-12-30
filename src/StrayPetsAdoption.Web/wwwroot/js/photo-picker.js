// The listing form's photo picker (Views/Shared/_PhotoPicker.cshtml): previews of the chosen photos, the cover
// choice and removing a photo before saving. The file box keeps the chosen files, so the form posts exactly what
// the previews show. The server checks every file again; this only saves a wasted upload.
(function (root) {
    "use strict";

    const TYPES = ["image/jpeg", "image/png", "image/webp"];

    /**
     * Which files can join the ones already chosen: allowed type, at most maxBytes, and no more than max in all.
     * Returns the accepted files and a message for each refused one.
     */
    function checkFiles(current, added, { max, maxBytes }) {
        const accepted = [...current];
        const problems = [];
        for (const file of added) {
            if (!TYPES.includes(file.type)) {
                problems.push(`${file.name} is not a JPG, PNG or WebP photo.`);
            } else if (file.size > maxBytes) {
                problems.push(`${file.name} is larger than ${Math.round(maxBytes / 1024 / 1024)} MB.`);
            } else if (accepted.some(f => f.name === file.name && f.size === file.size)) {
                // Chosen twice: keep one.
            } else if (accepted.length >= max) {
                problems.push(`${file.name} was not added: up to ${max} ${max === 1 ? "photo" : "photos"}.`);
            } else {
                accepted.push(file);
            }
        }
        return { accepted, problems };
    }

    /** The cover's index after removing the file at removedIndex. */
    function coverAfterRemoval(cover, removedIndex) {
        if (removedIndex === cover) return 0;
        return removedIndex < cover ? cover - 1 : cover;
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { checkFiles, coverAfterRemoval };
    }

    if (typeof document === "undefined") return;

    document.querySelectorAll("[data-photo-picker]").forEach(input => {
        const fieldset = input.closest("fieldset");
        const preview = fieldset.querySelector("[data-photo-preview]");
        const status = fieldset.querySelector("[data-photo-status]");
        const primaryField = fieldset.querySelector("[data-primary-index]");
        const chooseCover = input.dataset.chooseCover === "true";
        const limits = { max: Number(input.dataset.max), maxBytes: Number(input.dataset.maxBytes) };
        const canEdit = typeof DataTransfer === "function";
        let files = [];
        let cover = 0;
        let urls = [];
        let dragFrom = -1;
        let lastDragX = 0;
        let justDroppedIndex = -1;

        function movePhoto(fromIndex, toIndex) {
            if (fromIndex === toIndex || fromIndex < 0 || toIndex < 0 || fromIndex >= files.length || toIndex >= files.length) return;
            const [moved] = files.splice(fromIndex, 1);
            files.splice(toIndex, 0, moved);
            if (cover === fromIndex) cover = toIndex;
            else if (fromIndex < cover && toIndex >= cover) cover -= 1;
            else if (fromIndex > cover && toIndex <= cover) cover += 1;
            justDroppedIndex = toIndex;
            status.textContent = `Moved ${moved.name} to position ${toIndex + 1}.`;
            sync();
        }

        function sync() {
            if (canEdit) {
                const transfer = new DataTransfer();
                files.forEach(f => transfer.items.add(f));
                input.files = transfer.files;
            }
            if (primaryField) primaryField.value = String(cover);
            render();
        }

        function render() {
            urls.forEach(URL.revokeObjectURL);
            urls = files.map(f => URL.createObjectURL(f));
            preview.replaceChildren();
            preview.hidden = files.length === 0;
            files.forEach((file, index) => {
                const item = document.createElement("li");
                item.className = "photo-tile"
                    + (chooseCover && index === cover ? " is-cover" : "")
                    + (index === justDroppedIndex ? " just-dropped" : "");

                // Physics drag-and-drop reorder when multiple photos are staged.
                if (canEdit && files.length > 1) {
                    item.draggable = true;
                    item.title = "Drag to reorder photos";
                    item.addEventListener("dragstart", event => {
                        dragFrom = index;
                        lastDragX = event.clientX;
                        item.classList.add("is-dragging");
                        if (event.dataTransfer) {
                            event.dataTransfer.effectAllowed = "move";
                            event.dataTransfer.setData("text/plain", String(index));
                        }
                    });
                    item.addEventListener("drag", event => {
                        if (!event.clientX) return;
                        const vx = Math.max(-10, Math.min(10, (event.clientX - lastDragX) * 0.6));
                        lastDragX = event.clientX;
                        item.style.setProperty("--drag-tilt", `${vx.toFixed(1)}deg`);
                    });
                    item.addEventListener("dragover", event => {
                        if (dragFrom === -1 || dragFrom === index) return;
                        event.preventDefault();
                        item.classList.add("is-drop-target");
                    });
                    item.addEventListener("dragleave", () => item.classList.remove("is-drop-target"));
                    item.addEventListener("drop", event => {
                        event.preventDefault();
                        item.classList.remove("is-drop-target");
                        const source = dragFrom;
                        dragFrom = -1;
                        movePhoto(source, index);
                    });
                    item.addEventListener("dragend", () => {
                        dragFrom = -1;
                        item.classList.remove("is-dragging");
                        item.style.removeProperty("--drag-tilt");
                        preview.querySelectorAll(".is-drop-target").forEach(el => el.classList.remove("is-drop-target"));
                    });
                }

                const img = document.createElement("img");
                img.src = urls[index];
                img.alt = `Preview of ${file.name}`;
                item.appendChild(img);

                if (chooseCover && index === cover) {
                    const badge = document.createElement("span");
                    badge.className = "photo-badge";
                    badge.textContent = "Cover";
                    item.appendChild(badge);
                }

                const actions = document.createElement("div");
                actions.className = "photo-tile-actions";
                if (chooseCover && index !== cover) {
                    actions.appendChild(button("Make cover", `Make ${file.name} the cover photo`, () => { cover = index; sync(); }));
                }
                if (canEdit) {
                    actions.appendChild(button("Remove", `Remove ${file.name}`, () => {
                        files.splice(index, 1);
                        cover = coverAfterRemoval(cover, index);
                        sync();
                        status.textContent = `${file.name} removed.`;
                    }, true));
                }
                item.appendChild(actions);
                preview.appendChild(item);
            });
            justDroppedIndex = -1;
        }

        function button(text, label, onClick, danger) {
            const b = document.createElement("button");
            b.type = "button";
            b.className = "photo-chip" + (danger ? " photo-chip-danger" : "");
            b.textContent = text;
            b.setAttribute("aria-label", label);
            b.addEventListener("click", onClick);
            return b;
        }

        input.addEventListener("change", () => {
            const added = [...input.files];
            // Without DataTransfer the box can only hold its latest choice, so show just that.
            const result = checkFiles(canEdit ? files : [], added, limits);
            files = result.accepted;
            if (cover >= files.length) cover = 0;
            status.textContent = result.problems.join(" ");
            sync();
        });
    });

    // Keep unsaved listing edits when Make main or Delete triggers a photo postback on Edit.
    const editForm = document.querySelector("form.listing-form[data-pet-id]");
    if (editForm && typeof sessionStorage !== "undefined") {
        const draftKey = `spap-edit-draft-${editForm.dataset.petId}`;
        const serializeDraft = () => {
            const fields = [];
            editForm.querySelectorAll("input, select, textarea").forEach(el => {
                if (!el.name || el.type === "file" || el.type === "hidden") return;
                if (el.type === "checkbox" || el.type === "radio") {
                    fields.push({ name: el.name, value: el.value, checked: el.checked, kind: "check" });
                } else {
                    fields.push({ name: el.name, value: el.value, kind: "value" });
                }
            });
            return JSON.stringify(fields);
        };

        const rawDraft = sessionStorage.getItem(draftKey);
        if (rawDraft) {
            sessionStorage.removeItem(draftKey);
            try {
                const saved = JSON.parse(rawDraft);
                if (Array.isArray(saved)) {
                    saved.forEach(entry => {
                        if (entry.kind === "check") {
                            const match = [...editForm.querySelectorAll("input[type='checkbox'], input[type='radio']")]
                                .find(el => el.name === entry.name && el.value === entry.value);
                            if (match) match.checked = Boolean(entry.checked);
                        } else {
                            const el = editForm.querySelector(`[name="${CSS.escape(entry.name)}"]`);
                            if (el) {
                                el.value = entry.value;
                                if (el.dataset.addressLevel) el.dataset.addressValue = entry.value;
                                el.dispatchEvent(new Event("change", { bubbles: true }));
                            }
                        }
                    });
                }
            } catch {
                // Ignore corrupt storage values.
            }
        }

        document.querySelectorAll("form[id^='photo-main-'], form[id^='photo-delete-']").forEach(photoForm => {
            photoForm.addEventListener("submit", () => {
                sessionStorage.setItem(draftKey, serializeDraft());
            });
        });

        editForm.addEventListener("submit", () => {
            sessionStorage.removeItem(draftKey);
        });
    }
})(typeof window !== "undefined" ? window : globalThis);
