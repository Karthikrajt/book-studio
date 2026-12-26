import { useEffect, useRef, useState } from 'react';
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import Opening from './Opening.jsx';
import Doors from './Doors.jsx';
import Card from './Card.jsx';
import TurnBook from './TurnBook.jsx';
import SplitText from './reactbits/SplitText.jsx';
import { wantsStills } from './calm.js';
import { AGES, BUDGETS, CHILDREN, PRODUCTS, matches, rupees, sum } from './products.js';

const LINKS = [['Books', '#books'], ['Toys', '#toys'], ['Return gifts', '#return-gifts'], ['For parents', '#parents']];

function useSoftWheel() {
  // Lenis softens a mouse wheel on computers. Phones keep their own scrolling.
  useEffect(() => {
    if (!window.matchMedia('(hover: hover) and (pointer: fine) and (prefers-reduced-motion: no-preference)').matches) return undefined;
    let lenis;
    let gone = false;
    const tick = t => lenis.raf(t * 1000);
    import('lenis').then(({ default: Lenis }) => {
      if (gone) return;
      lenis = new Lenis({ anchors: true });
      lenis.on('scroll', ScrollTrigger.update);
      gsap.ticker.add(tick);
    });
    return () => {
      gone = true;
      gsap.ticker.remove(tick);
      lenis?.destroy();
    };
  }, []);
}

function Header({ onCart }) {
  const [open, setOpen] = useState(false);
  const button = useRef(null);
  return (
    <header onKeyDown={e => { if (e.key === 'Escape' && open) { setOpen(false); button.current.focus(); } }}>
      <a className="logo" href="#top" aria-label="Home"><img src="./pictures/logo.webp" alt="" width="192" height="210" /></a>
      <nav id="menu" className={open ? 'open' : ''} aria-label="Shop">
        {LINKS.map(([name, to]) => <a key={to} href={to} onClick={() => setOpen(false)}>{name}</a>)}
      </nav>
      <button className="plain" onClick={onCart}>Cart</button>
      <button className="plain menu" ref={button} aria-expanded={open} aria-controls="menu" onClick={() => setOpen(!open)}>{open ? 'Close' : 'Menu'}</button>
    </header>
  );
}

/** A cut-out thing that floats beside the text and drifts with the scroll. Only for looks. */
function Floating({ id, className, by }) {
  const box = useRef(null);
  useEffect(() => {
    if (wantsStills()) return undefined;
    const drift = gsap.fromTo(box.current, { y: by }, { y: -by, ease: 'none', scrollTrigger: { trigger: box.current.parentElement, start: 'top bottom', end: 'bottom top', scrub: 0.5 } });
    return () => { drift.scrollTrigger?.kill(); drift.kill(); };
  }, [by]);
  return <div className={`floating ${className}`} ref={box} aria-hidden="true"><img src={`./pictures/${id}.webp`} alt="" width="640" height="640" loading="lazy" /></div>;
}

function Choice({ legend, name, options, value, onChange }) {
  return (
    <fieldset>
      <legend>{legend}</legend>
      <div className="choice">
        {options.map(o => (
          <label key={o.id}>
            <input type="radio" name={name} value={o.id} checked={value.id === o.id} onChange={() => onChange(o)} />
            <span>{o.label}</span>
          </label>
        ))}
      </div>
    </fieldset>
  );
}

function Finder({ onShop }) {
  const [age, setAge] = useState(AGES[1]);
  const [children, setChildren] = useState(CHILDREN[1]);
  const [budget, setBudget] = useState(BUDGETS[1]);
  const found = matches(age, budget);
  return (
    <section className="finder" id="finder">
      <Floating id="gift" className="f-gift" by={90} />
      <Floating id="mini-potli" className="f-potli" by={-70} />
      <div className="finder-ask">
        <SplitText tag="h2" text="Return gifts for the whole party" splitType="words" delay={60} duration={0.7} textAlign="left" />
        <p>Tell us about the party. The gifts that fit show up at once.</p>
        <form onSubmit={e => e.preventDefault()}>
          <Choice legend="Age of the children" name="age" options={AGES} value={age} onChange={setAge} />
          <Choice legend="Number of children" name="children" options={CHILDREN} value={children} onChange={setChildren} />
          <Choice legend="Budget for each child" name="budget" options={BUDGETS} value={budget} onChange={setBudget} />
        </form>
      </div>
      <div className="finder-found">
        <p className="total" role="status">{found.length === 1 ? '1 gift fits' : `${found.length} gifts fit`} {children.count} children</p>
        <ul>
          {found.map(p => (
            <li key={`${p.id}-${age.id}-${budget.id}`}>
              <span className="mini" style={{ background: p.tile }}><img src={`./pictures/${p.id}.webp`} alt="" width="640" height="640" loading="lazy" /></span>
              <div>
                <h3>{p.name}</h3>
                <p>{sum(p, children)}</p>
              </div>
              <button className="button small" aria-label={`Choose ${p.name}`} onClick={() => onShop(`${children.count} × ${p.name}`)}>Choose</button>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}

function ComingSoon({ item, onClose }) {
  const box = useRef(null);
  useEffect(() => {
    if (item && !box.current.open) box.current.showModal();
  }, [item]);
  return (
    <dialog ref={box} onClose={onClose} aria-labelledby="soon">
      <h2 id="soon">Coming soon</h2>
      <p>{item}</p>
      <p>The shop is not open yet. This page shows how it will look.</p>
      <form method="dialog"><button className="button">Close</button></form>
    </dialog>
  );
}

export default function App() {
  const [item, setItem] = useState(null);
  useSoftWheel();
  // A link such as /#toys: the parts are drawn after the browser looked for them, so go there once all is measured.
  useEffect(() => {
    const go = () => document.getElementById(window.location.hash.slice(1))?.scrollIntoView({ behavior: 'instant' });
    if (!window.location.hash) return undefined;
    const wait = setTimeout(go, 60);
    window.addEventListener('load', go, { once: true });
    return () => { clearTimeout(wait); window.removeEventListener('load', go); };
  }, []);
  return (
    <>
      <a className="skip" href="#new">Skip to the products</a>
      <Header onCart={() => setItem('Your cart is empty.')} />
      <main>
        <Opening />
        <Doors />
        <section className="new" id="new">
          <SplitText tag="h2" text="New in the shop" splitType="words" delay={60} duration={0.7} textAlign="left" />
          <p>Sample products and prices, to show the layout.</p>
          <ul>
            {PRODUCTS.map(p => (
              <li key={p.id}>
                <Card product={p} />
                <h3>{p.name}</h3>
                <p><b>{rupees(p.price)}</b> {p.unit}</p>
                <button className="button line" aria-label={`Add to cart: ${p.name}`} onClick={() => setItem(p.name)}>Add to cart</button>
              </li>
            ))}
          </ul>
        </section>
        <TurnBook />
        <Finder onShop={setItem} />
        <section className="parents" id="parents">
          <Floating id="teddy" className="f-teddy" by={50} />
          <h2>For parents</h2>
          <dl>
            <div><dt>Pay your way</dt><dd>UPI, cards and net banking.</dd></div>
            <div><dt>PDF books at once</dt><dd>Download after paying. Print for your family as often as you like.</dd></div>
            <div><dt>Private for children</dt><dd>No ads, no tracking and no accounts for children.</dd></div>
          </dl>
        </section>
      </main>
      <footer>
        <img src="./pictures/logo.webp" alt="Dhi-Ruv's Adventure" width="192" height="210" loading="lazy" />
        <ul>
          {['Delivery', 'Returns and refunds', 'Privacy', 'Contact'].map(n => (
            <li key={n}><button className="plain" onClick={() => setItem(n)}>{n}</button></li>
          ))}
        </ul>
      </footer>
      <ComingSoon item={item} onClose={() => setItem(null)} />
    </>
  );
}
