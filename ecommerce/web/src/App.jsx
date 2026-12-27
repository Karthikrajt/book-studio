import { useEffect, useRef, useState } from 'react';
import Hero from './Hero.jsx';
import Cards from './Cards.jsx';
import Shelf from './Shelf.jsx';
import Book from './Book.jsx';
import Gifts from './Gifts.jsx';
import Party from './Party.jsx';
import Why from './Why.jsx';
import Sheet from './Sheet.jsx';
import Icon from './Icon.jsx';
import { FACTS } from './facts.jsx';
import { isCalm } from './calm.js';
import { KINDS, byId, cleanCart, count, withAmount } from './products.js';

const SAVED = 'dhiruv-cart';
const readCart = () => {
  try {
    return cleanCart(JSON.parse(localStorage.getItem(SAVED)));
  } catch {
    return {}; // private windows may refuse storage
  }
};

/** The picture of a product flies into the cart, so the visitor sees where it went. */
function fly(from, to) {
  if (!from || !to || isCalm()) return;
  const [a, b] = [from.getBoundingClientRect(), to.getBoundingClientRect()];
  const copy = from.cloneNode();
  copy.className = 'flying';
  copy.alt = '';
  copy.style.cssText = `left:${a.left}px;top:${a.top}px;width:${a.width}px;height:${a.height}px`;
  document.body.append(copy);
  const [x, y] = [b.left + b.width / 2 - a.left - a.width / 2, b.top + b.height / 2 - a.top - a.height / 2];
  copy.animate([
    { transform: 'none' },
    { transform: `translate(${x * 0.35}px, ${y * 0.35 - 70}px) scale(.7) rotate(-8deg)`, offset: 0.4 },
    { transform: `translate(${x}px, ${y}px) scale(.08) rotate(14deg)`, opacity: 0.6 },
  ], { duration: 650, easing: 'cubic-bezier(.4,0,.5,1)' }).finished.finally(() => copy.remove());
}

function Header({ items, cartButton, onCart, go }) {
  const [open, setOpen] = useState(false);
  const button = useRef(null);
  const top = useRef(null);
  // A tap anywhere else closes the phone menu.
  useEffect(() => {
    if (!open) return undefined;
    const away = e => { if (!top.current.contains(e.target)) setOpen(false); };
    document.addEventListener('pointerdown', away);
    return () => document.removeEventListener('pointerdown', away);
  }, [open]);
  return (
    <header ref={top} onKeyDown={e => { if (e.key === 'Escape' && open) { setOpen(false); button.current.focus(); } }}>
      <a className="brand" href="#top">
        <img src="./pictures/logo.webp" alt="" width="192" height="210" />
        <span>Dhi-Ruv’s <br />Adventure</span>
      </a>
      <nav id="menu" className={open ? 'open' : ''} aria-label="Shop" onClick={() => setOpen(false)}>
        {Object.entries(KINDS).map(([kind, k]) => <a key={kind} href={`#${kind}`} onClick={go(kind)}>{k.name}</a>)}
        <a href="#why">Why us</a>
        <a href="#parents">For parents</a>
      </nav>
      <button className="cart-button" ref={cartButton} onClick={onCart} aria-label={`Cart, ${items === 1 ? '1 item' : `${items} items`}`}>
        <Icon name="cart" /><span>Cart</span>{items > 0 && <b key={items}>{items}</b>}
      </button>
      <button className="round menu" ref={button} aria-label="Menu" aria-expanded={open} aria-controls="menu" onClick={() => setOpen(!open)}><Icon name={open ? 'close' : 'menu'} /></button>
    </header>
  );
}

export default function App() {
  const [show, setShow] = useState('all');
  const [savedCart, setSavedCart] = useState(null); // null until the saved cart is read
  const cart = savedCart ?? {};
  const [sheet, setSheet] = useState(null);
  const [note, setNote] = useState(null);
  const cartButton = useRef(null);
  const stepped = useRef(false);

  useEffect(() => { setSavedCart(readCart()); }, []);
  useEffect(() => {
    if (!savedCart) return;
    try { localStorage.setItem(SAVED, JSON.stringify(savedCart)); } catch { /* the cart then lasts until the page closes */ }
  }, [savedCart]);

  // The back button of a phone closes an open sheet instead of leaving the shop.
  useEffect(() => {
    const back = () => { stepped.current = false; setSheet(null); };
    window.addEventListener('popstate', back);
    return () => window.removeEventListener('popstate', back);
  }, []);
  const open = next => {
    setNote(null);
    if (!sheet) {
      try { window.history.pushState({ sheet: true }, ''); stepped.current = true; } catch { /* some frames refuse it */ }
    }
    setSheet(next);
  };
  const close = () => {
    setSheet(null);
    if (stepped.current) { stepped.current = false; window.history.back(); }
  };

  // Links such as #toys show only the toys on the shelf.
  const goTo = kind => {
    setShow(kind);
    requestAnimationFrame(() => {
      document.getElementById('shop').scrollIntoView();
      document.getElementById('shop-title').focus({ preventScroll: true });
    });
  };
  const go = kind => e => {
    e.preventDefault();
    goTo(kind);
  };
  useEffect(() => {
    const read = () => {
      const id = window.location.hash.slice(1).replace('return-gifts', 'gifts');
      if (KINDS[id]) goTo(id);
      else if (id) document.getElementById(id)?.scrollIntoView();
    };
    const wait = setTimeout(read, 60); // the parts are drawn after the browser looked for them
    window.addEventListener('hashchange', read);
    return () => { clearTimeout(wait); window.removeEventListener('hashchange', read); };
  }, []);

  useEffect(() => {
    if (!note) return undefined;
    const wait = setTimeout(() => setNote(null), 6000);
    return () => clearTimeout(wait);
  }, [note]);

  const add = (id, n, picture) => {
    const product = byId(id);
    if (product.pdf && cart[id]) {
      setNote({ text: `${product.name} is already in your cart.`, at: Date.now() });
      return;
    }
    setSavedCart(withAmount(cart, id, (cart[id] ?? 0) + n));
    setNote({ text: `${n > 1 ? `${n} × ` : ''}${product.name} added.`, at: Date.now() });
    fly(picture, cartButton.current);
  };

  return (
    <>
      <a className="skip" href="#shop">Skip to the products</a>
      <aside className="preview" aria-label="Notice">Preview: sample products. Ordering is not open yet.</aside>
      <Header items={count(cart)} cartButton={cartButton} onCart={() => open({ cart: true })} go={go} />
      <main>
        <Hero go={go} />
        <Cards go={go} />
        <Shelf show={show} setShow={setShow} onLook={id => open({ look: id })} onAdd={add} />
        <Book onAdd={add} onLook={id => open({ look: id })} />
        <Gifts go={go} />
        <Party onAdd={add} />
        <Why />
        <section className="parents" id="parents">
          <h2>Good to know before you buy</h2>
          <dl>
            {Object.entries(FACTS).map(([id, f]) => (
              <div key={id}>
                <dt><Icon name={f.icon} />{f.title}</dt>
                <dd>{f.short}</dd>
              </div>
            ))}
          </dl>
        </section>
      </main>
      <footer>
        <div className="foot-brand">
          <img src="./pictures/logo.webp" alt="Dhi-Ruv’s Adventure" width="192" height="210" loading="lazy" />
          <p>Two little brothers.<br />Endless adventures!</p>
        </div>
        <nav aria-label="Shop, at the end of the page">
          <strong>Shop</strong>
          {Object.entries(KINDS).map(([kind, k]) => <a key={kind} href={`#${kind}`} onClick={go(kind)}>{k.name}</a>)}
          <a href="#party">Party gift finder</a>
        </nav>
        <nav aria-label="Help">
          <strong>Help</strong>
          {Object.entries(FACTS).map(([id, f]) => <button className="plain" key={id} onClick={() => open({ fact: id })}>{f.title}</button>)}
        </nav>
        <p className="rights">© 2026 Dhi-Ruv’s Adventure</p>
      </footer>
      <div className="note" role="status" data-on={Boolean(note)}>
        {note && <><span key={note.at}>{note.text}</span><button className="plain" onClick={() => open({ cart: true })}>View cart</button></>}
      </div>
      <Sheet sheet={sheet} cart={cart} onAmount={(id, n) => setSavedCart(withAmount(cart, id, n))} onAdd={(id, n) => { close(); add(id, n); }} onClose={close} />
    </>
  );
}
