import { useState } from 'react';
import Icon from '../Icon.jsx';
import { Format } from '../Shelf.jsx';
import { AGES, KINDS, byId, onSale, rupees } from '../products.js';
import { giftPrice, left } from '../rules.js';
import { Empty, Field, Head } from './bits.jsx';

const LEADS = {
  books: 'Colouring books to print at home, or printed for you.',
  gifts: 'One small gift for every party guest.',
  toys: 'Little toys to give alone, or to put into a return gift pack.',
};
const PRICES = [['60', 'Up to ₹60', 60], ['100', 'Up to ₹100', 100], ['200', 'Up to ₹200', 200]];
const uniq = list => [...new Set(list.filter(Boolean))];
const sizes = p => [p.pdf && 'PDF', ...(p.variants ?? []).map(v => v.size)].filter(Boolean);

function Tile({ p, shop, add }) {
  const out = left(shop, p.id) === 0;
  return (
    <li className={`tile ${p.kind}`}>
      <a href={`#/product/${p.id}`}>
        <span className="tile-picture"><img src={`./pictures/${p.id}.webp`} alt="" loading="lazy" /></span>
        <strong>{p.name}</strong>
      </a>
      <p className="kind"><Format product={p} /><span className="sample">Sample</span></p>
      <p className="price"><b>{rupees(p.price)}</b>{p.each && ' a child'}</p>
      {out
        ? <a className="button small line" href={`#/request/back/${p.id}`}>Tell me when it is back</a>
        : <button className="button small" aria-label={`Add to cart: ${p.name}`} onClick={e => add(p.id, 1, e.currentTarget.closest('.tile').querySelector('img'))}><Icon name="cart" />Add to cart</button>}
    </li>
  );
}

/** One kind of product, or a search through all of them. */
export function Catalogue({ kind, words = '', shop, add }) {
  const [text, setText] = useState(words);
  const [pick, setPick] = useState({});
  const all = onSale().filter(p => !kind || p.kind === kind);
  const has = {
    kind: kind ? [] : Object.entries(KINDS).map(([id, k]) => [id, k.name]),
    theme: uniq(all.map(p => p.theme)).map(t => [t, t]),
    size: uniq(all.flatMap(sizes)).map(s => [s, s]),
    language: uniq(all.map(p => p.language)).map(l => [l, l]),
    age: AGES.map(a => [a.id, `${a.label} years`]),
    price: PRICES,
    stock: [['in', 'In stock'], ['out', 'Out of stock']],
  };
  const names = { kind: 'Kind', theme: 'Theme', size: 'Size', language: 'Language', age: 'Age', price: 'Price', stock: 'Stock' };
  const wanted = text.toLowerCase().split(/\s+/).filter(Boolean);
  const found = all.filter(p => {
    const about = [p.name, p.about, p.theme, p.language, KINDS[p.kind].name, ...sizes(p)].join(' ').toLowerCase();
    return wanted.every(w => about.includes(w))
      && (!pick.kind || p.kind === pick.kind) && (!pick.theme || p.theme === pick.theme) && (!pick.language || p.language === pick.language)
      && (!pick.size || sizes(p).includes(pick.size)) && (!pick.age || p.ages?.includes(pick.age)) && (!pick.price || p.price <= Number(pick.price))
      && (!pick.stock || (left(shop, p.id) > 0) === (pick.stock === 'in'));
  }).sort((a, b) => (pick.sort === 'low' ? a.price - b.price : pick.sort === 'high' ? b.price - a.price : 0));
  const select = (id, label, options) => (
    <Field key={id} label={label} as="select" value={pick[id] ?? ''} onChange={e => setPick({ ...pick, [id]: e.target.value })}>
      <option value="">{id === 'sort' ? 'Our order' : 'All'}</option>
      {options.map(([value, name]) => <option key={value} value={value}>{name}</option>)}
    </Field>
  );
  return (
    <>
      <Head title={kind ? KINDS[kind].name : 'Find a gift'}>{kind ? LEADS[kind] : 'Search books, return gifts and add-ons.'}</Head>
      {kind === 'gifts' && (
        <a className="build-card" href="#/gift-builder">
          <img src="./pictures/friend-girl.webp" alt="" width="295" height="620" />
          <span><strong>Build your own gift pack</strong>Choose a book, add little toys, and pick the packing.<em className="button small">Start building</em></span>
        </a>
      )}
      <search className="filters">
        <label className="search">Search
          <input type="search" value={text} onChange={e => setText(e.target.value)} placeholder="Teddy, Pongal, train" />
        </label>
        <details>
          <summary>Filters and order{Object.values(pick).filter(Boolean).length > 0 && <b>{Object.values(pick).filter(Boolean).length}</b>}</summary>
          <div>
            {Object.entries(has).filter(([, options]) => options.length > 0).map(([id, options]) => select(id, names[id], options))}
            {select('sort', 'Order', [['low', 'Lowest price first'], ['high', 'Highest price first']])}
            <button className="plain" onClick={() => { setPick({}); setText(''); }}>Clear all</button>
          </div>
        </details>
      </search>
      <p className="found" role="status">{found.length === 1 ? '1 product' : `${found.length} products`}</p>
      {found.length > 0
        ? <ul className="tiles">{found.map(p => <Tile key={p.id} p={p} shop={shop} add={add} />)}</ul>
        : <Empty as="h2" title="Nothing fits yet"><p>Try fewer filters, or tell us what you are looking for.</p><a className="button" href="#/request/other">Ask for something else</a></Empty>}
    </>
  );
}

export function Product({ id, shop, add }) {
  const p = byId(id);
  const forms = p && !p.hidden ? [p, ...(p.variants ?? []).map(v => byId(v.id)).filter(v => !v.hidden)] : [];
  const [form, setForm] = useState(id);
  const [n, setN] = useState(1);
  if (!forms.length || p.of) return <Empty title="We can’t find this product"><p>It may have left the shop.</p><a className="button" href="#/search">See all products</a></Empty>;
  const it = forms.find(f => f.id === form) ?? forms[0];
  const stock = left(shop, it.id);
  const amount = it.pdf ? 1 : Math.min(n, Math.max(1, stock));
  const facts = [
    ['Size', it.pdf ? 'PDF file' : it.size], ['Language', p.language], ['Age', p.age ?? p.ages?.map(a => AGES.find(x => x.id === a).label).join(', ')], ['Theme', p.theme],
    ['Stock', it.pdf ? 'Always ready' : stock === 0 ? 'Out of stock' : stock <= shop.low ? `Only ${stock} left` : 'In stock'],
    ['Delivery', it.pdf ? 'Nothing is sent by post' : `${rupees(shop.delivery)} for the whole order (sample)`],
  ].filter(([, value]) => value);
  return (
    <>
      <div className="product-page">
        <div className={`look-picture ${p.kind}`}><img src={`./pictures/${p.id === 'book' ? 'kaanum-pongal' : p.id}.webp`} alt={p.name} /></div>
        <div className="product-side">
          <Head title={p.name} trail={[[KINDS[p.kind].name, `#/${p.kind}`]]}>{p.about}</Head>
          <p className="kind"><Format product={it} /><span className="sample">Sample</span></p>
          {forms.length > 1 && <div className="pick-wrap"><fieldset className="pick"><legend>How do you want it?</legend><div>{forms.map(f => <label key={f.id}><input type="radio" name="form" checked={it.id === f.id} onChange={() => setForm(f.id)} /><span><b>{f.label ?? 'PDF to print'}</b><em>{rupees(f.price)}</em></span></label>)}</div></fieldset></div>}
          <p className="price big"><b>{rupees(it.price)}</b>{p.each ? ' a child' : ''}</p>
          {stock === 0 ? (
            <div className="actions">
              <a className="button" href={`#/request/back/${it.id}`}>Tell me when it is back</a>
              <a className="button line" href={`#/request/product/${it.id}`}>Request this product</a>
            </div>
          ) : (
            <div className="buy-row">
              {!it.pdf && (
                <div className="stepper" role="group" aria-label="How many">
                  <button aria-label="One fewer" disabled={amount <= 1} onClick={() => setN(amount - 1)}><Icon name="minus" /></button><b>{amount}</b>
                  <button aria-label="One more" disabled={amount >= stock} onClick={() => setN(amount + 1)}><Icon name="plus" /></button>
                </div>
              )}
              <button className="button" onClick={() => add(it.id, amount, document.querySelector('.look-picture img'))}><Icon name="cart" />Add to cart</button>
            </div>
          )}
          <dl className="facts">{facts.map(([name, value]) => <div key={name}><dt>{name}</dt><dd>{value}</dd></div>)}</dl>
          <h2>What you get</h2>
          <ul className="gets">{it.gets.map(g => <li key={g}>{g}</li>)}</ul>
          {(p.kind !== 'gifts') && <p className="in-pack"><Icon name="gift" /><span>In a return gift pack: <b>{rupees(giftPrice(shop, p.variants?.[0].id ?? p.id))}</b> each. <a href="#/gift-builder">Build a pack</a></span></p>}
        </div>
      </div>
      <section className="reviews"><h2>Reviews</h2><p>No reviews yet. Only people who bought it will be able to write one.</p></section>
    </>
  );
}
