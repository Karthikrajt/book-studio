import { Fragment, Suspense, lazy, useEffect, useRef, useState } from 'react';
import Hero from './Hero.jsx';
import Cards from './Cards.jsx';
import Shelf from './Shelf.jsx';
import Book from './Book.jsx';
import Party from './Party.jsx';
import Sheet from './Sheet.jsx';
import Icon from './Icon.jsx';
import { FACTS } from './facts.jsx';
import { isCalm } from './calm.js';
import { KINDS, byId, bySlug, cleanCart, count, isLive, mainBook, setCatalogue, withAmount } from './products.js';
import { POLICIES, START, chatLink, left, shopFrom } from './rules.js';
import { call, catalogue, drop, put } from './api.js';
import NewYearExperience from './newyear/NewYearExperience.jsx';
import { NewYearLine } from './newyear/MagicalCountdown.jsx';
import { usePhase, useShownHere } from './newyear/clock.js';
import { fromServer } from './newyear/rules.js';
import { PREVIEW, watchPreview } from './newyear/preview.js';

// The home page comes first; the other pages load when somebody opens one.
const Pages = lazy(() => import('./pages/Pages.jsx'));

const SAVED = 'dhiruv-cart';
const WISHES = 'dhiruv-wishes';
const read = (key, clean) => {
  try {
    return clean(JSON.parse(localStorage.getItem(key)));
  } catch {
    return clean(null); // private windows may refuse storage
  }
};
const keep = (key, value) => { try { localStorage.setItem(key, JSON.stringify(value)); } catch { /* it then lasts until the page closes */ } };
// Links to parts of the first home page. Whoever kept one still gets to the right place.
const MOVED = { books: '#/books', toys: '#/toys', gifts: '#/gifts', 'return-gifts': '#/gifts', parents: '#faq', why: '#top' };
/** "#/books" is a page; "#party" is a part of the home page. */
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

function Header({ items, cartButton, onCart, me }) {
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
        <img src="./pictures/logo-wide.webp" alt="Dhi-Ruv’s Adventure" width="560" height="218" />
      </a>
      <nav id="menu" className={open ? 'open' : ''} aria-label="Shop" onClick={() => setOpen(false)}>
        <a href="#top">Home</a>
        <a href="#/books">Books</a>
        <a href="#/gifts">Return gifts</a>
        <a href="#/toys">Add-ons</a>
        <a href="#/about">About us</a>
        <a href="#/help">Help</a>
        <a href="#/account">{me ? 'My account' : 'Sign in'}</a>
      </nav>
      <a className="round search-link" href="#/search" aria-label="Search"><Icon name="search" /></a>
      <button className="cart-button" ref={cartButton} onClick={onCart} aria-label={`Cart, ${items === 1 ? '1 item' : `${items} items`}`}>
        <Icon name="cart" /><span>Cart</span>{' '}{items > 0 && <b key={items}>{items}</b>}
      </button>
      <button className="round menu" ref={button} aria-label="Menu" aria-expanded={open} aria-controls="menu" onClick={() => setOpen(!open)}><Icon name={open ? 'close' : 'menu'} /></button>
    </header>
  );
}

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
      {faqs.slice(0, 4).map(f => <details key={f.id}><summary>{f.ask}</summary><p>{f.answer}</p></details>)}
    </div>
    <a className="button line" href="#/help">All questions</a>
  </section>
);

/** Pages where the New Year keeps quiet: somebody is paying or signing in. */
const BUSY = ['checkout', 'order', 'login', 'reset', 'verify'];

/** live: the shop has real products (the server then sends the page that was built for them), so no sample is ever shown.
 *  newYear: "countdown" or "celebration" when the server sent the page with the New Year on it (prerender.js).
 *  soon: the shop opens with the New Year, and until then this visitor sees only the countdown. */
export default function App({ live = false, soon = false, newYear }) {
  const [savedCart, setSavedCart] = useState(null); // null until the saved cart is read
  const cart = savedCart ?? {};
  const [shop, setShop] = useState(START);
  const [ready, setReady] = useState(!live && !soon); // the real products are here
  const [waiting, setWaiting] = useState(soon); // the server keeps the shop closed for this visitor
  const [failed, setFailed] = useState(false);
  const [me, setMe] = useState(undefined); // undefined: not asked yet; null: a guest
  const [wishes, setWishes] = useState([]);
  const [page, setPage] = useState('');
  const [sheet, setSheet] = useState(null);
  const [note, setNote] = useState(null);
  const cartButton = useRef(null);
  const stepped = useRef(false);
  const [season, setSeason] = useState(newYear ? undefined : null); // undefined: there is one, its settings are on their way; null: none
  const phase = usePhase(season, newYear);
  const only = waiting || Boolean(season?.onlyCountdown && phase === 'countdown' && PREVIEW()); // the preview shows what visitors will see
  const festive = (useShownHere(season) && phase !== 'off') || only;

  const load = async () => {
    setFailed(false);
    const [saved, liked] = [read(SAVED, c => c), read(WISHES, w => (Array.isArray(w) ? w.filter(id => typeof id === 'string') : []))];
    try {
      const s = await call('/shop');
      if (s.onlyCountdown) { setSeason(fromServer(s.newYear)); setWaiting(true); return; }
      for (const c of s.categories) if (KINDS[c.slug]) { KINDS[c.slug].name = c.name; if (c.description) KINDS[c.slug].text = c.description; }
      if (s.hasProducts) setCatalogue(await catalogue());
      setShop(shopFrom(s));
      if (!PREVIEW()) setSeason(fromServer(s.newYear) ?? null);
      setReady(true);
      setWaiting(false);
    } catch {
      if (waiting) { setTimeout(load, 5000 + Math.random() * 5000); return; }
      if (live) { setFailed(true); return; } // without a server the page stays what it is: samples to look at
    }
    // What somebody chose while the server was answering stays.
    setSavedCart(now => cleanCart({ ...cleanCart(saved), ...now }));
    setWishes(now => [...new Set([...liked, ...now])]);
    call('/auth/me').then(signedIn, () => setMe(null));
  };
  useEffect(() => { load(); }, []);
  useEffect(() => watchPreview(setSeason), []);
  // It is New Year: the shop opens by itself. Not everybody asks the server in the same second.
  useEffect(() => {
    if (!waiting || !season || phase === 'countdown') return undefined;
    const wait = setTimeout(load, 1500 + Math.random() * 3500);
    return () => clearTimeout(wait);
  }, [waiting, season, phase]); // eslint-disable-line react-hooks/exhaustive-deps

  /** After signing in, the cart and wishes of this device and of the account become one. */
  const signedIn = async user => {
    setMe(user);
    if (!user) return;
    try {
      const [items, liked] = await Promise.all([call('/account/cart'), call('/account/wishlist')]);
      setSavedCart(now => {
        const both = { ...now };
        for (const i of items) if (byId(i.variantId)) both[i.variantId] = Math.max(both[i.variantId] ?? 0, i.quantity);
        return cleanCart(both);
      });
      setWishes(now => {
        for (const id of now) if (!liked.includes(id)) put(`/account/wishlist/${id}`).catch(() => {});
        return [...new Set([...now, ...liked])];
      });
    } catch { /* the things of this device stay */ }
  };
  /** The next visitor of this device starts empty. */
  const signedOut = () => { setMe(null); setSavedCart({}); setWishes([]); };
  const wish = id => {
    const has = wishes.includes(id);
    setWishes(has ? wishes.filter(w => w !== id) : [...wishes, id]);
    if (me) (has ? drop : put)(`/account/wishlist/${id}`).catch(() => {});
  };
  useEffect(() => { if (me !== undefined) keep(WISHES, wishes); }, [wishes, me]);
  useEffect(() => {
    if (!savedCart) return undefined;
    keep(SAVED, savedCart);
    if (!me) return undefined;
    const wait = setTimeout(() => put('/account/cart', Object.entries(savedCart).map(([variantId, quantity]) => ({ variantId, quantity }))).catch(() => {}), 800);
    return () => clearTimeout(wait);
  }, [savedCart, me]);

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

  /** Goes to another page, also from an open sheet, without leaving the sheet's step behind. */
  const leave = to => {
    setSheet(null);
    setNote(null);
    if (stepped.current) { stepped.current = false; window.history.replaceState(null, '', to); setPage(pageNow()); } else window.location.hash = to;
  };

  useEffect(() => {
    let wait;
    const look = () => {
      const id = window.location.hash.slice(1);
      if (MOVED[id]) { window.location.replace(MOVED[id]); return; }
      setPage(pageNow());
      clearTimeout(wait);
      wait = setTimeout(() => { // the parts are drawn after the browser looked for them
        if (id === 'top') window.scrollTo({ top: 0, behavior: 'instant' });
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
      setNote({ text: left(shop, id) > 0 ? `There are only ${left(shop, id)} of ${product.name}.` : `${product.name} is out of stock.`, at: Date.now() });
      return;
    }
    setSavedCart(withAmount(cart, id, (cart[id] ?? 0) + n));
    setNote({ text: `${n > 1 ? `${n} × ` : ''}${product.name} added.`, at: Date.now() });
    fly(picture, cartButton.current);
  };
  /** Sets how many are in the cart, never more than there are. */
  const amount = (id, n) => setSavedCart(now => withAmount(now ?? {}, id, Math.min(n, left(shop, id))));
  const buying = { cart, shop, onAdd: add, onAmount: amount };
  const shown = id => !shop.hidden.includes(id);
  const book = mainBook();

  const sections = {
    cards: <Cards />,
    shelf: <Shelf without={shown('book') ? book?.id : undefined} onLook={id => open({ look: id })} buying={buying} />,
    book: book && <Book book={book} buying={buying} onLook={id => open({ look: id })} />,
    party: <Party buying={buying} />,
    request: <Else />,
    faq: <Questions faqs={shop.faqs} />,
  };

  // The first child of <main> stays the same when the shop opens, so the party goes on without a jump.
  return (
    <>
      {!only && <a className="skip" href={page ? '#main' : '#shop'} onClick={page ? e => { e.preventDefault(); document.getElementById('main').focus(); } : undefined}>Skip to the products</a>}
      {!only && ready && shop.onlyTeam && <aside className="preview" aria-label="For the team">Only your team sees the shop. Visitors see just the countdown until it opens.</aside>}
      {!only && ready && !shop.open && <aside className="preview" aria-label="Notice">{isLive() ? 'Welcome! Ordering is not open yet.' : 'Sample products. Ordering is not open yet.'}</aside>}
      {only ? <header className="only-logo"><span className="brand"><img src="./pictures/logo-wide.webp" alt="Dhi-Ruv’s Adventure" width="560" height="218" /></span></header> : <Header items={count(cart)} cartButton={cartButton} onCart={() => open({ cart: true })} me={me} />}
      {!only && festive && season && page && !BUSY.includes(page.split(/[/?]/)[0]) && <NewYearLine season={season} phase={phase} />}
      <main id="main" tabIndex={-1}>
        {page && ready && !only ? (
          <Suspense fallback={<p className="loading" role="status">Opening…</p>}>
            <Pages path={page} shop={shop} cart={cart} setCart={setSavedCart} buying={buying} leave={leave} me={me} onMe={signedIn} onOut={signedOut} wishes={wishes} onWish={wish} />
          </Suspense>
        ) : (
          <>
            {(!page || only) && (festive ? <NewYearExperience season={season} phase={phase === 'off' ? 'countdown' : phase} only={only} /> : <Hero />)}
            {!ready && !only && <div className="loading" id="shop" role="status">{failed
              ? <><p>We can’t reach the shop right now.</p><button className="button" onClick={load}>Try again</button></>
              : <p>Opening the shop…</p>}</div>}
            {ready && !only && shop.sections.filter(id => sections[id] && !shop.hidden.includes(id)).map(id => <Fragment key={id}>{sections[id]}</Fragment>)}
          </>
        )}
      </main>
      {!only && <footer>
        <div className="foot-brand">
          <img src="./pictures/logo-emblem.webp" alt="Dhi-Ruv’s Adventure" width="420" height="431" loading="lazy" />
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
          <a href="#/account">My account</a>
          <a href="#/request/help">Ask us or complain</a>
          {Object.entries(FACTS).map(([id, f]) => <button className="plain" key={id} onClick={() => open({ fact: id })}>{f.title}</button>)}
        </nav>
        <nav className="foot-policies" aria-label="Policies">
          <strong>{Object.keys(POLICIES).some(id => shop.policies[id]) ? 'Policies' : 'Policies (drafts)'}</strong>
          {Object.entries(POLICIES).filter(([id]) => id !== 'privacy').map(([id, [title]]) => <a key={id} href={`#/policy/${id}`}>{title}</a>)}
        </nav>
        <p className="rights">© 2026 Dhi-Ruv’s Adventure{shop.seller && <>. Sold by {shop.seller.name}, {shop.seller.address}. <a href={`mailto:${shop.seller.email}`}>{shop.seller.email}</a>, <a href={`tel:${shop.seller.phone}`}>{shop.seller.phone}</a></>}</p>
      </footer>}
      {!only && shop.whatsApp && <a className="chat" href={chatLink(shop.whatsApp, page, bySlug(page.split('?')[0].split('/')[1]))} target="_blank" rel="noreferrer" aria-label="Write to us on WhatsApp"><Icon name="chat" /><span>WhatsApp</span></a>}
      <div className="note" role="status" data-on={Boolean(note)}>
        {note && <><span key={note.at}>{note.text}</span><button className="plain" onClick={() => open({ cart: true })}>View cart</button></>}
      </div>
      {!only && <Sheet sheet={sheet} buying={buying} onCart={() => open({ cart: true })} onClose={close} leave={leave} />}
    </>
  );
}
