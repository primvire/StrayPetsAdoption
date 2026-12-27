// Checks wwwroot/js/phone-input.js, with no packages to install.
// Usage, from the repository folder: node tests/js/phone-input.test.js
"use strict";
const path = require("path");
const {
    REQUIRED_MESSAGE,
    INVALID_MESSAGE,
    sanitizeMobileDigits,
    validatePhilippineMobile,
} = require(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/phone-input.js"));

let failures = 0;
const check = (name, ok, detail) => {
    console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail));
    if (!ok) failures++;
};

check("strips non-digits from pasted input", sanitizeMobileDigits("0917-123 4567abc") === "09171234567", sanitizeMobileDigits("0917-123 4567abc"));
check("normalizes +63 mobile format to 09XXXXXXXXX", sanitizeMobileDigits("+63 917 123 4567") === "09171234567", sanitizeMobileDigits("+63 917 123 4567"));
check("normalizes 10-digit 9XXXXXXXXX format to 09XXXXXXXXX", sanitizeMobileDigits("9171234567") === "09171234567", sanitizeMobileDigits("9171234567"));
check("caps digits at 11 characters", sanitizeMobileDigits("091712345678999") === "09171234567", sanitizeMobileDigits("091712345678999"));
check("accepts valid 11-digit PH mobile number", validatePhilippineMobile("09171234567") === "", validatePhilippineMobile("09171234567"));
check("reports required message when empty", validatePhilippineMobile("") === REQUIRED_MESSAGE, validatePhilippineMobile(""));
check("reports invalid message when fewer than 11 digits", validatePhilippineMobile("0917123456") === INVALID_MESSAGE, validatePhilippineMobile("0917123456"));
check("reports invalid message when not starting with 09", validatePhilippineMobile("08171234567") === INVALID_MESSAGE, validatePhilippineMobile("08171234567"));

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
