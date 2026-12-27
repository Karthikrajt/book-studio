import { useEffect, useRef, useState } from 'react';
import Icon from './Icon.jsx';
import { useMatch, useScrollPlace, wantsStill } from './calm.js';

/** The children's film behind the shop window. It rests while it is out of sight, and the visitor can stop it. */
function Film({ shape }) {
  const [still, setStill] = useState(wantsStill);
  const [stopped, setStopped] = useState(false);
  const [ready, setReady] = useState(document.readyState === 'complete');
  const video = useRef(null);

  // The page itself comes first, then the film.
  useEffect(() => {
    if (ready) return undefined;
    const go = () => setReady(true);
    window.addEventListener('load', go, { once: true });
    return () => window.removeEventListener('load', go);
  }, [ready]);

  useEffect(() => {
    if (still || !ready) return undefined;
    const v = video.current;
    const seen = new IntersectionObserver(([e]) => {
      if (e.isIntersecting && !stopped) v.play().catch(error => { if (error.name === 'NotAllowedError') setStopped(true); });
      else v.pause();
    });
    seen.observe(v);
    return () => seen.disconnect();
  }, [still, ready, stopped, shape]);

  const size = shape === 'wide' ? { width: 1280, height: 720 } : { width: 720, height: 1280 };
  return (
    <>
      <img className="film" src={`./film/${shape}.webp`} alt="Four children in a garden with gifts, a ball and a story book" fetchPriority="high" {...size} />
      {!still && ready && (
        <video className="film" key={shape} ref={video} src={`./film/loop-${shape}.mp4`} muted loop playsInline preload="auto" aria-hidden="true" tabIndex={-1} disableRemotePlayback onError={() => setStill(true)} />
      )}
      {!still && (
        <button className="film-button" aria-label={stopped ? 'Play the film' : 'Stop the film'} onClick={() => setStopped(!stopped)}>
          <Icon name={stopped ? 'play' : 'pause'} />
        </button>
      )}
    </>
  );
}

export default function Front({ go }) {
  const root = useRef(null);
  const wide = useMatch('(min-width: 600px)');
  useScrollPlace(root);

  // On a computer the toys on the window sill shift against the film with the mouse.
  const lean = e => {
    if (e.pointerType !== 'mouse') return;
    root.current.style.setProperty('--lean', (e.clientX / window.innerWidth - 0.5).toFixed(3));
  };

  return (
    <section className="front" id="top" ref={root} onPointerMove={lean}>
      <div className="front-words">
        <h1>Books, toys and return gifts for happy little people</h1>
        <p>Little gifts from ₹45, and colouring books you print at home.</p>
        <div className="actions">
          <a className="button" href="#shop" onClick={go('all')}>Explore gifts</a>
          <a className="button line" href="#party">Find return gifts</a>
        </div>
      </div>
      <div className="window">
        <div className="glass" data-film={wide ? 'wide' : 'phone'}><Film shape={wide ? 'wide' : 'phone'} /></div>
        <picture className="awning">
          <source media="(min-width: 600px)" srcSet="./pictures/awning.webp" />
          <img src="./pictures/awning-phone.webp" alt="" />
        </picture>
        <div className="sill" aria-hidden="true">
          <img className="s-rings" src="./pictures/rings.webp" alt="" />
          <img className="s-train" src="./pictures/train.webp" alt="" />
          <img className="s-gift" src="./pictures/gift.webp" alt="" />
        </div>
      </div>
    </section>
  );
}
