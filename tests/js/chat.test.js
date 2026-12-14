// Checks the pure parts of wwwroot/js/chat.js, with no packages to install.
// Usage, from the repository folder: node tests/js/chat.test.js
"use strict";
const path = require("path");
const { linkify, isSafeHttps, newMessages, oldestShownId, shouldSend, validateChatPhoto, LINK_REL } = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/chat.js"));

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };
const same = (a, b) => JSON.stringify(a) === JSON.stringify(b);

let parts = linkify("Meet at https://maps.example/place?a=1&b=2. Thanks!");
check("https address becomes a link without the full stop", same(parts, [
    { type: "text", value: "Meet at " }, { type: "link", value: "https://maps.example/place?a=1&b=2" }, { type: "text", value: ". Thanks!" }]), parts);
parts = linkify("<script>alert(1)</script>");
check("markup stays text (the page inserts it as a text node)", same(parts, [{ type: "text", value: "<script>alert(1)</script>" }]), parts);
check("http is not linked", linkify("http://example.org").every(p => p.type === "text"));
check("javascript: is not linked", linkify("javascript:alert(1)").every(p => p.type === "text"));
check("sign-in details in the address are not linked", linkify("https://user@evil.example").every(p => p.type === "text"));
parts = linkify('https://x.example/"onmouseover="alert(1)');
check("a quote ends the link", parts[0].type === "link" && parts[0].value === "https://x.example/", parts);
check("empty text", same(linkify(""), []) && same(linkify(null), []));
check("isSafeHttps", isSafeHttps("https://a.example") && !isSafeHttps("not a url") && !isSafeHttps("ftp://a.example"));
check("links get the safe rel value", LINK_REL === "nofollow noopener noreferrer ugc");

const fresh = newMessages([1, 2, 3], [{ id: 5 }, { id: 3 }, { id: 4 }]);
check("only unseen messages are added, oldest first", same(fresh.map(m => m.id), [4, 5]), fresh);
check("nothing new", newMessages([1, 2], [{ id: 2 }, { id: 1 }]).length === 0);
check("oldestShownId picks lowest id", oldestShownId([15, 3, 9]) === 3 && oldestShownId([]) === 0);

check("Enter sends", shouldSend({ key: "Enter", shiftKey: false, isComposing: false }));
check("Shift+Enter adds a line", !shouldSend({ key: "Enter", shiftKey: true, isComposing: false }));
check("Enter while composing (input methods) does not send", !shouldSend({ key: "Enter", shiftKey: false, isComposing: true }));
check("other keys do not send", !shouldSend({ key: "a", shiftKey: false, isComposing: false }));

check("valid chat photo passes", validateChatPhoto({ name: "cat.jpg", type: "image/jpeg", size: 1024 }, 5 * 1024 * 1024) === null);
check("oversized chat photo rejected", validateChatPhoto({ name: "big.jpg", type: "image/jpeg", size: 6 * 1024 * 1024 }, 5 * 1024 * 1024) === "The photo must be 5 MB or smaller.");
check("invalid chat photo type rejected", validateChatPhoto({ name: "bad.gif", type: "image/gif", size: 1024 }, 5 * 1024 * 1024) === "The photo must be a .jpg, .jpeg, .png or .webp file.");

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
