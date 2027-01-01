import Icon from './Icon.jsx';
import { KINDS, from, rupees } from './products.js';

/** The three ways into the shop. Each card opens the page of its own kind. */
export default function Cards() {
  return (
    <nav className="cards" id="doors" aria-label="Kinds of gifts">
      <ul>
        {Object.entries(KINDS).map(([kind, k]) => (
          <li key={kind}>
            <a className={`card ${kind}`} href={`#/${kind}`}>
              <span className="card-picture"><img src={`./pictures/card-${kind}.webp`} alt="" width="1080" height="560" /></span>
              <span className="card-words">
                <Icon name={k.icon} />
                <strong>{k.name}</strong>
                <span><i>{k.text}</i>{Number.isFinite(from(kind)) && <> <b>From {rupees(from(kind))}.</b></>}</span>
                <em>{k.see}<Icon name="next" /></em>
              </span>
            </a>
          </li>
        ))}
      </ul>
    </nav>
  );
}
