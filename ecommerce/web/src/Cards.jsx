import Icon from './Icon.jsx';
import { KINDS, from, rupees } from './products.js';

/** The three ways into the shop. Each card opens the products with only its own kind. */
export default function Cards({ go }) {
  return (
    <nav className="cards" id="doors" aria-label="Kinds of gifts">
      <ul>
        {Object.entries(KINDS).map(([kind, k]) => (
          <li key={kind}>
            <a className={`card ${kind}`} href={`#${kind}`} onClick={go(kind)}>
              <span className="card-picture"><img src={`./pictures/card-${kind}.webp`} alt="" width="1080" height="560" /></span>
              <span className="card-words">
                <Icon name={k.icon} />
                <strong>{k.name}</strong>
                <span>{k.text} <b>From {rupees(from(kind))}.</b></span>
                <i aria-hidden="true"><Icon name="next" /></i>
              </span>
            </a>
          </li>
        ))}
      </ul>
    </nav>
  );
}
