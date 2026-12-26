import { useEffect, useRef, useState } from 'react';
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import Walk from './Walk.jsx';
import TurnBook from './TurnBook.jsx';
import SplitText from './reactbits/SplitText.jsx';
import TiltedCard from './reactbits/TiltedCard.jsx';
import { BUDGETS, CHILDREN, buttonText, totalText } from './finder.js';

const LINKS = [['Books', '#books'], ['Toys', '#toys'], ['Return gifts', '#return-gifts'], ['For parents', '#parents']];
const PRODUCTS = [
  { name: 'Silk potli gift bags', price: '₹60 a child', picture: './pictures/potli.webp' },
  { name: 'Kaanum Pongal colouring book', price: 'PDF, ₹79', picture: './pictures/book.webp' },
  { name: 'Brown teddy', price: '₹199', picture: './pictures/teddy.webp' },
];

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
  const [solid, setSolid] = useState(false);
  const button = useRef(null);
  useEffect(() => {
    const walk = document.querySelector('[data-walk]');
    const look = () => setSolid(walk.getBoundingClientRect().bottom < window.innerHeight * 0.6);
    look();
    window.addEventListener('scroll', look, { passive: true });
    return () => window.removeEventListener('scroll', look);
  }, []);
  return (
    <header className={solid || open ? 'solid' : ''} onKeyDown={e => { if (e.key === 'Escape' && open) { setOpen(false); button.current.focus(); } }}>
      <a className="logo" href="#top" aria-label="Home"><img src="./pictures/logo.webp" alt="" width="192" height="210" /></a>
      <nav id="menu" className={open ? 'open' : ''} aria-label="Shop">
        {LINKS.map(([name, to]) => <a key={to} href={to} onClick={() => setOpen(false)}>{name}</a>)}
      </nav>
      <button className="plain" onClick={onCart}>Cart</button>
      <button className="plain menu" ref={button} aria-expanded={open} aria-controls="menu" onClick={() => setOpen(!open)}>{open ? 'Close' : 'Menu'}</button>
    </header>
  );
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
  const [children, setChildren] = useState(CHILDREN[1]);
  const [budget, setBudget] = useState(BUDGETS[1]);
  return (
    <section className="finder" id="finder">
      <div>
        <SplitText tag="h2" text="Return gifts for the whole party" splitType="words" delay={60} duration={0.7} textAlign="left" />
        <p>Choose the number of children and what you want to spend on each.</p>
      </div>
      <form onSubmit={e => { e.preventDefault(); onShop(`${children.label} return gifts, ${budget.label} each`); }}>
        <Choice legend="Children" name="children" options={CHILDREN} value={children} onChange={setChildren} />
        <Choice legend="Budget for each child" name="budget" options={BUDGETS} value={budget} onChange={setBudget} />
        <p className="total" role="status">{totalText(children, budget)}</p>
        <button className="button light" type="submit">{buttonText(children)}</button>
      </form>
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
  return (
    <>
      <a className="skip" href="#new">Skip to the products</a>
      <Header onCart={() => setItem('Your cart is empty.')} />
      <main>
        <Walk onShop={setItem} />
        <TurnBook />
        <Finder onShop={setItem} />
        <section className="new" id="new">
          <SplitText tag="h2" text="New in the shop" splitType="words" delay={60} duration={0.7} textAlign="left" />
          <p>Sample products and prices, to show the layout.</p>
          <ul>
            {PRODUCTS.map(p => (
              <li key={p.name}>
                <TiltedCard containerHeight="auto" imageWidth="100%" imageHeight="auto" radius={6} rotateAmplitude={7} scaleOnHover={1.02} showTooltip={false} gyroscope={false} intro={false} imageSrc={p.picture} altText={p.name} />
                <h3>{p.name}</h3>
                <p>{p.price}</p>
                <button className="button line" aria-label={`Add to cart: ${p.name}`} onClick={() => setItem(p.name)}>Add to cart</button>
              </li>
            ))}
          </ul>
        </section>
        <section className="parents" id="parents">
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
