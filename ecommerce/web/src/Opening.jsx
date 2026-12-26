import { useEffect, useRef, useState } from 'react';
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import { wantsStills, wide } from './calm.js';

gsap.registerPlugin(ScrollTrigger);

// Loose clouds in front of the film: where each one starts (from the middle, in % of the stage), its width,
// and how near it is. Near clouds rush past faster.
const CLOUDS = [
  { x: -70, y: 48, size: 50, near: 1.7, pic: 2 },
  { x: 76, y: 44, size: 46, near: 1.5, pic: 1 },
  { x: -74, y: -34, size: 42, near: 1.3, pic: 3 },
  { x: 78, y: -36, size: 46, near: 1.4, pic: 2 },
  { x: -30, y: 80, size: 62, near: 2.2, pic: 1 },
  { x: 34, y: 84, size: 66, near: 2.4, pic: 2 },
  { x: -6, y: -78, size: 60, near: 2, pic: 3 },
];

export default function Opening() {
  const [still, setStill] = useState(wantsStills);
  const [shape, setShape] = useState(() => (wide().matches ? 'wide' : 'phone'));
  const root = useRef(null);
  const first = useRef(null);
  const loop = useRef(null);

  useEffect(() => {
    const query = wide();
    const turned = () => setShape(query.matches ? 'wide' : 'phone');
    query.addEventListener('change', turned);
    return () => query.removeEventListener('change', turned);
  }, []);

  // The film: once out of the clouds, then a loop that never ends. It rests while it is out of sight.
  useEffect(() => {
    if (still) return undefined;
    const [a, b] = [first.current, loop.current];
    let now = a;
    let inSight = true;
    const play = () => { if (inSight) now.play().catch(e => { if (e.name === 'NotAllowedError') setStill(true); }); };
    const swap = () => {
      now = b;
      b.addEventListener('playing', () => { a.style.visibility = 'hidden'; }, { once: true });
      play();
    };
    const fail = () => setStill(true);
    a.addEventListener('ended', swap);
    a.addEventListener('error', fail);
    const sight = new IntersectionObserver(([e]) => {
      inSight = e.isIntersecting;
      if (inSight) play();
      else now.pause();
    });
    sight.observe(root.current.querySelector('.stage'));
    return () => {
      sight.disconnect();
      a.removeEventListener('ended', swap);
      a.removeEventListener('error', fail);
    };
  }, [still, shape]);

  // Scrolling flies into the picture, and the clouds close around the visitor.
  useEffect(() => {
    if (still) return undefined;
    const all = gsap.context(() => {
      const fly = gsap.timeline({ defaults: { ease: 'none' }, scrollTrigger: { trigger: root.current, start: 'top top', end: 'bottom bottom', scrub: 0.3, invalidateOnRefresh: true } });
      fly.to('.film', { scale: 1.45, ease: 'power1.in', duration: 1 }, 0);
      fly.to('.opening-words', { y: -70, autoAlpha: 0, duration: 0.22 }, 0.04);
      gsap.utils.toArray('.puff').forEach((puff, i) => {
        const { x, y, near } = CLOUDS[i];
        const stage = root.current.querySelector('.stage');
        const out = shape === 'phone' ? 1.45 : 1;
        const across = part => () => (x * out * part * stage.clientWidth) / 100;
        const down = part => () => (y * part * stage.clientHeight) / 100;
        fly.fromTo(puff, { xPercent: -50, yPercent: -50, x: across(1), y: down(1), scale: 1 },
          { x: across(0.25), y: down(0.25), scale: 1 + near * 2.2, ease: 'power2.in', duration: 0.9 }, 0);
      });
      fly.to('.white', { autoAlpha: 1, duration: 0.3 }, 0.62);
    }, root);
    return () => all.revert();
  }, [still, shape]);

  const film = { muted: true, playsInline: true, preload: 'auto', 'aria-hidden': true, tabIndex: -1, disableRemotePlayback: true };
  return (
    <section className={still ? 'opening still-opening' : 'opening'} id="top" ref={root} data-opening={still ? 'still' : 'film'}>
      <div className="stage">
        <div className="film" key={`${shape}${still}`}>
          {still ? (
            <img src={`./film/${shape}.webp`} alt="Four children in a garden, opening gifts and reading a book" width={shape === 'wide' ? 1280 : 720} height={shape === 'wide' ? 720 : 1280} />
          ) : (
            <>
              <video ref={loop} src={`./film/loop-${shape}.mp4`} loop {...film} />
              <video ref={first} src={`./film/intro-${shape}.mp4`} {...film} />
            </>
          )}
        </div>
        {!still && CLOUDS.map((c, i) => <img className="puff" key={i} src={`./pictures/cloud-${c.pic}.webp`} alt="" style={{ width: `${c.size}cqmax`, transform: `translate(-50%, -50%) translate(${c.x * (shape === 'phone' ? 1.45 : 1)}cqw, ${c.y}cqh)` }} />)}
        <div className="opening-words">
          <h1>Gifts children love to open</h1>
          <p>Books, toys and return gifts, delivered across India.</p>
          <a className="button big" href="#doors">Open the doors</a>
        </div>
        {!still && <div className="white" />}
      </div>
    </section>
  );
}
