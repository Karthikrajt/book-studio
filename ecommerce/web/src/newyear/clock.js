import { useEffect, useState } from 'react';
import { partsOf, phaseAt } from './rules.js';

const clock = season => Date.now() + season.skew;

/** "off", "countdown" or "celebration", and it changes by itself. first: what the server put on the page, until its settings are here (season undefined). */
export function usePhase(season, first = 'off') {
  const [phase, setPhase] = useState(first);
  useEffect(() => {
    if (season === undefined) return undefined;
    if (!season) { setPhase('off'); return undefined; }
    let wait;
    const look = () => {
      clearTimeout(wait);
      const now = clock(season);
      setPhase(phaseAt(season, now));
      const next = [season.start, season.target, season.end].find(t => t > now);
      if (next) wait = setTimeout(look, Math.min(next - now, 60_000)); // never far ahead: a sleeping phone loses count
    };
    look();
    document.addEventListener('visibilitychange', look);
    return () => { clearTimeout(wait); document.removeEventListener('visibilitychange', look); };
  }, [season]);
  return phase;
}

/** [days, hours, minutes, seconds] that are left, new every second. Always worked out from the clock, never counted down. */
export function useTimeLeft(season) {
  const [left, setLeft] = useState(null);
  useEffect(() => {
    if (!season) return undefined;
    let wait;
    const look = () => {
      clearTimeout(wait);
      const ms = season.target - clock(season);
      setLeft(partsOf(ms));
      if (ms > 0) wait = setTimeout(look, ((ms - 1) % 1000) + 1);
    };
    look();
    document.addEventListener('visibilitychange', look);
    return () => { clearTimeout(wait); document.removeEventListener('visibilitychange', look); };
  }, [season]);
  return left;
}

/** Whether this screen shows the New Year: the owner can leave out phones or computers. */
export function useShownHere(season) {
  const [phone, setPhone] = useState(null);
  useEffect(() => {
    const narrow = window.matchMedia('(max-width: 859px)');
    const look = () => setPhone(narrow.matches);
    look();
    narrow.addEventListener('change', look);
    return () => narrow.removeEventListener('change', look);
  }, []);
  return !season || phone === null || (phone ? season.onPhones : season.onComputers);
}
