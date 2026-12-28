import { Fragment, useState } from 'react';
import { useTimeLeft } from './clock.js';

const NAMES = ['Days', 'Hours', 'Minutes', 'Seconds'];

/** One digit on two flaps. When it changes, the upper flap falls and shows the new digit. */
function Digit({ digit }) {
  const [[now, before], turn] = useState([digit, digit]);
  if (now !== digit) turn([digit, now]);
  const turning = before !== now && before !== ' ';
  return (
    <span className="flap">
      <i>{now}</i><i className="low">{turning ? before : now}</i>
      {turning && <Fragment key={now}><i className="falls">{before}</i><i className="low lands">{now}</i></Fragment>}
    </span>
  );
}
export const FlipCountdownNumber = ({ value }) => [...(value === undefined ? '  ' : String(value).padStart(2, '0'))].map((digit, i, all) => <Digit key={all.length - i} digit={digit} />);

const spoken = left => NAMES.slice(0, 3).map((name, i) => `${left[i]} ${left[i] === 1 ? name.slice(0, -1).toLowerCase() : name.toLowerCase()}`).join(', ');

/** The large clock on the first screen. */
export default function MagicalCountdown({ season }) {
  const left = useTimeLeft(season);
  const last = left && left[0] + left[1] + left[2] === 0 && left[3] <= 10;
  return (
    <div className="ny-clock" role="timer" aria-label={left ? `${spoken(left)} until the New Year` : 'Time until the New Year'} data-last={Boolean(last)}>
      {NAMES.map((name, i) => (
        <Fragment key={name}>
          {i > 0 && <span className="ny-dots" aria-hidden="true"><i /><i /></span>}
          <span className="ny-unit" aria-hidden="true"><span className="ny-cards"><FlipCountdownNumber value={left?.[i]} /></span><small>{name}</small></span>
        </Fragment>
      ))}
    </div>
  );
}

/** The narrow line on the other pages. It leads home and is never in the way. */
export function NewYearLine({ season, phase }) {
  const left = useTimeLeft(phase === 'countdown' ? season : null);
  if (phase === 'celebration') return <a className="ny-line" href="#top"><b>{season.heading}</b><span>{season.text.split('\n')[0]}</span></a>;
  return (
    <a className="ny-line" href="#top" aria-label={season.countdownHeading}>
      <b>{season.year} is coming</b>
      {left && <span aria-hidden="true">{left[0]}d {left.slice(1).map((n, i) => `${String(n).padStart(2, '0')}${'hms'[i]}`).join(' ')}</span>}
    </a>
  );
}
