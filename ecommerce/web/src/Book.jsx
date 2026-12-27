import { useEffect, useRef } from 'react';
import { Format } from './Shelf.jsx';
import { isCalm } from './calm.js';
import { byId, rupees } from './products.js';

const FRONT = -28;
const BACK = 152;

/** A book made of six flat sides that the browser turns in 3D. It needs no 3D library, and the price is beside it. */
export default function Book({ onAdd, onLook }) {
  const book = byId('book');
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
      <div className="book-stage" onPointerDown={e => { drag.current = { x: e.clientX, from: angle.current }; e.currentTarget.setPointerCapture(e.pointerId); }}
        onPointerMove={e => { if (drag.current) turn(drag.current.from + (e.clientX - drag.current.x) * 0.6, false); }}
        onPointerUp={() => { drag.current = null; }} onPointerCancel={() => { drag.current = null; }}>
        <div className="turning" ref={box} data-side="front">
          <img className="side cover" src="./pictures/kaanum-pongal.webp" alt="Front cover: two brothers at a Pongal picnic by a lake with their family" width="640" height="912" loading="lazy" draggable="false" />
          <div className="side rear" aria-hidden="true">
            <img src="./pictures/logo.webp" alt="" width="192" height="210" loading="lazy" draggable="false" />
            <span>Sample back cover</span>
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
        <p>{book.name}. {book.about} You get a PDF file, print it at home and start colouring.</p>
        <div className="actions">
          <button className="button line" onClick={() => to(FRONT)}>Front</button>
          <button className="button line" onClick={() => to(BACK)}>Back</button>
        </div>
        <div className="book-buy">
          <Format product={book} />
          <span className="sample">Sample</span>
          <p className="price"><b>{rupees(book.price)}</b></p>
          <button className="button" aria-label={`Add to cart: ${book.name}`} onClick={() => onAdd(book.id, 1, box.current.querySelector('.cover'))}>Add to cart</button>
          <button className="button line" onClick={() => onLook(book.id)}>What you get</button>
        </div>
      </div>
    </section>
  );
}
