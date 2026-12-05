// Checks wwwroot/js/photo-picker.js, with no packages to install.
// Usage, from the repository folder: node tests/js/photo-picker.test.js
"use strict";
const path = require("path");
const { checkFiles, coverAfterRemoval } = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/photo-picker.js"));

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };
const MB = 1024 * 1024;
const file = (name, type = "image/jpeg", size = MB) => ({ name, type, size });
const limits = { max: 3, maxBytes: 5 * MB };

let r = checkFiles([], [file("a.jpg"), file("b.png", "image/png"), file("c.webp", "image/webp")], limits);
check("JPG, PNG and WebP are accepted", r.accepted.length === 3 && r.problems.length === 0, r);

r = checkFiles([], [file("doc.pdf", "application/pdf"), file("anim.gif", "image/gif")], limits);
check("other types are refused with their names", r.accepted.length === 0 && r.problems.length === 2 && r.problems[0].includes("doc.pdf"), r);

r = checkFiles([], [file("big.jpg", "image/jpeg", 6 * MB)], limits);
check("files over 5 MB are refused", r.accepted.length === 0 && r.problems[0].includes("5 MB"), r);

r = checkFiles([], [file("edge.jpg", "image/jpeg", 5 * MB)], limits);
check("exactly 5 MB is allowed", r.accepted.length === 1, r);

r = checkFiles([file("a.jpg"), file("b.jpg")], [file("c.jpg"), file("d.jpg")], limits);
check("no more than the limit, counting ones already chosen", r.accepted.length === 3 && r.problems.length === 1 && r.problems[0].includes("d.jpg"), r);

r = checkFiles([file("a.jpg")], [file("a.jpg")], limits);
check("the same file chosen twice is kept once", r.accepted.length === 1 && r.problems.length === 0, r);

check("removing the cover makes the first photo the cover", coverAfterRemoval(2, 2) === 0);
check("removing a photo before the cover keeps the same cover", coverAfterRemoval(2, 0) === 1);
check("removing a photo after the cover changes nothing", coverAfterRemoval(1, 3) === 1);

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
