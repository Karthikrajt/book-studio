import { useEffect, useRef, useState } from 'react';
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import { END, SETS, STOPS, frameAt, frameUrl, loadOrder, nearestLoaded } from './walk.js';

gsap.registerPlugin(ScrollTrigger);

const wide = () => window.matchMedia('(min-aspect-ratio: 1/1)');
const wantsStills = () =>
  window.matchMedia('(prefers-reduced-motion: reduce)').matches ||
  window.matchMedia('(prefers-reduced-data: reduce)').matches ||
  navigator.connection?.saveData === true;

/** Follows the walk by itself after "Open the gift". Any touch, wheel or key gives the scroll back. */
function playTo(top, seconds) {
  const place = { y: window.scrollY };
  const stops = ['wheel', 'touchstart', 'keydown', 'pointerdown'];
  const move = gsap.to(place, {
    y: top,
    duration: seconds,
    ease: 'power1.inOut',
    onUpdate: () => window.scrollTo({ top: place.y, behavior: 'instant' }),
    onComplete: () => end(),
  });
  const end = () => {
    move.kill();
    stops.forEach(s => window.removeEventListener(s, end));
  };
  stops.forEach(s => window.addEventListener(s, end, { passive: true }));
}

function Words({ stop, first, onOpen, onShop }) {
  const Title = first ? 'h1' : 'h2';
  return (
    <>
      <div className="words">
        <Title>{stop.title}</Title>
        <p>{stop.text}</p>
      </div>
      <div className="actions">
        {first ? (
          <>
            {onOpen && <button className="button" onClick={onOpen}>Open the gift</button>}
            <a className={onOpen ? 'button quiet' : 'button'} href="#new">Shop now</a>
          </>
        ) : stop.id === 'return-gifts' ? (
          <a className="button" href="#finder">{stop.action}</a>
        ) : stop.id === 'shop' ? (
          <a className="button" href="#new">{stop.action}</a>
        ) : (
          <button className="button" onClick={() => onShop(stop.title)}>{stop.action}</button>
        )}
      </div>
    </>
  );
}

export default function Walk({ onShop }) {
  const [stills, setStills] = useState(wantsStills);
  const [isWide, setIsWide] = useState(() => wide().matches);
  const root = useRef(null);
  const canvas = useRef(null);
  const words = useRef([]);
  const set = isWide ? SETS.wide : SETS.phone;

  useEffect(() => {
    const shape = wide();
    const calm = window.matchMedia('(prefers-reduced-motion: reduce)');
    const turned = () => setIsWide(shape.matches);
    const calmed = () => setStills(wantsStills());
    shape.addEventListener('change', turned);
    calm.addEventListener('change', calmed);
    return () => {
      shape.removeEventListener('change', turned);
      calm.removeEventListener('change', calmed);
    };
  }, []);

  useEffect(() => {
    if (stills) return undefined;
    const pen = canvas.current.getContext('2d');
    if (!pen) {
      setStills(true);
      return undefined;
    }
    let alive = true;
    let failed = 0;
    let shown = -1;
    let time = 0;
    const pictures = new Array(set.count);

    const draw = () => {
      const n = nearestLoaded(pictures, frameAt(set, time));
      if (n < 0 || n === shown) return;
      shown = n;
      pen.drawImage(pictures[n], 0, 0, set.width, set.height);
      canvas.current.dataset.frame = n;
    };
    const speak = () =>
      STOPS.forEach((stop, i) => {
        const on = time >= stop.from && time <= stop.to;
        words.current[i]?.classList.toggle('on', on);
        if (words.current[i]) words.current[i].inert = !on;
      });

    const order = loadOrder(set.count);
    const next = () => {
      const n = order.shift();
      if (n === undefined || !alive) return;
      const picture = new Image();
      picture.onload = () => {
        if (!alive) return;
        pictures[n] = picture;
        shown = -1;
        draw();
        canvas.current.dataset.loaded = Number(canvas.current.dataset.loaded || 0) + 1;
        next();
      };
      picture.onerror = () => {
        failed += 1;
        // The film can't be fetched: show the still pictures instead.
        if (alive && failed >= 4) setStills(true);
        else next();
      };
      picture.src = frameUrl(set, n);
    };
    canvas.current.dataset.loaded = 0;
    const start = () => { for (let i = 0; i < 6; i++) next(); };
    if (document.readyState === 'complete') start();
    else window.addEventListener('load', start, { once: true });

    const follow = { time: 0 };
    const move = gsap.to(follow, {
      time: END,
      ease: 'none',
      scrollTrigger: { trigger: root.current, start: 'top top', end: 'bottom bottom', scrub: 0.35 },
      onUpdate: () => {
        time = follow.time;
        draw();
        speak();
      },
    });
    speak();
    return () => {
      alive = false;
      window.removeEventListener('load', start);
      move.scrollTrigger?.kill();
      move.kill();
    };
  }, [stills, set]);

  if (stills)
    return (
      <div className="stills" data-walk="stills">
        {STOPS.map((stop, i) => (
          <section className="still" id={stop.id} key={stop.id}>
            <img src={frameUrl(set, frameAt(set, stop.at))} alt="" width={set.width} height={set.height} loading={i ? 'lazy' : 'eager'} />
            <Words stop={stop} first={!i} onShop={onShop} />
          </section>
        ))}
      </div>
    );

  const open = () => {
    const box = root.current;
    const length = box.offsetHeight - window.innerHeight;
    playTo(box.offsetTop + (length * STOPS[1].at) / END, 5);
  };

  return (
    <div className="walk" ref={root} data-walk="film">
      {STOPS.map(stop => (
        <div className="mark" id={stop.id} key={stop.id} style={{ '--at': stop.at / END }} />
      ))}
      <div className="stage">
        <img className="poster" src={frameUrl(set, 0)} alt="" width={set.width} height={set.height} fetchPriority="high" />
        <canvas ref={canvas} width={set.width} height={set.height} aria-hidden="true" key={set.folder} />
        {STOPS.map((stop, i) => (
          <section className={i ? 'stop' : 'stop on'} key={stop.id} ref={el => { words.current[i] = el; }}>
            <Words stop={stop} first={!i} onOpen={i ? null : open} onShop={onShop} />
          </section>
        ))}
      </div>
    </div>
  );
}
