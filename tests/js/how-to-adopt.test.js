// Checks the How to Adopt page: the stepper and mascot logic in wwwroot/js/how-to-adopt.js (pure functions and the
// page wiring on a stub DOM), the readiness:change event from readiness.js, the prefers-reduced-motion guards, and
// that the page's CSS, view and mascot SVG stay flat and stroke-only (no gradient, shadow or filter).
// Usage, from the repository folder: node tests/js/how-to-adopt.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");
const web = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web");
const read = rel => fs.readFileSync(path.join(web, rel), "utf8");
const scriptPath = path.join(web, "wwwroot/js/how-to-adopt.js");
const { nextStep, stepView, moodFor, readinessCue, scrollBehavior } = require(scriptPath);

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

// ---- Step logic ----
check("next moves on", nextStep(0, 6, "next") === 1);
check("next stops at the last step", nextStep(5, 6, "next") === 5);
check("prev stops at the first step", nextStep(0, 6, "prev") === 0);
check("first and last", nextStep(3, 6, "first") === 0 && nextStep(1, 6, "last") === 5);
check("a step number is clamped", nextStep(0, 6, 9) === 5 && nextStep(0, 6, -2) === 0);
check("no steps stays at 0", nextStep(3, 0, "next") === 0);

const steps = [
    { pose: "wave", cue: "Hi!" }, { pose: "sniff", cue: "Sniff." }, { pose: "write", cue: "Write." },
    { pose: "wait", cue: "Wait." }, { pose: "chat", cue: "Chat." }, { pose: "cheer", cue: "Home!" },
];
const first = stepView(0, steps), mid = stepView(2, steps), last = stepView(5, steps);
check("step 1 view", first.label === "Step 1 of 6" && first.isFirst && !first.isLast && first.progress === 17 && first.pose === "wave" && first.nextLabel === "Next step", first);
check("step 3 view", mid.label === "Step 3 of 6" && mid.progress === 50 && mid.pose === "write" && mid.cue === "Write.", mid);
check("last step view offers to start again", last.isLast && last.progress === 100 && last.pose === "cheer" && last.nextLabel === "Start again", last);
check("an out-of-range view is clamped", stepView(42, steps).index === 5);

check("moods follow readiness", moodFor("ready") === "ready" && moodFor("almost") === "hopeful" && moodFor("prepare") === "calm" && moodFor("start") === "calm");
check("readiness lines", readinessCue("ready", 8, 8).startsWith("All ticked")
    && readinessCue("almost", 6, 8) === "Almost there: 2 to go."
    && readinessCue("prepare", 3, 8) === "3 of 8 so far. No rush."
    && readinessCue("start", 0, 8) === "");

// ---- Reduced motion ----
const media = matches => ({ matchMedia: q => ({ matches: q === "(prefers-reduced-motion: reduce)" && matches }) });
check("reduced motion scrolls instantly", scrollBehavior(media(true)) === "auto");
check("otherwise scrolls smoothly", scrollBehavior(media(false)) === "smooth");
check("no matchMedia falls back safely", scrollBehavior({}) === "smooth");

// ---- Page wiring on a stub DOM ----
function element(tag, extra = {}) {
    const listeners = {};
    const classes = new Set();
    const attrs = {};
    return Object.assign({
        tag, dataset: {}, hidden: false, disabled: false, textContent: "", style: {},
        classList: {
            add: c => classes.add(c), remove: c => classes.delete(c), contains: c => classes.has(c),
            toggle: (c, on) => (on ?? !classes.has(c)) ? classes.add(c) : classes.delete(c),
        },
        setAttribute: (k, v) => { attrs[k] = String(v); }, removeAttribute: k => { delete attrs[k]; }, getAttribute: k => attrs[k] ?? null,
        addEventListener: (type, fn) => { (listeners[type] ||= []).push(fn); },
        dispatch: (type, event = {}) => (listeners[type] || []).forEach(fn => fn({ type, ...event })),
        focus() {}, scrollIntoView(options) { this.scrolledWith = options; }, offsetWidth: 1,
    }, extra);
}

function page({ reducedMotion = false } = {}) {
    const items = steps.map((s, i) => {
        const summary = element("summary");
        const details = element("details", { querySelector: sel => (sel === "summary" ? summary : null) });
        let open = true;
        Object.defineProperty(details, "open", { get: () => open, set: v => { const changed = v !== open; open = v; if (changed) details.dispatch("toggle"); } });
        const item = element("li", { querySelector: sel => (sel === "details" ? details : null) });
        Object.assign(item.dataset, { pose: s.pose, cue: s.cue, step: String(i) });
        return { item, details, summary };
    });
    const fill = element("span"), label = element("span"), prev = element("button"), next = element("button");
    const progress = element("div", { hidden: true }), nav = element("div", { hidden: true }), hint = element("p", { hidden: true });
    const section = element("section", {
        querySelectorAll: sel => (sel === ".hta-step" ? items.map(x => x.item) : sel.includes("data-stepper-progress") ? [progress, nav, hint] : []),
        querySelector: sel => ({ "[data-stepper-fill]": fill, "[data-stepper-label]": label, "[data-step-prev]": prev, "[data-step-next]": next })[sel] ?? null,
    });
    const cue = element("p");
    const stage = element("div", { querySelector: sel => (sel === "[data-mascot-cue]" ? cue : null) });
    const meterFill = element("span"), meterCount = element("span");
    const meter = element("div", { hidden: true, querySelector: sel => ({ "[data-readiness-fill]": meterFill, "[data-readiness-count]": meterCount })[sel] ?? null });
    const form = element("form");
    const sandbox = {
        document: {
            querySelector: sel => ({ "[data-stepper]": section, "[data-mascot-stage]": stage, "[data-readiness-meter]": meter })[sel] ?? null,
            getElementById: id => (id === "readiness" ? form : null),
            querySelectorAll: () => [],
        },
        matchMedia: q => ({ matches: reducedMotion && q === "(prefers-reduced-motion: reduce)" }),
    };
    sandbox.window = sandbox;
    vm.runInNewContext(fs.readFileSync(scriptPath, "utf8"), sandbox);
    return { items, fill, label, prev, next, progress, nav, hint, section, stage, cue, meter, meterFill, meterCount, form };
}

{
    const p = page();
    const openPattern = () => p.items.map(x => (x.details.open ? 1 : 0)).join("");
    check("enhancing shows the progress, nav and hint", !p.progress.hidden && !p.nav.hidden && !p.hint.hidden && p.section.classList.contains("is-enhanced"));
    check("only the first step starts open", openPattern() === "100000", openPattern());
    check("the first step is current and Back is disabled", p.items[0].summary.getAttribute("aria-current") === "step" && p.prev.disabled);
    check("the stage starts on step 1's pose and line", p.stage.dataset.pose === "wave" && p.cue.textContent === "Hi!");

    p.next.dispatch("click");
    check("Next opens step 2 only", openPattern() === "010000", openPattern());
    check("step 1 is marked done, step 2 active", p.items[0].item.classList.contains("is-done") && p.items[1].item.classList.contains("is-active"));
    check("progress and label follow", p.fill.style.width === "33%" && p.label.textContent === "Step 2 of 6", [p.fill.style.width, p.label.textContent]);
    check("the mascots change pose and line", p.stage.dataset.pose === "sniff" && p.cue.textContent === "Sniff." && p.cue.classList.contains("is-new"));
    check("moving steps scrolls smoothly", p.items[1].item.scrolledWith?.behavior === "smooth", p.items[1].item.scrolledWith);

    p.items[4].details.open = true;
    check("opening a step directly makes it current", openPattern() === "000010" && p.stage.dataset.pose === "chat", openPattern());
    p.items[4].details.open = false;
    check("the current step cannot be closed", p.items[4].details.open === true);

    p.next.dispatch("click");
    check("the last step says Start again", p.next.textContent === "Start again" && p.stage.dataset.pose === "cheer");
    p.next.dispatch("click");
    check("Start again returns to step 1", openPattern() === "100000" && p.prev.disabled);
    p.prev.dispatch("click");
    check("Back on step 1 stays put", openPattern() === "100000");

    check("the readiness meter is shown", !p.meter.hidden);
    p.form.dispatch("readiness:change", { detail: { level: "almost", checked: 6, total: 8 } });
    check("almost: meter, mood and line", p.meterFill.style.width === "75%" && p.meterCount.textContent === "6 of 8"
        && p.stage.dataset.mood === "hopeful" && p.cue.textContent === "Almost there: 2 to go.");
    p.form.dispatch("readiness:change", { detail: { level: "ready", checked: 8, total: 8 } });
    check("all ticked: the mascots cheer", p.stage.dataset.mood === "ready" && p.stage.dataset.pose === "cheer" && p.meter.classList.contains("is-complete"));
}
{
    const p = page({ reducedMotion: true });
    p.next.dispatch("click");
    check("under reduced motion steps scroll instantly", p.items[1].item.scrolledWith?.behavior === "auto", p.items[1].item.scrolledWith);
}

// ---- readiness.js announces changes ----
{
    const boxes = Array.from({ length: 8 }, () => {
        const listeners = {};
        return { checked: false, addEventListener: (t, fn) => { listeners[t] = fn; }, fire: () => listeners.change() };
    });
    const events = [];
    const form = { hidden: true, querySelectorAll: () => boxes, dispatchEvent: e => events.push(e) };
    const result = { className: "", textContent: "" };
    const sandbox = {
        document: { getElementById: id => ({ readiness: form, "readiness-result": result })[id] },
        CustomEvent: class { constructor(type, init) { this.type = type; this.detail = init.detail; } },
    };
    sandbox.window = sandbox;
    vm.runInNewContext(read("wwwroot/js/readiness.js"), sandbox);
    boxes.slice(0, 6).forEach(b => { b.checked = true; b.fire(); });
    const last = events.at(-1);
    check("readiness.js dispatches readiness:change", last?.type === "readiness:change" && last.detail.level === "almost" && last.detail.checked === 6 && last.detail.total === 8, last);
    check("the checklist message still updates", result.textContent.startsWith("Almost there"));
}

// ---- Flat, stroke-only, motion-safe assets ----
const css = read("wwwroot/css/how-to-adopt.css");
const rules = css.replace(/\/\*[\s\S]*?\*\//g, "");
const view = read("Views/Home/HowToAdopt.cshtml");
const svg = read("Views/Home/_AdoptMascots.cshtml");
check("no gradient in the stylesheet, view or SVG", ![rules, view, svg].some(t => /gradient/i.test(t)));
check("no drop-shadow or filter", !/drop-shadow|filter\s*:/i.test(rules) && !/<filter|feDropShadow|filter=/i.test(svg));
const shadows = [...rules.matchAll(/box-shadow\s*:\s*([^;]+);/g)].map(m => m[1].trim());
check("every box-shadow is none", shadows.length > 0 && shadows.every(v => /^none(\s*!important)?$/.test(v)), shadows);
check("no skew", !/skew/i.test(rules));
const radii = [...rules.matchAll(/border-radius\s*:\s*([^;]+);/g)].map(m => m[1].trim());
const radiusOk = r => ["var(--hta-radius)", "999px", "50%"].includes(r) || (/^\d+px$/.test(r) && +r.slice(0, -2) >= 12 && +r.slice(0, -2) <= 16);
check("radii: 12-16px cards, pills and round step numbers only", radii.every(radiusOk), radii.filter(r => !radiusOk(r)));
check("the card radius token is 14px", /--hta-radius:\s*14px/.test(rules));
check("no inline styles in the view or SVG", !/style="/.test(view) && !/style="/.test(svg));
const literal = [...rules.matchAll(/#[0-9a-f]{3,8}\b/gi)].map(m => m[0].toLowerCase());
check("colours are theme tokens (white aside)", literal.every(c => c === "#fff"), literal);
const tokens = new Set([...read("wwwroot/css/theme.css").matchAll(/--([\w-]+)\s*:/g)].map(m => m[1]));
const used = [...rules.matchAll(/var\(--([\w-]+)/g)].map(m => m[1]).filter(t => !t.startsWith("hta-"));
check("every var() is a theme.css token", used.every(t => tokens.has(t)), used.filter(t => !tokens.has(t)));

const reduce = rules.match(/@media \(prefers-reduced-motion: reduce\)\s*\{([\s\S]*?)\n\}/);
check("a reduced-motion block exists", !!reduce);
check("it stops every animation and transition on the page",
    !!reduce && /\.hta \*/.test(reduce[1]) && /animation:\s*none !important/.test(reduce[1]) && /transition:\s*none !important/.test(reduce[1]));
check("the reduced-motion block comes last, so nothing overrides it", !!reduce && rules.trimEnd().endsWith(reduce[0].trimEnd()));
const animated = [...rules.matchAll(/([^{}]+)\{[^}]*\banimation(?:-name)?\s*:[^}]*\}/g)].map(m => m[1].trim()).filter(s => !s.startsWith("@") && !/^(from|to|\d)/.test(s));
check("every animated selector is inside .hta", animated.length > 0 && animated.every(s => s.split(",").every(p => p.trim().startsWith(".hta"))), animated.filter(s => !s.startsWith(".hta")));
const keyframes = [...rules.matchAll(/@keyframes ([\w-]+)/g)].map(m => m[1]);
check("keyframes are namespaced hta-", keyframes.length >= 8 && keyframes.every(k => k.startsWith("hta-")), keyframes);
const usedAnims = [...rules.matchAll(/animation:\s*(hta-[\w-]+)/g)].map(m => m[1]);
check("every animation used is defined", usedAnims.every(a => keyframes.includes(a)), usedAnims.filter(a => !keyframes.includes(a)));

// ---- Mascot size: large, fluid, never fixed ----
const viewBox = (svg.match(/viewBox="([^"]+)"/) || [])[1]?.split(/\s+/).map(Number);
check("the viewBox is cropped close to the figures", !!viewBox && viewBox[0] > 0 && viewBox[1] > 0 && viewBox[2] <= 304 && viewBox[3] <= 182, viewBox);
const mascotRule = (rules.match(/\.hta-mascots \{(\s*display: block[^}]*)\}/) || [])[1] || "";
check("the drawing fills its stage and scales with it", /width:\s*100%/.test(mascotRule) && /height:\s*auto/.test(mascotRule) && /overflow:\s*visible/.test(mascotRule), mascotRule);
check("no fixed pixel width or height on the drawing", ![...rules.matchAll(/\.hta-mascots[^{]*\{([^}]*)\}/g)].some(m => /(^|[;\s])(width|height|max-width)\s*:\s*\d+px/.test(m[1])));
const stageCol = (rules.match(/--hta-stage-col:\s*([^;]+);/) || [])[1] || "";
const clampParts = (stageCol.match(/clamp\(([\d.]+)rem,\s*([\d.]+)vw,\s*([\d.]+)rem\)/) || []).slice(1).map(Number);
check("the stage column is fluid: clamp(rem, vw, rem)", clampParts.length === 3 && clampParts[0] < clampParts[2], stageCol);
check("the stage column is at least 24rem wide on desktop", clampParts[0] >= 24, clampParts);
check("the desktop grid uses the fluid stage column", /grid-template-columns:\s*minmax\(0, 1fr\) var\(--hta-stage-col\)/.test(rules));
const mobileMax = (rules.match(/--hta-mascots-max:\s*([\d.]+)rem/) || [])[1];
check("above the steps the drawing may grow to 30rem (no small cap)", Number(mobileMax) >= 28 && !/max-width:\s*18rem/.test(rules), mobileMax);

// ---- Motion: wider ranges, smooth loops, transform only ----
const frames = Object.fromEntries([...rules.matchAll(/@keyframes (hta-[\w-]+) \{([\s\S]*?)\}\s*\}/g)].map(m => [m[1], m[2] + "}"]));
const degs = name => [...(frames[name] || "").matchAll(/rotate\((-?[\d.]+)deg\)/g)].map(m => +m[1]);
const pxs = name => [...(frames[name] || "").matchAll(/translate(?:Y)?\((?:-?[\d.]+px,\s*)?(-?[\d.]+)px\)/g)].map(m => Math.abs(+m[1]));
const span = list => (list.length ? Math.max(...list) - Math.min(...list) : 0);
check("the wag swings at least 45deg", span(degs("hta-wag")) >= 45, degs("hta-wag"));
check("the cat's tail sways at least 20deg", span(degs("hta-sway")) >= 20, degs("hta-sway"));
check("the ear twitch reaches at least 20deg", Math.max(...degs("hta-twitch").map(Math.abs)) >= 20, degs("hta-twitch"));
check("the paw wave lifts at least 80deg", Math.max(...degs("hta-wave").map(Math.abs)) >= 80, degs("hta-wave"));
check("the hop rises 20-30px", Math.max(...pxs("hta-hop")) >= 20 && Math.max(...pxs("hta-hop")) <= 30, pxs("hta-hop"));
check("the paw tap lifts at least 10px", Math.max(...pxs("hta-tap")) >= 10, pxs("hta-tap"));
check("the sniff dips at least 10px", Math.max(...pxs("hta-sniff")) >= 10, pxs("hta-sniff"));
check("the nod is visible (at least 6px)", Math.max(...pxs("hta-nod")) >= 6, pxs("hta-nod"));
check("the head tilt stays gentle (at most 12deg)", Math.max(...degs("hta-tilt").map(Math.abs)) <= 12 && Math.max(...degs("hta-tilt").map(Math.abs)) > 0, degs("hta-tilt"));
check("nothing spins: every rotation stays within 100deg", Object.keys(frames).every(k => degs(k).every(d => Math.abs(d) <= 100)));
for (const name of ["hta-breathe", "hta-flop", "hta-tilt", "hta-peek"]) {
    check(`${name} is defined and used`, name in frames && new RegExp(`animation:\\s*${name}\\b`).test(rules));
}
const loops = Object.keys(frames).filter(k => !["hta-pop", "hta-fade-up"].includes(k));
check("every looping keyframe starts and ends at rest (0%, 100% share a frame)", loops.length >= 14 && loops.every(k => /(^|\n|\{)\s*0%, (?:[\d%, ]*)100%/.test(frames[k])), loops.filter(k => !/0%, (?:[\d%, ]*)100%/.test(frames[k])));
const mascotFrames = Object.entries(frames).filter(([k]) => k !== "hta-pop" && k !== "hta-fade-up");
check("mascot keyframes animate transform only (no layout shift)", mascotFrames.every(([, body]) => [...body.matchAll(/([\w-]+)\s*:/g)].every(m => m[1] === "transform")),
    mascotFrames.map(([k, b]) => [k, [...b.matchAll(/([\w-]+)\s*:/g)].map(m => m[1]).filter(p => p !== "transform")]).filter(([, p]) => p.length));
check("scales stay subtle (0.85-1.2)", [...rules.matchAll(/scale\(([\d.]+)(?:,\s*([\d.]+))?\)/g)].every(m => [m[1], m[2]].filter(Boolean).every(v => +v >= .85 && +v <= 1.2) || m[1] === ".1" || m[1] === "1"));
check("the bubble leaves room for the heart", /\.hta-bubble \{[^}]*margin:\s*0 0 1\.75rem/.test(rules));

// ---- The steps, poses and mascots line up ----
const guide = fs.readFileSync(path.join(web, "Services/Guides/AdoptionGuide.cs"), "utf8");
const poses = [...guide.match(/enum MascotPose\s*\{([^}]*)\}/)[1].matchAll(/(\w+),/g)].map(m => m[1].toLowerCase());
check("six poses", poses.length === 6, poses);
for (const pose of poses) {
    check(`pose "${pose}" has a CSS rule`, rules.includes(`[data-pose="${pose}"]`));
}
for (const part of ["hta-dog-tail", "hta-cat-tail", "hta-eye", "hta-dog-paw-front", "hta-cat-paw-front", "hta-dog-head", "hta-cat-head", "hta-heart"]) {
    check(`the SVG has the animated part .${part}`, svg.includes(part));
}
check("the SVG is a labelled group, so the animal buttons inside stay reachable", /<svg[^>]*role="group"/.test(svg) && !/role="img"/.test(svg) && /<title id="hta-mascots-title">/.test(svg) && /aria-labelledby="hta-mascots-title"/.test(svg));
check("the steps are <details>, open without JavaScript", (view.match(/<details class="hta-step-card" open>/g) || []).length === 1 && /@for \(var i = 0; i < steps.Count; i\+\+\)/.test(view));
check("each step carries its pose and cue", /data-pose="@step.PoseToken"/.test(view) && /data-cue="@step.Cue"/.test(view));
check("the scripted controls start hidden", ["data-stepper-progress", "data-stepper-nav", "data-stepper-hint", "data-readiness-meter"].every(a => new RegExp(`${a}[^>]*hidden`).test(view)));
check("the cue bubble is announced politely", /data-mascot-cue aria-live="polite"/.test(view));
check("readiness.js loads before how-to-adopt.js", view.indexOf("readiness.js") < view.indexOf("how-to-adopt.js") && view.includes("how-to-adopt.css"));
check("the CTA leads into the adoption flow", /asp-controller="Pets" asp-action="Index"/.test(view) && /asp-controller="Account" asp-action="Register"/.test(view));

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
