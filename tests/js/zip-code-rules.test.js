// Checks that wwwroot/js/zip-code.js applies the same ZIP code rule as the server (PhilippineZipCode): spaces
// removed, full-width digits made ASCII, then four digits within the range PHLPost assigns. The range is read from
// the C# source so the two cannot drift apart. Usage, from the repository folder: node tests/js/zip-code-rules.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const script = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/zip-code.js");
const server = fs.readFileSync(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/Services/Addresses/PhilippineZipCode.cs"), "utf8");
const hints = JSON.parse(fs.readFileSync(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/Data/Psgc/phlpost-zip.json"), "utf8"));
const { normalizeZip, isValidZip, MIN_VALUE, MAX_VALUE } = require(script);

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

const serverConst = name => Number(server.match(new RegExp(`const int ${name} = (\\d+);`))?.[1]);
check("the range matches the server's", MIN_VALUE === serverConst("MinValue") && MAX_VALUE === serverConst("MaxValue"),
    { js: [MIN_VALUE, MAX_VALUE], server: [serverConst("MinValue"), serverConst("MaxValue")] });

const cases = {
    "0400": true, "1011": true, "4114": true, "9811": true, "9899": true,
    "0399": false, "9900": false, "0000": false, "9999": false,
    " 4 1 1 4 ": true, "４１１４": true, "4\u00a0114": true,
    "411": false, "41145": false, "41a4": false, "": false,
};
for (const [value, valid] of Object.entries(cases)) {
    check(`${JSON.stringify(value)} is ${valid ? "valid" : "refused"}`, isValidZip(value) === valid);
}
check("normalizing gives the code the server stores", normalizeZip(" ４ 1 1 5 ") === "4115");

const codes = Object.values(hints.places).flatMap(p => p.z);
check("every code in the PHLPost table is accepted (none refused by region or range)",
    codes.length === 899 && codes.every(isValidZip), codes.filter(c => !isValidZip(c)));

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
