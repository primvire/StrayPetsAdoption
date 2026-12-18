// Guards the flat Happy Tails theme: no gradients anywhere in its stylesheet or views, colours only from the site's
// tokens in theme.css, straight cards with a 12-16px radius, and palette badges instead of Bootstrap's.
// Usage, from the repository folder: node tests/js/happy-tails-style.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const web = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web");
const read = rel => fs.readFileSync(path.join(web, rel), "utf8");

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

const css = read("wwwroot/css/happy-tails.css");
const rules = css.replace(/\/\*[\s\S]*?\*\//g, "");
const views = [
    "Views/HappyTails/Index.cshtml",
    "Views/HappyTails/Details.cshtml",
    "Views/HappyTails/Share.cshtml",
    "Views/HappyTails/_HappyTailCard.cshtml",
    "Views/Shared/Components/RescuerHappyTails/Default.cshtml",
    "Areas/Admin/Views/HappyTails/Index.cshtml",
].map(rel => ({ rel, text: read(rel) }));

// No gradients: not in a rule, a comment, or a view's inline style or <style> block.
check("happy-tails.css has zero gradient rules", !/gradient/i.test(css), css.match(/.*gradient.*/gi));
for (const { rel, text } of views) {
    check(`${rel} has no gradient`, !/gradient/i.test(text), text.match(/.*gradient.*/gi));
    check(`${rel} has no <style> block`, !/<style[\s>]/i.test(text));
    check(`${rel} has no inline colours`, !/style="[^"]*(background|color|border-color)\s*:/i.test(text), text.match(/style="[^"]*"/g));
}

// Colours: every colour is a theme token, white, or the brand rgb token at an alpha.
const tokens = new Set([...read("wwwroot/css/theme.css").matchAll(/--([\w-]+)\s*:/g)].map(m => m[1]));
const used = [...rules.matchAll(/var\(--([\w-]+)/g)].map(m => m[1]);
check("every var() used is a theme.css token", used.every(t => tokens.has(t)), used.filter(t => !tokens.has(t)));
const hexes = [...rules.matchAll(/#[0-9a-f]{3,8}\b/gi)].map(m => m[0].toLowerCase());
check("the only literal colour is white", hexes.every(h => h === "#fff"), [...new Set(hexes)]);
const rgbas = [...rules.matchAll(/rgba?\(((?:var\([^)]*\)|[^)])*)\)/g)].map(m => m[1].trim());
check("rgba() only tints the brand token", rgbas.every(v => v.startsWith("var(--brand-rgb)")), rgbas);

// Shape: straight cards, 12-16px radius (or a pill), no transforms.
const radii = [...rules.matchAll(/border-radius:\s*([^;]+);/g)].map(m => m[1].trim());
const radiusOk = r => r === "999px" || (/^\d+px$/.test(r) && parseInt(r, 10) >= 12 && parseInt(r, 10) <= 16);
check("every radius is 12-16px or a pill", radii.length > 0 && radii.every(radiusOk), radii.filter(r => !radiusOk(r)));
check("no transform, rotate or skew", !/transform|rotate|skew/i.test(rules), rules.match(/.*(transform|rotate|skew).*/gi));
check("no blur or backdrop filters", !/filter\s*:/i.test(rules));

// Badges and panels: palette classes, not Bootstrap's off-brand colours.
for (const { rel, text } of views) {
    const offBrand = text.match(/\b(bg-success|bg-warning|bg-danger|bg-dark|bg-light|text-bg-(warning|light|success|secondary)|rounded-4)\b/g);
    check(`${rel} uses palette badges and panels`, offBrand === null, offBrand);
}
const display = fs.readFileSync(path.join(web, "ViewModels/HappyTails/HappyTailViewModels.cs"), "utf8");
const statusClasses = [...display.matchAll(/=> "(ht-badge[^"]*)"/g)].map(m => m[1]);
check("each story status maps to an ht-badge", statusClasses.length === 3, statusClasses);
for (const cls of new Set(statusClasses.flatMap(c => c.split(" ")))) {
    check(`.${cls} is styled`, new RegExp(`\\.${cls}\\b`).test(rules));
}

// One load point, so story cards on profile pages are styled too.
const layout = read("Views/Shared/_Layout.cshtml");
check("the layout loads happy-tails.css", layout.includes('href="~/css/happy-tails.css"'));
check("no view loads it a second time", views.every(v => !v.text.includes("happy-tails.css")), views.filter(v => v.text.includes("happy-tails.css")).map(v => v.rel));

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
