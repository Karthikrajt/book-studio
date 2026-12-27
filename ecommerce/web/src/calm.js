import { useEffect, useState } from 'react';

/** True when the visitor asked for less motion: everything then stands still. */
export const isCalm = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/** True when the film should not be fetched: less motion, the data saver, or a slow connection. */
export const wantsStill = () =>
  isCalm() || window.matchMedia('(prefers-reduced-data: reduce)').matches ||
  navigator.connection?.saveData === true || /2g|3g/.test(navigator.connection?.effectiveType ?? '');

export function useMatch(query) {
  const [on, setOn] = useState(() => window.matchMedia(query).matches);
  useEffect(() => {
    const m = window.matchMedia(query);
    const change = () => setOn(m.matches);
    m.addEventListener('change', change);
    return () => m.removeEventListener('change', change);
  }, [query]);
  return on;
}

/** Tells a part how far it is up the screen: 0 when its top comes in from below, 1 when it reaches the top.
 *  The part gets this as --up, and the page works out all movement from it in the stylesheet. */
export function useScrollPlace(ref) {
  useEffect(() => {
    if (isCalm()) return undefined;
    const el = ref.current;
    let asked = 0;
    const measure = () => {
      asked = 0;
      const { top } = el.getBoundingClientRect();
      el.style.setProperty('--up', Math.max(0, Math.min(1.6, 1 - top / window.innerHeight)).toFixed(3));
    };
    const ask = () => { asked ||= requestAnimationFrame(measure); };
    // Only listens while the part is on the screen.
    const seen = new IntersectionObserver(([e]) => {
      window.removeEventListener('scroll', ask);
      if (e.isIntersecting) window.addEventListener('scroll', ask, { passive: true });
      ask();
    });
    seen.observe(el);
    window.addEventListener('resize', ask);
    return () => {
      seen.disconnect();
      cancelAnimationFrame(asked);
      window.removeEventListener('scroll', ask);
      window.removeEventListener('resize', ask);
    };
  }, [ref]);
}
