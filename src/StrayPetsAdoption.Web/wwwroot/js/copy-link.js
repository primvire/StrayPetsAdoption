// "Copy story link": copies the address in data-copy-link, falling back to a prompt where the clipboard is blocked.
(function () {
    "use strict";
    document.querySelectorAll("[data-copy-link]").forEach(button => button.addEventListener("click", async () => {
        const url = button.dataset.copyLink;
        const status = document.querySelector("[data-copy-status]");
        try {
            await navigator.clipboard.writeText(url);
            if (status) status.textContent = "Link copied.";
        } catch {
            window.prompt("Copy this link:", url);
        }
    }));
})();
