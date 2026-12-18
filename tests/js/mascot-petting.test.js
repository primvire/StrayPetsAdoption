// Checks petting the How to Adopt mascots: the dog and cat SVG groups are themselves the buttons (no button chrome),
// click/tap and Enter/Space play the next reaction and announce it, the reaction resets when its lead animation ends
// (or by timer, which is all that happens under reduced motion), and the reaction CSS stays flat and motion-safe.
// Usage, from the repository folder: node tests/js/mascot-petting.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");
const web = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web");
const read = rel => fs.readFileSync(path.join(web, rel), "utf8").replace(/\r\n/g, "\n");
const scriptPath = path.join(web, "wwwroot/js/how-to-adopt.js");
const { petReaction, isPressKey, PET_REACTIONS, REACTION_MS } = require(scriptPath);

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

const css = read("wwwroot/css/how-to-adopt.css").replace(/\/\*[\s\S]*?\*\//g, "");
const svg = read("Views/Home/_AdoptMascots.cshtml");
const view = read("Views/Home/HowToAdopt.cshtml");

// ---- Reactions ----
for (const animal of ["dog", "cat"]) {
    const four = [0, 1, 2, 3].map(i => petReaction(animal, i));
    check(`${animal}: four different reactions in turn`, new Set(four.map(r => r.name)).size === 4, four.map(r => r.name));
    check(`${animal}: the fifth pat starts the cycle again`, petReaction(animal, 4) === four[0] && petReaction(animal, -1) === four[3]);
    check(`${animal}: every line is distinct and names the animal`, new Set(four.map(r => r.line)).size === 4
        && four.every(r => r.line.startsWith(animal === "dog" ? "Bantay" : "Mingming")), four.map(r => r.line));
}
check("an unknown animal falls back to the dog's reactions", petReaction("bird", 0) === PET_REACTIONS.dog[0]);
check("Enter and Space press; other keys do not", isPressKey("Enter") && isPressKey(" ") && isPressKey("Spacebar") && !isPressKey("a") && !isPressKey("Tab"));

const keyframes = new Set([...css.matchAll(/@keyframes ([\w-]+)/g)].map(m => m[1]));
const all = [...PET_REACTIONS.dog, ...PET_REACTIONS.cat];
for (const r of new Set(all.map(r => r.name))) {
    check(`reaction "${r}" has CSS`, css.includes(`[data-reaction="${r}"]`));
}
for (const r of all) {
    check(`lead ${r.lead} is a defined hta-react-* keyframe used by "${r.name}"`, r.lead.startsWith("hta-react-") && keyframes.has(r.lead)
        && new RegExp(`\\[data-reaction="${r.name}"\\][^{]*\\{[^}]*animation:\\s*${r.lead}\\b`).test(css));
}
const reactionDecls = [...css.matchAll(/\[data-reaction="[\w-]+"\][^{]*\{\s*animation:\s*([\w-]+)\s+([\d.]+)s[^;]*?(?:\s(\d+))?;/g)]
    .map(m => ({ name: m[1], ms: +m[2] * 1000 * (m[3] ? +m[3] : 1) }));
const longest = Math.max(...reactionDecls.map(d => d.ms));
check("every reaction finishes before the reset timer", reactionDecls.length >= 12 && longest < REACTION_MS && REACTION_MS <= 2000, { longest, REACTION_MS });
const reactFrames = [...css.matchAll(/@keyframes (hta-react-[\w-]+) \{([\s\S]*?)\}\s*\}/g)];
check("reaction keyframes animate transform only (no layout shift)", reactFrames.length >= 7
    && reactFrames.every(m => [...m[2].matchAll(/([\w-]+)\s*:/g)].every(p => p[1] === "transform")));
check("reaction keyframes start and end at rest", reactFrames.every(m => /0%, (?:[\d%, ]*)100%/.test(m[2])));
const frame = name => (reactFrames.find(m => m[1] === name) || [, , ""])[2];
const degs = name => [...frame(name).matchAll(/rotate\((-?[\d.]+)deg\)/g)].map(m => +m[1]);
const lifts = name => [...frame(name).matchAll(/translateY\((-?[\d.]+)px\)/g)].map(m => -m[1]);
const squints = [...frame("hta-react-squint").matchAll(/scaleY\(([\d.]+)\)/g)].map(m => +m[1]);
check("reactions are big: wag swings 60deg+, ears and head move 15deg+, bounce 30px+, squint to 25% or less",
    Math.max(...degs("hta-react-wag")) - Math.min(...degs("hta-react-wag")) >= 60
    && Math.max(...degs("hta-react-perk").map(Math.abs)) >= 15 && Math.max(...degs("hta-react-tilt").map(Math.abs)) >= 15
    && Math.max(...lifts("hta-react-bounce")) >= 30 && Math.min(...squints) <= .25,
    { wag: degs("hta-react-wag"), perk: degs("hta-react-perk"), tilt: degs("hta-react-tilt"), bounce: lifts("hta-react-bounce"), squints });
const reactionSelectors = [...css.matchAll(/([^{}]*\[data-reaction=[^{}]*)\{/g)].map(m => m[1].trim());
check("every reaction rule is scoped inside .hta-stage", reactionSelectors.every(s => s.split(",").every(p => p.trim().startsWith(".hta-stage "))), reactionSelectors);
check("the reduced-motion block (last) covers every reaction", /@media \(prefers-reduced-motion: reduce\)\s*\{\s*\.hta \*/.test(css)
    && css.trimEnd().endsWith("}\n}") && css.lastIndexOf("prefers-reduced-motion") > css.lastIndexOf("data-reaction"));

// ---- No button chrome, accessible targets ----
check("the SVG is a group (an img would hide the buttons)", /<svg[^>]*role="group"/.test(svg) && !/role="img"/.test(svg));
const targets = [...svg.matchAll(/<g class="(hta-(?:dog|cat)) hta-pet" data-pet="(dog|cat)" role="button" tabindex="0" aria-label="([^"]+)">/g)];
check("the dog and cat groups are themselves the buttons", targets.length === 2 && targets.every(t => t[3].startsWith("Pet ")), targets.map(t => t[3]));
check("each has a transparent hit area", (svg.match(/<rect class="hta-hit"/g) || []).length === 2);
const stage = view.slice(view.indexOf("data-mascot-stage"), view.indexOf("</aside>"));
check("no <button>, .btn or foreignObject around the mascots", !/<button|class="[^"]*\bbtn\b|foreignObject/.test(stage + svg));
check("the reaction line is a polite live region outside the SVG", /<partial name="_AdoptMascots" \/>\s*<p class="hta-pet-line" data-pet-line aria-live="polite" hidden>/.test(view) && !/aria-live/.test(svg));
const petRules = [...css.matchAll(/([^{}]*\.hta-(?:pet|hit)\b[^{}]*)\{([^}]*)\}/g)];
const petCss = petRules.map(m => m[2]).join("\n");
check("the targets draw no box: no background, border, padding, radius or shadow", !/(^|[\s;])(background|border|padding|border-radius|box-shadow)\s*:/.test(petCss), petRules.map(m => m[1].trim()));
const pet = (css.match(/\.hta-pet \{([^}]*)\}/) || [])[1] || "";
check("pointer cursor, no outline, no tap highlight, fast taps", /cursor:\s*pointer/.test(pet) && /outline:\s*none/.test(pet)
    && /-webkit-tap-highlight-color:\s*transparent/.test(pet) && /touch-action:\s*manipulation/.test(pet), pet);
check("the hit area is invisible but catches taps", /\.hta-hit \{[^}]*fill:\s*transparent[^}]*stroke:\s*none[^}]*pointer-events:\s*all/.test(css));
check("keyboard focus recolours the animal's own stroke (no frame)", /\.hta-pet:focus-visible [^{]*\{[^}]*stroke:\s*var\(--blue\)/.test(css));

// ---- The page wiring on a stub DOM ----
function stubPage() {
    const timers = [];
    const make = animal => {
        const listeners = {};
        return {
            dataset: { pet: animal }, petTimer: undefined,
            addEventListener: (t, fn) => { (listeners[t] ||= []).push(fn); },
            fire: (t, e = {}) => (listeners[t] || []).forEach(fn => fn({ type: t, preventDefault() { e.prevented = true; }, ...e })),
            getBoundingClientRect: () => ({}),
        };
    };
    const dog = make("dog"), cat = make("cat");
    const line = { hidden: true, textContent: "" };
    const sandbox = {
        document: {
            querySelector: sel => (sel === "[data-pet-line]" ? line : null),
            querySelectorAll: sel => (sel === "[data-pet]" ? [dog, cat] : []),
            getElementById: () => null,
        },
        setTimeout: (fn, ms) => { timers.push({ fn, ms, live: true }); return timers.length; },
        clearTimeout: id => { if (timers[id - 1]) timers[id - 1].live = false; },
    };
    sandbox.window = sandbox;
    vm.runInNewContext(fs.readFileSync(scriptPath, "utf8"), sandbox);
    const runTimers = () => timers.filter(t => t.live).forEach(t => { t.live = false; t.fn(); });
    return { dog, cat, line, timers, runTimers };
}
{
    const p = stubPage();
    check("the reaction line is shown once the script runs", p.line.hidden === false);

    p.dog.fire("click");
    check("a click (or tap) pets: first reaction and its line", p.dog.dataset.reaction === "wag" && p.dog.dataset.reactionLead === "hta-react-wag"
        && p.line.textContent === PET_REACTIONS.dog[0].line, p.dog.dataset);
    check("a reset timer is armed for the reaction", p.timers.some(t => t.live && t.ms === REACTION_MS));
    p.dog.fire("animationend", { animationName: "hta-react-swell" });
    check("a supporting animation ending does not reset", p.dog.dataset.reaction === "wag");
    p.dog.fire("animationend", { animationName: "hta-react-wag" });
    check("the lead animation ending resets the animal", p.dog.dataset.reaction === undefined && p.dog.dataset.reactionLead === undefined);
    check("…and cancels its timer", p.timers.every(t => !t.live));

    const space = {};
    p.cat.fire("keydown", Object.assign(space, { key: " " }));
    check("Space pets the cat and does not scroll", p.cat.dataset.reaction === "purr" && space.prevented === true && p.line.textContent.startsWith("Mingming"));
    const enter = {};
    p.cat.fire("keydown", Object.assign(enter, { key: "Enter" }));
    check("Enter plays the next reaction straight away", p.cat.dataset.reaction === "perk" && enter.prevented === true);
    p.cat.fire("keydown", { key: "Enter", repeat: true });
    check("a held key does not repeat the pat", p.cat.dataset.reaction === "perk" && p.cat.dataset.pets === "2");
    const other = {};
    p.cat.fire("keydown", Object.assign(other, { key: "a" }));
    check("other keys are ignored and not swallowed", p.cat.dataset.reaction === "perk" && other.prevented !== true);

    // Reduced motion: no animation runs, so no animationend; the timer alone resets, and the line still updated.
    p.runTimers();
    check("without any animationend the timer resets the state", p.cat.dataset.reaction === undefined);
    check("the dog and cat keep separate turns", p.dog.dataset.pets === "1" && p.cat.dataset.pets === "2");
    p.dog.fire("click");
    check("the dog's next pat is its second reaction", p.dog.dataset.reaction === "perk" && p.line.textContent === PET_REACTIONS.dog[1].line);
}

// ---- Flat theme (whole stylesheet) ----
check("no gradient", !/gradient/i.test(css + svg));
check("no drop-shadow or filter", !/drop-shadow|filter\s*:/i.test(css) && !/<filter|feDropShadow/i.test(svg));
const shadows = [...css.matchAll(/box-shadow\s*:\s*([^;]+);/g)].map(m => m[1].trim());
check("every box-shadow is none", shadows.every(v => /^none(\s*!important)?$/.test(v)), shadows);
check("no skew", !/skew/i.test(css));

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
