const assert = require("node:assert/strict");
const { FOCUS_STEPS, wrapIndex, nextFocusStep, truncateStory, normalizePreviewData } =
    require("../../src/StrayPetsAdoption.Web/wwwroot/js/pet-preview.js");

function run(name, fn) {
    fn();
    console.log("PASS", name);
}

run("wrapIndex wraps forward and backward within bounds", () => {
    assert.equal(wrapIndex(0, 3), 0);
    assert.equal(wrapIndex(3, 3), 0);
    assert.equal(wrapIndex(-1, 3), 2);
    assert.equal(wrapIndex(0, 0), 0);
});

run("nextFocusStep cycles story -> health -> rescuer -> story", () => {
    assert.equal(FOCUS_STEPS.length, 3);
    assert.equal(nextFocusStep("story").key, "health");
    assert.equal(nextFocusStep("health").key, "rescuer");
    assert.equal(nextFocusStep("rescuer").key, "story");
    assert.equal(nextFocusStep("unknown").key, "health");
});

run("truncateStory preserves short text and trims long text cleanly at word boundary", () => {
    assert.equal(truncateStory("Sweet rescued kitten.", 50), "Sweet rescued kitten.");
    const longText = "A friendly orange tabby rescued near the market who loves sunny windowsills and gentle naps.";
    const cut = truncateStory(longText, 40);
    assert.ok(cut.endsWith("…"));
    assert.ok(cut.length <= 41);
});

run("normalizePreviewData filters invalid photos and sets safe defaults", () => {
    assert.equal(normalizePreviewData(null), null);
    const data = normalizePreviewData({
        id: "7",
        name: "Muning",
        photos: [{ url: "/uploads/pets/a.jpg", caption: "Hi" }, { url: "" }, null],
        traits: ["Calm", "Gentle"],
    });
    assert.equal(data.id, 7);
    assert.equal(data.name, "Muning");
    assert.equal(data.photos.length, 1);
    assert.equal(data.photos[0].url, "/uploads/pets/a.jpg");
    assert.deepEqual(data.traits, ["Calm", "Gentle"]);
    assert.equal(data.applyUrl, null);
});

console.log("all passed");
