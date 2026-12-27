import { useState } from 'react';
import { ITEMS, KINDS, byId, rupees } from '../products.js';
import { NO_COST, market, profit, recommend, warnings } from '../pricing.js';
import { POLICIES, REQUEST_KINDS, REQUEST_STATUS, SECTIONS, START, STATUS, canCancel, cancel, csv, giftPrice, kept, left, nextStep, onHand, packing, step, surpriseText, today } from '../rules.js';
import { Demo, Field, Head, Tick, day } from './bits.jsx';

const TABS = { orders: 'Orders', requests: 'Requests', products: 'Products', pricing: 'Smart pricing', gifts: 'Gift packs', pages: 'Pages', reports: 'Reports' };
const money = n => (n === undefined ? '–' : `₹${n.toFixed(2)}`);

/** A number that is saved when the owner leaves the field, so a half-typed price is never on sale. */
function Num({ label, value, onSave, hint, min = 0 }) {
  return <Field label={label} hint={hint} type="number" inputMode="decimal" min={min} step="any" key={value} defaultValue={value} onBlur={e => { const n = Number(e.target.value); if (e.target.value !== '' && Number.isFinite(n) && n >= min) { if (n !== value) onSave(n); } else e.target.value = value; }} />;
}
const save = (name, rows) => {
  const link = document.createElement('a');
  link.href = URL.createObjectURL(new Blob([`\ufeff${csv(rows)}`], { type: 'text/csv' }));
  link.download = `${name}-${today()}.csv`;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 1000);
};

function Orders({ shop, change }) {
  const [show, setShow] = useState('');
  const orders = shop.orders.filter(o => !show || o.status === show);
  if (!shop.orders.length) return <p className="none">No orders yet. Buy something in the shop, or send a gift pack enquiry, and it shows here.</p>;
  return (
    <>
      <Field label="Show" as="select" value={show} onChange={e => setShow(e.target.value)}><option value="">All orders</option>{[...new Set(shop.orders.map(o => o.status))].map(s => <option key={s} value={s}>{STATUS[s]}</option>)}</Field>
      <ul className="cards-list">{orders.map(o => {
        const next = nextStep(o);
        return (
          <li key={o.id} className="panel">
            <h2>{o.id} <span className="sample">{STATUS[o.status]}</span></h2>
            <p>{o.who.name}, {o.who.contact}{o.who.pin && `, PIN ${o.who.pin}`}. {day(o.at)}. <b>{rupees(o.total)}</b></p>
            <ul className="plain-list">{o.lines.map(l => <li key={l.id}>{l.n} × {l.name}</li>)}</ul>
            {o.gift && <details><summary>Packing list</summary><ul className="plain-list">
              <li>{o.gift.books} packs, needed by {day(o.gift.need)}{o.gift.event && `, party on ${day(o.gift.event)}`}</li>
              <li>Design: {o.gift.theme || 'standard, blank lines for the names'}{o.gift.name && ', printed name'}{o.gift.photo && ', printed photo'}</li>
              <li>{packing(o.gift)}</li><li>{surpriseText(o.gift)}</li>{o.gift.notes && <li>Buyer’s note: {o.gift.notes}</li>}
              <li>An adult checks the ribbon and the packing</li></ul></details>}
            {o.status === 'enquiry' && <Num label="Offer, total in rupees" value={o.total} min={1} onSave={n => change(s => ({ ...s, orders: s.orders.map(x => (x.id === o.id ? { ...x, total: n } : x)) }), `Offer for ${o.id} set to ${rupees(n)}`)} />}
            <div className="actions">
              {next?.by === 'owner' && <button className="button small" onClick={() => change(s => step(s, o.id, 'owner'), `${o.id}: ${STATUS[next.to]}`)}>Mark: {STATUS[next.to]}</button>}
              {next?.by === 'buyer' && <p className="hint">Waiting for the buyer: {next.label}</p>}
              {canCancel(o) && <button className="button small line" onClick={() => change(s => cancel(s, o.id), `${o.id} cancelled`)}>Cancel</button>}
              <a className="plain" href={`#/order/${o.id}`}>Buyer’s page</a>
            </div>
          </li>
        );
      })}</ul>
    </>
  );
}

function Requests({ shop, change }) {
  const [kind, setKind] = useState('');
  if (!shop.requests.length) return <p className="none">No requests yet.</p>;
  const demand = Object.entries(shop.requests.filter(q => byId(q.about)).reduce((all, q) => ({ ...all, [q.about]: (all[q.about] ?? 0) + (Number(q.n) || 1) }), {})).sort((a, b) => b[1] - a[1]);
  const set = (id, part, words) => change(s => ({ ...s, requests: s.requests.map(q => (q.id === id ? { ...q, ...part } : q)) }), words);
  return (
    <>
      {demand.length > 0 && <p className="rule ok"><span><b>Most wanted:</b> {demand.slice(0, 3).map(([id, n]) => `${byId(id).name} (${n})`).join(', ')}</span></p>}
      <Field label="Show" as="select" value={kind} onChange={e => setKind(e.target.value)}><option value="">All requests</option>{Object.entries(REQUEST_KINDS).map(([id, name]) => <option key={id} value={id}>{name}</option>)}</Field>
      <ul className="cards-list">{shop.requests.filter(q => !kind || q.kind === kind).map(q => {
        const twin = shop.requests.some(x => x.id !== q.id && x.contact === q.contact && x.kind === q.kind && x.about === q.about);
        return (
          <li key={q.id} className="panel">
            <h2>{q.id} <span className="sample">{REQUEST_KINDS[q.kind]}</span></h2>
            <p>{q.name}, {q.contact}. {day(q.at)}{twin && <b> Looks like a second request from the same person.</b>}</p>
            <p>{[byId(q.about)?.name ?? q.about, q.category, q.n && `${q.n} pieces`, q.budget && `budget ${rupees(Number(q.budget))}`, q.date && `by ${day(q.date)}`, q.use].filter(Boolean).join(', ')}</p>
            {q.text && <p>“{q.text}”</p>}
            {q.kind === 'back' && left(shop, q.about) > 0 && <p className="hint">This is in stock now, so you can tell them.</p>}
            <Field label="Status" as="select" value={q.status} onChange={e => set(q.id, { status: e.target.value }, `${q.id}: ${e.target.value}`)}>{REQUEST_STATUS.map(s => <option key={s}>{s}</option>)}</Field>
            <Field label="Answer the buyer can see" defaultValue={q.answer} onBlur={e => set(q.id, { answer: e.target.value })} />
            <Field label="My own note (supplier, cost, next call)" defaultValue={q.note} onBlur={e => set(q.id, { note: e.target.value })} />
          </li>
        );
      })}</ul>
    </>
  );
}

function Products({ shop, change }) {
  const edit = (id, part, words) => change(s => ({ ...s, edits: { ...s.edits, [id]: { ...s.edits[id], ...part } } }), words);
  return (
    <>
      <Num label="Warn me when fewer are left than" value={shop.low} onSave={low => change(s => ({ ...s, low }), `Low stock warning set to ${low}`)} />
      <ul className="cards-list two">{ITEMS.map(({ id }) => byId(id)).map(p => (
        <li key={p.id} className="panel">
          <h2><img src={`./pictures/${p.picture ?? p.id}.webp`} alt="" />{p.name}</h2>
          <Num label="Price in the shop (₹)" min={1} value={p.price} onSave={price => edit(p.id, { price }, `${p.name}: price ${rupees(p.price)} to ${rupees(price)}`)} />
          {!p.pdf && p.kind !== 'gifts' && <Num label="Price inside a gift pack (₹)" min={1} value={giftPrice(shop, p.id)} onSave={n => change(s => ({ ...s, giftPrices: { ...s.giftPrices, [p.id]: n } }), `${p.name}: gift pack price ${rupees(n)}`)} />}
          {!p.pdf && <Num label="Pieces on the shelf" value={onHand(shop, p.id)} hint={`${kept(shop, p.id)} kept for orders, ${left(shop, p.id)} free to sell${left(shop, p.id) <= shop.low ? '. Low stock.' : ''}`} onSave={n => change(s => ({ ...s, stock: { ...s.stock, [p.id]: Math.round(n) } }), `${p.name}: stock ${onHand(shop, p.id)} to ${Math.round(n)}`)} />}
          <Tick checked={!p.hidden} onChange={e => edit(p.id, { hidden: !e.target.checked }, `${p.name}: ${e.target.checked ? 'shown' : 'hidden'}`)}>Show in the shop</Tick>
        </li>
      ))}</ul>
    </>
  );
}

const COSTS = [['buy', 'Supplier or printing price for one lot (₹)'], ['pack', 'Pieces in one lot'], ['freight', 'Freight for one lot (₹)'], ['packaging', 'Packaging for one piece (₹)'], ['labour', 'Work for one piece (₹)'], ['overhead', 'Other costs for one piece (₹)'], ['wastage', 'Wastage (%)'], ['fee', 'Payment fee (%)'], ['fixed', 'Fixed fee for one sale (₹)'], ['margin', 'Profit I want (% of the price)'], ['least', 'Smallest profit for one piece (₹)']];
const NEW_OFFER = () => ({ seller: '', link: '', price: '', shipping: 0, pack: 1, kind: 'retail', available: true, date: today() });

function Pricing({ shop, change }) {
  const [id, setId] = useState('teddy');
  const [offer, setOffer] = useState(NEW_OFFER);
  const [reason, setReason] = useState('');
  const [typed, setTyped] = useState({});
  const p = byId(id);
  const c = { ...NO_COST, ...shop.costs[id] };
  const offers = shop.offers[id] ?? [];
  const found = market(offers);
  const best = recommend(c);
  const price = Number(typed[id] ?? best?.price ?? p.price);
  const warn = warnings(c, price, found);
  const mine = profit(c, price);
  const setCost = (key, value) => change(s => ({ ...s, costs: { ...s.costs, [id]: { ...c, [key]: value } } }), `${p.name}: cost “${key}” ${c[key] === '' ? 'set' : `${c[key]} to`} ${value}`);
  const setOffers = (list, words) => change(s => ({ ...s, offers: { ...s.offers, [id]: list } }), words);
  return (
    <>
      <Field label="Product" as="select" value={id} onChange={e => { setId(e.target.value); setReason(''); }}>{ITEMS.map(i => <option key={i.id} value={i.id}>{i.name}</option>)}</Field>
      <div className="builder">
        <section className="panel"><h2>What it costs</h2><div className="grid-fields" key={id}>{COSTS.map(([key, label]) => (
          <Field key={`${key}${c[key]}`} label={label} type="number" min="0" step="any" inputMode="decimal" defaultValue={c[key]} onBlur={e => { const n = Number(e.target.value); if (e.target.value !== '' && n >= 0 && n !== c[key]) setCost(key, n); }} />
        ))}</div></section>
        <section className="panel advice"><h2>Our advice</h2>
          {best ? <>
            <p className="row"><span>Cost of one piece</span><b>{money(best.cost)}</b></p>
            <p className="row"><span>No profit, no loss</span><b>{rupees(best.breakEven)}</b></p>
            <p className="row all"><span>Suggested price</span><b>{rupees(best.price)}</b></p>
          </> : <p>Type the supplier’s price first.</p>}
          <p className="row"><span>Other shops ({found.count}, {found.confidence})</span><b>{found.count ? `${money(found.low)} to ${money(found.high)}` : '–'}</b></p>
          {found.count > 0 && <p className="row"><span>Middle and average</span><b>{money(found.median)}, {money(found.average)}</b></p>}
          <Field label="Price I want to use (₹)" type="number" min="1" step="any" value={typed[id] ?? best?.price ?? p.price} onChange={e => setTyped({ ...typed, [id]: e.target.value })} />
          {best && <p className="row"><span>Profit on one piece</span><b>{money(mine.rupees)} ({mine.margin.toFixed(1)}%)</b></p>}
          <div role="status">{warn.length > 0 && <ul className="warnings">{warn.map(w => <li key={w}>{w}</li>)}</ul>}</div>
          {warn.length > 0 && <Field label="Why do you still want this price?" value={reason} onChange={e => setReason(e.target.value)} />}
          <button className="button" disabled={!(price > 0) || (warn.length > 0 && !reason.trim())} onClick={() => { change(s => ({ ...s, edits: { ...s.edits, [id]: { ...s.edits[id], price } } }), `${p.name}: price ${rupees(p.price)} to ${rupees(price)}, approved${reason ? `. Reason: ${reason}` : ''}`); setReason(''); setTyped({}); }}>Approve this price</button>
          <p className="hint">The price in the shop is {rupees(p.price)}. It changes only when you approve.</p>
        </section>
      </div>
      <section className="panel"><h2>Prices in other shops</h2>
        <p className="hint">Type what you see yourself. The demo does not look prices up. Compare only things of the same size and quality.</p>
        {offers.length > 0 && <ul className="plain-list">{offers.map((o, i) => <li key={i}>{o.seller}, {o.kind}: {rupees(o.price)} + {rupees(o.shipping)} for {o.pack}, seen {day(o.date)}{!o.available && ', sold out'} <button className="plain" aria-label={`Remove the price from ${o.seller}`} onClick={() => setOffers(offers.filter((_, j) => j !== i), `${p.name}: removed a price from ${o.seller}`)}>Remove</button></li>)}</ul>}
        <form className="grid-fields" onSubmit={e => { e.preventDefault(); setOffers([...offers, { ...offer, price: Number(offer.price), shipping: Number(offer.shipping), pack: Number(offer.pack) }], `${p.name}: added a price from ${offer.seller}`); setOffer(NEW_OFFER()); }}>
          <Field label="Shop or seller" required value={offer.seller} onChange={e => setOffer({ ...offer, seller: e.target.value })} />
          <Field label="Link" type="url" value={offer.link} onChange={e => setOffer({ ...offer, link: e.target.value })} />
          <Field label="Price (₹)" type="number" min="1" step="any" required value={offer.price} onChange={e => setOffer({ ...offer, price: e.target.value })} />
          <Field label="Delivery (₹)" type="number" min="0" step="any" required value={offer.shipping} onChange={e => setOffer({ ...offer, shipping: e.target.value })} />
          <Field label="Pieces in the pack" type="number" min="1" required value={offer.pack} onChange={e => setOffer({ ...offer, pack: e.target.value })} />
          <Field label="Seen on" type="date" max={today()} required value={offer.date} onChange={e => setOffer({ ...offer, date: e.target.value })} />
          <Field label="Kind" as="select" value={offer.kind} onChange={e => setOffer({ ...offer, kind: e.target.value })}><option value="retail">Shop price</option><option value="wholesale">Wholesale (not compared)</option></Field>
          <Tick checked={offer.available} onChange={e => setOffer({ ...offer, available: e.target.checked })}>In stock there</Tick>
          <button className="button small">Add this price</button>
        </form>
      </section>
    </>
  );
}

const CHARGES = { theme: 'Own design', name: 'Printed name', photo: 'Printed photo', pouch: 'Pouch and ribbon', cover: 'Clear cover and ribbon', wrap: 'Surprise wrapping' };
const GiftRules = ({ shop, change }) => (
  <section className="panel"><h2>Charges for one pack</h2>
    <div className="grid-fields">
      {Object.entries(CHARGES).map(([key, label]) => <Num key={key} label={`${label} (₹)`} value={shop.charges[key]} onSave={n => change(s => ({ ...s, charges: { ...s.charges, [key]: n } }), `${label}: ${rupees(n)}`)} />)}
      <Num label="Delivery for one order (₹)" value={shop.delivery} onSave={delivery => change(s => ({ ...s, delivery }), `Delivery: ${rupees(delivery)}`)} />
      <Field label="PIN codes we don’t serve" hint="Type how they start, with commas: 19, 744" defaultValue={shop.noPins} onBlur={e => change(s => ({ ...s, noPins: e.target.value.replace(/[^\d,\s]/g, '') }), 'PIN codes changed')} />
    </div>
    <p className="hint">Own designs, names and photos always need 26 books or more. That rule is fixed.</p>
  </section>
);

function Pages({ shop, change }) {
  const [policy, setPolicy] = useState('terms');
  const move = (i, by) => change(s => { const list = [...s.sections]; [list[i], list[i + by]] = [list[i + by], list[i]]; return { ...s, sections: list }; }, 'Home page order changed');
  const setFaq = (id, part) => change(s => ({ ...s, faqs: s.faqs.map(f => (f.id === id ? { ...f, ...part } : f)) }), 'A question changed');
  return (
    <>
      <section className="panel"><h2>Home page</h2><ul className="order-list">{shop.sections.map((id, i) => (
        <li key={id}><Tick checked={!shop.hidden.includes(id)} onChange={e => change(s => ({ ...s, hidden: e.target.checked ? s.hidden.filter(x => x !== id) : [...s.hidden, id] }), `${SECTIONS[id]}: ${e.target.checked ? 'shown' : 'hidden'}`)}>{SECTIONS[id]}</Tick>
          <button className="button small line" aria-label={`Move up: ${SECTIONS[id]}`} disabled={i === 0} onClick={() => move(i, -1)}>Up</button>
          <button className="button small line" aria-label={`Move down: ${SECTIONS[id]}`} disabled={i === shop.sections.length - 1} onClick={() => move(i, 1)}>Down</button></li>
      ))}</ul></section>
      <section className="panel"><h2>Questions</h2>
        {shop.faqs.map(f => <details key={f.id}><summary>{f.ask}</summary>
          <Field label="Group" defaultValue={f.group} onBlur={e => e.target.value.trim() && setFaq(f.id, { group: e.target.value.trim() })} />
          <Field label="Question" defaultValue={f.ask} onBlur={e => e.target.value.trim() && setFaq(f.id, { ask: e.target.value.trim() })} />
          <Field label="Answer" as="textarea" rows="3" defaultValue={f.answer} onBlur={e => setFaq(f.id, { answer: e.target.value })} />
          <button className="plain" onClick={() => change(s => ({ ...s, faqs: s.faqs.filter(x => x.id !== f.id) }), 'A question removed')}>Remove</button></details>)}
        <button className="button small" onClick={() => change(s => ({ ...s, faqs: [...s.faqs, { id: Math.max(0, ...s.faqs.map(f => f.id)) + 1, group: 'Orders', ask: 'New question', answer: '' }] }), 'A question added')}>Add a question</button>
      </section>
      <section className="panel"><h2>Policies</h2>
        <Field label="Page" as="select" value={policy} onChange={e => setPolicy(e.target.value)}>{Object.entries(POLICIES).map(([id, [name]]) => <option key={id} value={id}>{name}</option>)}</Field>
        <Field label="Text" as="textarea" rows="7" key={policy} defaultValue={shop.policies[policy] ?? POLICIES[policy][1]} onBlur={e => e.target.value !== (shop.policies[policy] ?? POLICIES[policy][1]) && change(s => ({ ...s, policies: { ...s.policies, [policy]: e.target.value } }), `${POLICIES[policy][0]} changed`)} />
        <p className="hint">You still have to decide: {POLICIES[policy][2]}</p>
      </section>
    </>
  );
}

function Reports({ shop, change }) {
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [sure, setSure] = useState(false);
  const inside = shop.orders.filter(o => (!from || today(o.at) >= from) && (!to || today(o.at) <= to));
  const sold = inside.filter(o => o.steps.some(([s]) => ['confirmed', 'paid'].includes(s)) && o.status !== 'cancelled');
  const channel = o => (o.kind === 'gift' ? 'Return gift packs' : null);
  const sales = {};
  const pieces = {};
  let [earned, missing] = [0, 0];
  for (const o of sold) {
    if (channel(o)) sales[channel(o)] = (sales[channel(o)] ?? 0) + o.total - o.delivery;
    for (const l of o.lines) {
      const kind = KINDS[byId(l.id)?.kind]?.name ?? 'Other';
      if (!channel(o)) sales[kind] = (sales[kind] ?? 0) + l.n * l.price;
      pieces[l.id] = (pieces[l.id] ?? 0) + l.n;
      const cost = shop.costs[l.id];
      if (cost && cost.buy !== '') earned += profit(cost, l.price).rupees * l.n; else missing += 1;
    }
  }
  return (
    <>
      <div className="grid-fields"><Field label="From" type="date" value={from} onChange={e => setFrom(e.target.value)} /><Field label="To" type="date" value={to} onChange={e => setTo(e.target.value)} /></div>
      <section className="panel"><h2>Sales</h2>
        <p className="row"><span>Paid orders</span><b>{sold.length}</b></p>
        {Object.entries(sales).map(([name, sum]) => <p className="row" key={name}><span>{name}</span><b>{rupees(sum)}</b></p>)}
        <p className="row all"><span>All sales, without delivery</span><b>{rupees(Object.values(sales).reduce((a, b) => a + b, 0))}</b></p>
        <p className="row"><span>Estimated profit</span><b>{money(earned)}</b></p>
        <p className="hint">{missing ? `${missing} lines have no cost yet, so they are not in the profit. Add costs in Smart pricing.` : 'Worked out from the costs you typed, not from real bills.'}</p>
      </section>
      <section className="panel"><h2>Best sellers</h2>{Object.keys(pieces).length ? Object.entries(pieces).sort((a, b) => b[1] - a[1]).map(([id, n]) => <p className="row" key={id}><span>{byId(id).name}</span><b>{n}</b></p>) : <p>Nothing sold yet.</p>}</section>
      <section className="panel"><h2>Save as a table</h2><div className="actions">
        <button className="button small" onClick={() => save('orders', [['Number', 'Date', 'Kind', 'Status', 'Items', 'Delivery', 'Total'], ...inside.map(o => [o.id, today(o.at), o.kind, STATUS[o.status], o.lines.map(l => `${l.n} x ${l.name}`).join('; '), o.delivery, o.total])])}>Orders</button>
        <button className="button small" onClick={() => save('products', [['Product', 'Price', 'Gift pack price', 'On the shelf', 'Free to sell'], ...ITEMS.map(i => byId(i.id)).map(p => [p.name, p.price, p.pdf ? '' : giftPrice(shop, p.id), p.pdf ? '' : onHand(shop, p.id), p.pdf ? '' : left(shop, p.id)])])}>Products</button>
        <button className="button small" onClick={() => save('requests', [['Number', 'Date', 'Kind', 'About', 'Pieces', 'Status', 'Words'], ...shop.requests.map(q => [q.id, today(q.at), REQUEST_KINDS[q.kind], byId(q.about)?.name ?? q.about, q.n, q.status, q.text])])}>Requests</button>
      </div></section>
      <section className="panel"><h2>What changed</h2>{shop.log.length ? <ul className="plain-list">{shop.log.map(([at, words], i) => <li key={i}>{new Date(at).toLocaleString('en-IN', { dateStyle: 'medium', timeStyle: 'short' })}: {words}</li>)}</ul> : <p>Nothing yet.</p>}</section>
      <section className="panel"><h2>Start the demo again</h2><p>This removes all demo orders, requests and changes in this browser.</p>
        {sure ? <div className="actions"><button className="button small" onClick={() => { change(() => START); setSure(false); }}>Yes, remove everything</button><button className="button small line" onClick={() => setSure(false)}>Keep it</button></div> : <button className="button small line" onClick={() => setSure(true)}>Start again</button>}
      </section>
    </>
  );
}

const PARTS = { orders: Orders, requests: Requests, products: Products, pricing: Pricing, gifts: GiftRules, pages: Pages, reports: Reports };
export default function Owner({ tab, shop, change }) {
  const here = PARTS[tab] ? tab : 'orders';
  const Part = PARTS[here];
  return (
    <div className="owner">
      <Head title={`Owner: ${TABS[here]}`} />
      <Demo>Demo without sign-in or database. Everything here stays in this browser. The real owner pages will need a sign-in.</Demo>
      <nav className="owner-tabs" aria-label="Owner pages">{Object.entries(TABS).map(([id, name]) => <a key={id} href={`#/owner/${id}`} aria-current={id === here ? 'page' : undefined}>{name}</a>)}</nav>
      <Part shop={shop} change={change} />
    </div>
  );
}
