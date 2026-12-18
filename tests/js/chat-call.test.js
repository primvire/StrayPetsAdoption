// Checks wwwroot/js/chat-call.js and video validation in wwwroot/js/chat.js.
// Usage: node tests/js/chat-call.test.js
"use strict";
const path = require("path");
const { formatDuration, normalizeCallType, detectVideoOrientation, nextCallState } = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/chat-call.js"));
const { validateChatVideo } = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/chat.js"));

let failures = 0;
const check = (name, ok, detail) => {
    console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail));
    if (!ok) failures++;
};

check("formats 0s as 00:00", formatDuration(0) === "00:00", formatDuration(0));
check("formats 65s as 01:05", formatDuration(65) === "01:05", formatDuration(65));
check("normalizes call types", normalizeCallType("video") === "video" && normalizeCallType("voice") === "voice" && normalizeCallType("other") === "voice");
check("detects portrait vs landscape video orientation",
    detectVideoOrientation(720, 1280) === "portrait"
    && detectVideoOrientation(1280, 720) === "landscape"
    && detectVideoOrientation(640, 640) === "landscape");
check("caller state: idle -> calling -> connecting -> active -> idle",
    nextCallState("idle", "invite-sent") === "calling"
    && nextCallState("calling", "accepted") === "connecting"
    && nextCallState("connecting", "connected") === "active"
    && nextCallState("active", "ended") === "idle");
check("callee state: idle -> ringing -> idle on reject",
    nextCallState("idle", "invite-received") === "ringing"
    && nextCallState("ringing", "rejected") === "idle");
check("validates MP4 chat video", validateChatVideo({ name: "clip.mp4", type: "video/mp4", size: 1024 * 1024 }) === null);
check("rejects oversized chat video", validateChatVideo({ name: "huge.mp4", type: "video/mp4", size: 26 * 1024 * 1024 }) !== null);
check("rejects disallowed chat video type", validateChatVideo({ name: "script.exe", type: "application/octet-stream", size: 1024 }) !== null);

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
