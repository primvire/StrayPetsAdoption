// Checks wwwroot/js/id-upload.js, the instant check on verification uploads (ID, photo holding the ID,
// certificate): same size limit, formats and wording as the server's VerificationDocumentRules, read from the C#
// source so the two cannot drift; and in the page, a refused file blocks the form while an accepted image previews.
// Usage, from the repository folder: node tests/js/id-upload.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");
const web = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web");
const scriptPath = path.join(web, "wwwroot/js/id-upload.js");
const rules = fs.readFileSync(path.join(web, "Services/Documents/VerificationDocumentRules.cs"), "utf8");
const { checkFile, MAX_BYTES, IMAGE_TYPES, IMAGE_EXTENSIONS } = require(scriptPath);

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

// ---- Same rules as the server ----
const serverMax = rules.match(/MaxBytes = ([\d\s*]+);/)[1].split("*").reduce((a, b) => a * Number(b.trim()), 1);
check("the size limit is the server's", MAX_BYTES === serverMax, { js: MAX_BYTES, server: serverMax });
const list = name => [...rules.match(new RegExp(`${name} \\{ get; \\} = \\[([^\\]]*)\\]`))[1].matchAll(/"([^"]+)"/g)].map(m => m[1]);
check("the image types are the server's", JSON.stringify(IMAGE_TYPES) === JSON.stringify(list("ImageContentTypes")), list("ImageContentTypes"));
check("the extensions are the server's", JSON.stringify(IMAGE_EXTENSIONS) === JSON.stringify(list("ImageExtensions")), list("ImageExtensions"));

const selfieName = rules.match(/IdSelfie \{ get; \} = new\("([^"]+)"/)[1];
const certificateName = rules.match(/ShelterCertificate \{ get; \} = new\("([^"]+)"/)[1];
check("the selfie is named as on the server", selfieName === "the photo of you holding your ID", selfieName);

const file = (name, type, size = 2048) => ({ name, type, size });
const wrong = "The photo of you holding your ID must be a valid JPEG, PNG or WebP image.";
const tooLarge = "The photo of you holding your ID must not be empty or larger than 10 MB.";
const cases = [
    ["a JPEG", file("me.jpg", "image/jpeg"), ""],
    ["an upper-case .JPEG", file("ME.JPEG", "image/jpeg"), ""],
    ["a PNG", file("me.png", "image/png"), ""],
    ["a WebP", file("me.webp", "image/webp"), ""],
    ["exactly 10 MB", file("me.jpg", "image/jpeg", serverMax), ""],
    ["a GIF", file("me.gif", "image/gif"), wrong],
    ["a PDF", file("me.pdf", "application/pdf"), wrong],
    ["a renamed text file", file("me.png", "text/plain"), wrong],
    ["a file with no extension", file("me", "image/jpeg"), wrong],
    ["an empty file", file("me.jpg", "image/jpeg", 0), tooLarge],
    ["10 MB and one byte", file("me.jpg", "image/jpeg", serverMax + 1), tooLarge],
];
for (const [name, f, expected] of cases) {
    const got = checkFile(f, selfieName, false);
    check(`selfie: ${name} -> ${expected || "accepted"}`, got === expected, got);
}
check("no file chosen is left to the required check", checkFile(null, selfieName, false) === "");
check("a certificate may be a PDF", checkFile(file("c.pdf", "application/pdf"), certificateName, true) === "");
check("a certificate refusal names PDF too",
    checkFile(file("c.gif", "image/gif"), certificateName, true) === "The certificate must be a PDF or a valid JPEG, PNG or WebP image.");

// ---- In the page ----
function page() {
    const listeners = {};
    const input = {
        dataset: { idUpload: selfieName, idPreview: "IdSelfie-preview", idUploadMessage: "IdSelfie-check" },
        files: [],
        validity: "",
        classes: new Set(),
        setCustomValidity(message) { this.validity = message; },
        classList: { toggle(name, on) { on ? input.classes.add(name) : input.classes.delete(name); } },
        addEventListener(type, fn) { listeners[type] = fn; },
    };
    const message = { textContent: "" };
    const preview = { hidden: true, src: undefined, removeAttribute(name) { delete this[name]; } };
    const revoked = [];
    const sandbox = {
        document: {
            querySelectorAll: selector => (selector === "[data-id-upload]" ? [input] : []),
            getElementById: id => ({ "IdSelfie-check": message, "IdSelfie-preview": preview })[id] ?? null,
        },
        URL: { createObjectURL: f => `blob:${f.name}`, revokeObjectURL: url => revoked.push(url) },
    };
    sandbox.window = sandbox;
    vm.runInNewContext(fs.readFileSync(scriptPath, "utf8"), sandbox);
    const choose = f => { input.files = f ? [f] : []; listeners.change(); };
    return { input, message, preview, revoked, choose };
}

{
    const p = page();
    p.choose(file("me.gif", "image/gif"));
    check("a refused file blocks the form with the server's words", p.input.validity === wrong && p.message.textContent === wrong, p.input.validity);
    check("a refused file is marked invalid and not previewed", p.input.classes.has("is-invalid") && p.preview.hidden);

    p.choose(file("me.jpg", "image/jpeg"));
    check("an accepted image clears the error", p.input.validity === "" && p.message.textContent === "" && !p.input.classes.has("is-invalid"));
    check("an accepted image is previewed locally", !p.preview.hidden && p.preview.src === "blob:me.jpg", p.preview);

    p.choose(file("other.png", "image/png"));
    check("choosing again releases the old preview", p.revoked.includes("blob:me.jpg") && p.preview.src === "blob:other.png", p.revoked);

    p.choose(null);
    check("clearing the choice hides the preview", p.preview.hidden && p.preview.src === undefined && p.input.validity === "");
}

// ---- Markup ----
const register = fs.readFileSync(path.join(web, "Views/Account/Register.cshtml"), "utf8");
check("registration has the selfie upload", /asp-for="IdSelfie"/.test(register) && /data-id-upload="@VerificationDocumentRules\.IdSelfie\.Name"/.test(register));
check("registration accepts only the server's types", /accept="@VerificationDocumentRules\.IdSelfie\.Accept"/.test(register));
check("registration loads the script", register.includes("~/js/id-upload.js"));
check("the identity card is flat", !/gradient/i.test(register) && !/style="/.test(register.slice(register.indexOf("id-upload-card"), register.indexOf("</fieldset>"))));
const profile = fs.readFileSync(path.join(web, "Views/Profile/Index.cshtml"), "utf8");
check("ID resubmission asks for the selfie too", /name="IdSelfie" required/.test(profile) && profile.includes("~/js/id-upload.js"));

// ---- The Identity check card stays flat and stroke-only ----
const theme = fs.readFileSync(path.join(web, "wwwroot/css/theme.css"), "utf8").replace(/\/\*[\s\S]*?\*\//g, "");
const cardRules = [...theme.matchAll(/([^{}]*\.id-upload[^{}]*)\{([^}]*)\}/g)].map(m => ({ selector: m[1].trim(), body: m[2] }));
const cardCss = cardRules.map(r => r.body).join("\n");
check("the card has its own rules", cardRules.length >= 8, cardRules.map(r => r.selector));
check("no gradient on the card or its controls", !/gradient/i.test(cardCss));
check("no drop-shadow filter", !/drop-shadow|filter\s*:/i.test(cardCss));
const shadows = [...cardCss.matchAll(/box-shadow\s*:\s*([^;]+);/g)].map(m => m[1].trim());
check("every box-shadow on the card is none", shadows.length > 0 && shadows.every(v => /^none(\s*!important)?$/.test(v)), shadows);
const radii = [...cardCss.matchAll(/border-radius\s*:\s*([^;]+);/g)].map(m => m[1].trim());
check("radii: 12-16px surfaces, 10px fields, square button segment",
    radii.every(r => r === "0" || r === "10px" || (/^\d+px$/.test(r) && parseInt(r, 10) >= 12 && parseInt(r, 10) <= 16)), radii);
check("no transforms or tilt", !/transform|rotate|skew/i.test(cardCss));
const header = cardRules.find(r => r.selector.includes(".id-upload-card-header"));
check("the legend is a full-width header row inside the border", header && /float:\s*left/.test(header.body) && /width:\s*100%/.test(header.body));
const button = cardRules.find(r => r.selector.includes("::file-selector-button") && !r.selector.includes(":hover"));
check("the file button is a flat square segment", button && /border-radius:\s*0/.test(button.body) && !/999px/.test(button.body));
const focus = cardRules.find(r => r.selector.includes(":focus"));
check("focus stays visible as an outline", focus && /outline:\s*2px solid/.test(focus.body));
check("the grid stacks unless the card has room", /@container \(min-width: 32rem\)\s*\{\s*\.id-upload-grid/.test(theme));

const card = register.slice(register.indexOf('<fieldset class="id-upload-card'), register.indexOf("</fieldset>", register.indexOf('<fieldset class="id-upload-card')));
const cardClasses = (card.match(/class="([^"]*)"/) || [, ""])[1].split(/\s+/);
check("the card is not a Bootstrap .card (no lift or shadow styles)", cardClasses.includes("id-upload-card") && !cardClasses.includes("card"), cardClasses);
check("the legend is the header row", /<legend class="id-upload-card-header">Identity check<\/legend>/.test(card));
check("the uploads use the stacking grid", /class="id-upload-grid"/.test(card) && (card.match(/class="id-upload-field"/g) || []).length === 2);
check("the formats line is shown once, not under each input", (card.match(/up to 10 MB/g) || []).length === 1 && /id="id-upload-formats"/.test(card));
check("both inputs are described by the shared formats line", (card.match(/aria-describedby="[^"]*id-upload-formats/g) || []).length === 2);

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
