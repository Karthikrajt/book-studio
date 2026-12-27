import { useEffect, useRef } from 'react';
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import { wantsStills } from './calm.js';

gsap.registerPlugin(ScrollTrigger);

/** A tile with a cut-out product that stands in front of it. It leans with the mouse, or with the scroll on a phone. */
export default function Card({ product, lazy = true }) {
  const box = useRef(null);
  useEffect(() => {
    if (wantsStills()) return undefined;
    const el = box.current;
    const plate = el.querySelector('.plate');
    const thing = el.querySelector('.thing');
    if (window.matchMedia('(hover: hover) and (pointer: fine)').matches) {
      const go = { duration: 0.5, ease: 'power3.out' };
      const [rx, ry, tx, ty] = [gsap.quickTo(plate, 'rotationX', go), gsap.quickTo(plate, 'rotationY', go), gsap.quickTo(thing, 'x', go), gsap.quickTo(thing, 'y', go)];
      const move = e => {
        const r = el.getBoundingClientRect();
        const x = (e.clientX - r.left) / r.width - 0.5;
        const y = (e.clientY - r.top) / r.height - 0.5;
        rx(y * -18); ry(x * 22); tx(x * 26); ty(y * 18);
      };
      const rest = () => { rx(0); ry(0); tx(0); ty(0); };
      el.addEventListener('pointermove', move);
      el.addEventListener('pointerleave', rest);
      return () => {
        el.removeEventListener('pointermove', move);
        el.removeEventListener('pointerleave', rest);
      };
    }
    const lean = gsap.timeline({ defaults: { ease: 'none' }, scrollTrigger: { trigger: el, start: 'top bottom', end: 'bottom top', scrub: 0.4 } })
      .fromTo(plate, { rotationX: 24 }, { rotationX: -16 }, 0)
      .fromTo(thing, { yPercent: 9 }, { yPercent: -9 }, 0);
    return () => { lean.scrollTrigger?.kill(); lean.kill(); };
  }, []);
  return (
    <div className="card" ref={box}>
      <div className="plate" style={{ background: product.tile }}>
        <img className="thing" src={`./pictures/${product.id}.webp`} alt={product.name} width="640" height="640" loading={lazy ? 'lazy' : 'eager'} />
      </div>
    </div>
  );
}
