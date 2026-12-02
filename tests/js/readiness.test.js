// Checks wwwroot/js/readiness.js, with no packages to install.
// Usage, from the repository folder: node tests/js/readiness.test.js
"use strict";
const path = require("path");
const { readiness } = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/readiness.js"));

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

check("nothing ticked asks to start", readiness(0, 8).level === "start");
check("no items at all", readiness(0, 0).level === "start");
check("all ticked is ready", readiness(8, 8).level === "ready");
check("6 of 8 is almost, with 2 to go", readiness(6, 8).level === "almost" && readiness(6, 8).message.includes("2 to go"), readiness(6, 8));
check("5 of 8 says prepare", readiness(5, 8).level === "prepare" && readiness(5, 8).message.startsWith("5 of 8"), readiness(5, 8));
check("1 of 8 says prepare", readiness(1, 8).level === "prepare");

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
