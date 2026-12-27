import { Fragment, Suspense, lazy, useEffect, useRef, useState } from 'react';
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
import { KINDS, applyEdits, byId, cleanCart, count, withAmount } from './products.js';
import { POLICIES, START, cleanShop, left } from './rules.js';

// The home page comes first; the other pages load when somebody opens one.
const Pages = lazy(() => import('./pages/Pages.jsx'));

const SAVED = 'dhiruv-cart';
const SHOP = 'dhiruv-demo'; // the demo's orders, requests and owner's changes, until there is a database
const read = (key, clean) => {
  try {
    return clean(JSON.parse(localStorage.getItem(key)));
  } catch {
    return clean(null); // private windows may refuse storage
  }
};
const keep = (key, value) => { try { localStorage.setItem(key, JSON.stringify(value)); } catch { /* it then lasts until the page closes */ } };
const readShop = () => {
  const shop = read(SHOP, cleanShop);
  applyEdits(shop.edits);
  return shop;
};
/** "#/books" is a page; "#why" is a part of the home page. */
const pageNow = () => (window.location.hash.startsWith('#/') ? window.location.hash.slice(2) : '');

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

function Header({ items, cartButton, onCart }) {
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
        <a href="#/books">Books</a>
        <a href="#/gifts">Return gifts</a>
        <a href="#/toys">Add-ons</a>
        <a href="#/about">About us</a>
        <a href="#/help">Help</a>
      </nav>
      <a className="round search-link" href="#/search" aria-label="Search"><Icon name="search" /></a>
      <button className="cart-button" ref={cartButton} onClick={onCart} aria-label={`Cart, ${items === 1 ? '1 item' : `${items} items`}`}>
        <Icon name="cart" /><span>Cart</span>{items > 0 && <b key={items}>{items}</b>}
      </button>
      <button className="round menu" ref={button} aria-label="Menu" aria-expanded={open} aria-controls="menu" onClick={() => setOpen(!open)}><Icon name={open ? 'close' : 'menu'} /></button>
    </header>
  );
}

const Parents = () => (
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
);

const Else = () => (
  <section className="else" id="request">
    <div>
      <h2>Have something else in mind?</h2>
      <p>Tell us what you are looking for, and we look for it. It is only a question, not an order.</p>
      <a className="button" href="#/request/other">Tell us</a>
    </div>
  </section>
);

const Questions = ({ faqs }) => (
  <section className="faq" id="faq">
    <h2>Questions parents ask</h2>
    <div className="questions">
      {faqs.slice(1, 5).map(f => <details key={f.id}><summary>{f.ask}</summary><p>{f.answer}</p></details>)}
    </div>
    <a className="button line" href="#/help">All questions</a>
  </section>
);

export default function App() {
  const [show, setShow] = useState('all');
  const [savedCart, setSavedCart] = useState(null); // null until the saved cart is read
  const cart = savedCart ?? {};
  const [shop, setShop] = useState(START);
  const [page, setPage] = useState('');
  const [sheet, setSheet] = useState(null);
  const [note, setNote] = useState(null);
  const cartButton = useRef(null);
  const stepped = useRef(false);

  useEffect(() => { setShop(readShop()); setSavedCart(read(SAVED, cleanCart)); }, []);
  useEffect(() => {
    if (!savedCart) return;
    keep(SAVED, savedCart);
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

  /** Changes the demo shop. It reads the newest copy first, so two open tabs don't undo each other's work. */
  const change = (how, words) => {
    const next = how(readShop());
    const told = words ? { ...next, log: [[Date.now(), words], ...next.log].slice(0, 200) } : next;
    applyEdits(told.edits);
    keep(SHOP, told);
    setShop(told);
    setSavedCart(now => cleanCart(now));
  };
  /** Goes to another page, also from an open sheet, without leaving the sheet's step behind. */
  const leave = to => {
    setSheet(null);
    if (stepped.current) { stepped.current = false; window.history.replaceState(null, '', to); setPage(pageNow()); } else window.location.hash = to;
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
    let wait;
    const look = () => {
      setPage(pageNow());
      clearTimeout(wait);
      wait = setTimeout(() => { // the parts are drawn after the browser looked for them
        const id = window.location.hash.slice(1).replace('return-gifts', 'gifts');
        if (KINDS[id]) goTo(id);
        else if (id && !id.startsWith('/')) document.getElementById(id)?.scrollIntoView();
      }, 60);
    };
    look();
    window.addEventListener('hashchange', look);
    return () => { clearTimeout(wait); window.removeEventListener('hashchange', look); };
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
    if (left(shop, id) < (cart[id] ?? 0) + n) {
      setNote({ text: `There are only ${left(shop, id)} of ${product.name}.`, at: Date.now() });
      return;
    }
    setSavedCart(withAmount(cart, id, (cart[id] ?? 0) + n));
    setNote({ text: `${n > 1 ? `${n} × ` : ''}${product.name} added.`, at: Date.now() });
    fly(picture, cartButton.current);
  };

  const sections = {
    cards: <Cards go={go} />,
    shelf: <Shelf show={show} setShow={setShow} onLook={id => open({ look: id })} onAdd={add} />,
    book: <Book onAdd={add} onLook={id => open({ look: id })} />,
    gifts: <Gifts go={go} />,
    party: <Party onAdd={add} />,
    why: <Why />,
    request: <Else />,
    faq: <Questions faqs={shop.faqs} />,
    parents: <Parents />,
  };

  return (
    <>
      <a className="skip" href={page ? '#main' : '#shop'} onClick={page ? e => { e.preventDefault(); document.getElementById('main').focus(); } : undefined}>Skip to the products</a>
      <aside className="preview" aria-label="Notice">Demo shop: sample products. Ordering is not open yet.</aside>
      <Header items={count(cart)} cartButton={cartButton} onCart={() => open({ cart: true })} />
      <main id="main" tabIndex={-1}>
        {page ? (
          <Suspense fallback={<p className="loading" role="status">Opening…</p>}>
            <Pages path={page} shop={shop} change={change} cart={cart} setCart={setSavedCart} add={add} leave={leave} />
          </Suspense>
        ) : (
          <>
            <Hero go={go} />
            {shop.sections.filter(id => sections[id] && !shop.hidden.includes(id)).map(id => <Fragment key={id}>{sections[id]}</Fragment>)}
          </>
        )}
      </main>
      <footer>
        <div className="foot-brand">
          <img src="./pictures/logo.webp" alt="Dhi-Ruv’s Adventure" width="192" height="210" loading="lazy" />
          <p>Two little brothers.<br />Endless adventures!</p>
        </div>
        <nav aria-label="Shop, at the end of the page">
          <strong>Shop</strong>
          {Object.entries(KINDS).map(([kind, k]) => <a key={kind} href={`#/${kind}`}>{k.name}</a>)}
          <a href="#party">Party gift finder</a>
          <a href="#/gift-builder">Build a gift pack</a>
          <a href="#/about">About us</a>
        </nav>
        <nav aria-label="Help">
          <strong>Help</strong>
          <a href="#/help">Questions</a>
          <a href="#/track">Follow my order</a>
          <a href="#/request/help">Ask us or complain</a>
          {Object.entries(FACTS).map(([id, f]) => <button className="plain" key={id} onClick={() => open({ fact: id })}>{f.title}</button>)}
        </nav>
        <nav className="foot-policies" aria-label="Policies">
          <strong>Policies (drafts)</strong>
          {Object.entries(POLICIES).filter(([id]) => id !== 'privacy').map(([id, [title]]) => <a key={id} href={`#/policy/${id}`}>{title}</a>)}
          <a href="#/owner">Owner’s pages (demo)</a>
        </nav>
        <p className="rights">© 2026 Dhi-Ruv’s Adventure</p>
      </footer>
      <div className="note" role="status" data-on={Boolean(note)}>
        {note && <><span key={note.at}>{note.text}</span><button className="plain" onClick={() => open({ cart: true })}>View cart</button></>}
      </div>
      <Sheet sheet={sheet} cart={cart} onAmount={(id, n) => setSavedCart(withAmount(cart, id, n))} onAdd={(id, n) => { close(); add(id, n); }} onClose={close} leave={leave} />
    </>
  );
}
