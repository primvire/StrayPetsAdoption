// Checks wwwroot/js/pet-form.js, with no packages to install: the age rules on their own, then the page wiring
// (species toggle, age group list, months box, preview) on a small stand-in for the browser's DOM.
// Usage, from the repository folder: node tests/js/pet-form.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");
const scriptPath = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/pet-form.js");
const { ageGroupsFor, carryAgeGroup, monthsField, ageText, describeAge } = require(scriptPath);

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };
const same = (a, b) => JSON.stringify(a) === JSON.stringify(b);

// ---- Age groups by species (Services/Pets/PetAge.cs)

check("dogs: Puppy, Young, Adult, Senior, Unknown", same(ageGroupsFor("Dog"), ["Puppy", "Young", "Adult", "Senior", "Unknown"]), ageGroupsFor("Dog"));
check("cats: Kitten, Young, Adult, Senior, Unknown", same(ageGroupsFor("Cat"), ["Kitten", "Young", "Adult", "Senior", "Unknown"]), ageGroupsFor("Cat"));
check("other species: Baby, Young, Adult, Senior, Unknown", same(ageGroupsFor("Other"), ["Baby", "Young", "Adult", "Senior", "Unknown"]));
check("an unlisted or missing species falls back to the general list", same(ageGroupsFor("Rabbit"), ageGroupsFor("Other")) && same(ageGroupsFor(""), ageGroupsFor("Other")) && same(ageGroupsFor(undefined), ageGroupsFor("Other")));
check("the lists cannot be changed by a caller", (() => { ageGroupsFor("Dog").push("X"); return !ageGroupsFor("Dog").includes("X"); })());
check("a cat list never offers Puppy, a dog list never offers Kitten", !ageGroupsFor("Cat").includes("Puppy") && !ageGroupsFor("Dog").includes("Kitten"));

check("switching species keeps a shared stage", carryAgeGroup("Senior", "Cat") === "Senior" && carryAgeGroup("Unknown", "Dog") === "Unknown");
check("switching species maps the baby stage", carryAgeGroup("Puppy", "Cat") === "Kitten" && carryAgeGroup("Kitten", "Dog") === "Puppy" && carryAgeGroup("Puppy", "Other") === "Baby");
check("nothing chosen stays unchosen", carryAgeGroup("", "Dog") === "");

// ---- Months box by age information

check("Known shows and requires Age (months)", same(monthsField("Known"), { visible: true, required: true, label: "Age (months)" }), monthsField("Known"));
check("Estimated relabels to Estimated age (months) and requires it", same(monthsField("Estimated"), { visible: true, required: true, label: "Estimated age (months)" }), monthsField("Estimated"));
check("Unknown hides the box and does not require it", monthsField("Unknown").visible === false && monthsField("Unknown").required === false);

// ---- What adopters see (the same strings as PetAge.Describe)

check("known: Dog · Puppy · 2 months old", describeAge("Dog", "Puppy", "Known", 2) === "Dog · Puppy · 2 months old", describeAge("Dog", "Puppy", "Known", 2));
check("known, singular: 1 month old", describeAge("Dog", "Puppy", "Known", "1") === "Dog · Puppy · 1 month old");
check("estimated: Approximately 2 months old", describeAge("Dog", "Puppy", "Estimated", 2) === "Dog · Puppy · Approximately 2 months old");
check("years and months", describeAge("Cat", "Adult", "Known", 15) === "Cat · Adult · 1 year 3 months old");
check("unknown age with a stage", describeAge("Dog", "Puppy", "Unknown", "") === "Dog · Puppy · Exact age unknown");
check("unknown age and stage", describeAge("Dog", "Unknown", "Unknown", null) === "Dog · Exact age unknown" && ageText("Unknown", "Unknown", null) === "Age unknown");
check("months never show for an unknown age", describeAge("Dog", "Puppy", "Unknown", 5) === "Dog · Puppy · Exact age unknown");
check("a known age with no stage", describeAge("Cat", "", "Known", 2) === "Cat · 2 months old");
check("no species, no line", describeAge("", "Puppy", "Known", 2) === "");
check("a box not yet filled in says the exact age is unknown", describeAge("Dog", "Puppy", "Known", "") === "Dog · Puppy · Exact age unknown");

// ---- The page: a small DOM with just what pet-form.js uses

class ClassList {
    constructor(el) { this.el = el; }
    get items() { return (this.el.attrs.class || "").split(/\s+/).filter(Boolean); }
    contains(c) { return this.items.includes(c); }
    toggle(c, on) { const set = new Set(this.items); (on ?? !set.has(c)) ? set.add(c) : set.delete(c); this.el.attrs.class = [...set].join(" "); }
}

class El {
    constructor(tag, attrs = {}, children = []) {
        this.tagName = tag; this.attrs = { ...attrs }; this.children = []; this.listeners = {}; this.parent = null;
        this.classList = new ClassList(this); this.textContent = attrs.text || ""; delete this.attrs.text;
        this.hidden = "hidden" in attrs; this.checked = "checked" in attrs; this.required = "required" in attrs;
        this._value = attrs.value ?? "";
        children.forEach(c => this.appendChild(c));
    }
    get dataset() {
        const d = {};
        for (const [k, v] of Object.entries(this.attrs)) if (k.startsWith("data-")) d[k.slice(5).replace(/-([a-z])/g, (_, c) => c.toUpperCase())] = v;
        return d;
    }
    get value() {
        if (this.tagName !== "select") return this._value;
        return this._selected ?? "";
    }
    set value(v) {
        if (this.tagName !== "select") { this._value = String(v); return; }
        this._selected = this.children.some(o => o.value === v) ? v : "";
    }
    getAttribute(n) { return n in this.attrs ? this.attrs[n] : null; }
    setAttribute(n, v) { this.attrs[n] = String(v); }
    appendChild(c) { c.parent = this; this.children.push(c); return c; }
    replaceChildren(...cs) { this.children = []; cs.forEach(c => this.appendChild(c)); }
    addEventListener(type, fn) { (this.listeners[type] ||= []).push(fn); }
    dispatchEvent(event) { (this.listeners[event.type] || []).forEach(fn => fn(event)); this.dispatched = [...(this.dispatched || []), event.type]; return true; }
    fire(type, extra = {}) { const e = { type, preventDefault() { this.defaultPrevented = true; }, ...extra }; this.dispatchEvent(e); return e; }
    focus() { focused = this; }
    descendants() { return this.children.flatMap(c => [c, ...c.descendants()]); }
    matches(sel) {
        let m = sel.match(/^\[([\w-]+)\]$/);
        if (m) return m[1] in this.attrs;
        m = sel.match(/^(\w+)\[([\w-]+)='(.*)'\]$/);
        if (m) return this.tagName === m[1] && (m[2] === "value" ? this.value : this.getAttribute(m[2])) === m[3];
        return this.tagName === sel;
    }
    querySelectorAll(sel) {
        const [first, ...rest] = sel.split(" ");
        const found = this.descendants().filter(e => e.matches(first));
        return rest.length === 0 ? found : [...new Set(found.flatMap(e => e.querySelectorAll(rest.join(" "))))];
    }
    querySelector(sel) { return this.querySelectorAll(sel)[0] ?? null; }
}
let focused = null;

// Mirrors _PetFormBasics.cshtml: Species radios (Dog, Cat, plus Other for a listing saved as Other) in
// [data-species-picker], then the Age information radios, the Age group list, the months box and the preview.
function page({ species = "", group = "", info = "Known", months = "", choices = ["Dog", "Cat"] } = {}) {
    const option = (v, t) => { const o = new El("option", { value: v, text: t }); return o; };
    const groupSelect = new El("select", { "data-age-group-select": "" }, [option("", "Choose..."), ...ageGroupsFor(species).map(g => option(g, g))]);
    groupSelect.value = group;
    const speciesRadios = choices.map(s => new El("input", { type: "radio", name: "Species", id: `Species_${s}`, value: s, ...(s === species ? { checked: "" } : {}) }));
    const picker = new El("div", { "data-species-picker": "", role: "radiogroup" }, speciesRadios);
    const radios = ["Known", "Estimated", "Unknown"].map(v => new El("input", { type: "radio", name: "AgeInformation", value: v, "data-age-info": "", ...(v === info ? { checked: "" } : {}) }));
    const monthsInput = new El("input", { name: "AgeMonths", value: months });
    const monthsLabel = new El("label", { text: "Age (months)" });
    const monthsWrap = new El("div", { "data-months-field": "" }, [monthsLabel, monthsInput]);
    const previewText = new El("strong", { "data-age-preview-text": "" });
    const preview = new El("p", { "data-age-preview": "" }, [previewText]);
    const section = new El("div", { "data-pet-age": "" }, [picker, ...radios, groupSelect, monthsWrap, preview]);
    const document = { querySelectorAll: sel => (section.matches(sel) ? [section] : []), createElement: tag => new El(tag) };
    class Event { constructor(type, init) { this.type = type; this.bubbles = init?.bubbles; } }
    vm.runInNewContext(fs.readFileSync(scriptPath, "utf8"), { document, Event, console });
    // What the browser does when a radio's label is clicked: check it, uncheck the rest of its group, fire change.
    const pick = (list, v) => { const r = list.find(x => x.value === v); if (r.checked) return; list.forEach(x => { x.checked = x === r; }); r.fire("change"); };
    const speciesOf = () => speciesRadios.find(r => r.checked)?.value || "";
    return { speciesRadios, speciesOf, chooseSpecies: v => pick(speciesRadios, v), groupSelect, radios, choose: v => pick(radios, v), monthsWrap, monthsInput, monthsLabel, preview, previewText };
}
const groups = select => select.children.map(o => o.value).filter(Boolean);

let p = page();
check("the toggle offers Dog and Cat, none chosen yet, and no preview", same(p.speciesRadios.map(r => r.value), ["Dog", "Cat"]) && p.speciesOf() === "" && p.preview.hidden);

p.chooseSpecies("Dog");
check("choosing Dog checks only the Dog radio", p.speciesOf() === "Dog" && p.speciesRadios.filter(r => r.checked).length === 1);
check("choosing Dog offers the dog age groups at once", same(groups(p.groupSelect), ["Puppy", "Young", "Adult", "Senior", "Unknown"]), groups(p.groupSelect));
check("the placeholder option stays first", p.groupSelect.children[0].value === "" && p.groupSelect.children[0].textContent === "Choose...");

p.groupSelect.value = "Puppy"; p.groupSelect.fire("change");
p.monthsInput.value = "2"; p.monthsInput.fire("input");
check("the preview shows the profile line", p.previewText.textContent === "Dog · Puppy · 2 months old" && !p.preview.hidden, p.previewText.textContent);

p.chooseSpecies("Cat");
check("switching to Cat swaps in the cat age groups", same(groups(p.groupSelect), ["Kitten", "Young", "Adult", "Senior", "Unknown"]));
check("a chosen Puppy becomes Kitten, never a cat Puppy", p.groupSelect.value === "Kitten" && !groups(p.groupSelect).includes("Puppy"), p.groupSelect.value);
check("only the Cat radio is checked after switching", p.speciesOf() === "Cat" && p.speciesRadios.filter(r => r.checked).length === 1);

p.choose("Estimated");
check("Estimated relabels the box and keeps it required", p.monthsLabel.textContent === "Estimated age (months)" && !p.monthsWrap.hidden && p.monthsInput.required);
check("the preview says approximately", p.previewText.textContent === "Cat · Kitten · Approximately 2 months old", p.previewText.textContent);

p.choose("Unknown");
check("Unknown hides the box, clears it and drops required", p.monthsWrap.hidden && p.monthsInput.value === "" && !p.monthsInput.required);
check("the preview says the exact age is unknown", p.previewText.textContent === "Cat · Kitten · Exact age unknown", p.previewText.textContent);
p.groupSelect.value = "Unknown"; p.groupSelect.fire("change");
check("with no stage either, a clean unknown-age line", p.previewText.textContent === "Cat · Exact age unknown", p.previewText.textContent);

p.choose("Known");
check("Known shows the box again with its plain label", !p.monthsWrap.hidden && p.monthsLabel.textContent === "Age (months)" && p.monthsInput.required);

// A listing saved as Other keeps an Other choice, with the general age groups.
p = page({ species: "Other", group: "Baby", info: "Known", months: "2", choices: ["Dog", "Cat", "Other"] });
check("a listing saved as Other keeps it checked with the general age groups", p.speciesOf() === "Other" && same(groups(p.groupSelect), ["Baby", "Young", "Adult", "Senior", "Unknown"]) && p.groupSelect.value === "Baby");
p.chooseSpecies("Dog");
check("moving it to Dog maps Baby to Puppy", p.groupSelect.value === "Puppy" && p.previewText.textContent === "Dog · Puppy · 2 months old", p.previewText.textContent);

// A form returned after a validation error keeps what was chosen.
p = page({ species: "Cat", group: "Kitten", info: "Unknown", months: "" });
check("a returned form keeps its species checked", p.speciesOf() === "Cat");
check("a returned form keeps its age group and hides the months box for Unknown", p.groupSelect.value === "Kitten" && p.monthsWrap.hidden);
check("a returned form shows its preview", p.previewText.textContent === "Cat · Kitten · Exact age unknown", p.previewText.textContent);

// A draft may be saved with its months still empty; reopening it (Continue editing) or getting it back with an
// error keeps every choice and shows the box still to fill in.
p = page({ species: "Dog", group: "Puppy", info: "Known", months: "" });
check("a returned draft keeps its species, stage and age information",
    p.speciesOf() === "Dog" && p.groupSelect.value === "Puppy" && p.radios.find(r => r.checked).value === "Known");
check("a returned draft shows the empty months box, still required for review", !p.monthsWrap.hidden && p.monthsInput.required && p.monthsInput.value === "");
check("a returned draft previews an unknown exact age until months are given", p.previewText.textContent === "Dog · Puppy · Exact age unknown", p.previewText.textContent);

p = page({ species: "Dog", group: "Young", info: "Estimated", months: "14" });
check("a returned estimated age keeps its months and relabels the box", p.monthsInput.value === "14" && p.monthsLabel.textContent === "Estimated age (months)");
check("a returned estimate previews approximately", p.previewText.textContent === "Dog · Young · Approximately 1 year 2 months old", p.previewText.textContent);

p = page({ species: "", group: "", info: "Known", months: "" });
check("a draft with no species yet checks nothing and shows no preview", p.speciesOf() === "" && p.preview.hidden);

p = page({ species: "Cat", group: "Kitten", info: "Unknown", months: "" });
p.chooseSpecies("Cat");
check("choosing the checked species again changes nothing", p.speciesOf() === "Cat" && p.groupSelect.value === "Kitten");

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
