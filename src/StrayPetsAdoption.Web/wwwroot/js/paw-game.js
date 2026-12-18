(() => {
    const PET_CARDS = [
        { id: "aspin", name: "Bantay", breed: "Aspin", emoji: "🐕" },
        { id: "puspin", name: "Muning", breed: "Puspin", emoji: "🐈" },
        { id: "orange", name: "Kahel", breed: "Orange Cat", emoji: "🐱" },
        { id: "puppy", name: "Tala", breed: "Puppy", emoji: "🐶" },
        { id: "tuxedo", name: "Maxwell", breed: "Tuxedo Cat", emoji: "🐈‍⬛" },
        { id: "poodle", name: "Choco", breed: "Terrier Mix", emoji: "🐩" },
        { id: "siamese", name: "Luna", breed: "Siamese Mix", emoji: "😺" },
        { id: "hound", name: "Kiko", breed: "Rescued Dog", emoji: "🦮" }
    ];

    const DIFFICULTIES = {
        cozy: { pairs: 6, label: "3x4 Cozy" },
        challenge: { pairs: 8, label: "4x4 Challenge" }
    };

    const STORAGE_KEY_PREFIX = "furever.pawmatch.best.";

    let currentMode = "cozy";
    let deck = [];
    let flippedCards = [];
    let matchedPairs = 0;
    let totalPairs = 6;
    let moves = 0;
    let seconds = 0;
    let timerId = null;
    let isLocked = false;

    function shuffle(items) {
        const copy = items.slice();
        for (let i = copy.length - 1; i > 0; i--) {
            const j = Math.floor(Math.random() * (i + 1));
            [copy[i], copy[j]] = [copy[j], copy[i]];
        }
        return copy;
    }

    function formatTime(totalSeconds) {
        const mins = Math.floor(totalSeconds / 60);
        const secs = totalSeconds % 60;
        return `${String(mins).padStart(2, "0")}:${String(secs).padStart(2, "0")}`;
    }

    function getBestMoves(mode) {
        try {
            const raw = window.localStorage.getItem(STORAGE_KEY_PREFIX + mode);
            const parsed = raw ? Number.parseInt(raw, 10) : NaN;
            return Number.isFinite(parsed) && parsed > 0 ? parsed : null;
        } catch {
            return null;
        }
    }

    function saveBestMoves(mode, scoreMoves) {
        try {
            const prev = getBestMoves(mode);
            if (prev === null || scoreMoves < prev) {
                window.localStorage.setItem(STORAGE_KEY_PREFIX + mode, String(scoreMoves));
                return true;
            }
        } catch {
            // Ignore storage restrictions.
        }
        return false;
    }

    function initGame() {
        const board = document.getElementById("paw-board");
        const movesEl = document.getElementById("paw-moves");
        const matchesEl = document.getElementById("paw-matches");
        const timeEl = document.getElementById("paw-time");
        const bestEl = document.getElementById("paw-best");
        const winBanner = document.getElementById("paw-win-banner");
        const winSummary = document.getElementById("paw-win-summary");
        const restartBtn = document.getElementById("paw-restart");
        const diffButtons = Array.from(document.querySelectorAll("[data-paw-mode]"));

        if (!board || !movesEl || !matchesEl || !timeEl || !bestEl || !winBanner) {
            return;
        }

        function stopTimer() {
            if (timerId !== null) {
                window.clearInterval(timerId);
                timerId = null;
            }
        }

        function startTimerIfNeeded() {
            if (timerId !== null) {
                return;
            }
            timerId = window.setInterval(() => {
                seconds += 1;
                timeEl.textContent = formatTime(seconds);
            }, 1000);
        }

        function updateHud() {
            movesEl.textContent = String(moves);
            matchesEl.textContent = `${matchedPairs}/${totalPairs}`;
            timeEl.textContent = formatTime(seconds);
            const best = getBestMoves(currentMode);
            bestEl.textContent = best === null ? "—" : `${best} moves`;
        }

        function renderBoard() {
            stopTimer();
            const config = DIFFICULTIES[currentMode] || DIFFICULTIES.cozy;
            totalPairs = config.pairs;
            const selected = PET_CARDS.slice(0, totalPairs);
            deck = shuffle([...selected, ...selected]);
            flippedCards = [];
            matchedPairs = 0;
            moves = 0;
            seconds = 0;
            isLocked = false;

            winBanner.hidden = true;
            board.classList.toggle("is-hard", currentMode === "challenge");
            board.innerHTML = "";
            updateHud();

            deck.forEach((pet, index) => {
                const btn = document.createElement("button");
                btn.type = "button";
                btn.className = "paw-card";
                btn.dataset.petId = pet.id;
                btn.dataset.index = String(index);
                btn.setAttribute("aria-label", `Hidden pet card ${index + 1}`);
                btn.setAttribute("aria-pressed", "false");

                btn.innerHTML = `
                    <span class="paw-card-inner">
                        <span class="paw-card-face paw-card-back" aria-hidden="true">
                            <span class="paw-card-back-mark">🐾</span>
                            <span class="paw-card-back-sub">FurEver</span>
                        </span>
                        <span class="paw-card-face paw-card-front">
                            <span class="paw-card-emoji" aria-hidden="true">${pet.emoji}</span>
                            <span class="paw-card-name">${pet.name}</span>
                            <span class="paw-card-breed">${pet.breed}</span>
                        </span>
                    </span>
                `;

                btn.addEventListener("click", () => handleCardClick(btn, pet));
                board.appendChild(btn);
            });
        }

        function handleCardClick(cardEl, pet) {
            if (isLocked || cardEl.classList.contains("is-flipped") || cardEl.classList.contains("is-matched")) {
                return;
            }

            startTimerIfNeeded();
            cardEl.classList.add("is-flipped");
            cardEl.setAttribute("aria-pressed", "true");
            cardEl.setAttribute("aria-label", `${pet.name}, ${pet.breed}`);
            flippedCards.push({ el: cardEl, pet });

            if (flippedCards.length < 2) {
                return;
            }

            moves += 1;
            const [first, second] = flippedCards;
            if (first.pet.id === second.pet.id) {
                first.el.classList.add("is-matched");
                second.el.classList.add("is-matched");
                first.el.disabled = true;
                second.el.disabled = true;
                flippedCards = [];
                matchedPairs += 1;
                updateHud();

                if (matchedPairs === totalPairs) {
                    stopTimer();
                    const isNewBest = saveBestMoves(currentMode, moves);
                    updateHud();
                    if (winSummary) {
                        winSummary.textContent = `You matched all ${totalPairs} rescue pairs in ${moves} moves (${formatTime(seconds)})${isNewBest ? " — New personal best!" : "!"}`;
                    }
                    winBanner.hidden = false;
                }
                return;
            }

            updateHud();
            isLocked = true;
            window.setTimeout(() => {
                first.el.classList.add("is-mismatch");
                second.el.classList.add("is-mismatch");
            }, 180);

            window.setTimeout(() => {
                first.el.classList.remove("is-flipped", "is-mismatch");
                second.el.classList.remove("is-flipped", "is-mismatch");
                first.el.setAttribute("aria-pressed", "false");
                second.el.setAttribute("aria-pressed", "false");
                first.el.setAttribute("aria-label", `Hidden pet card ${Number(first.el.dataset.index) + 1}`);
                second.el.setAttribute("aria-label", `Hidden pet card ${Number(second.el.dataset.index) + 1}`);
                flippedCards = [];
                isLocked = false;
            }, 780);
        }

        diffButtons.forEach((btn) => {
            btn.addEventListener("click", () => {
                const mode = btn.dataset.pawMode;
                if (!mode || mode === currentMode) {
                    return;
                }
                currentMode = mode;
                diffButtons.forEach((b) => {
                    const active = b.dataset.pawMode === currentMode;
                    b.classList.toggle("is-active", active);
                    b.setAttribute("aria-pressed", active ? "true" : "false");
                });
                renderBoard();
            });
        });

        if (restartBtn) {
            restartBtn.addEventListener("click", renderBoard);
        }

        renderBoard();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initGame);
    } else {
        initGame();
    }
})();
