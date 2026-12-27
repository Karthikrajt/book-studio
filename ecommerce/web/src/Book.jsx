import Buy from './Buy.jsx';
import Icon from './Icon.jsx';
import { useEffect, useRef } from 'react';
import { Format } from './Shelf.jsx';
import { isCalm } from './calm.js';
import { bigPicture, rupees } from './products.js';
import { left } from './rules.js';

const FRONT = -28;
const BACK = 152;

/** A dot kolam, the pattern drawn on the floor for Pongal. It lies behind the book. */
function Kolam() {
  const turns = n => Array.from({ length: n }, (_, i) => (i * 360) / n);
  return (
    <svg className="kolam" viewBox="-100 -100 200 200" fill="none" strokeWidth="1.6" aria-hidden="true">
      {turns(8).map(a => (
        <g key={a} transform={`rotate(${a})`}>
          <path d="M0 0C-26 -30 -22 -58 0 -70C22 -58 26 -30 0 0" />
          <path d="M0 -70C-15 -80 -11 -95 0 -96C11 -95 15 -80 0 -70" />
          <path d="M-26.8 -64.7C-19 -52 -9 -52 0 -58C9 -52 19 -52 26.8 -64.7" />
          <circle cy="-44" r="2.6" /><circle cy="-84" r="2.2" /><circle cx="14" cy="-72" r="1.8" /><circle cx="-14" cy="-72" r="1.8" />
        </g>
      ))}
    </svg>
  );
}

/** A book made of six flat sides that the browser turns in 3D. It needs no 3D library, and the price is beside it. */
export default function Book({ book, buying, onLook }) {
  const box = useRef(null);
  const angle = useRef(FRONT);
  const drag = useRef(null);

  const turn = (to, slow = true) => {
    angle.current = to;
    box.current.classList.toggle('slow', slow);
    box.current.style.setProperty('--turn', `${to}deg`);
    box.current.dataset.side = Math.cos((to * Math.PI) / 180) >= 0 ? 'front' : 'back';
  };

  // It turns to the visitor once, when it comes into view.
  useEffect(() => {
    if (isCalm()) return undefined;
    turn(-100, false);
    const seen = new IntersectionObserver(([e]) => {
      if (!e.isIntersecting) return;
      seen.disconnect();
      turn(FRONT);
    }, { threshold: 0.5 });
    seen.observe(box.current);
    return () => seen.disconnect();
  }, []);

  const to = side => {
    // The shorter way round from where the book is now.
    const round = Math.round((angle.current - side) / 360);
    turn(side + round * 360);
  };

  return (
    <section className="book" id="book">
      <Kolam />
      <div className="book-stage" onPointerDown={e => { drag.current = { x: e.clientX, from: angle.current }; e.currentTarget.setPointerCapture(e.pointerId); }}
        onPointerMove={e => { if (drag.current) turn(drag.current.from + (e.clientX - drag.current.x) * 0.6, false); }}
        onPointerUp={() => { drag.current = null; }} onPointerCancel={() => { drag.current = null; }}>
        <div className="turning" ref={box} data-side="front">
          <img className="side cover" src={bigPicture(book)} alt={book.sample ? 'Front cover: two brothers at a Pongal picnic by a lake with their family' : `Front cover: ${book.name}`} width="640" height="912" loading="lazy" draggable="false" />
          <div className="side rear" aria-hidden="true">
            <img src="./pictures/logo-emblem.webp" alt="" width="420" height="431" loading="lazy" draggable="false" />
            <span>Dhi-Ruv’s Adventure</span>
          </div>
          <div className="side spine" aria-hidden="true" />
          <div className="side pages" aria-hidden="true" />
          <div className="side top" aria-hidden="true" />
          <div className="side foot" aria-hidden="true" />
        </div>
        <div className="book-shadow" aria-hidden="true" />
      </div>
      <div className="book-words">
        <h2>Pick it up and look around</h2>
        <p>{book.name}. {book.about}{book.pdf && ' You get a PDF file, print it at home and start colouring.'}</p>
        {book.pdf && <ul className="steps">
          <li><Icon name="download" />One PDF file</li>
          <li><Icon name="printer" />Print at home</li>
          <li><Icon name="crayon" />Colour it in</li>
        </ul>}
        <div className="actions">
          <button className="button line" onClick={() => to(FRONT)}>Front</button>
          <button className="button line" onClick={() => to(BACK)}>Back</button>
        </div>
        <div className="book-buy">
          <Format product={book} />
          {book.sample && <span className="sample">Sample</span>}
          <p className="price"><b>{rupees(book.price)}</b></p>
          {left(buying.shop, book.id) === 0 && !buying.cart[book.id] ? <a className="button" href={`#/request/back/${book.id}`}>Tell me when it is back</a> : <Buy product={book} most={left(buying.shop, book.id)} {...buying} small={false} picture={() => box.current.querySelector('.cover')} />}
          <button className="button line" onClick={() => onLook(book.id)}>What you get</button>
        </div>
      </div>
    </section>
  );
}
