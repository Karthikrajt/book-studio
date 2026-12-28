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
    }
};

window.addEventListener("beforeinstallprompt", function (event) {
    event.preventDefault();
    window.bookStudio.installQuestion = event;
});
