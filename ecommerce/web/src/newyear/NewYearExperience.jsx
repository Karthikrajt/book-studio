import { useEffect, useRef, useState } from 'react';
import Icon from '../Icon.jsx';
import { isCalm } from '../calm.js';
import MagicalBackground from './MagicalBackground.jsx';
import CharacterCelebration from './CharacterCelebration.jsx';
import MagicalCountdown from './MagicalCountdown.jsx';
import NewYearWelcome from './NewYearWelcome.jsx';
import ConfettiAnimation from './Confetti.jsx';
import { DEFAULTS, FRIENDS } from './rules.js';
import './new-year.css';

const FIRST = { ...DEFAULTS, year: Number(DEFAULTS.target.slice(0, 4)) };

/** Moves the layers a little against each other, with the mouse and with scrolling. */
function useDepth(root, on) {
  useEffect(() => {
    if (!on || isCalm()) return undefined;
    const it = root.current;
    let run = 0;
    let [x, y] = [0, 0];
    const set = () => { run = 0; it.style.setProperty('--px', x.toFixed(3)); it.style.setProperty('--py', y.toFixed(3)); it.style.setProperty('--sy', Math.min(1, window.scrollY / it.offsetHeight).toFixed(3)); };
    const soon = () => { run ||= requestAnimationFrame(set); };
    const move = e => { if (e.pointerType !== 'mouse') return; const r = it.getBoundingClientRect(); [x, y] = [(e.clientX - r.left) / r.width - 0.5, (e.clientY - r.top) / r.height - 0.5]; soon(); };
    it.addEventListener('pointermove', move);
    window.addEventListener('scroll', soon, { passive: true });
    return () => { cancelAnimationFrame(run); it.removeEventListener('pointermove', move); window.removeEventListener('scroll', soon); };
  }, [on]); // eslint-disable-line react-hooks/exhaustive-deps
}

/** The first screen around New Year: a storybook under the night sky, with the clock, and after midnight the party.
 *  phase comes from usePhase. A visitor who is here at midnight sees the numbers go and the party begin; nothing reloads.
 *  only: the shop isn't open yet, so there is no way into it. */
export default function NewYearExperience({ season, phase, only = false }) {
  const root = useRef(null);
  const s = season ?? FIRST;
  const [stage, setStage] = useState(phase);
  const [live, setLive] = useState(false);
  const before = useRef(phase);
  useEffect(() => {
    const was = before.current;
    before.current = phase;
    if (was === 'countdown' && phase === 'celebration' && season && !isCalm()) {
      setStage('leaving');
      const wait = setTimeout(() => { setLive(true); setStage('celebration'); }, 1100);
      return () => clearTimeout(wait);
    }
    setLive(false);
    setStage(phase);
    return undefined;
  }, [phase]); // eslint-disable-line react-hooks/exhaustive-deps
  useDepth(root, s.backgroundMoves);
  const party = stage === 'celebration';
  return (
    <section ref={root} className="new-year" id="top" data-only={only || undefined} data-stage={stage} data-live={live} data-own={!s.matchTheme || undefined} data-sky={s.backgroundMoves ? undefined : 'still'} data-friends={s.charactersMove ? undefined : 'still'}>
      <MagicalBackground fireworks={s.fireworks} party={party} />
      <div className="ny-stage">
        <div className="ny-land" aria-hidden="true">
          <img src="./pictures/ny-land.webp" alt="" width="1400" height="693" fetchPriority="high" />
          <span style={{ maskImage: 'url(./pictures/ny-land.webp)', WebkitMaskImage: 'url(./pictures/ny-land.webp)' }} />
        </div>
        <CharacterCelebration characters={s.characters.filter(id => FRIENDS[id])} year={s.year} />
      </div>
      {s.confetti && party && <ConfettiAnimation />}
      <div className="ny-words">
        {party ? <NewYearWelcome season={s} only={only} /> : (
          <>
            <h1 className="ny-title">{s.countdownHeading}</h1>
            <MagicalCountdown season={season} />
            {s.announcement && <p className="ny-news">{s.announcement}</p>}
            {only ? <p className="ny-opens">Our gift shop opens with the New Year.</p> : <a className="button ny-go" href="#shop">Explore gift shop<Icon name="arrow" /></a>}
          </>
        )}
        <span className="ny-said" role="status">{live ? s.heading : ''}</span>
      </div>
    </section>
  );
}
