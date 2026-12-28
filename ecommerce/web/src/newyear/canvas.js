import { useEffect, useRef } from 'react';
import { isCalm } from '../calm.js';

/** A canvas as large as its box that draws only while it can be seen. begin(helpers) gives back { frame(ctx, seconds), still(ctx) }.
 *  A visitor who asked for less motion gets one still picture. */
export function useCanvas(begin, keys) {
  const canvas = useRef(null);
  useEffect(() => {
    const it = canvas.current;
    const ctx = it.getContext('2d');
    if (!ctx) return undefined;
    const size = { w: 0, h: 0, small: false };
    // The colours are asked for again each time, so they follow the shop when its colours change.
    const colours = () => { const css = getComputedStyle(it); return [1, 2, 3, 4, 5].map(n => css.getPropertyValue(`--ny-${n}`).trim()); };
    const show = begin({ size, colours });
    const calm = isCalm();
    let [run, last, seen] = [0, 0, true];
    const draw = at => {
      run = requestAnimationFrame(draw);
      if (at - last < 14) return; // fast screens don't need more than 60 pictures a second
      show.frame(ctx, Math.min(0.05, (at - last) / 1000));
      last = at;
    };
    const go = on => { cancelAnimationFrame(run); if (on && !calm) { last = performance.now(); run = requestAnimationFrame(draw); } };
    const fit = new ResizeObserver(() => {
      const { clientWidth: w, clientHeight: h } = it;
      if (!w || (w === size.w && h === size.h)) return;
      const sharp = Math.min(window.devicePixelRatio || 1, w < 860 ? 2 : 1.5);
      [it.width, it.height] = [Math.round(w * sharp), Math.round(h * sharp)];
      ctx.setTransform(sharp, 0, 0, sharp, 0, 0);
      Object.assign(size, { w, h, small: w < 860 });
      if (calm) show.still(ctx);
    });
    fit.observe(it);
    const watch = new IntersectionObserver(([e]) => { if (e.isIntersecting !== seen) { seen = e.isIntersecting; go(seen); } });
    watch.observe(it);
    go(true);
    return () => { cancelAnimationFrame(run); fit.disconnect(); watch.disconnect(); };
  }, keys); // eslint-disable-line react-hooks/exhaustive-deps
  return canvas;
}
