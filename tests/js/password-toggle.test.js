// Checks wwwroot/js/password-toggle.js, with no packages to install.
// Usage, from the repository folder: node tests/js/password-toggle.test.js
"use strict";
const path = require("path");
const { toggleState } = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/password-toggle.js"));

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

check("shown makes a text field labelled Hide", toggleState(true).type === "text" && toggleState(true).label === "Hide password" && toggleState(true).pressed === "true", toggleState(true));
check("hidden makes a password field labelled Show", toggleState(false).type === "password" && toggleState(false).label === "Show password" && toggleState(false).pressed === "false", toggleState(false));

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
