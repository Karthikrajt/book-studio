import { useEffect, useRef, useState } from 'react';
import Icon from './Icon.jsx';

const WIDE = '(min-width: 960px)';

/** The shop's blue doors. They are two flat pictures that the browser swings on their hinges once, as soon as the pictures are here.
 *  The stylesheet lets them stand open where the visitor asked for less movement. */
function Doorway() {
  const root = useRef(null);
  const [ready, setReady] = useState(false);
  const [doors, setDoors] = useState(true);
  useEffect(() => {
    let gone = false;
    const open = () => { if (!gone) setReady(true); };
    const wait = setTimeout(open, 3000); // never leaves the shop shut on a slow connection
    Promise.all([...root.current.querySelectorAll('img')].map(i => i.decode().catch(() => { if (i.closest('.leaf')) setDoors(false); }))).then(open);
    return () => { gone = true; clearTimeout(wait); };
  }, []);
  const leaf = side => (
    <span className={`leaf ${side}`}>
      <picture>
        <source media={WIDE} srcSet="./pictures/door-wide.webp" />
        <img src="./pictures/door-tall.webp" alt="" />
      </picture>
    </span>
  );
  return (
    <div className="scene" ref={root} data-ready={ready}>
      <picture>
        <source media={WIDE} type="image/avif" srcSet="./pictures/scene-wide.avif" width="1630" height="965" />
        <source media={WIDE} srcSet="./pictures/scene-wide.webp" width="1630" height="965" />
        <source type="image/avif" srcSet="./pictures/scene-tall.avif" />
        <img className="wall" src="./pictures/scene-tall.webp" alt="Blue doors open into a warm little shop with books and toys. Flowers, plants and gift boxes stand outside." width="941" height="1560" fetchPriority="high" />
      </picture>
      <img className="sign" src="./pictures/logo-emblem.webp" alt="" width="420" height="431" />
      <i className="glow lantern" /><i className="glow star" /><i className="glow star two" />
      <div className="children" role="img" aria-label="Four happy children at the open doors: Dishu with a gift, Ruva with a book, a girl with a big parcel and a boy untying a ribbon.">
        <img src="./pictures/brothers.webp" alt="" width="540" height="760" />
        <img src="./pictures/friend-girl.webp" alt="" width="295" height="620" />
        <img src="./pictures/friend-boy.webp" alt="" width="466" height="560" />
      </div>
      {doors && <div className="doorway" aria-hidden="true">{leaf('left')}{leaf('right')}</div>}
      <img className="little" src="./pictures/friend-little.webp" alt="A little boy sits in front of the door with his teddy and waves." width="354" height="520" />
    </div>
  );
}

/** The first screen: what the shop is, and the way in. The words never wait for the doors. */
export default function Hero({ go }) {
  return (
    <section className="hero" id="top">
      <Doorway />
      <div className="hero-words">
        <h1>Little gifts. <span>Big adventures.</span></h1>
        <p>Books, toys and return gifts for happy children.</p>
        <a className="button" href="#shop" onClick={go('all')}>Explore gifts<Icon name="arrow" /></a>
        <a className="hero-more" href="#book">Discover our books</a>
      </div>
    </section>
  );
}
