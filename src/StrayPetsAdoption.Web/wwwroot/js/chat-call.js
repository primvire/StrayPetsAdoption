// Real-time voice & video calls via WebRTC with WebSocket signaling (primary) and HTTP polling fallback.
(function (root) {
    "use strict";

    // Fast, reachable STUN + TURN relay servers (UDP, TCP, and port 443) so calls connect reliably
    // across laptop Wi-Fi, campus/office firewalls, and Android 4G/5G carrier-grade NAT.
    const ICE_SERVERS = [
        { urls: "stun:stun.l.google.com:19302" },
        { urls: "stun:stun1.l.google.com:19302" },
        { urls: "stun:stun.cloudflare.com:3478" },
        { urls: "stun:global.stun.twilio.com:3478" },
        {
            urls: "turn:global.relay.metered.ca:80",
            username: "openrelayproject",
            credential: "openrelayproject",
        },
        {
            urls: "turn:global.relay.metered.ca:443",
            username: "openrelayproject",
            credential: "openrelayproject",
        },
        {
            urls: "turn:standard.relay.metered.ca:80",
            username: "openrelayproject",
            credential: "openrelayproject",
        },
        {
            urls: "turn:standard.relay.metered.ca:443?transport=tcp",
            username: "openrelayproject",
            credential: "openrelayproject",
        },
    ];
    const IDLE_POLL_MS = 1500;
    const ACTIVE_POLL_MS = 450;
    const WS_PING_MS = 25000;
    const WS_RECONNECT_MS = 5000;
    const DISCONNECT_GRACE_MS = 10000;
    const CONNECT_TIMEOUT_MS = 30000;
    const RING_TIMEOUT_MS = 35000;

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
    const remoteAudio = document.getElementById("call-remote-audio");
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
    const csrfToken = form?.querySelector("input[name='__RequestVerificationToken']")?.value
        || document.querySelector("input[name='__RequestVerificationToken']")?.value
        || "";

    if (!voiceBtn || !videoBtn || !stage) return;

    let callState = "idle";
    let callType = "voice";
    let isCaller = false;
    let pc = null;
    let localStream = null;
    let remoteStream = null;
    let pendingCandidates = [];
    let socket = null;
    let pingTimer = null;
    let wsReconnectTimer = null;
    let lastSequence = 0;
    let pollTimer = null;
    let pollingInFlight = false;
    let durationTimer = null;
    let disconnectTimer = null;
    let connectTimeoutTimer = null;
    let ringTimeoutTimer = null;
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

    function clearRecoveryTimers() {
        if (disconnectTimer) { clearTimeout(disconnectTimer); disconnectTimer = null; }
        if (connectTimeoutTimer) { clearTimeout(connectTimeoutTimer); connectTimeoutTimer = null; }
        if (ringTimeoutTimer) { clearTimeout(ringTimeoutTimer); ringTimeoutTimer = null; }
    }

    // Unlock audio/video playback inside the user's click gesture so remote media plays on mobile/desktop callers.
    function primePlaybackElements() {
        if (remoteAudio) {
            remoteAudio.play().catch(() => {});
        }
        if (remoteVideo && callType === "video") {
            remoteVideo.play().catch(() => {});
        }
    }

    function startDurationTimer() {
        if (durationTimer) return;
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
        if (remoteVideo) {
            remoteVideo.hidden = !isVideo;
            remoteVideo.muted = !isVideo;
        }
        if (remoteAudio) {
            remoteAudio.muted = isVideo;
        }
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

    async function sendSignal(type, payload = null, explicitCallType = null, keepalive = false) {
        const msg = { type, callType: explicitCallType || callType, payload: payload ? JSON.stringify(payload) : null };
        // Send critical control, SDP, and server-reflexive/relay ICE candidates via HTTP POST so they
        // succeed even on half-open mobile WebSockets; local host candidates can still use WebSocket.
        const isCriticalIce = type === "webrtc-ice" && payload?.candidate
            && (payload.candidate.includes(" typ relay ") || payload.candidate.includes(" typ srflx "));
        const useWs = !keepalive && type === "webrtc-ice" && !isCriticalIce && socket && socket.readyState === WebSocket.OPEN;
        if (useWs) {
            try {
                socket.send(JSON.stringify(msg));
                return true;
            } catch {
                // Fall through to HTTP POST fallback.
            }
        }
        try {
            const res = await fetch(`/messages/${conversationId}/call/signal`, {
                method: "POST",
                keepalive,
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": csrfToken,
                    "Accept": "application/json",
                },
                body: JSON.stringify(msg),
            });
            return res.ok;
        } catch {
            return false;
        }
    }

    function scheduleNextPoll() {
        if (pollTimer) {
            clearTimeout(pollTimer);
            pollTimer = null;
        }
        if (socket && socket.readyState === WebSocket.OPEN) return;
        const interval = (callState === "calling" || callState === "connecting" || callState === "ringing")
            ? ACTIVE_POLL_MS
            : IDLE_POLL_MS;
        pollTimer = setTimeout(runHttpPoll, interval);
    }

    async function runHttpPoll() {
        pollTimer = null;
        if (socket && socket.readyState === WebSocket.OPEN) return;
        // Keep polling while in a call/ringing even if a mobile permission prompt briefly hides the tab.
        if (document.hidden && callState === "idle") {
            scheduleNextPoll();
            return;
        }
        if (pollingInFlight) {
            scheduleNextPoll();
            return;
        }
        pollingInFlight = true;
        try {
            const res = await fetch(`/messages/${conversationId}/call/poll?after=${lastSequence}`, {
                headers: { Accept: "application/json" },
                cache: "no-store",
            });
            if (res.ok) {
                const data = await res.json();
                for (const sig of (data.signals || [])) {
                    await processIncomingSignal(sig);
                }
            }
        } catch {
            // Retry on next tick.
        } finally {
            pollingInFlight = false;
            scheduleNextPoll();
        }
    }

    function startHttpPolling() {
        if (!pollTimer && !pollingInFlight) {
            pollTimer = setTimeout(runHttpPoll, 50);
        }
    }

    function stopWsPing() {
        if (pingTimer) {
            clearInterval(pingTimer);
            pingTimer = null;
        }
    }

    function scheduleWsReconnect() {
        if (wsReconnectTimer || typeof WebSocket === "undefined") return;
        wsReconnectTimer = setTimeout(() => {
            wsReconnectTimer = null;
            if (!socket || socket.readyState === WebSocket.CLOSED) {
                connectSignaling();
            }
        }, WS_RECONNECT_MS);
    }

    async function processIncomingSignal(sig) {
        if (!sig) return;
        const seq = Number(sig.sequence) || 0;
        if (seq > 0 && seq <= lastSequence) return;
        if (seq > lastSequence) lastSequence = seq;
        await handleSignal(sig);
    }

    function connectSignaling() {
        if (typeof WebSocket === "undefined") {
            startHttpPolling();
            return;
        }
        if (socket && (socket.readyState === WebSocket.OPEN || socket.readyState === WebSocket.CONNECTING)) {
            return;
        }
        const proto = location.protocol === "https:" ? "wss:" : "ws:";
        try {
            socket = new WebSocket(`${proto}//${location.host}/ws/call/${conversationId}`);
            socket.addEventListener("open", () => {
                if (pollTimer) { clearTimeout(pollTimer); pollTimer = null; }
                stopWsPing();
                pingTimer = setInterval(() => {
                    if (socket && socket.readyState === WebSocket.OPEN) {
                        try { socket.send(JSON.stringify({ type: "ping" })); } catch { /* ignore */ }
                    }
                }, WS_PING_MS);
            });
            socket.addEventListener("message", async event => {
                try {
                    const sig = JSON.parse(event.data);
                    await processIncomingSignal(sig);
                } catch {
                    // Ignore malformed frames.
                }
            });
            socket.addEventListener("error", () => {
                startHttpPolling();
            });
            socket.addEventListener("close", () => {
                stopWsPing();
                startHttpPolling();
                scheduleWsReconnect();
            });
        } catch {
            startHttpPolling();
        }
    }

    async function acquireMedia(type) {
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            throw new Error("Your browser does not support voice/video calls on this connection (HTTPS required).");
        }
        if (type === "video") {
            try {
                localStream = await navigator.mediaDevices.getUserMedia({
                    audio: true,
                    video: { facingMode: "user" },
                });
            } catch (err) {
                if (err && (err.name === "OverconstrainedError" || err.name === "ConstraintNotSatisfiedError" || err.name === "NotReadableError" || err.name === "AbortError")) {
                    localStream = await navigator.mediaDevices.getUserMedia({ audio: true, video: true });
                } else {
                    throw err;
                }
            }
            if (localVideo) {
                localVideo.srcObject = localStream;
                localVideo.play().catch(() => {});
            }
        } else {
            localStream = await navigator.mediaDevices.getUserMedia({ audio: true, video: false });
        }
    }

    function markConnected() {
        clearRecoveryTimers();
        if (callState !== "active") {
            callState = nextCallState(callState, "connected");
            setStatus(callType === "video" ? "Video call connected" : "Voice call connected");
            startDurationTimer();
            updateCallUi();
        }
    }

    let iceRestarted = false;

    function createPeerConnection() {
        iceRestarted = false;
        pc = new RTCPeerConnection({
            iceServers: ICE_SERVERS,
            iceCandidatePoolSize: 2,
        });
        remoteStream = new MediaStream();
        if (remoteVideo) {
            remoteVideo.srcObject = remoteStream;
        }
        if (remoteAudio) {
            remoteAudio.srcObject = remoteStream;
        }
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
            if (event.streams && event.streams[0]) {
                remoteStream = event.streams[0];
                if (remoteVideo) remoteVideo.srcObject = remoteStream;
                if (remoteAudio) remoteAudio.srcObject = remoteStream;
            } else if (event.track) {
                remoteStream.addTrack(event.track);
                if (remoteVideo && remoteVideo.srcObject !== remoteStream) {
                    remoteVideo.srcObject = remoteStream;
                }
                if (remoteAudio && remoteAudio.srcObject !== remoteStream) {
                    remoteAudio.srcObject = remoteStream;
                }
            }
            if (remoteVideo && callType === "video") {
                remoteVideo.play().catch(() => {});
            }
            if (remoteAudio && callType === "voice") {
                remoteAudio.play().catch(() => {});
            }
        });
        pc.addEventListener("iceconnectionstatechange", () => {
            if (!pc) return;
            const state = pc.iceConnectionState;
            if (state === "connected" || state === "completed") {
                markConnected();
            } else if (state === "disconnected") {
                if (!disconnectTimer) {
                    setStatus("Reconnecting…");
                    disconnectTimer = setTimeout(() => {
                        if (pc && (pc.iceConnectionState === "disconnected" || pc.connectionState === "disconnected")) {
                            sendSignal("call-end", null);
                            cleanupCall("Call disconnected.");
                        }
                    }, DISCONNECT_GRACE_MS);
                }
            } else if (state === "failed") {
                if (!iceRestarted && isCaller && typeof pc.restartIce === "function") {
                    iceRestarted = true;
                    setStatus("Retrying connection…");
                    pc.restartIce();
                    pc.createOffer({ iceRestart: true })
                        .then(offer => pc.setLocalDescription(offer).then(() => sendSignal("webrtc-offer", offer)))
                        .catch(() => {
                            sendSignal("call-end", null);
                            cleanupCall("Could not connect media. Please check your internet connection and try again.");
                        });
                } else {
                    sendSignal("call-end", null);
                    cleanupCall("Could not connect media. Please check your internet connection and try again.");
                }
            }
        });
        pc.addEventListener("connectionstatechange", () => {
            if (!pc) return;
            if (pc.connectionState === "connected") {
                markConnected();
            } else if (pc.connectionState === "failed") {
                // Allow caller's iceRestart attempt in iceconnectionstatechange to finish before giving up.
                if (isCaller && !iceRestarted && typeof pc.restartIce === "function") {
                    return;
                }
                sendSignal("call-end", null);
                cleanupCall("Call connection failed. Please try again.");
            }
        });

        clearRecoveryTimers();
        connectTimeoutTimer = setTimeout(() => {
            if (callState === "connecting") {
                sendSignal("call-end", null);
                cleanupCall("Connection timed out. Please make sure both devices have a stable internet connection.");
            }
        }, CONNECT_TIMEOUT_MS);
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
        clearRecoveryTimers();
        if (pc) {
            try { pc.close(); } catch { /* ignore */ }
            pc = null;
        }
        if (localStream) {
            for (const track of localStream.getTracks()) track.stop();
            localStream = null;
        }
        remoteStream = null;
        if (localVideo) { localVideo.srcObject = null; delete localVideo.dataset.orientation; }
        if (remoteVideo) { remoteVideo.srcObject = null; delete remoteVideo.dataset.orientation; }
        if (remoteAudio) { remoteAudio.srcObject = null; }
        if (videoWrap) videoWrap.dataset.fit = "contain";
        if (fitBtn) fitBtn.textContent = "Full frame";
        stage.classList.remove("call-stage--expanded");
        if (expandBtn) expandBtn.textContent = "Expand";
        pendingCandidates = [];
        isCaller = false;
        callState = nextCallState(callState, "ended");
        if (muteBtn) {
            muteBtn.classList.remove("is-off");
            muteBtn.setAttribute("aria-pressed", "false");
            muteBtn.setAttribute("aria-label", "Mute");
            muteBtn.title = "Mute";
        }
        if (camBtn) {
            camBtn.classList.remove("is-off");
            camBtn.setAttribute("aria-pressed", "false");
            camBtn.setAttribute("aria-label", "Camera off");
            camBtn.title = "Camera off";
        }
        updateCallUi();
        if (reasonMessage) setError(reasonMessage);
    }

    async function startCall(type) {
        if (callState !== "idle") return;
        setError("");
        callType = normalizeCallType(type);
        isCaller = true;
        callState = nextCallState(callState, "invite-sent");
        setStatus(callType === "video" ? "Starting camera…" : "Starting microphone…");
        updateCallUi();
        primePlaybackElements();
        try {
            await acquireMedia(callType);
        } catch (err) {
            cleanupCall(err?.message || "Could not access microphone/camera. Please allow permission in your browser.");
            return;
        }
        if (callState !== "calling") return;
        setStatus(callType === "video" ? "Calling (video)…" : "Calling (voice)…");
        updateCallUi();
        scheduleNextPoll();
        clearRecoveryTimers();
        ringTimeoutTimer = setTimeout(() => {
            if (callState === "calling") {
                sendSignal("call-end", null);
                cleanupCall("No answer.");
            }
        }, RING_TIMEOUT_MS);
        const sent = await sendSignal("call-invite", null, callType);
        if (!sent) {
            cleanupCall("Could not reach the server to start the call. Please refresh and try again.");
        }
    }

    async function acceptIncomingCall() {
        setError("");
        clearRecoveryTimers();
        isCaller = false;
        primePlaybackElements();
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
        scheduleNextPoll();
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
        try {
            switch (sig.type) {
                case "call-invite":
                    if (callState === "active" || callState === "connecting") {
                        await sendSignal("call-reject", { reason: "Busy" });
                        return;
                    }
                    // If an older unanswered ring/call was lingering, replace it cleanly.
                    if (callState !== "idle") {
                        cleanupCall("");
                    }
                    callType = normalizeCallType(sig.callType);
                    callState = nextCallState(callState, "invite-received");
                    if (incomingText) {
                        incomingText.textContent = `${sig.senderName || "Member"} is calling (${callType === "video" ? "Video call" : "Voice call"})…`;
                    }
                    setError("");
                    updateCallUi();
                    scheduleNextPoll();
                    clearRecoveryTimers();
                    ringTimeoutTimer = setTimeout(() => {
                        if (callState === "ringing") {
                            cleanupCall("");
                        }
                    }, RING_TIMEOUT_MS);
                    break;

                case "call-accept":
                    if (!isCaller || callState !== "calling") return;
                    callState = nextCallState(callState, "accepted");
                    setStatus("Connecting…");
                    updateCallUi();
                    scheduleNextPoll();
                    createPeerConnection();
                    const offer = await pc.createOffer({
                        offerToReceiveAudio: true,
                        offerToReceiveVideo: callType === "video",
                    });
                    await pc.setLocalDescription(offer);
                    await sendSignal("webrtc-offer", offer);
                    break;

                case "call-reject":
                    if (callState !== "idle") {
                        cleanupCall(payload?.reason === "Busy" ? "The other member is already on a call." : "Call declined.");
                    }
                    break;

                case "call-end":
                    if (callState !== "idle") {
                        cleanupCall("Call ended.");
                    }
                    break;

                case "webrtc-offer":
                    if (callState === "idle") return;
                    if (!pc) createPeerConnection();
                    if (pc.signalingState !== "stable") return;
                    await pc.setRemoteDescription(new RTCSessionDescription(payload));
                    await flushPendingCandidates();
                    const answer = await pc.createAnswer();
                    await pc.setLocalDescription(answer);
                    await sendSignal("webrtc-answer", answer);
                    break;

                case "webrtc-answer":
                    if (!pc || pc.signalingState !== "have-local-offer") return;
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
        } catch (err) {
            cleanupCall(err?.message || "Call negotiation failed. Please try again.");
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
        const isMuted = !audioTrack.enabled;
        muteBtn.classList.toggle("is-off", isMuted);
        muteBtn.setAttribute("aria-pressed", String(isMuted));
        const label = isMuted ? "Unmute" : "Mute";
        muteBtn.setAttribute("aria-label", label);
        muteBtn.title = label;
    });

    camBtn?.addEventListener("click", () => {
        if (!localStream) return;
        const videoTrack = localStream.getVideoTracks()[0];
        if (!videoTrack) return;
        videoTrack.enabled = !videoTrack.enabled;
        const isOff = !videoTrack.enabled;
        camBtn.classList.toggle("is-off", isOff);
        camBtn.setAttribute("aria-pressed", String(isOff));
        const label = isOff ? "Camera on" : "Camera off";
        camBtn.setAttribute("aria-label", label);
        camBtn.title = label;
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
            sendSignal("call-end", null, null, true);
        }
    });

    connectSignaling();
    updateCallUi();
})(typeof window !== "undefined" ? window : globalThis);
