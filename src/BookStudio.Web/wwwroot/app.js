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

    // Records a voice, or takes a sound file the owner chose. "take" hands over what was heard last.
    sound: {
        // "on", "no" (the owner said no to the microphone) or "none" (this browser can't record).
        start: async function () {
            if (!navigator.mediaDevices || !window.MediaRecorder) {
                return "none";
            }
            let line;
            try {
                line = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, channelCount: 1 } });
            } catch {
                return "no";
            }
            const type = ["audio/webm;codecs=opus", "audio/mp4"].find(t => MediaRecorder.isTypeSupported(t));
            const recorder = new MediaRecorder(line, { mimeType: type, audioBitsPerSecond: 64000 });
            const parts = [];
            recorder.ondataavailable = e => parts.push(e.data);
            recorder.start();
            this.now = { recorder, parts, line };
            return "on";
        },

        // Ends the recording. Returns its length in milliseconds.
        stop: async function () {
            const { recorder, parts, line } = this.now;
            await new Promise(done => { recorder.onstop = done; recorder.stop(); });
            line.getTracks().forEach(t => t.stop());
            this.now = null;
            return await this.keep(new Blob(parts, { type: recorder.mimeType }));
        },

        // The file in this input. Returns its length, or 0 when it isn't a sound or there is none.
        file: async function (input) {
            return input.files.length ? await this.keep(input.files[0]) : 0;
        },

        keep: async function (blob) {
            this.blob = blob;
            const ears = new AudioContext();
            try {
                return Math.round((await ears.decodeAudioData(await blob.arrayBuffer())).duration * 1000);
            } catch {
                return 0;
            } finally {
                ears.close();
            }
        },

        take: function () {
            return this.blob;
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
