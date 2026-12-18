// Verification uploads ([data-id-upload]): as soon as a file is chosen, refuses an empty, oversized or wrongly
// typed file with the same words the server uses (Services/Documents/VerificationDocumentRules.cs), and previews an
// accepted image in the element named by data-id-preview. The preview is a local object URL: nothing is uploaded
// until the form is sent, and the server still checks and re-encodes every file.
(function (root) {
    "use strict";

    const MAX_BYTES = 10 * 1024 * 1024;
    const IMAGE_TYPES = ["image/jpeg", "image/png", "image/webp"];
    const IMAGE_EXTENSIONS = [".jpg", ".jpeg", ".png", ".webp"];

    const capitalized = name => name.charAt(0).toUpperCase() + name.slice(1);

    /** "" when the file may be sent; otherwise the message to show. */
    function checkFile(file, name, allowsPdf) {
        if (!file) return "";
        const label = capitalized(name || "the file");
        if (!file.size || file.size > MAX_BYTES) return `${label} must not be empty or larger than 10 MB.`;

        const fileName = String(file.name || "").toLowerCase();
        const dot = fileName.lastIndexOf(".");
        const extension = dot >= 0 ? fileName.slice(dot) : "";
        const type = String(file.type || "").toLowerCase();
        const isImage = IMAGE_TYPES.includes(type) && IMAGE_EXTENSIONS.includes(extension);
        const isPdf = allowsPdf && type === "application/pdf" && extension === ".pdf";
        if (isImage || isPdf) return "";

        return allowsPdf
            ? `${label} must be a PDF or a valid JPEG, PNG or WebP image.`
            : `${label} must be a valid JPEG, PNG or WebP image.`;
    }

    if (typeof module !== "undefined" && module.exports) {
        module.exports = { checkFile, MAX_BYTES, IMAGE_TYPES, IMAGE_EXTENSIONS };
    }

    if (typeof document === "undefined") return;

    document.querySelectorAll("[data-id-upload]").forEach(input => {
        const message = document.getElementById(input.dataset.idUploadMessage || "");
        const preview = document.getElementById(input.dataset.idPreview || "");
        let objectUrl = null;

        const clearPreview = () => {
            if (objectUrl) root.URL.revokeObjectURL(objectUrl);
            objectUrl = null;
            if (preview) {
                preview.hidden = true;
                preview.removeAttribute("src");
            }
        };

        input.addEventListener("change", () => {
            const file = input.files && input.files[0];
            const error = checkFile(file, input.dataset.idUpload, input.dataset.allowsPdf === "true");
            input.setCustomValidity(error);
            input.classList.toggle("is-invalid", error !== "");
            if (message) message.textContent = error;
            clearPreview();
            if (file && !error && preview && file.type.startsWith("image/")) {
                objectUrl = root.URL.createObjectURL(file);
                preview.src = objectUrl;
                preview.hidden = false;
            }
        });
    });
})(typeof window !== "undefined" ? window : globalThis);
