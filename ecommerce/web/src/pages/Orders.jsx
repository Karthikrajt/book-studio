import { useRef, useState } from 'react';
import Icon from '../Icon.jsx';
import { byId, byKind, rupees, total } from '../products.js';
import { STATUS, canCancel, cancel, find, left, nextStep, orderCart, step, surpriseText, wayOf, wrong } from '../rules.js';
import { Demo, Empty, Field, Head, Tick, day, toMistake } from './bits.jsx';

const Lines = ({ lines }) => <ul className="mini-lines">{lines.map(l => <li key={l.id}><span>{l.n} × {l.name}</span><b>{rupees(l.n * l.price)}</b></li>)}</ul>;

export function Checkout({ shop, change, cart, setCart, leave }) {
  const [who, setWho] = useState({});
  const [mistakes, setMistakes] = useState({});
  const form = useRef(null);
  const ids = Object.keys(cart);
  if (!ids.length) return <Empty title="Your cart is empty"><a className="button" href="#/search">See all products</a></Empty>;
  const posted = ids.some(id => !byId(id).pdf);
  const short = ids.filter(id => left(shop, id) < cart[id]);
  const delivery = posted ? shop.delivery : 0;
  const send = e => {
    e.preventDefault();
    const bad = { ...wrong(shop, who, posted), ...(!who.ok && { ok: 'Please read and tick this.' }) };
    setMistakes(bad);
    if (Object.keys(bad).length) { toMistake(form.current); return; }
    const done = orderCart(shop, cart, who);
    if (!done) return;
    change(() => done.shop);
    setCart({});
    leave(`#/order/${done.id}`);
  };
  const person = (id, label, more) => <Field label={label} value={who[id] ?? ''} error={mistakes[id]} onChange={e => setWho({ ...who, [id]: e.target.value })} {...more} />;
  return (
    <>
      <Head title="Checkout">No account needed.</Head>
      <div className="builder">
        <form className="panel" ref={form} noValidate onSubmit={send}>
          <h2>{posted ? 'Where shall we send it?' : 'Who is it for?'}</h2>
          <Demo>This is a demo. Please use made-up details: they stay in this browser and are not sent to us.</Demo>
          {person('name', 'Your name', { autoComplete: 'name' })}
          {person('contact', 'Phone number or email', { autoComplete: 'tel' })}
          {posted && person('address', 'Address', { as: 'textarea', rows: 3, autoComplete: 'street-address' })}
          {posted && person('pin', 'PIN code', { inputMode: 'numeric', maxLength: 6, autoComplete: 'postal-code' })}
          <Tick checked={Boolean(who.ok)} onChange={e => setWho({ ...who, ok: e.target.checked })}>I have read the <a href="#/policy/terms" target="_blank">terms</a> and the <a href="#/policy/returns" target="_blank">return rules</a> (drafts for now).</Tick>
          {mistakes.ok && <p className="error" role="alert">{mistakes.ok}</p>}
          {short.length > 0 && <p className="error" role="alert">There are fewer left than you want: {short.map(id => `${byId(id).name} (${left(shop, id)} left)`).join(', ')}. Please change your cart.</p>}
          <button className="button" disabled={short.length > 0}>Go to payment</button>
        </form>
        <aside className="panel sum-up" aria-label="Your order">
          <h2>Your order <span className="sample">Sample prices</span></h2>
          {byKind(cart).map(g => <div className="group" key={g.kind}><h3>{g.name}</h3><Lines lines={g.lines.map(([p, n]) => ({ id: p.id, n, name: p.name, price: p.price }))} /></div>)}
          <p className="row"><span>Delivery</span><b>{posted ? rupees(delivery) : 'None'}</b></p>
          <p className="row all"><span>Total</span><b>{rupees(total(cart) + delivery)}</b></p>
          <p className="hint">Tax is not worked out in this demo.</p>
        </aside>
      </div>
    </>
  );
}

/** The demo's stand-in for a payment company's page. It never asks for card or UPI details. */
function Pay({ order, onPaid }) {
  const [said, setSaid] = useState('');
  return (
    <section className="panel pay">
      <h2>Pay {rupees(order.total)}</h2>
      <Demo>No money is taken. In the real shop a payment company’s own page opens here. Choose what should happen:</Demo>
      <div className="actions">
        <button className="button" onClick={onPaid}>Payment works</button>
        <button className="button line" onClick={() => setSaid('The payment failed. Nothing was taken, and you can try again.')}>Payment fails</button>
        <button className="button line" onClick={() => setSaid('The bank has not answered yet. Please wait before you pay again.')}>Bank is slow</button>
      </div>
      <p role="status" className={said ? 'told on' : 'told'}>{said}</p>
    </section>
  );
}

export function Order({ id, shop, change }) {
  const order = shop.orders.find(o => o.id === id);
  if (!order) return <Empty title="We can’t find this order"><p>The demo keeps orders only in the browser where they were made.</p><a className="button" href="#/track">Look for an order</a></Empty>;
  const next = nextStep(order);
  const way = wayOf(order);
  const at = way.indexOf(order.status);
  const late = order.status === 'quoted' && Date.now() > order.validTo;
  const gone = order.status === 'quoted' ? order.lines.filter(l => left(shop, l.id) < l.n) : [];
  const move = () => change(s => step(s, id, 'buyer'));
  const g = order.gift;
  return (
    <>
      <Head title={order.status === 'enquiry' ? 'We have your enquiry' : order.status === 'waiting' ? 'Almost done' : STATUS[order.status]}>
        {order.kind === 'gift' ? 'Enquiry' : 'Order'} number <b>{order.id}</b>, {day(order.at)}. Keep the number to follow it.
      </Head>
      {next?.by === 'buyer' && ['confirmed', 'paid'].includes(next.to) && <Pay order={order} onPaid={move} />}
      {next?.by === 'buyer' && next.to === 'accepted' && (
        <section className="panel">
          <h2>Our offer: {rupees(order.total)}</h2>
          <p>{late ? 'This offer has ended. Please ask us again.' : `This price holds until ${day(order.validTo)}.`}</p>
          {gone.length > 0 && <p className="error">We no longer have enough of: {gone.map(l => l.name).join(', ')}.</p>}
          {!late && gone.length === 0 && <button className="button" onClick={move}>{next.label}</button>}
        </section>
      )}
      {next?.by === 'buyer' && next.to === 'approved' && (
        <section className="panel">
          <h2>Please check your design</h2>
          <p>Look at the spelling, the photo, the theme and the layout. We start making the gifts only after you say yes.</p>
          <p className="hint">In the demo there is no real drawing to show here.</p>
          <button className="button" onClick={move}>{next.label}</button>
        </section>
      )}
      <div className="builder">
        <section className="panel">
          <h2>Where it is now</h2>
          <ol className="way">
            {order.status === 'cancelled' && <li data-done><Icon name="close" /><b>Cancelled</b></li>}
            {order.status !== 'cancelled' && way.map((s, i) => <li key={s} data-done={i <= at} aria-current={i === at ? 'step' : undefined}><Icon name={i <= at ? 'tick' : 'minus'} /><b>{STATUS[s]}</b><span>{order.steps.find(([name]) => name === s) && day(order.steps.find(([name]) => name === s)[1])}</span></li>)}
          </ol>
          {next?.by === 'owner' && <p className="hint">The next step is ours. In the demo, move it along on the <a href="#/owner/orders">owner’s pages</a>.</p>}
          {canCancel(order) && <button className="plain" onClick={() => change(s => cancel(s, id))}>Cancel this {order.kind === 'gift' ? 'enquiry' : 'order'}</button>}
          <p><a href={`#/request/help/${order.id}`}>Get help with this order</a></p>
        </section>
        <aside className="panel sum-up">
          <h2>What is in it</h2>
          {g ? <>
            <ul className="mini-lines">{order.rows.map(([name, each]) => <li key={name}><span>{name}</span><b>{rupees(each)}</b></li>)}</ul>
            <p className="row"><span>{g.books} packs</span><b>{rupees(order.goods)}</b></p>
            <p className="hint">{surpriseText(g)}. Needed by {day(g.need)}.</p>
          </> : <Lines lines={order.lines} />}
          <p className="row"><span>Delivery</span><b>{order.delivery ? rupees(order.delivery) : 'None'}</b></p>
          <p className="row all"><span>Total</span><b>{rupees(order.total)}</b></p>
        </aside>
      </div>
    </>
  );
}

export function Track({ shop, leave }) {
  const [id, setId] = useState('');
  const [contact, setContact] = useState('');
  const [found, setFound] = useState();
  const look = e => {
    e.preventDefault();
    const hit = find(shop, id, contact);
    if (hit?.order) leave(`#/order/${hit.order.id}`); else setFound(hit);
  };
  return (
    <>
      <Head title="Follow your order">Type the number you got, and the phone number or email you gave.</Head>
      <form className="panel narrow" onSubmit={look}>
        <Field label="Order or request number" value={id} onChange={e => setId(e.target.value)} placeholder="DR-…" autoCapitalize="characters" />
        <Field label="Phone number or email" value={contact} onChange={e => setContact(e.target.value)} />
        <button className="button">Look</button>
        <div role="status">
          {found === null && <p className="error">We found nothing with this number and contact.</p>}
          {found?.request && <p className="rule ok"><Icon name="tick" /><span>Request {found.request.id}: <b>{found.request.status}</b>{found.request.answer && `. ${found.request.answer}`}</span></p>}
        </div>
      </form>
      <Demo>The demo keeps orders only in the browser where they were made.</Demo>
    </>
  );
}
