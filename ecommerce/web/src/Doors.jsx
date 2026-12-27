import { useRef } from 'react';
import { useScrollPlace } from './calm.js';
import { KINDS, from, rupees } from './products.js';

/** Three doors that swing open as the visitor scrolls to them. Each leads to its own kind of gift. */
export default function Doors({ go }) {
  const root = useRef(null);
  useScrollPlace(root);
  return (
    <section className="doors" id="doors" ref={root}>
      <h2>Pick a door</h2>
      <ul>
        {Object.entries(KINDS).map(([kind, k], i) => (
          <li key={kind}>
            <a className={`door ${kind}`} href={`#${kind}`} onClick={go(kind)} style={{ '--n': i }}>
              <span className="arch" aria-hidden="true">
                <img src={`./pictures/room-${kind}.webp`} alt="" width="600" height="860" loading="lazy" />
                <img className="leaf" src={`./pictures/leaf-${kind}.webp`} alt="" width="600" height="860" loading="lazy" />
              </span>
              <span className="door-words">
                <strong>{k.name}</strong>
                <span>{k.text} <b>From {rupees(from(kind))}.</b></span>
                <span className="button">{k.action}</span>
              </span>
            </a>
          </li>
        ))}
      </ul>
    </section>
  );
}
