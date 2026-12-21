// Set up event handlers
const reconnectModal = document.getElementById("components-reconnect-modal");
reconnectModal.addEventListener("components-reconnect-state-changed", handleReconnectStateChanged);

const retryButton = document.getElementById("components-reconnect-button");
retryButton.addEventListener("click", retry);

const resumeButton = document.getElementById("components-resume-button");
resumeButton.addEventListener("click", resume);

document.getElementById("components-reload-button").addEventListener("click", () => location.reload());

const attemptLabel = document.getElementById("rc-attempt");
const secondsLabel = document.getElementById("components-seconds-to-next-attempt");
let attempt = 1;
let closeTimer = 0;

// Setiap hitung mundur baru dari Blazor = satu percobaan baru: naikkan penghitung dan selaraskan garis progres.
new MutationObserver(() => {
    const seconds = parseInt(secondsLabel.textContent, 10);
    if (!Number.isNaN(seconds) && seconds > 0) {
        if (seconds > (lastSeconds ?? 0)) {
            attempt++;
            attemptLabel.textContent = attempt;
        }
        lastSeconds = seconds;
        reconnectModal.style.setProperty("--rc-dur", `${seconds}s`);
        const meter = reconnectModal.querySelector(".rc-meter span");
        meter.style.animation = "none";
        void meter.offsetWidth;
        meter.style.animation = "";
    }
}).observe(secondsLabel, { childList: true, characterData: true, subtree: true });
let lastSeconds = 0;

function showModal() {
    clearTimeout(closeTimer);
    reconnectModal.classList.remove("rc-ok");
    if (!reconnectModal.open) {
        attempt = 1;
        lastSeconds = 0;
        attemptLabel.textContent = attempt;
        reconnectModal.showModal();
    }
}

// Tampilkan "Kembali online" sebentar sebelum menutup.
function closeModal() {
    if (!reconnectModal.open) {
        return;
    }

    reconnectModal.classList.add("rc-ok");
    clearTimeout(closeTimer);
    closeTimer = setTimeout(() => {
        reconnectModal.close();
        reconnectModal.classList.remove("rc-ok");
    }, 1600);
}

function handleReconnectStateChanged(event) {
    if (event.detail.state === "show") {
        showModal();
    } else if (event.detail.state === "hide") {
        closeModal();
    } else if (event.detail.state === "failed") {
        document.addEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
    } else if (event.detail.state === "rejected") {
        location.reload();
    }
}

async function retry() {
    document.removeEventListener("visibilitychange", retryWhenDocumentBecomesVisible);

    try {
        // Reconnect will asynchronously return:
        // - true to mean success
        // - false to mean we reached the server, but it rejected the connection (e.g., unknown circuit ID)
        // - exception to mean we didn't reach the server (this can be sync or async)
        const successful = await Blazor.reconnect();
        if (!successful) {
            // We have been able to reach the server, but the circuit is no longer available.
            // We'll reload the page so the user can continue using the app as quickly as possible.
            const resumeSuccessful = await Blazor.resumeCircuit();
            if (!resumeSuccessful) {
                location.reload();
            } else {
                closeModal();
            }
        }
    } catch (err) {
        // We got an exception, server is currently unavailable
        document.addEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
    }
}

async function resume() {
    try {
        const successful = await Blazor.resumeCircuit();
        if (!successful) {
            location.reload();
        }
    } catch {
        reconnectModal.classList.replace("components-reconnect-paused", "components-reconnect-resume-failed");
    }
}

async function retryWhenDocumentBecomesVisible() {
    if (document.visibilityState === "visible") {
        await retry();
    }
}
