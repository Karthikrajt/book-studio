// Trying the New Year out without touching what visitors see: the admin portal's preview, and a switch for developers.
import { call } from '../api.js';
import { DEFAULTS, fromAdmin } from './rules.js';

const asked = name => new URLSearchParams(window.location.search).get(name);
/** True on "/?new-year-preview", which the admin portal opens. It then shows the settings the team is looking at. */
export const PREVIEW = () => typeof window !== 'undefined' && asked('new-year-preview') !== null;

/** set(season) for a preview. In the admin's frame the settings come from the form beside it; in a tab of its own the saved ones
 *  come from the server, which gives them only to the team. "npm run dev" also knows /?simulate=last and /?simulate=party. */
export function watchPreview(set) {
  if (import.meta.env.DEV && asked('simulate')) { set(fromAdmin(DEFAULTS, asked('simulate'))); return undefined; }
  if (!PREVIEW()) return undefined;
  if (window.parent === window) {
    call('/admin/new-year').then(s => set(fromAdmin(s, asked('new-year-preview'))), () => set(null));
    return undefined;
  }
  const hear = e => { if (e.origin === window.location.origin && e.source === window.parent && e.data?.newYear) set(fromAdmin(e.data.newYear, e.data.play)); };
  window.addEventListener('message', hear);
  window.parent.postMessage('new-year-ready', window.location.origin);
  return () => window.removeEventListener('message', hear);
}
