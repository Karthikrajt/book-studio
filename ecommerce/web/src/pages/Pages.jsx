import { useEffect, useRef } from 'react';
import { KINDS, bySlug } from '../products.js';
import Icon from '../Icon.jsx';
import '../pages.css';
import { Catalogue, Product } from './Catalogue.jsx';
import Builder from './Builder.jsx';
import { Checkout, Order, Track } from './Orders.jsx';
import { About, Help, Policy, Request } from './Info.jsx';
import { Account, Login, Reset, Verify } from './Account.jsx';
import { Empty } from './bits.jsx';

/** Every page except the home page. The address after "#/" says which one: "product/teddy", "request/back/teddy", "search?q=train". */
export default function Pages({ path, ...all }) {
  const root = useRef(null);
  const [address, after] = path.split('?');
  const query = new URLSearchParams(after);
  const [name, one = '', two = ''] = address.split('/').map(part => { try { return decodeURIComponent(part); } catch { return ''; } });
  const first = useRef(true);
  useEffect(() => {
    // Every page starts at its top, with the keyboard on its heading.
    const title = root.current.querySelector('h1');
    window.scrollTo({ top: 0, behavior: 'instant' });
    if (!first.current || document.activeElement === document.body) title?.focus({ preventScroll: true });
    first.current = false;
    const before = document.title;
    if (title) document.title = `${title.textContent} | Dhi-Ruv’s Adventure`;
    return () => { document.title = before; };
  }, [path]);
  // Pages that wait for the server get their heading later.
  useEffect(() => {
    const see = new MutationObserver(() => { const h1 = root.current?.querySelector('h1'); if (h1) document.title = `${h1.textContent} | Dhi-Ruv’s Adventure`; });
    see.observe(root.current, { childList: true, subtree: true, characterData: true });
    return () => see.disconnect();
  }, []);
  const page = () => {
    if (KINDS[name] || name === 'search') return <Catalogue key={path} kind={KINDS[name] ? name : undefined} words={query.get('q') ?? ''} {...all} />;
    switch (name) {
      case 'product': return <Product key={path} id={one} {...all} />;
      case 'gift-builder': return <Builder {...all} />;
      case 'checkout': return <Checkout {...all} />;
      case 'order': return <Order key={path} id={one} query={query} {...all} />;
      case 'track': return <Track {...all} />;
      case 'request': return <Request key={path} kind={one} about={two} {...all} />;
      case 'help': return <Help {...all} />;
      case 'about': return <About />;
      case 'policy': return <Policy key={path} id={one} {...all} />;
      case 'login': return <Login key={path} query={query} {...all} />;
      case 'reset': return <Reset query={query} />;
      case 'verify': return <Verify query={query} {...all} />;
      case 'account': return <Account tab={one} {...all} />;
      default: return <Empty title="We can’t find this page"><a className="button" href="#/search">See all products</a></Empty>;
    }
  };
  // One step back towards the home page: from a product to its kind, for example.
  const kind = name === 'product' ? bySlug(one)?.kind : name === 'gift-builder' ? 'gifts' : undefined;
  const up = kind ? [KINDS[kind].name, `#/${kind}`] : { order: all.me ? ['My orders', '#/account'] : ['Follow my order', '#/track'], policy: ['Help', '#/help'] }[name];
  // The lists and the products have a small way back, so that the products start higher (specs/060-shop-product-pages).
  const crumbs = KINDS[name] || name === 'search' || (name === 'product' && kind);
  return (
    <div className="page" ref={root}>
      {crumbs ? (
        <nav className="crumbs" aria-label="Way back">
          <a href="#top">Home</a><span aria-hidden="true">/</span>
          {up ? <a href={up[1]}>{up[0]}</a> : <span aria-current="page">{name === 'search' ? 'All gifts' : KINDS[name].name}</span>}
        </nav>
      ) : (
        <nav className="ways" aria-label="Way back">
          <a className="button small line" href="#top"><Icon name="home" />Home</a>
          {up && <a className="button small line" href={up[1]}>{up[0]}</a>}
        </nav>
      )}
      {page()}
      {!crumbs && <a className="button line page-end" href="#top"><Icon name="home" />Back to the home page</a>}
    </div>
  );
}
