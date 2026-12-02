// Checks the pure parts of wwwroot/js/saved-pets.js, with no packages to install.
// Usage, from the repository folder: node tests/js/saved-pets.test.js
"use strict";
const path = require("path");
const { heartView, badgeText, needsSend, compareError, errorMessage, submitUrl, readRemoved, SEND_DELAY_MS, UNDO_MS } =
    require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/saved-pets.js"));

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

let view = heartView(true, "Mingming");
check("saved heart is filled, pressed and says remove", view.text === "♥" && view.pressed === "true" && view.label === "Remove Mingming from saved pets", view);
view = heartView(false, "Mingming");
check("unsaved heart is empty, not pressed and says save", view.text === "♡" && view.pressed === "false" && view.label === "Save Mingming", view);

check("badge hides at 0", badgeText(0) === "" && badgeText(-1) === "");
check("badge shows the count", badgeText(3) === "3");

check("no request when nothing changed", !needsSend(true, true, false));
check("a request when the member changed their mind", needsSend(true, false, false));
check("no second request while one is on its way", !needsSend(true, false, true));

check("compare needs at least 2", compareError(1) === "Choose 2 or 3 pets to compare.");
check("compare allows 2 and 3", compareError(2) === null && compareError(3) === null);
check("compare refuses 4", compareError(4) !== null);

check("429 explains the limit", errorMessage(429, {}).startsWith("You're doing that too quickly"));
check("server error text is shown", errorMessage(400, { error: "You can save up to 50 pets." }) === "You can save up to 50 pets.");
check("unknown failure has a fallback", errorMessage(500, null).startsWith("That didn't work"));
// The Remove bug: a button's formAction property is the page address (/SavedPets) when it has no formaction
// attribute, so a single Remove posted to /SavedPets (405) and showed "That didn't work".
check("single Remove and Clear Adopted Pets post to their form's action", submitUrl("http://localhost:5172/SavedPets/Remove", null) === "http://localhost:5172/SavedPets/Remove"
    && submitUrl("http://localhost:5172/SavedPets/ClearAdopted", "") === "http://localhost:5172/SavedPets/ClearAdopted");
check("Remove selected uses its button's formaction", submitUrl("http://localhost:5172/SavedPets/Remove", "/SavedPets/Remove") === "/SavedPets/Remove");
// Exactly what SavedPetsController.Remove answers (see SavedPetsControllerTests).
const answer = { removed: [{ petId: 7, tag: 1, note: "Call on Friday", savedAt: "2026-12-01T08:00:00+00:00" }], count: 2 };
const read = readRemoved(answer);
check("the Remove answer is read without the error fallback", read.count === 2 && read.petIds.join() === "7" && read.removed === answer.removed, read);
check("Undo sends back what Remove answered", JSON.stringify(read.removed) === JSON.stringify(answer.removed));
check("an empty Remove answer is fine", readRemoved({ removed: [], count: 0 }).petIds.length === 0);
let threw = false; try { readRemoved({ removed: [] }); } catch { threw = true; }
check("a malformed answer is reported, not ignored", threw);
check("double taps within the delay cancel out", SEND_DELAY_MS >= 200 && SEND_DELAY_MS <= 1000);
check("Undo lasts 5 seconds", UNDO_MS === 5000);

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
