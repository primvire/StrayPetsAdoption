// Checks wwwroot/js/feed.js, with no packages to install.
// Usage, from the repository folder: node tests/js/feed.test.js
"use strict";
const path = require("path");
const { nextIndex, shouldShowFivFelv, readSelectedSpeciesLabel } = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/feed.js"));

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

check("the first layer shows the next photo", nextIndex(0, 1, 3) === 1);
check("the second layer shows the one after", nextIndex(0, 2, 3) === 2);
check("layers wrap round to the first photo", nextIndex(2, 1, 3) === 0 && nextIndex(2, 2, 3) === 1);
check("with two photos the layer shows the other one", nextIndex(1, 1, 2) === 0);
check("FIV/FeLV shown for Cat and unselected species", shouldShowFivFelv("Cat") && shouldShowFivFelv("Choose...") && shouldShowFivFelv(""));
check("FIV/FeLV hidden for Dog and Other", !shouldShowFivFelv("Dog") && !shouldShowFivFelv("Other"));
check("species picker reads checked radio label", readSelectedSpeciesLabel({ querySelector: () => ({ dataset: { speciesLabel: "Dog" }, value: "Dog" }) }, null) === "Dog");
check("species picker returns empty when neither toggle is selected", readSelectedSpeciesLabel({ querySelector: () => null }, null) === "");

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
