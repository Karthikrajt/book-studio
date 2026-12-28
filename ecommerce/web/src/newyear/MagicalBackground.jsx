import FireworksAnimation from './Fireworks.jsx';

// Fixed places, so the page that the server sends and the page in the browser are the same.
const at = (n, step) => (n * step) % 1;
const STARS = Array.from({ length: 26 }, (_, i) => ({ left: `${(at(i + 1, 0.618) * 98 + 1).toFixed(1)}%`, top: `${(at(i + 1, 0.377) * 62 + 2).toFixed(1)}%`, '--size': `${8 + ((i * 7) % 13)}px`, '--late': `${(-at(i, 0.71) * 5).toFixed(2)}s` }));
const MOTES = Array.from({ length: 16 }, (_, i) => ({ left: `${(at(i + 1, 0.618) * 96 + 2).toFixed(1)}%`, '--size': `${4 + (i % 4) * 2}px`, '--late': `${(-at(i, 0.83) * 11).toFixed(2)}s`, '--drift': `${((i % 5) - 2) * 16}px` }));

/** The night around the storybook: sky, moon, stars, clouds, fireworks and floating lights. */
export default function MagicalBackground({ fireworks, party }) {
  return (
    <div className="ny-sky" aria-hidden="true">
      <div className="ny-stars">{STARS.map((style, i) => <i key={i} style={style} />)}</div>
      <div className="ny-moon"><img src="./pictures/ny-moon.webp" alt="" width="380" height="380" /></div>
      {fireworks && <FireworksAnimation key={String(party)} party={party} />}
      {[1, 2, 3, 4].map(n => <img key={n} className={`ny-cloud c${n}`} src="./pictures/ny-cloud.webp" alt="" width="420" height="178" />)}
      <div className="ny-motes">{MOTES.map((style, i) => <i key={i} style={style} />)}</div>
    </div>
  );
}
