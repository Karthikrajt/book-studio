// Small helpers for Book Studio pages.
window.bookStudio = {
    // Copies text for the KDP upload pack. Returns true when it worked.
    copy: async function (text) {
        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            const area = document.createElement("textarea");
            area.value = text;
            document.body.appendChild(area);
            area.select();
            const ok = document.execCommand("copy");
            area.remove();
            return ok;
        }
    },

    // How wide and high something is on the screen now.
    size: element => [element.clientWidth, element.clientHeight],

    // Opens the browser's own "Install" question. Says "app" (this is the installed app), "yes", "no" (the owner closed the
    // question) or "menu" (the browser can't ask from a button, so the owner uses its menu).
    install: async function () {
        if (window.matchMedia("(display-mode: standalone)").matches) {
            return "app";
        }
        const question = window.bookStudio.installQuestion;
        if (!question) {
            return "menu";
        }
        window.bookStudio.installQuestion = null; // It can be asked once; the browser sends a new one when it may be asked again.
        try {
            await question.prompt();
            return (await question.userChoice).outcome === "accepted" ? "yes" : "no";
        } catch {
            return "menu";
        }
    },

    // Notifications on this device. The browser keeps the subscription; the server only knows its address and keys.
    push: {
        // state: "yes" (can be used), "blocked" (the owner said no in the browser) or "no" (this browser can't).
        look: async function () {
            if (!("serviceWorker" in navigator && "PushManager" in window && "Notification" in window)) {
                return { state: "no" };
            }
            const worker = await navigator.serviceWorker.getRegistration(document.baseURI);
            const now = await worker?.pushManager.getSubscription();
            return { state: Notification.permission === "denied" ? "blocked" : "yes", endpoint: now?.endpoint };
        },

        on: async function (key) {
            if (await Notification.requestPermission() !== "granted") {
                return { state: Notification.permission === "denied" ? "blocked" : "yes" };
            }
            try {
                await navigator.serviceWorker.register("push.js");
                const worker = await navigator.serviceWorker.ready;
                await (await worker.pushManager.getSubscription())?.unsubscribe(); // It may belong to an older key of the server.
                const made = (await worker.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: key })).toJSON();
                return { state: "yes", endpoint: made.endpoint, publicKey: made.keys.p256dh, authSecret: made.keys.auth };
            } catch {
                return { state: "failed" };
            }
        },

        off: async function () {
            const worker = await navigator.serviceWorker.getRegistration(document.baseURI);
            await (await worker?.pushManager.getSubscription())?.unsubscribe();
        }
    }
};

window.addEventListener("beforeinstallprompt", function (event) {
    event.preventDefault();
    window.bookStudio.installQuestion = event;
});
