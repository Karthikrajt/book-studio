// The admin portal as an app of its own (specs/047-install-as-apps): opens the browser's own "Install" question.
let question = null;
window.addEventListener('beforeinstallprompt', event => { event.preventDefault(); question = event; });

export const isApp = () => window.matchMedia('(display-mode: standalone)').matches;

/** The sentence to show after the button was pressed. */
export async function install() {
  const asked = question;
  question = null; // It can be asked once; the browser sends a new one when it may be asked again.
  try {
    await asked.prompt();
    return (await asked.userChoice).outcome === 'accepted' ? 'Done. Look for the blue Shop admin icon.' : 'Not installed. You can do it later from your browser’s menu.';
  } catch {
    return 'Open your browser’s menu (⋮) and choose “Add to Home screen” or “Install”. If it says “Open in Shop admin” instead, the app is installed already. On an iPhone, press Share, then “Add to Home Screen”.';
  }
}
