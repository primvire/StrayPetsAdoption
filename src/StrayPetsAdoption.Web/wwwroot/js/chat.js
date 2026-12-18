// Post-adoption chat: polling while the page is visible, sending with a duplicate-send guard, photo preview,
// quick replies, Enter to send, "Seen" and a dismissible tip. Messages are built with DOM text nodes, never HTML,
// and only https:// addresses become links, matching Services/Chat/ChatText.cs on the server.
(function (root) {
    "use strict";

    const POLL_MS = 5000;
    const LINK_REL = "nofollow noopener noreferrer ugc";
    const ALLOWED_TYPES = new Set(["image/jpeg", "image/png", "image/webp"]);
    const ALLOWED_EXT = /\.(jpe?g|png|webp)$/i;
    const DEFAULT_MAX_BYTES = 5 * 1024 * 1024;
    const ALLOWED_VIDEO_TYPES = new Set(["video/mp4", "video/webm", "video/quicktime"]);
    const ALLOWED_VIDEO_EXT = /\.(mp4|webm|mov)$/i;
    const DEFAULT_MAX_VIDEO_BYTES = 25 * 1024 * 1024;

    function validateChatPhoto(file, maxBytes) {
        if (!file) return null;
        const typeOk = file.type ? ALLOWED_TYPES.has(file.type.toLowerCase()) : ALLOWED_EXT.test(file.name || "");
        if (!typeOk) return "The photo must be a .jpg, .jpeg, .png or .webp file.";
        if (file.size > (maxBytes || DEFAULT_MAX_BYTES)) return "The photo must be 5 MB or smaller.";
        return null;
    }

    function validateChatVideo(file, maxBytes) {
        if (!file) return null;
        const typeOk = file.type ? ALLOWED_VIDEO_TYPES.has(file.type.toLowerCase()) : ALLOWED_VIDEO_EXT.test(file.name || "");
        if (!typeOk) return "The video must be an MP4, WebM or MOV file.";
        if (file.size > (maxBytes || DEFAULT_MAX_VIDEO_BYTES)) return "The video must be 25 MB or smaller.";
        return null;
    }

    /** Splits text into plain parts and https:// links. Trailing punctuation stays outside the link. */
    function linkify(text) {
        const parts = [];
        const pattern = /https:\/\/[^\s<>"]+/gi;
        let position = 0;
        for (const match of (text || "").matchAll(pattern)) {
            const url = match[0].replace(/[.,!?;:)'"]+$/, "");
            if (match.index > position) parts.push({ type: "text", value: text.slice(position, match.index) });
            parts.push(isSafeHttps(url) ? { type: "link", value: url } : { type: "text", value: url });
            position = match.index + url.length;
        }
        if (position < (text || "").length) parts.push({ type: "text", value: text.slice(position) });
        return parts;
    }

    function isSafeHttps(url) {
        try {
            const parsed = new URL(url);
            return parsed.protocol === "https:" && parsed.username === "" && parsed.password === "";
        } catch {
            return false;
        }
    }

    /** Messages not yet on the page, oldest first; a message already shown is never added twice. */
    function newMessages(shownIds, incoming) {
        const seen = new Set(shownIds);
        return incoming.filter(m => !seen.has(m.id)).sort((a, b) => a.id - b.id);
    }

    /** Lowest message id currently shown on the page, or 0 when none are rendered. */
    function oldestShownId(shownIds) {
        return shownIds.length ? Math.min(...shownIds) : 0;
    }

    /** Enter sends; Shift+Enter, and Enter while an input method is composing, add a line. */
    function shouldSend(event) {
        return event.key === "Enter" && !event.shiftKey && !event.isComposing;
    }

    function newClientId() {
        if (root.crypto && root.crypto.randomUUID) return root.crypto.randomUUID();
        return `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`;
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { linkify, isSafeHttps, newMessages, oldestShownId, shouldSend, validateChatPhoto, validateChatVideo, LINK_REL };
        return;
    }

    const chat = document.getElementById("chat");
    if (!chat) return;

    const conversationId = chat.dataset.conversationId;
    const isAdmin = chat.dataset.admin === "true";
    const viewingOlder = chat.dataset.viewingOlder === "true";
    let canSend = chat.dataset.canSend === "true";
    let lastId = Number(chat.dataset.lastId) || 0;
    let seenUpTo = Number(chat.dataset.seenUpTo) || 0;
    const list = document.getElementById("messages");
    const seen = document.getElementById("seen");
    const olderBar = document.getElementById("older-messages-bar");
    const olderLink = document.getElementById("load-older-link");
    const form = document.getElementById("send-form");
    const token = form ? form.querySelector("input[name='__RequestVerificationToken']")?.value : null;

    function appendText(container, text) {
        const lines = (text || "").split(/\r?\n/);
        lines.forEach((line, index) => {
            if (index > 0) container.appendChild(document.createElement("br"));
            for (const part of linkify(line)) {
                if (part.type === "link") {
                    const a = document.createElement("a");
                    a.href = part.value;
                    a.textContent = part.value;
                    a.target = "_blank";
                    a.rel = LINK_REL;
                    container.appendChild(a);
                } else {
                    container.appendChild(document.createTextNode(part.value));
                }
            }
        });
    }

    function render(message) {
        const row = document.createElement("div");
        row.dataset.messageId = message.id;
        if (message.isSystem) {
            row.className = "text-center small text-muted my-2";
            appendText(row, message.body);
            return row;
        }
        row.className = "d-flex mb-2" + (message.mine ? " justify-content-end" : "");
        row.dataset.mine = message.mine ? "true" : "false";
        const bubble = document.createElement("div");
        bubble.className = "p-2 rounded " + (message.mine ? "bg-primary text-white" : "bg-white border");
        bubble.style.maxWidth = "75%";
        if (message.imageUrl) {
            const link = document.createElement("a");
            link.href = message.imageUrl;
            link.target = "_blank";
            link.rel = "noopener";
            const img = document.createElement("img");
            img.src = message.imageUrl;
            img.alt = "Photo in chat";
            img.className = "img-fluid rounded mb-1";
            img.style.maxHeight = "240px";
            link.appendChild(img);
            bubble.appendChild(link);
        }
        if (message.videoUrl) {
            const video = document.createElement("video");
            video.src = message.videoUrl;
            video.controls = true;
            video.playsInline = true;
            video.preload = "metadata";
            video.className = "rounded mb-1 d-block w-100";
            video.style.maxHeight = "260px";
            bubble.appendChild(video);
        }
        if (message.body) {
            const text = document.createElement("div");
            text.className = "chat-text";
            appendText(text, message.body);
            bubble.appendChild(text);
        }
        const time = document.createElement("div");
        time.className = "small opacity-75 text-end";
        time.textContent = new Date(message.sentAt).toLocaleString([], { month: "short", day: "numeric", hour: "numeric", minute: "2-digit" });
        bubble.appendChild(time);
        row.appendChild(bubble);
        return row;
    }

    function shownIds() {
        return [...list.querySelectorAll("[data-message-id]")].map(e => Number(e.dataset.messageId));
    }

    function add(messages) {
        const fresh = newMessages(shownIds(), messages);
        if (fresh.length === 0) return false;
        const nearBottom = list.scrollHeight - list.scrollTop - list.clientHeight < 80;
        for (const message of fresh) {
            list.insertBefore(render(message), seen);
            lastId = Math.max(lastId, message.id);
        }
        if (nearBottom || fresh.some(m => m.mine)) list.scrollTop = list.scrollHeight;
        return fresh.some(m => !m.mine && !m.isSystem);
    }

    function showSeen() {
        const own = [...list.querySelectorAll("[data-mine='true']")];
        const last = own.length ? Number(own[own.length - 1].dataset.messageId) : 0;
        seen.hidden = !(last > 0 && seenUpTo >= last);
    }

    async function markRead() {
        if (isAdmin || !token || document.hidden) return;
        await fetch(`/Messages/${conversationId}/Read`, { method: "POST", headers: { RequestVerificationToken: token } });
    }

    let loadingOlder = false;
    async function loadOlder(event) {
        if (event) event.preventDefault();
        if (loadingOlder || !olderLink) return;
        const beforeId = oldestShownId(shownIds());
        if (!beforeId) return;
        loadingOlder = true;
        olderLink.classList.add("disabled");
        olderLink.setAttribute("aria-disabled", "true");
        try {
            const response = await fetch(`/Messages/${conversationId}/Older?beforeId=${beforeId}`, { headers: { Accept: "application/json" } });
            if (!response.ok) return;
            const data = await response.json();
            const fresh = newMessages(shownIds(), data.messages || []);
            const prevHeight = list.scrollHeight;
            const prevTop = list.scrollTop;
            const anchor = list.querySelector("[data-message-id]") || seen;
            for (const message of fresh) {
                list.insertBefore(render(message), anchor);
                lastId = Math.max(lastId, message.id);
            }
            list.scrollTop = prevTop + (list.scrollHeight - prevHeight);
            showSeen();
            if (!data.hasOlder) {
                if (olderBar) olderBar.hidden = true;
            } else {
                const nextBefore = oldestShownId(shownIds());
                olderLink.href = `/Messages/${conversationId}?beforeId=${nextBefore}`;
            }
        } catch (err) {
            console.error("Failed to load older messages.", err);
        } finally {
            loadingOlder = false;
            olderLink.classList.remove("disabled");
            olderLink.removeAttribute("aria-disabled");
        }
    }

    if (olderLink) {
        olderLink.addEventListener("click", loadOlder);
    }

    let polling = false;
    async function poll() {
        if (polling || document.hidden || viewingOlder) return;
        polling = true;
        try {
            const response = await fetch(`/Messages/${conversationId}/Poll?after=${lastId}`, { headers: { Accept: "application/json" } });
            if (!response.ok) return;
            const data = await response.json();
            if (add(data.messages)) await markRead();
            seenUpTo = data.seenUpTo;
            showSeen();
            if (!data.canSend && canSend) {
                canSend = false;
                location.reload(); // the other member was suspended: show the read-only banner
            }
        } catch (error) {
            console.error("Chat polling failed; retrying.", error);
        } finally {
            polling = false;
        }
    }

    list.scrollTop = list.scrollHeight;
    showSeen();
    setInterval(poll, POLL_MS);
    document.addEventListener("visibilitychange", () => { if (!document.hidden) { poll(); markRead(); } });

    // The handover tip stays dismissed on this device.
    const tip = document.getElementById("handover-tip");
    if (tip) {
        if (localStorage.getItem("chatTipDismissed") === "1") tip.remove();
        else tip.addEventListener("closed.bs.alert", () => localStorage.setItem("chatTipDismissed", "1"));
    }

    function wirePhotoPreview(inputEl, previewEl, clearEl, errorEl, maxBytes) {
        if (!inputEl || !previewEl) return;
        inputEl.addEventListener("change", () => {
            const file = inputEl.files[0];
            if (!file) { previewEl.hidden = true; if (errorEl) errorEl.textContent = ""; return; }
            if (errorEl) errorEl.textContent = validateChatPhoto(file, maxBytes) || "";
            const img = previewEl.querySelector("img");
            if (img.src) URL.revokeObjectURL(img.src);
            img.src = URL.createObjectURL(file);
            previewEl.hidden = false;
        });
        if (clearEl) {
            clearEl.addEventListener("click", () => {
                inputEl.value = "";
                previewEl.hidden = true;
                if (errorEl) errorEl.textContent = "";
            });
        }
    }

    const updatePhoto = document.getElementById("update-photo");
    wirePhotoPreview(
        updatePhoto,
        document.getElementById("update-photo-preview"),
        document.getElementById("update-photo-clear"),
        document.getElementById("update-error"),
        Number(updatePhoto?.dataset.maxBytes) || DEFAULT_MAX_BYTES);

    if (!form) return;
    const body = document.getElementById("body");
    const photo = document.getElementById("photo");
    const preview = document.getElementById("photo-preview");
    const videoInput = document.getElementById("video");
    const videoPreview = document.getElementById("video-preview");
    const videoClear = document.getElementById("video-clear");
    const count = document.getElementById("count");
    const error = document.getElementById("send-error");
    const clientId = document.getElementById("client-message-id");
    const submitBtn = form.querySelector("button[type='submit']");
    const maxPhotoBytes = Number(photo?.dataset.maxBytes) || DEFAULT_MAX_BYTES;
    const maxVideoBytes = Number(videoInput?.dataset.maxBytes) || DEFAULT_MAX_VIDEO_BYTES;
    let pendingId = null;
    let sending = false;

    const updateCount = () => { count.textContent = body.value.length; };
    body.addEventListener("input", updateCount);
    body.addEventListener("keydown", event => {
        if (shouldSend(event)) {
            event.preventDefault();
            form.requestSubmit();
        }
    });

    document.querySelectorAll("[data-quick-reply]").forEach(button => button.addEventListener("click", () => {
        body.value = button.dataset.quickReply;
        updateCount();
        body.focus();
    }));

    wirePhotoPreview(photo, preview, document.getElementById("photo-clear"), error, maxPhotoBytes);

    if (videoInput && videoPreview) {
        videoInput.addEventListener("change", () => {
            const file = videoInput.files[0];
            if (!file) { videoPreview.hidden = true; error.textContent = ""; return; }
            error.textContent = validateChatVideo(file, maxVideoBytes) || "";
            const vid = videoPreview.querySelector("video");
            if (vid.src) URL.revokeObjectURL(vid.src);
            vid.src = URL.createObjectURL(file);
            videoPreview.hidden = false;
        });
        if (videoClear) {
            videoClear.addEventListener("click", () => {
                videoInput.value = "";
                const vid = videoPreview.querySelector("video");
                if (vid?.src) { URL.revokeObjectURL(vid.src); vid.removeAttribute("src"); }
                videoPreview.hidden = true;
                error.textContent = "";
            });
        }
    }

    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (sending) return;
        const selectedFile = photo.files[0];
        const selectedVideo = videoInput?.files[0];
        if (!body.value.trim() && !selectedFile && !selectedVideo) { error.textContent = "Type a message, or choose a photo or video."; return; }
        const photoErr = validateChatPhoto(selectedFile, maxPhotoBytes);
        if (photoErr) { error.textContent = photoErr; pendingId = null; return; }
        const videoErr = validateChatVideo(selectedVideo, maxVideoBytes);
        if (videoErr) { error.textContent = videoErr; pendingId = null; return; }
        sending = true;
        if (submitBtn) { submitBtn.disabled = true; submitBtn.textContent = "Sending…"; }
        error.textContent = "";
        // The same id is reused if this send is retried, so the server stores the message once.
        pendingId = pendingId || newClientId();
        clientId.value = pendingId;
        try {
            const response = await fetch(form.action, { method: "POST", body: new FormData(form), headers: { Accept: "application/json" } });
            if (response.status === 413) { error.textContent = "The attachment exceeds the maximum size limit."; pendingId = null; return; }
            if (response.status === 429) { error.textContent = "You're sending messages too quickly. Wait a moment."; return; }
            const data = await response.json().catch(() => ({}));
            if (!response.ok) { error.textContent = data.error || "The message could not be sent."; pendingId = null; return; }
            if (data.message) add([data.message]);
            body.value = "";
            photo.value = "";
            preview.hidden = true;
            if (videoInput) videoInput.value = "";
            if (videoPreview) videoPreview.hidden = true;
            updateCount();
            pendingId = null;
            showSeen();
        } catch {
            error.textContent = "No connection. Press Send again; the message will not be sent twice.";
        } finally {
            sending = false;
            if (submitBtn) { submitBtn.disabled = false; submitBtn.textContent = "Send"; }
        }
    });
})(typeof window !== "undefined" ? window : globalThis);
