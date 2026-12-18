// Checks wwwroot/js/postal-hint.js, with no packages to install: the advice rule mirrors the server's
// (PostalCodeAdvice), and on a small stand-in for the page a hint fills only an empty field or an earlier hint, never
// a code the member typed. Usage, from the repository folder: node tests/js/postal-hint.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");
const script = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/wwwroot/js/postal-hint.js");
const partial = fs.readFileSync(path.resolve(__dirname, "../../src/StrayPetsAdoption.Web/Views/Shared/_PostalCodeHint.cshtml"), "utf8");
const { normalize, advise, describe, hintUrl } = require(script);

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

const dasma = { found: true, zipCode: "4114", zipCodes: ["4114"], cityOrMunicipality: "City of Dasmariñas" };
const baguio = { found: true, zipCode: "2600", zipCodes: ["2600"], cityOrMunicipality: "City of Baguio" };
const several = { found: true, zipCode: null, zipCodes: ["4114", "4115"], cityOrMunicipality: "City of Dasmariñas" };
const none = { found: false, zipCode: null, zipCodes: [] };

// ---- The rule (PostalCodeAdvice.For)

check("an empty field is filled", advise("", false, dasma).kind === "fill" && advise("", false, dasma).value === "4114");
check("the hint's own code matches, however typed", advise(" 4 1 1 4 ", false, dasma).kind === "matches" && advise("４１１４", false, dasma).kind === "matches");
check("a typed code is kept and the hint only suggested", advise("4115", false, dasma).kind === "suggest");
check("an earlier hint the member never edited is replaced", advise("2600", true, dasma).kind === "fill");
check("several codes: choose, never fill", advise("", false, several).kind === "choose");
check("no hint leaves a typed code alone", advise("4115", false, none).kind === "none" && advise("4115", false, null).kind === "none");
check("no hint clears only an earlier hint", advise("4114", true, none).kind === "clear" && advise("", true, none).kind === "none");
check("normalize removes spaces and makes digits ASCII", normalize(" １ 1 0 5 ") === "1105");

// ---- The words, as the server's partial shows them

const words = [
    [describe("matches", dasma, true).text, "Filled in from PHLPost for"],
    [describe("matches", dasma, false).text, "Matches PHLPost's code for"],
    [describe("suggest", dasma, false).text, "Keep yours if your area has its own code."],
    [describe("choose", several, false).text, "PHLPost lists several codes for"],
    [describe("none", null, false).text, "4 digits."],
];
check("each message starts or ends as the server partial words it", words.every(([text, part]) => text.includes(part) && partial.includes(part)), words.filter(([t, p]) => !(t.includes(p) && partial.includes(p))));
check("suggest offers the hint as a button; choose offers every code", same(describe("suggest", dasma).apply, ["4114"]) && same(describe("choose", several).apply, ["4114", "4115"]) && describe("matches", dasma).apply.length === 0);
check("the lookup needs a city", hintUrl("/Address/PostalCode", "CALABARZON", "Cavite", "") === null);
check("the lookup sends the names", hintUrl("/Address/PostalCode", "CALABARZON", "Cavite", "City of Dasmariñas") === "/Address/PostalCode?region=CALABARZON&province=Cavite&city=City+of+Dasmari%C3%B1as");

function same(a, b) { return JSON.stringify(a) === JSON.stringify(b); }

// ---- The page

class El {
    constructor(tag, attrs = {}, children = []) {
        this.tagName = tag; this.attrs = attrs; this.children = []; this.listeners = {}; this.dataset = {};
        this.value = attrs.value ?? ""; this.textContent = "";
        for (const [k, v] of Object.entries(attrs)) if (k.startsWith("data-")) this.dataset[k.slice(5).replace(/-([a-z])/g, (_, c) => c.toUpperCase())] = v;
        children.forEach(c => this.appendChild(c));
    }
    appendChild(c) { c.parent = this; this.children.push(c); return c; }
    replaceChildren(...cs) { this.children = []; cs.forEach(c => this.appendChild(c)); }
    addEventListener(type, fn) { (this.listeners[type] ||= []).push(fn); }
    fire(type, target = this) { let el = this; const e = { type, target }; while (el) { (el.listeners[type] || []).forEach(fn => fn(e)); el = el.parent; } }
    all() { return this.children.flatMap(c => [c, ...c.all()]); }
    matches(sel) {
        return sel.split(",").map(s => s.trim()).some(s => {
            if (/^[a-z]+$/.test(s)) return this.tagName === s; // a tag, as in closest("form")
            const m = s.match(/^\[([\w-]+)(?:="([^"]*)")?\]$/);
            if (!m) return false;
            // As in a browser, data-* attributes and dataset are the same thing.
            const key = m[1].startsWith("data-") ? m[1].slice(5).replace(/-([a-z])/g, (_, c) => c.toUpperCase()) : null;
            const value = m[1] in this.attrs ? this.attrs[m[1]] : key !== null && key in this.dataset ? this.dataset[key] : undefined;
            return value !== undefined && (m[2] === undefined || value === m[2]);
        });
    }
    closest(sel) { let el = this; while (el && !el.matches?.(sel)) el = el.parent; return el ?? null; }
    querySelector(sel) { return this.all().find(e => e.matches(sel)) ?? null; }
}

function page({ zip = "", fromHint = false, city = "", needsBarangay = false, barangay = "", answers = {}, url = "/Address/PostalCode" } = {}) {
    const level = (name, value) => new El("select", { "data-address-level": name, value });
    const fields = { region: level("region", "CALABARZON"), province: level("province", "Cavite"), city: level("city", city), barangay: level("barangay", barangay) };
    const zipInput = new El("input", { "data-zip-code": "", value: zip });
    const state = new El("input", { "data-postal-hint-state": "", value: fromHint ? "True" : "False" });
    const text = new El("span", { "data-postal-hint-text": "" });
    const actions = new El("span", { "data-postal-hint-actions": "" });
    // As the shared _PostalCodeHint partial renders it: the help block carries the endpoint and the barangay rule.
    const helpAttrs = { "data-postal-hint": "", "data-postal-hint-needs-barangay": needsBarangay ? "true" : "false" };
    if (url) helpAttrs["data-postal-hint-url"] = url;
    const help = new El("div", helpAttrs, [text, actions]);
    const form = new El("form", {}, [...Object.values(fields), zipInput, state, help]);
    const requests = [];
    const pending = [];
    const fetch = url => new Promise(resolve => {
        requests.push(url);
        const city = new URLSearchParams(url.split("?")[1]).get("city");
        pending.push(() => resolve({ ok: true, json: async () => answers[city] ?? none }));
    });
    const document = { querySelectorAll: sel => (sel === "[data-postal-hint]" ? [help] : []), createElement: tag => new El(tag) };
    vm.runInNewContext(fs.readFileSync(script, "utf8"), { document, fetch, URLSearchParams, console });
    const settle = async () => { while (pending.length) pending.shift()(); for (let i = 0; i < 5; i++) await new Promise(r => setImmediate(r)); };
    const pick = (value, name = "city") => { fields[name].value = value; fields[name].fire("change"); };
    const choose = async (value, name = "city") => { pick(value, name); await settle(); };
    const type = value => { zipInput.value = value; zipInput.fire("input"); };
    const buttons = () => actions.children.map(b => b.dataset.postalHintApply);
    const click = code => actions.children.find(b => b.dataset.postalHintApply === code).fire("click");
    return { zipInput, state, text, buttons, click, pick, choose, type, settle, requests, pending };
}
const answers = { "City of Dasmariñas": dasma, "City of Baguio": baguio, "Quezon City": none };

(async () => {
    let p = page({ answers });
    await p.choose("City of Dasmariñas");
    check("choosing a city fills an empty ZIP code", p.zipInput.value === "4114" && p.state.value === "true", [p.zipInput.value, p.state.value]);
    check("and says where it came from", p.text.textContent.startsWith("Filled in from PHLPost for City of Dasmariñas"), p.text.textContent);

    await p.choose("City of Baguio");
    check("another city replaces a hint the member never edited", p.zipInput.value === "2600" && p.state.value === "true");

    await p.choose("Quezon City");
    check("a city with no hint clears the earlier hint", p.zipInput.value === "" && p.state.value === "false" && p.text.textContent === "4 digits.");

    p = page({ answers });
    p.type("4115");
    check("typing marks the code as the member's", p.state.value === "false");
    await p.choose("City of Dasmariñas");
    check("a typed code is never overwritten", p.zipInput.value === "4115", p.zipInput.value);
    check("the hint is offered instead", p.text.textContent.includes("PHLPost lists 4114") && same(p.buttons(), ["4114"]), [p.text.textContent, p.buttons()]);
    p.click("4114");
    check("clicking Use applies the hint", p.zipInput.value === "4114" && p.state.value === "true" && p.buttons().length === 0);

    p = page({ answers, zip: "4115" });
    await p.choose("Quezon City");
    check("a city with no hint never clears a typed code", p.zipInput.value === "4115");

    // A form that came back with errors: the server says whether the code was from a hint.
    p = page({ answers, zip: "4101", fromHint: true, city: "City of Dasmariñas" });
    await p.settle();
    check("a returned form's earlier hint is updated for its city", p.zipInput.value === "4114", p.zipInput.value);
    p = page({ answers, zip: "4101", fromHint: false, city: "City of Dasmariñas" });
    await p.settle();
    check("a returned form's typed code is kept", p.zipInput.value === "4101" && same(p.buttons(), ["4114"]));

    // Edit Profile: a ZIP code needs a barangay there, so nothing is filled until one is chosen.
    p = page({ answers, needsBarangay: true });
    await p.choose("City of Dasmariñas");
    check("no barangay yet: the hint is offered, not filled", p.zipInput.value === "" && same(p.buttons(), ["4114"]));
    await p.choose("Burol I", "barangay");
    check("choosing a barangay lets it fill", p.zipInput.value === "4114" && p.state.value === "true");

    // Quick changes: only the newest answer counts.
    p = page({ answers });
    p.pick("City of Baguio");
    const slowBaguio = p.pending.shift(); // its answer is held back
    await p.choose("City of Dasmariñas");
    slowBaguio();
    await p.settle();
    check("both lookups were made", p.requests.length === 2, p.requests);
    check("an older answer arriving late is ignored", p.zipInput.value === "4114", p.zipInput.value);

    // The stand-in page is the markup the shared partial renders for every address form.
    check("the partial carries the hint block, endpoint, barangay rule and hidden state",
        ["data-postal-hint", 'data-postal-hint-url="@Url.Action("PostalCode", "Address")"', "data-postal-hint-needs-barangay=",
            '"true" : "false"', "data-postal-hint-state", "data-postal-hint-text", "data-postal-hint-actions"].every(s => partial.includes(s)));

    // The same fill-in on every form: the application (apply and edit) and Edit Profile once a barangay is chosen.
    const forms = { "application form": { needsBarangay: false }, "Edit Profile": { needsBarangay: true, barangay: "Burol I" } };
    for (const [name, options] of Object.entries(forms)) {
        p = page({ answers, ...options });
        await p.choose("City of Dasmariñas");
        check(`${name}: choosing a city fills an empty ZIP code`, p.zipInput.value === "4114" && p.state.value === "true");
        p.type("4115");
        await p.choose("City of Baguio");
        check(`${name}: a typed code survives another city, with the hint offered`, p.zipInput.value === "4115" && same(p.buttons(), ["2600"]));
        await p.choose("Quezon City");
        check(`${name}: no hint falls back to the plain field and keeps the typed code`,
            p.zipInput.value === "4115" && p.text.textContent === "4 digits." && same(p.buttons(), []));
        p = page({ answers, ...options, zip: "4115", city: "City of Dasmariñas" });
        await p.settle();
        check(`${name}: a returned form's typed code is kept`, p.zipInput.value === "4115" && p.state.value.toLowerCase() === "false" && same(p.buttons(), ["4114"]));
    }

    // A help block without an endpoint (a page that did not render the partial fully) asks nothing and changes nothing.
    p = page({ answers, url: null });
    await p.choose("City of Dasmariñas");
    check("no endpoint: no lookup and the field is left alone", p.requests.length === 0 && p.zipInput.value === "");

    console.log(failures === 0 ? "all passed" : `${failures} failed`);
    process.exit(failures === 0 ? 0 : 1);
})();
