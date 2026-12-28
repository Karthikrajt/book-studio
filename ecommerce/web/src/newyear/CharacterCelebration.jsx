import { FRIENDS, HEIGHT, WIDTH, places } from './rules.js';

// Whoever waves has an arm of its own, cut out of the same picture. It turns around the elbow.
const ARMS = { grandpa: 'ny-grandpa-arm', little: 'ny-little-arm' };
const percent = n => `${(n * 100).toFixed(2)}%`;

/** The children and grandparents in front of the storybook. Their pictures are the owner's own and are never redrawn. */
export default function CharacterCelebration({ characters, year }) {
  const all = places(characters);
  if (!all.length) return null;
  return (
    <div className="ny-friends" role="img" aria-label={`${all.map(p => FRIENDS[p.id][4]).join(', ')} celebrate the New Year together.`} style={{ aspectRatio: `${WIDTH} / ${HEIGHT}` }}>
      {all.map((p, i) => (
        <span key={p.id} className={`ny-friend ${p.id}`} style={{ left: percent(p.left), width: percent(p.width), height: percent(p.height), '--n': i }}>
          <span className="ny-body">
            {ARMS[p.id] && <img className="ny-arm" src={`./pictures/${ARMS[p.id]}.webp`} alt="" />}
            <img src={`./pictures/${p.picture}.webp`} alt="" />
            {p.id === 'grandma' && <span className="ny-board"><b>{year}</b></span>}
          </span>
        </span>
      ))}
    </div>
  );
}
