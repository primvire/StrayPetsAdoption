// Real-time voice & video calls via WebRTC with WebSocket signaling (primary) and HTTP polling fallback.
(function (root) {
    "use strict";

    const ICE_SERVERS = [
        { urls: "stun:stun.l.google.com:19302" },
        { urls: "stun:stun1.l.google.com:19302" },
    ];
    const FALLBACK_POLL_MS = 1200;

    /** Formats elapsed seconds as MM:SS. */
    function formatDuration(totalSeconds) {
        const s = Math.max(0, Math.floor(Number(totalSeconds) || 0));
        const mins = String(Math.floor(s / 60)).padStart(2, "0");
        const secs = String(s % 60).padStart(2, "0");
        return `${mins}:${secs}`;
    }

    function normalizeCallType(type) {
        return type === "video" ? "video" : "voice";
    }

    /** Detects whether a video stream is portrait (e.g. Android phone) or landscape (e.g. laptop). */
    function detectVideoOrientation(width, height) {
        const w = Number(width) || 0;
        const h = Number(height) || 0;
        return h > w ? "portrait" : "landscape";
    }

    /** Pure call state transition helper (also unit-tested in Node.js). */
    function nextCallState(current, event) {
        switch (event) {
            case "invite-sent": return current === "idle" ? "calling" : current;
            case "invite-received": return current === "idle" ? "ringing" : current;
            case "accepted": return (current === "calling" || current === "ringing") ? "connecting" : current;
            case "connected": return (current === "connecting" || current === "calling" || current === "ringing") ? "active" : current;
            case "rejected":
            case "ended": return "idle";
            default: return current;
        }
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { formatDuration, normalizeCallType, detectVideoOrientation, nextCallState };
        return;
    }

    const chat = document.getElementById("chat");
    if (!chat || chat.dataset.canSend !== "true" || chat.dataset.admin === "true") return;

    const conversationId = chat.dataset.conversationId;
    const voiceBtn = document.getElementById("btn-voice-call");
    const videoBtn = document.getElementById("btn-video-call");
    const incomingBanner = document.getElementById("call-incoming");
    const incomingText = document.getElementById("call-incoming-text");
    const acceptBtn = document.getElementById("btn-call-accept");
    const rejectBtn = document.getElementById("btn-call-reject");
    const stage = document.getElementById("call-stage");
    const videoWrap = document.getElementById("call-video-wrap");
    const remoteVideo = document.getElementById("call-remote-video");
    const localVideo = document.getElementById("call-local-video");
    const voicePlaceholder = document.getElementById("call-voice-placeholder");
    const statusLabel = document.getElementById("call-status-label");
    const timerLabel = document.getElementById("call-timer");
    const muteBtn = document.getElementById("btn-call-mute");
    const camBtn = document.getElementById("btn-call-camera");
    const fitBtn = document.getElementById("btn-call-fit");
    const expandBtn = document.getElementById("btn-call-expand");
    const endBtn = document.getElementById("btn-call-end");
    const callError = document.getElementById("call-error");
    const form = document.getElementById("send-form");
    const csrfToken = form?.querySelector("input[name='__RequestVerificationToken']")?.value || "";

    if (!voiceBtn || !videoBtn || !stage) return;

    let callState = "idle";
    let callType = "voice";
    let isCaller = false;
    let pc = null;
    let localStream = null;
    let pendingCandidates = [];
    let socket = null;
    let useHttpFallback = false;
    let lastSequence = 0;
    let pollTimer = null;
    let durationTimer = null;
    let elapsedSeconds = 0;

    function setError(msg) {
        if (callError) {
            callError.textContent = msg || "";
            callError.hidden = !msg;
        }
    }

    function setStatus(text) {
        if (statusLabel) statusLabel.textContent = text;
    }

    function startDurationTimer() {
        stopDurationTimer();
        elapsedSeconds = 0;
        if (timerLabel) timerLabel.textContent = "00:00";
        durationTimer = setInterval(() => {
            elapsedSeconds += 1;
            if (timerLabel) timerLabel.textContent = formatDuration(elapsedSeconds);
        }, 1000);
    }

    function stopDurationTimer() {
        if (durationTimer) {
            clearInterval(durationTimer);
            durationTimer = null;
        }
        if (timerLabel) timerLabel.textContent = "";
    }

    function updateCallUi() {
        const inCall = callState === "calling" || callState === "connecting" || callState === "active";
        stage.hidden = !inCall;
        if (incomingBanner) incomingBanner.hidden = callState !== "ringing";
        voiceBtn.disabled = inCall || callState === "ringing";
        videoBtn.disabled = inCall || callState === "ringing";

        const isVideo = callType === "video";
        if (remoteVideo) remoteVideo.hidden = !isVideo;
        if (localVideo) localVideo.hidden = !isVideo;
        if (voicePlaceholder) voicePlaceholder.hidden = isVideo;
        if (camBtn) camBtn.hidden = !isVideo;
        if (fitBtn) fitBtn.hidden = !isVideo;
        if (expandBtn) expandBtn.hidden = !isVideo;
    }

    function syncVideoOrientation(videoEl) {
        if (!videoEl || !videoEl.videoWidth || !videoEl.videoHeight) return;
        videoEl.dataset.orientation = detectVideoOrientation(videoEl.videoWidth, videoEl.videoHeight);
    }

    async function sendSignal(type, payload = null, explicitCallType = null) {
        const msg = { type, callType: explicitCallType || callType, payload: payload ? JSON.stringify(payload) : null };
        if (socket && socket.readyState === WebSocket.OPEN) {
            socket.send(JSON.stringify(msg));
            return;
        }
        try {
            await fetch(`/messages/${conversationId}/call/signal`, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": csrfToken,
                    "Accept": "application/json",
                },
                body: JSON.stringify(msg),
            });
        } catch {
            // Signaling failure handled gracefully on timeout/end.
        }
    }

    function startHttpPolling() {
        if (pollTimer) return;
        useHttpFallback = true;
        pollTimer = setInterval(async () => {
            if (document.hidden) return;
            try {
                const res = await fetch(`/messages/${conversationId}/call/poll?after=${lastSequence}`, {
                    headers: { Accept: "application/json" },
                });
                if (!res.ok) return;
                const data = await res.json();
                for (const sig of (data.signals || [])) {
                    lastSequence = Math.max(lastSequence, sig.sequence || 0);
                    await handleSignal(sig);
                }
            } catch {
                // Retry on next tick.
            }
        }, FALLBACK_POLL_MS);
    }

    function connectSignaling() {
        if (typeof WebSocket === "undefined") {
            startHttpPolling();
            return;
        }
        const proto = location.protocol === "https:" ? "wss:" : "ws:";
        try {
            socket = new WebSocket(`${proto}//${location.host}/ws/call/${conversationId}`);
            socket.addEventListener("message", async event => {
                try {
                    const sig = JSON.parse(event.data);
                    lastSequence = Math.max(lastSequence, sig.sequence || 0);
                    await handleSignal(sig);
                } catch {
                    // Ignore malformed frames.
                }
            });
            socket.addEventListener("error", () => {
                startHttpPolling();
            });
            socket.addEventListener("close", () => {
                if (!useHttpFallback) startHttpPolling();
            });
        } catch {
            startHttpPolling();
        }
    }

    async function acquireMedia(type) {
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            throw new Error("Your browser does not support voice/video calls on this connection.");
        }
        const constraints = type === "video"
            ? { audio: true, video: { facingMode: "user", width: { ideal: 960, max: 1280 }, height: { ideal: 720, max: 1280 } } }
            : { audio: true, video: false };
        localStream = await navigator.mediaDevices.getUserMedia(constraints);
        if (localVideo && type === "video") {
            localVideo.srcObject = localStream;
        }
    }

    function createPeerConnection() {
        pc = new RTCPeerConnection({ iceServers: ICE_SERVERS });
        if (localStream) {
            for (const track of localStream.getTracks()) {
                pc.addTrack(track, localStream);
            }
        }
        pc.addEventListener("icecandidate", event => {
            if (event.candidate) {
                sendSignal("webrtc-ice", event.candidate);
            }
        });
        pc.addEventListener("track", event => {
            if (remoteVideo && event.streams && event.streams[0]) {
                remoteVideo.srcObject = event.streams[0];
            }
        });
        pc.addEventListener("connectionstatechange", () => {
            if (!pc) return;
            if (pc.connectionState === "connected") {
                callState = nextCallState(callState, "connected");
                setStatus(callType === "video" ? "Video call connected" : "Voice call connected");
                startDurationTimer();
                updateCallUi();
            } else if (pc.connectionState === "failed" || pc.connectionState === "disconnected") {
                cleanupCall("Call disconnected.");
            }
        });
    }

    async function flushPendingCandidates() {
        if (!pc || !pc.remoteDescription) return;
        const queued = pendingCandidates.splice(0);
        for (const c of queued) {
            try { await pc.addIceCandidate(new RTCIceCandidate(c)); } catch { /* ignore stale candidate */ }
        }
    }

    function cleanupCall(reasonMessage = "") {
        stopDurationTimer();
        if (pc) {
            try { pc.close(); } catch { /* ignore */ }
            pc = null;
        }
        if (localStream) {
            for (const track of localStream.getTracks()) track.stop();
            localStream = null;
        }
        if (localVideo) { localVideo.srcObject = null; delete localVideo.dataset.orientation; }
        if (remoteVideo) { remoteVideo.srcObject = null; delete remoteVideo.dataset.orientation; }
        if (videoWrap) videoWrap.dataset.fit = "contain";
        if (fitBtn) fitBtn.textContent = "Full frame";
        stage.classList.remove("call-stage--expanded");
        if (expandBtn) expandBtn.textContent = "Expand";
        pendingCandidates = [];
        isCaller = false;
        callState = nextCallState(callState, "ended");
        if (muteBtn) muteBtn.textContent = "Mute";
        if (camBtn) camBtn.textContent = "Camera off";
        updateCallUi();
        if (reasonMessage) setError(reasonMessage);
    }

    async function startCall(type) {
        setError("");
        callType = normalizeCallType(type);
        isCaller = true;
        try {
            await acquireMedia(callType);
        } catch (err) {
            cleanupCall(err?.message || "Could not access microphone/camera. Please allow permission in your browser.");
            return;
        }
        callState = nextCallState(callState, "invite-sent");
        setStatus(callType === "video" ? "Calling (video)…" : "Calling (voice)…");
        updateCallUi();
        await sendSignal("call-invite", null, callType);
    }

    async function acceptIncomingCall() {
        setError("");
        isCaller = false;
        try {
            await acquireMedia(callType);
        } catch (err) {
            await sendSignal("call-reject", { reason: "No media access" });
            cleanupCall(err?.message || "Could not access microphone/camera.");
            return;
        }
        createPeerConnection();
        callState = nextCallState(callState, "accepted");
        setStatus("Connecting…");
        updateCallUi();
        await sendSignal("call-accept", null, callType);
    }

    async function rejectIncomingCall() {
        await sendSignal("call-reject", { reason: "Declined" });
        cleanupCall("");
    }

    async function endActiveCall() {
        await sendSignal("call-end", null);
        cleanupCall("");
    }

    async function handleSignal(sig) {
        const payload = sig.payload ? JSON.parse(sig.payload) : null;
        switch (sig.type) {
            case "call-invite":
                if (callState !== "idle") {
                    await sendSignal("call-reject", { reason: "Busy" });
                    return;
                }
                callType = normalizeCallType(sig.callType);
                callState = nextCallState(callState, "invite-received");
                if (incomingText) {
                    incomingText.textContent = `${sig.senderName || "Member"} is calling (${callType === "video" ? "Video call" : "Voice call"})…`;
                }
                setError("");
                updateCallUi();
                break;

            case "call-accept":
                if (!isCaller || callState !== "calling") return;
                callState = nextCallState(callState, "accepted");
                setStatus("Connecting…");
                updateCallUi();
                createPeerConnection();
                const offer = await pc.createOffer();
                await pc.setLocalDescription(offer);
                await sendSignal("webrtc-offer", offer);
                break;

            case "call-reject":
                cleanupCall(payload?.reason === "Busy" ? "The other member is already on a call." : "Call declined.");
                break;

            case "call-end":
                cleanupCall("Call ended.");
                break;

            case "webrtc-offer":
                if (!pc) createPeerConnection();
                await pc.setRemoteDescription(new RTCSessionDescription(payload));
                await flushPendingCandidates();
                const answer = await pc.createAnswer();
                await pc.setLocalDescription(answer);
                await sendSignal("webrtc-answer", answer);
                break;

            case "webrtc-answer":
                if (!pc) return;
                await pc.setRemoteDescription(new RTCSessionDescription(payload));
                await flushPendingCandidates();
                break;

            case "webrtc-ice":
                if (!payload) return;
                if (pc && pc.remoteDescription) {
                    try { await pc.addIceCandidate(new RTCIceCandidate(payload)); } catch { /* ignore */ }
                } else {
                    pendingCandidates.push(payload);
                }
                break;
        }
    }

    voiceBtn.addEventListener("click", () => startCall("voice"));
    videoBtn.addEventListener("click", () => startCall("video"));
    acceptBtn?.addEventListener("click", acceptIncomingCall);
    rejectBtn?.addEventListener("click", rejectIncomingCall);
    endBtn?.addEventListener("click", endActiveCall);

    muteBtn?.addEventListener("click", () => {
        if (!localStream) return;
        const audioTrack = localStream.getAudioTracks()[0];
        if (!audioTrack) return;
        audioTrack.enabled = !audioTrack.enabled;
        muteBtn.textContent = audioTrack.enabled ? "Mute" : "Unmute";
    });

    camBtn?.addEventListener("click", () => {
        if (!localStream) return;
        const videoTrack = localStream.getVideoTracks()[0];
        if (!videoTrack) return;
        videoTrack.enabled = !videoTrack.enabled;
        camBtn.textContent = videoTrack.enabled ? "Camera off" : "Camera on";
    });

    fitBtn?.addEventListener("click", () => {
        if (!videoWrap) return;
        const nextFit = videoWrap.dataset.fit === "cover" ? "contain" : "cover";
        videoWrap.dataset.fit = nextFit;
        fitBtn.textContent = nextFit === "cover" ? "Fill screen" : "Full frame";
    });

    expandBtn?.addEventListener("click", () => {
        const expanded = stage.classList.toggle("call-stage--expanded");
        expandBtn.textContent = expanded ? "Shrink" : "Expand";
    });

    for (const videoEl of [localVideo, remoteVideo]) {
        if (!videoEl) continue;
        videoEl.addEventListener("loadedmetadata", () => syncVideoOrientation(videoEl));
        videoEl.addEventListener("resize", () => syncVideoOrientation(videoEl));
    }

    window.addEventListener("beforeunload", () => {
        if (callState !== "idle") {
            sendSignal("call-end", null);
        }
    });

    connectSignaling();
    updateCallUi();
})(typeof window !== "undefined" ? window : globalThis);
