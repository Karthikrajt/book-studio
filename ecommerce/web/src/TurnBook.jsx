import { Component, Suspense, lazy, useEffect, useRef, useState } from 'react';

const Book3D = lazy(() => import('./Book3D.jsx'));
const COVER = './pictures/kaanum-pongal.webp';
const LOGO = './pictures/logo.webp';

const hasWebGL = () => {
  try {
    return Boolean(document.createElement('canvas').getContext('webgl2'));
  } catch {
    return false;
  }
};

const picture = src =>
  new Promise((done, fail) => {
    const i = new Image();
    i.crossOrigin = 'anonymous'; // 3D may only use pictures that are allowed to be read
    i.onload = () => done(i);
    i.onerror = fail;
    i.src = src;
  });

class Safe extends Component {
  state = { broken: false };
  static getDerivedStateFromError() { return { broken: true }; }
  render() { return this.state.broken ? this.props.instead : this.props.children; }
}

export default function TurnBook() {
  const box = useRef(null);
  const target = useRef({ x: 0.06, y: -0.42 });
  const drag = useRef(null);
  const [pictures, setPictures] = useState(null);
  const [flat, setFlat] = useState(false);

  // The 3D code is fetched only when the visitor gets near this part.
  useEffect(() => {
    const seen = new IntersectionObserver(entries => {
      if (!entries.some(e => e.isIntersecting)) return;
      seen.disconnect();
      if (!hasWebGL()) setFlat(true);
      else Promise.all([picture(COVER), picture(LOGO), document.fonts.ready]).then(setPictures, () => setFlat(true));
    }, { rootMargin: '600px' });
    seen.observe(box.current);
    return () => seen.disconnect();
  }, []);

  const turn = (x, y) => {
    target.current.x = Math.max(-0.5, Math.min(0.5, x));
    target.current.y = y;
    target.current.wake?.();
  };
  const down = e => {
    drag.current = { px: e.clientX, py: e.clientY, x: target.current.x, y: target.current.y };
    e.currentTarget.setPointerCapture(e.pointerId);
  };
  const move = e => {
    const d = drag.current;
    if (d) turn(d.x + (e.clientY - d.py) * 0.004, d.y + (e.clientX - d.px) * 0.011);
  };
  const up = () => { drag.current = null; };
  const still = <img className="flat-book" src={COVER} alt="Kaanum Pongal colouring book, front cover" width="772" height="1100" loading="lazy" />;

  return (
    <section className="book" id="turn">
      <div className="book-words">
        <h2>Turn the book around</h2>
        <p>Drag it with your finger to see both sides. Every book comes as a PDF, so you can print it at home the same evening.</p>
        {!flat && (
          <div className="actions">
            <button className="button quiet" onClick={() => turn(0.06, -0.42)}>Front</button>
            <button className="button quiet" onClick={() => turn(0.06, Math.PI - 0.42)}>Back</button>
          </div>
        )}
      </div>
      <div className="book-stage" ref={box} data-book={flat ? 'flat' : pictures ? '3d' : 'waiting'} onPointerDown={down} onPointerMove={move} onPointerUp={up} onPointerCancel={up}>
        {flat || !pictures ? still : (
          <Safe instead={still}>
            <Suspense fallback={still}>
              <Book3D target={target} front={pictures[0]} logo={pictures[1]} onLost={() => setFlat(true)} />
            </Suspense>
          </Safe>
        )}
      </div>
    </section>
  );
}
