import { lazy, useEffect, useRef } from 'react';
import { KINDS } from '../products.js';
import '../pages.css';
import { Catalogue, Product } from './Catalogue.jsx';
import Builder from './Builder.jsx';
import { Checkout, Order, Track } from './Orders.jsx';
import { About, Help, Policy, Request } from './Info.jsx';
import { Empty } from './bits.jsx';

// Buyers never download the owner’s pages.
const Owner = lazy(() => import('./Owner.jsx'));

/** Every page except the home page. The address after "#/" says which one: "product/teddy", "request/back/teddy", "search?q=train". */
export default function Pages({ path, ...all }) {
  const root = useRef(null);
  const [address, query] = path.split('?');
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
  const page = () => {
    if (KINDS[name] || name === 'search') return <Catalogue key={path} kind={KINDS[name] ? name : undefined} words={new URLSearchParams(query).get('q') ?? ''} {...all} />;
    switch (name) {
      case 'product': return <Product key={path} id={one} {...all} />;
      case 'gift-builder': return <Builder {...all} />;
      case 'checkout': return <Checkout {...all} />;
      case 'order': return <Order key={path} id={one} {...all} />;
      case 'track': return <Track {...all} />;
      case 'request': return <Request key={path} kind={one} about={two} {...all} />;
      case 'help': return <Help {...all} />;
      case 'about': return <About />;
      case 'policy': return <Policy key={path} id={one} {...all} />;
      case 'owner': return <Owner tab={one} {...all} />;
      default: return <Empty title="We can’t find this page"><a className="button" href="#/search">See all products</a></Empty>;
    }
  };
  return <div className="page" ref={root}>{page()}</div>;
}
