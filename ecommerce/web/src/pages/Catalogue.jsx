import { useRef, useState } from 'react';
import { call } from '../api.js';
import Buy from '../Buy.jsx';
import Icon from '../Icon.jsx';
import { Format } from '../Shelf.jsx';
import { AGES, KINDS, bigPicture, byId, bySlug, onSale, pageOf, picture, rupees } from '../products.js';
import { left } from '../rules.js';
import { Empty, Field, Head, Heart, Stars, day, useAnswer } from './bits.jsx';

const LEADS = {
  books: 'Colouring books to print at home, or printed for you.',
  gifts: 'One small gift for every party guest.',
  toys: 'Little toys to give alone, or to put into a return gift pack.',
};
const PRICES = [['60', 'Up to ₹60'], ['100', 'Up to ₹100'], ['200', 'Up to ₹200'], ['500', 'Up to ₹500']];
const uniq = list => [...new Set(list.filter(Boolean))];
const formsOf = p => [p, ...(p.variants ?? [])];
const sizes = p => uniq(formsOf(p).map(v => (v.pdf ? 'PDF' : v.size ?? (v.kind === 'books' ? 'Printed' : undefined))));
const any = (shop, p) => Math.max(...formsOf(p).map(v => left(shop, v.id)));

export function Tile({ p, shop, buying, wishes, onWish }) {
  const out = any(shop, p) === 0;
  const first = left(shop, p.id) === 0 && !buying.cart[p.id];
  return (
    <li className={`tile ${p.kind}`}>
      <Heart p={p} wishes={wishes} onWish={onWish} />
      <a href={pageOf(p)}>
        <span className="tile-picture"><img src={picture(p)} alt="" loading="lazy" /></span>
        <strong>{p.name}</strong>
      </a>
      <p className="kind"><Format product={p} />{p.sample && <span className="sample">Sample</span>}</p>
      <p className="price"><b>{rupees(p.price)}</b>{p.before && <> <s aria-label="before">{rupees(p.before)}</s></>}{p.each && ' a child'}</p>
      {first && !out ? <a className="button small line" href={pageOf(p)}>See all kinds</a> : first
        ? <a className="button small line" href={`#/request/back/${p.id}`}>Tell me when it is back</a>
        : <Buy product={p} most={left(shop, p.id)} {...buying} picture={box => box.closest('.tile').querySelector('img')} />}
    </li>
  );
}

/** One kind of product, or a search through all of them. */
export function Catalogue({ kind, words = '', shop, buying, wishes, onWish }) {
  const [text, setText] = useState(words);
  const [pick, setPick] = useState({});
  const [more, setMore] = useState(false);
  const searchBox = useRef(null);
  const all = onSale().filter(p => !kind || p.kind === kind);
  const has = {
    kind: kind ? [] : Object.entries(KINDS).map(([id, k]) => [id, k.name]),
    category: uniq(all.map(p => p.category)).length > 1 ? uniq(all.map(p => p.category)).sort().map(c => [c, c]) : [],
    theme: uniq(all.map(p => p.theme)).map(t => [t, t]),
    size: uniq(all.flatMap(sizes)).map(s => [s, s]),
    language: uniq(all.map(p => p.language)).map(l => [l, l]),
    age: AGES.map(a => [a.id, `${a.label} years`]),
    price: PRICES,
    stock: [['in', 'In stock'], ['out', 'Out of stock']],
  };
  const names = { category: 'Category', theme: 'Theme', size: 'Size', language: 'Language', age: 'Age', price: 'Price', stock: 'Stock' };
  const wanted = text.toLowerCase().split(/\s+/).filter(Boolean);
  const found = all.filter(p => {
    const about = [p.name, p.about, p.words, p.category, p.theme, p.language, KINDS[p.kind].name, ...sizes(p)].join(' ').toLowerCase();
    return wanted.every(w => about.includes(w))
      && (!pick.kind || p.kind === pick.kind) && (!pick.category || p.category === pick.category) && (!pick.theme || p.theme === pick.theme) && (!pick.language || p.language === pick.language)
      && (!pick.size || sizes(p).includes(pick.size)) && (!pick.age || p.ages?.includes(pick.age)) && (!pick.price || p.price <= Number(pick.price))
      && (!pick.stock || (any(shop, p) > 0) === (pick.stock === 'in'));
  }).sort((a, b) => (pick.sort === 'low' ? a.price - b.price : pick.sort === 'high' ? b.price - a.price : 0));
  // The filters most parents need stand in sight. One that would leave all products or none says nothing, so it is left out.
  const tells = test => { const n = all.filter(test).length; return n > 0 && n < all.length; };
  const kinds = has.kind.filter(([id]) => all.some(p => p.kind === id));
  const quick = [
    ...(tells(p => p.price <= 100) ? [['price', '100', 'Up to ₹100']] : []),
    ...AGES.filter(a => tells(p => p.ages?.includes(a.id))).map(a => ['age', a.id, `Ages ${a.label}`]),
  ];
  const chosen = Object.entries(pick).filter(([id, value]) => value && id !== 'kind').length;
  const chip = (id, value, name) => <button key={id + value} className="chip" data-id={id} aria-pressed={(pick[id] ?? '') === value} onClick={() => setPick({ ...pick, [id]: pick[id] === value ? '' : value })}>{name}</button>;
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
      <search className="filters" ref={searchBox}>
        <div className="search"><Icon name="search" /><input type="search" aria-label="Search" value={text} onChange={e => setText(e.target.value)} placeholder="Teddy, Pongal, train" /></div>
        <div className="chips" role="group" aria-label="Filters" data-kinds={kinds.length > 1 || undefined}>
          {kinds.length > 1 && <>{chip('kind', '', 'All')}{kinds.map(([id, name]) => chip('kind', id, name))}</>}
          {quick.map(q => chip(...q))}
          <button className="chip more" aria-expanded={more} aria-controls="more-filters" onClick={() => setMore(!more)}>More filters{chosen > 0 && <b><span className="off">, chosen: </span>{chosen}</b>}</button>
        </div>
        <div id="more-filters" className="more-filters" hidden={!more}>
          {Object.entries(has).filter(([id, options]) => id !== 'kind' && options.length > 0).map(([id, options]) => select(id, names[id], options))}
          {select('sort', 'Order', [['low', 'Lowest price first'], ['high', 'Highest price first']])}
        </div>
      </search>
      <div className="found">
        <p role="status">{found.length === 1 ? '1 product' : `${found.length} products`}</p>
        {(text || Object.values(pick).some(Boolean)) && <button className="plain" onClick={() => { setPick({}); setText(''); searchBox.current?.querySelector('input').focus({ preventScroll: true }); }}>Clear all</button>}
      </div>
      {found.length > 0
        ? <ul className="tiles">{found.map(p => <Tile key={p.id} p={p} shop={shop} buying={buying} wishes={wishes} onWish={onWish} />)}</ul>
        : <Empty as="h2" title="Nothing fits yet"><p>Try fewer filters, or tell us what you are looking for.</p><a className="button" href="#/request/other">Ask for something else</a></Empty>}
    </>
  );
}

/** What buyers wrote. The team looks at each one before it shows. */
function Reviews({ p }) {
  const [data, error] = useAnswer(() => (p.slug ? call(`/products/${p.slug}`) : Promise.resolve({ reviews: [] })), [p.id]);
  const list = data?.reviews ?? [];
  return (
    <section className="reviews"><h2>Reviews</h2>
      {error ? <p>The reviews can’t be shown right now.</p> : list.length === 0 ? <p>No reviews yet. Only people who bought it can write one, from their order.</p> : (
        <ul>{list.map((r, i) => <li key={i}><p><Stars n={r.stars} /> <b>{r.authorName}</b>, {day(r.createdAt)}</p>{r.text && <p>{r.text}</p>}{r.reply && <p className="rule"><span><b>Dhi-Ruv’s Adventure:</b> {r.reply}</span></p>}</li>)}</ul>
      )}
    </section>
  );
}

export function Product({ id, shop, buying, wishes, onWish }) {
  const p = bySlug(id);
  const forms = p ? [p, ...(p.variants ?? []).map(v => byId(v.id))] : [];
  const [form, setForm] = useState(() => forms.find(f => left(shop, f.id) > 0)?.id);
  const [seen, setSeen] = useState(0);
  const [n, setN] = useState(1);
  if (!forms.length) return <Empty title="We can’t find this product"><p>It may have left the shop.</p><a className="button" href="#/search">See all products</a></Empty>;
  const it = forms.find(f => f.id === form) ?? forms[0];
  const stock = left(shop, it.id);
  const out = stock === 0 && !buying.cart[it.id];
  const amount = it.pdf ? 1 : Math.min(n, Math.max(1, stock));
  const facts = [
    ['Size', it.pdf ? 'PDF file' : it.size ?? it.measure], ['Language', p.language], ['Age', p.age ?? (p.sample ? p.ages?.map(a => AGES.find(x => x.id === a).label).join(', ') : undefined)], ['Theme', p.theme], ['ISBN', it.isbn],
  ].filter(([, value]) => value);
  // What a buyer asks before pressing the button: is it there, and what does sending it cost?
  const ready = [
    ['tick', it.pdf ? 'Always ready' : stock === 0 ? 'Out of stock' : stock <= shop.low ? `Only ${stock} left` : 'In stock'],
    [it.pdf ? 'download' : 'truck', it.pdf ? 'Nothing is sent by post' : p.sample ? undefined : shop.delivery === null ? 'You see the delivery charge before you pay' : `${shop.delivery === 0 ? 'Free delivery' : `Delivery ${rupees(shop.delivery)} for the whole order`}${shop.freeFrom ? `, free from ${rupees(shop.freeFrom)}` : ''}`],
  ].filter(([, value]) => value);
  return (
    <>
      <div className="product-page">
        <div className="product-pictures">
          <div className={`look-picture ${p.kind}`}><img src={p.images?.[seen]?.url ?? bigPicture(p)} alt={p.images?.[seen]?.alt || p.name} /></div>
          {p.images?.length > 1 && <div className="thumbs">{p.images.map((i, n) => <button key={i.url} aria-label={`Picture ${n + 1}`} aria-pressed={seen === n} onClick={() => setSeen(n)}><img src={i.url} alt="" loading="lazy" /></button>)}</div>}
        </div>
        <div className="product-side">
          <Head title={p.name}>{p.about}</Head>
          <p className="kind"><Format product={it} />{p.sample && <span className="sample">Sample</span>}{p.reviews > 0 && <span><Stars n={p.rating} /> {p.reviews === 1 ? '1 review' : `${p.reviews} reviews`}</span>}<Heart p={p} wishes={wishes} onWish={onWish} /></p>
          {forms.length > 1 && <div className="pick-wrap"><fieldset className="pick"><legend>How do you want it?</legend><div>{forms.map(f => <label key={f.id}><input type="radio" name="form" checked={it.id === f.id} onChange={() => setForm(f.id)} /><span><b>{f.label ?? 'PDF to print'}</b><em>{rupees(f.price)}</em></span></label>)}</div></fieldset></div>}
          <ul className="ready">{ready.map(([icon, value]) => <li key={icon}><Icon name={icon === 'tick' && stock === 0 ? 'close' : icon} />{value}</li>)}</ul>
          {/* On phones and small tablets this stands at the bottom of the screen, so the price and the button are always in sight. */}
          <div className="buy-bar">
            <p className="price big"><b>{rupees(it.price)}</b>{it.before && <> <s aria-label="before">{rupees(it.before)}</s></>}{p.each && <span> a child</span>}</p>
            {out ? <a className="button" href={`#/request/back/${it.id}`}>Tell me when it is back</a> : (
              <div className="buy-row">
                <Buy key={it.id} product={it} most={stock} {...buying} small={false} n={amount} picture={() => document.querySelector('.look-picture img')} before={!it.pdf && (
                  <div className="stepper" role="group" aria-label="How many">
                    <button aria-label="One fewer" disabled={amount <= 1} onClick={() => setN(amount - 1)}><Icon name="minus" /></button><b>{amount}</b>
                    <button aria-label="One more" disabled={amount >= stock} onClick={() => setN(amount + 1)}><Icon name="plus" /></button>
                  </div>
                )} />
              </div>
            )}
          </div>
          {out && <a className="button line" href={`#/request/product/${it.id}`}>Request this product</a>}
          <dl className="facts">{facts.map(([name, value]) => <div key={name}><dt>{name}</dt><dd>{value}</dd></div>)}</dl>
          {p.words && p.words !== p.about && <div className="story">{p.words.split('\n').filter(Boolean).map((line, i) => <p key={i}>{line}</p>)}</div>}
          {it.gets.length > 0 && <><h2>What you get</h2>
          <ul className="gets">{it.gets.map(g => <li key={g}>{g}</li>)}</ul></>}
          {p.disclosure && <p className="hint">{p.disclosure}</p>}
          {(p.kind !== 'gifts') && <p className="in-pack"><Icon name="gift" /><span>It can also go into a return gift pack. <a href="#/gift-builder">Build a pack</a></span></p>}
        </div>
      </div>
      <Reviews p={p} />
    </>
  );
}
