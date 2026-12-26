import { useEffect, useRef, useState } from 'react';
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import { wantsStills, wide } from './calm.js';
import { playFilm } from './film.js';
import { END, SETS, STOPS, frameAt, frameUrl, placeAt } from './walk.js';

gsap.registerPlugin(ScrollTrigger);

function Words({ stop, first }) {
  return (
    <>
      <div className="words">
        <h2>{stop.title}</h2>
        <p>{stop.text}</p>
      </div>
      <div className="actions">
        {first
          ? STOPS.slice(1).map(s => <a className={`button door-${s.id}`} key={s.id} href={`#${s.id}`}>{s.title}</a>)
          : <a className="button" href={stop.link}>{stop.action}</a>}
      </div>
    </>
  );
}

export default function Doors() {
  const [stills, setStills] = useState(wantsStills);
  const [isWide, setIsWide] = useState(() => wide().matches);
  const root = useRef(null);
  const canvas = useRef(null);
  const words = useRef([]);
  const veil = useRef(null);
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
    const film = playFilm(canvas.current, set, () => setStills(true));
    if (!film) {
      setStills(true);
      return undefined;
    }
    const speak = time =>
      STOPS.forEach((stop, i) => {
        const on = time >= stop.from && time <= stop.to;
        const part = words.current[i];
        if (!part || part.inert === !on) return;
        part.classList.toggle('on', on);
        part.inert = !on;
      });

    const follow = { time: 0 };
    const move = gsap.to(follow, {
      time: END,
      ease: 'none',
      scrollTrigger: { trigger: root.current, start: 'top top', end: 'bottom bottom', scrub: 0.35 },
      onUpdate: () => {
        const { time } = follow;
        film.show(placeAt(time));
        speak(time);
        // Out of the white at the start, and back into it at the end.
        veil.current.style.opacity = Math.max(0, 1 - time / 7, (time - END + 9) / 8).toFixed(3);
      },
    });
    film.show(0);
    speak(0);
    return () => {
      film.stop();
      move.scrollTrigger?.kill();
      move.kill();
    };
  }, [stills, set]);

  if (stills)
    return (
      <div className="stills" data-walk="stills">
        {STOPS.map((stop, i) => (
          <section className="still" id={stop.id} key={stop.id}>
            <img src={frameUrl(set, frameAt(stop.at))} alt="" width={set.width} height={set.height} loading="lazy" />
            <Words stop={stop} first={!i} />
          </section>
        ))}
      </div>
    );

  return (
    <div className="walk" ref={root} data-walk="film">
      {STOPS.map(stop => (
        <div className="mark" id={stop.id} key={stop.id} style={{ '--at': stop.at / END }} />
      ))}
      <div className="stage">
        <canvas ref={canvas} width={set.width} height={set.height} aria-hidden="true" key={set.folder} />
        <div className="white" ref={veil} style={{ opacity: 1, visibility: 'visible' }} />
        {STOPS.map((stop, i) => (
          <section className={`stop ${stop.id === 'doors' ? 'middle' : ''}`} key={stop.id} ref={el => { words.current[i] = el; }}>
            <Words stop={stop} first={!i} />
          </section>
        ))}
      </div>
    </div>
  );
}
