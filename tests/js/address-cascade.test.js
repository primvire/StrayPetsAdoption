// Runs wwwroot/js/address-cascade.js against a minimal fake DOM, with no packages to install. The /Address/*
// answers come from the real psgc.json, the same way AddressController answers them.
// Usage, from the repository folder: node tests/js/address-cascade.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");

const repo = process.argv[2] ?? path.resolve(__dirname, "..", "..");
const script = fs.readFileSync(path.join(repo, "src/StrayPetsAdoption.Web/wwwroot/js/address-cascade.js"), "utf8");
const data = JSON.parse(fs.readFileSync(path.join(repo, "src/StrayPetsAdoption.Web/Data/Psgc/psgc.json"), "utf8"));
const provinces = new Map(), places = new Map();
for (const r of data.regions) for (const p of r.p) { provinces.set(p.c, p); for (const m of p.m) places.set(m.c, m); }
const answer = url => {
    const [, kind, code] = url.match(/^\/Address\/(\w+)\/?(.*)$/);
    const id = decodeURIComponent(code);
    switch (kind) {
        case "Regions": return data.regions.map(r => ({ code: r.c, name: r.n }));
        case "Provinces": return (data.regions.find(r => r.c === id)?.p ?? []).map(p => ({ code: p.c, name: p.n }));
        case "Cities": return (provinces.get(id)?.m ?? []).map(m => ({ code: m.c, name: m.n }));
        case "Barangays": return places.get(id)?.b ?? [];
    }
};

class Element {
    constructor(tag, page) { this.tagName = tag; this.page = page; this.attributes = {}; this.listeners = {}; this.id = ""; this.name = ""; this.className = ""; this.required = false; this.disabled = false; this._value = ""; this.options = []; this.dataset = {}; }
    getAttribute(n) { return this.attributes[n]; }
    setAttribute(n, v) { this.attributes[n] = String(v); }
    getAttributeNames() { return Object.keys(this.attributes); }
    replaceWith(other) { const i = this.page.elements.indexOf(this); this.page.elements[i] = other; }
    addEventListener(type, fn) { (this.listeners[type] ??= []).push(fn); }
    change() { (this.listeners.change ?? []).forEach(fn => fn()); }
    get value() { return this.tagName === "select" ? (this.options.find(o => o.selected)?.value ?? "") : this._value; }
    set value(v) { if (this.tagName === "select") { this.options.forEach(o => o.selected = false); const o = this.options.find(x => x.value === v); if (o) o.selected = true; } else this._value = v; }
    get selectedOptions() { return this.options.filter(o => o.selected); }
    add(option) { this.options.push(option); }
    replaceChildren(...items) { this.options = items; }
}
class Option { constructor(text, value) { this.text = text; this.value = value; this.selected = false; this.dataset = {}; } }

async function run(levels, values, { failFetch = false, placeholders = {} } = {}) {
    const page = { elements: [] };
    levels.forEach((level, i) => {
        const input = new Element("input", page);
        Object.assign(input, { id: level, name: level, required: true, _value: values[i] ?? "" });
        input.setAttribute("data-address-level", level);
        if (placeholders[level]) input.setAttribute("data-address-placeholder", placeholders[level]);
        page.elements.push(input);
    });
    const document = {
        querySelector: sel => page.elements.find(e => e.getAttribute("data-address-level") === sel.match(/"(.+)"/)[1]) ?? null,
        createElement: tag => new Element(tag, page),
    };
    const fetch = async url => failFetch ? { ok: false, status: 503 } : { ok: true, json: async () => answer(url) };
    const errors = [];
    vm.runInNewContext(script, { document, fetch, Option, console: { error: (...a) => errors.push(a.join(" ")) }, encodeURIComponent });
    await new Promise(r => setTimeout(r, 50));
    const settle = () => new Promise(r => setTimeout(r, 50));
    return { page, errors, settle, field: level => page.elements.find(e => e.name === level) };
}

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

(async () => {
    let t = await run(["region", "province", "city", "barangay"], ["Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "Burol I"]);
    check("four inputs become dropdowns", ["region", "province", "city", "barangay"].every(l => t.field(l).tagName === "select"));
    check("prefilled values are selected", ["region", "province", "city", "barangay"].map(l => t.field(l).value).join("|") === "Region IV-A (CALABARZON)|Cavite|City of Dasmariñas|Burol I",
        ["region", "province", "city", "barangay"].map(l => t.field(l).value));
    check("names, ids and required are kept", t.field("barangay").id === "barangay" && t.field("barangay").required && t.field("region").getAttribute("data-address-level") === "region");
    check("each option carries its code", t.field("city").selectedOptions[0].dataset.code === "042106000");
    check("barangay list is complete", t.field("barangay").options.length === 76, t.field("barangay").options.length);

    const ncr = t.field("region").options.find(o => o.value.startsWith("NCR"));
    t.field("region").value = ncr.value; t.field("region").change(); await t.settle();
    check("changing the region refills provinces and empties the rest",
        t.field("province").options.slice(1).map(o => o.value).join(",") === "First District,Fourth District,Second District,Third District"
        && t.field("province").value === "" && t.field("city").options.length === 1 && t.field("city").disabled && t.field("barangay").disabled,
        t.field("province").options.map(o => o.value));
    t.field("province").value = "First District"; t.field("province").change(); await t.settle();
    t.field("city").value = "City of Manila"; t.field("city").change(); await t.settle();
    check("Manila barangays name their district", t.field("barangay").options[1].value === "Barangay 1 (Tondo I/ii)" && t.field("barangay").options.length === 898);

    t = await run(["region", "province", "city", "barangay"], ["calabarzon", "cavite", "dasmarinas", "burol i"]);
    check("loosely typed values are matched", ["region", "province", "city", "barangay"].map(l => t.field(l).value).join("|") === "Region IV-A (CALABARZON)|Cavite|City of Dasmariñas|Burol I",
        ["region", "province", "city", "barangay"].map(l => t.field(l).value));

    t = await run(["region", "province", "city"], ["Region IV-A (CALABARZON)", "Laguna", "City of Calamba"]);
    check("pet form: three levels work", t.field("city").value === "City of Calamba" && !t.page.elements.some(e => e.name === "barangay"));

    t = await run(["region", "province", "city", "barangay"], ["CALABARZON", "Laguna", "City of Dasmariñas", ""]);
    check("a mismatched prefill stops at the first wrong level", t.field("region").value.includes("CALABARZON") && t.field("province").value === "Laguna" && t.field("city").value === "");

    t = await run(["region"], ["Central Luzon"]);
    check("region only", t.field("region").tagName === "select" && t.field("region").value === "Region III (Central Luzon)", t.field("region").value);

    t = await run(["region", "province", "city"], ["Region IV-A (CALABARZON)", "Cavite", "Imus"], { failFetch: true });
    check("lookups unavailable: text boxes stay with their values", t.field("region").tagName === "input" && t.field("city").value === "Imus" && t.errors.length === 1, t.errors);

    const any = { region: "Any region", province: "Any province", city: "Any city or municipality" };
    t = await run(["region", "province", "city"], ["", "", ""], { placeholders: any });
    check("Browse filter: empty choices read Any ...", t.field("region").options[0].text === "Any region" && t.field("region").value === ""
        && t.field("province").options[0].text === "Any province" && t.field("province").disabled && t.field("city").options[0].text === "Any city or municipality",
        [t.field("region").options[0].text, t.field("province").options[0].text]);
    t = await run(["region", "province", "city"], ["Region IV-A (CALABARZON)", "", ""], { placeholders: any });
    check("Browse filter: a region alone keeps the other levels on Any", t.field("region").value === "Region IV-A (CALABARZON)" && t.field("province").value === ""
        && !t.field("province").disabled && t.field("province").options[0].text === "Any province" && t.field("city").disabled);
    t = await run(["region", "province", "city"], ["Region IV-A (CALABARZON)", "Cavite", "City of Imus"], { placeholders: any });
    check("Browse filter: a chosen city is kept after searching", t.field("city").value === "City of Imus");
    t = await run(["region", "province", "city"], ["", "", ""]);
    check("forms without placeholders keep Choose ...", t.field("region").options[0].text === "Choose a region");

    t = await run(["province", "city"], ["Cavite", "Imus"]);
    check("without a region box nothing changes", t.field("province").tagName === "input");

    console.log(failures === 0 ? "all passed" : `${failures} failed`);
    process.exit(failures === 0 ? 0 : 1);
})();
