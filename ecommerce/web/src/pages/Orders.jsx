import { useEffect, useRef, useState } from 'react';
import Icon from '../Icon.jsx';
import { call, link, paymentWindow, post } from '../api.js';
import { byId, isLive, rupees } from '../products.js';
import { PARCEL, STATUS, addressWrong, wayOf } from '../rules.js';
import { AddressFields, NO_ADDRESS } from './Account.jsx';
import { Do, Empty, Field, Head, Pick, Problem, Tick, Wait, day, toMistake, useAnswer } from './bits.jsx';

const place = (number, token) => `#/order/${number}?t=${encodeURIComponent(token)}`;
const time = at => new Date(at).toLocaleString('en-IN', { day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit' });

/** Opens Razorpay's window. True: the server has checked the payment. False: the buyer closed the window. */
async function pay(start, order, token, who) {
  if (start.paid) return true;
  const Razorpay = await paymentWindow();
  return new Promise((done, failed) => {
    const box = new Razorpay({
      key: start.keyId, order_id: start.providerOrderId, amount: start.amountInPaise, currency: 'INR', name: 'Dhi-Ruv’s Adventure', description: `Order ${order}`,
      prefill: { name: who.name, email: who.email, contact: who.phone }, theme: { color: '#d8372f' }, retry: { enabled: true },
      // Only the server decides whether it is paid: it checks the signature and asks Razorpay.
      handler: r => post(`/orders/${order}/verify?t=${encodeURIComponent(token)}`, { razorpayOrderId: r.razorpay_order_id, razorpayPaymentId: r.razorpay_payment_id, razorpaySignature: r.razorpay_signature }).then(() => done(true), failed),
      modal: { ondismiss: () => done(false) },
    });
    box.open();
  });
}

export function Checkout({ shop, cart, setCart, leave, me }) {
  const [who, setWho] = useState({ ...NO_ADDRESS });
  const [email, setEmail] = useState('');
  const [use, setUse] = useState('new'); // a saved address, or "new"
  const [more, setMore] = useState({ gstin: '', note: '', coupon: '', way: undefined, ok: false });
  const [typed, setTyped] = useState('');
  const [mistakes, setMistakes] = useState({});
  const [refused, setRefused] = useState(null);
  const [busy, setBusy] = useState(false);
  const form = useRef(null);
  const key = useRef(null); // the same tap twice makes one order
  const [saved] = useAnswer(() => (me ? call('/account/addresses') : Promise.resolve([])), [me?.email]);
  useEffect(() => { if (saved?.length) setUse(saved[0].id); }, [saved]);

  const items = Object.entries(cart).map(([variantId, quantity]) => ({ variantId, quantity }));
  const address = saved?.find(a => a.id === use)?.address ?? who;
  const place_ = /^[1-9]\d{5}$/.test(address.pin ?? '') && address.stateCode ? { ...NO_ADDRESS, stateCode: address.stateCode, pin: address.pin } : null;
  const wanted = JSON.stringify({ items, coupon: more.coupon || null, shippingOption: more.way, address: place_ });
  const [quote, wrongQuote, again] = useAnswer(() => (items.length && shop.open ? post('/checkout/quote', JSON.parse(wanted)) : Promise.resolve(null)), [wanted, me?.email]);

  if (!items.length) return <Empty title="Your cart is empty"><a className="button" href="#/search">See all products</a></Empty>;
  if (!shop.open || !isLive()) return <Empty title="Ordering is not open yet"><p>Your cart stays here. Would you like us to write to you about these things?</p><a className="button" href="#/request/product/cart">Ask us about these</a></Empty>;
  if (me === null && !shop.guest) return <Empty title="Please sign in to order"><a className="button" href="#/login?to=checkout">Sign in</a></Empty>;
  if (!quote) return wrongQuote ? <Empty title="The checkout didn’t open"><p>{wrongQuote.message}</p><Do work={async () => again()}>Try again</Do></Empty> : <Wait />;

  const send = async e => {
    e.preventDefault();
    const bad = {
      ...(!me && !/^\S+@\S+\.\S+$/.test(email.trim()) && { email: 'Please type your email address. The order goes there.' }),
      ...(use === 'new' && (quote.needsDelivery ? addressWrong(who) : { ...(who.name.trim().length < 2 && { name: 'Please type a name.' }), ...(!who.stateCode && { stateCode: 'Please choose your state.' }) })),
      ...(!more.ok && { ok: 'Please read and tick this.' }),
    };
    setMistakes(bad);
    setRefused(null);
    if (Object.keys(bad).length) { toMistake(form.current); return; }
    setBusy(true);
    key.current ??= crypto.randomUUID();
    try {
      const made = await post('/checkout', { items, coupon: quote.coupon, shippingOption: quote.deliveryOption, email: email.trim(), address, gstin: more.gstin.trim() || null, note: more.note.trim() || null, requestKey: key.current });
      const to = place(made.number, made.token);
      try {
        if (made.pay) await pay(made.pay, made.number, made.token, { ...address, email: me?.email ?? email });
      } catch { /* the order's page says what happened and offers to pay again */ }
      setCart({});
      leave(to);
    } catch (error) {
      setMistakes(error.field ? { [error.field]: error.message } : {});
      setRefused(error);
      setBusy(false);
      again();
    }
  };
  // Another order needs another key.
  const change = what => { key.current = null; setMore({ ...more, ...what }); };
  const policy = id => <a href={`#/policy/${id}`} target="_blank" rel="noreferrer">{id === 'terms' ? 'terms' : 'return rules'}</a>;
  return (
    <>
      <Head title="Checkout">{me ? <>Signed in as <b>{me.email}</b>.</> : <>No account needed. <a href="#/login?to=checkout">Sign in</a> to use your saved addresses.</>}</Head>
      <div className="builder checkout">
        <aside className="panel sum-up" aria-label="Your order">
          <h2>Your order</h2>
          <ul className="mini-lines">{quote.lines.map(l => (
            <li key={l.variantId}><span>{l.quantity} × {byId(l.variantId)?.name ?? l.name}{l.problem && <b className="error"> {l.problem}</b>}</span><b>{rupees(l.unitPrice * l.quantity)}</b></li>
          ))}</ul>
          {quote.problems.length > 0 && <div role="alert">{quote.problems.map(p => <p className="error" key={p}>{p}</p>)}</div>}
          <details>
            <summary>I have a discount code</summary>
            <form className="code" onSubmit={e => { e.preventDefault(); change({ coupon: typed.trim() }); }}>
              <Field label="Discount code" value={typed} autoCapitalize="characters" maxLength="30" onChange={e => setTyped(e.target.value)} error={more.coupon && !quote.coupon ? quote.couponMessage : undefined} />
              <button className="button small line" disabled={!typed.trim()}>Use</button>
            </form>
          </details>
          {quote.coupon && <p className="told">{quote.coupon} is used. <button className="plain" onClick={() => { setTyped(''); change({ coupon: '' }); }}>Take it off</button></p>}
          <p className="row"><span>Things</span><b>{rupees(quote.subtotal)}</b></p>
          {quote.discount > 0 && <p className="row"><span>{quote.promotion ?? 'Discount'}</span><b>−{rupees(quote.discount)}</b></p>}
          <p className="row"><span>Delivery</span><b>{!quote.needsDelivery ? 'None' : !quote.deliveryOption ? 'Not known yet' : quote.shipping ? rupees(quote.shipping) : 'Free'}</b></p>
          <p className="row all" role="status"><span>Total</span><b>{rupees(quote.total)}</b></p>
          {quote.tax > 0 && <p className="hint">With {rupees(quote.tax)} GST inside.</p>}
        </aside>
        <form className="panel" ref={form} noValidate onSubmit={send} onChange={() => { key.current = null; }}>
          <h2>{quote.needsDelivery ? 'Where shall we send it?' : 'Who is it for?'}</h2>
          {!me && <Field label="Email" type="email" autoComplete="email" value={email} error={mistakes.email} hint={quote.needsDelivery ? 'We send the order and its news there.' : 'We send the link to your files there.'} onChange={e => setEmail(e.target.value)} />}
          {saved?.length > 0 && <Pick legend="Address" name="saved" value={use} onChange={setUse} options={[...saved.map(a => [a.id, a.label || a.address.name, `${a.address.line1}, ${a.address.city} ${a.address.pin}`]), ['new', 'Another address']]} />}
          {use === 'new' && (quote.needsDelivery
            ? <AddressFields value={who} onChange={setWho} mistakes={mistakes} states={shop.states} />
            : <>
              <Field label="Your name" autoComplete="name" value={who.name} error={mistakes.name} onChange={e => setWho({ ...who, name: e.target.value })} />
              <Field label="State" as="select" value={who.stateCode} error={mistakes.stateCode} hint="For the bill." onChange={e => setWho({ ...who, stateCode: e.target.value })}><option value="">Choose</option>{shop.states.map(s => <option key={s.code} value={s.code}>{s.name}</option>)}</Field>
            </>)}
          {quote.deliveryOptions.length > 1 && <Pick legend="Delivery" name="way" value={quote.deliveryOption} onChange={way => change({ way })} options={quote.deliveryOptions.map(o => [o.id, o.name, `${o.price ? rupees(o.price) : 'Free'}${o.days ? `, about ${o.days} days` : ''}`])} />}
          {quote.needsDelivery && <Field label="Note for us (optional)" as="textarea" rows="2" maxLength="500" value={more.note} onChange={e => setMore({ ...more, note: e.target.value })} />}
          {shop.seller?.gst && <Field label="Your GSTIN, for a business bill (optional)" value={more.gstin} error={mistakes.gstin} maxLength="15" onChange={e => setMore({ ...more, gstin: e.target.value.toUpperCase() })} />}
          <Tick checked={more.ok} aria-invalid={mistakes.ok ? true : undefined} onChange={e => setMore({ ...more, ok: e.target.checked })}>I have read the {policy('terms')} and the {policy('returns')}.</Tick>
          {mistakes.ok && <p className="error" role="alert">{mistakes.ok}</p>}
          <Problem error={refused} />
          {quote.problems.map(p => <p className="error again" key={p}>{p}</p>)}
          <p className="row again"><span>Total{quote.deliveryOption && ', with delivery'}</span><b>{rupees(quote.total)}</b></p>
          <button className="button" disabled={busy || quote.problems.length > 0} aria-busy={busy}>{quote.total > 0 ? `Pay ${rupees(quote.total)}` : 'Order for free'}</button>
          {quote.total > 0 && <p className="hint">You pay in Razorpay’s own window, by UPI, card or net banking. We never see those details.</p>}
        </form>
      </div>
    </>
  );
}

/** The way of a parcel, as the courier told it. */
const Parcel = ({ p }) => (
  <section className="panel">
    <h2>{p.isReturn ? 'Your return' : 'Your parcel'}: {PARCEL[p.status] ?? p.status}</h2>
    <p>{p.courierName}{p.awb && <>, number <b>{p.awb}</b></>}{p.trackingUrl && <>. <a href={p.trackingUrl} target="_blank" rel="noreferrer">Follow it at the courier</a></>}</p>
    {p.news.length > 0 && <ul className="mini-lines">{p.news.slice(0, 8).map((n, i) => <li key={i}><span>{n.words}{n.place && `, ${n.place}`}</span><span>{time(n.at)}</span></li>)}</ul>}
  </section>
);

/** One question before something that can't be taken back. */
function Ask({ label, title, words, need, button, work }) {
  const [open, setOpen] = useState(false);
  const [text, setText] = useState('');
  const [error, setError] = useState(null);
  if (!open) return <button className="plain" onClick={() => setOpen(true)}>{label}</button>;
  return (
    <div className="ask" role="group" aria-label={title}>
      <h3>{title}</h3>
      <p>{words}</p>
      <Field label={need ?? 'Why? (optional)'} as="textarea" rows="2" maxLength="400" value={text} onChange={e => setText(e.target.value)} />
      <Problem error={error} />
      <div className="actions"><Do disabled={need && text.trim().length < 5} onError={setError} work={() => work(text.trim())}>{button}</Do><button className="button line" onClick={() => setOpen(false)}>No, keep it</button></div>
    </div>
  );
}

function Review({ item }) {
  const [stars, setStars] = useState(0);
  const [text, setText] = useState('');
  const [done, setDone] = useState(false);
  const [error, setError] = useState(null);
  if (done) return <p className="rule ok"><Icon name="tick" /><span>Thank you! We look at your review of {item.name} and then show it.</span></p>;
  return (
    <details className="help-me"><summary>Write a review of {item.name}</summary>
      <Pick legend="Stars" name={`stars-${item.id}`} value={stars} onChange={setStars} options={[1, 2, 3, 4, 5].map(n => [n, '★'.repeat(n), ['', 'Bad', 'Not good', 'Fine', 'Good', 'Lovely'][n]])} />
      <Field label="In your words (optional)" as="textarea" rows="3" maxLength="1900" value={text} onChange={e => setText(e.target.value)} hint="Your first name is shown with it. Please don’t name children." />
      <Problem error={error} />
      <Do className="button small" disabled={!stars} onError={setError} work={async () => { await post(`/account/reviews/${item.productId}`, { stars, text }); setDone(true); }}>Send</Do>
    </details>
  );
}

export function Order({ id, query, me }) {
  const token = query.get('t') ?? '';
  const path = `/orders/${encodeURIComponent(id)}`;
  const t = `?t=${encodeURIComponent(token)}`;
  const [order, error, again] = useAnswer(() => call(path + t), [path, t, me?.email]);
  const [refused, setRefused] = useState(null);
  const looks = useRef(0);
  // The bank's answer can take a few seconds: look again, but not for ever.
  useEffect(() => {
    if (!order?.canPay || looks.current >= 6) return undefined;
    const wait = setTimeout(() => { looks.current++; again(); }, 5000);
    return () => clearTimeout(wait);
  }, [order]);
  if (error && !order) return <Empty title="We can’t show this order"><p>{error.message}</p><a className="button" href="#/track">Look for an order</a></Empty>;
  if (!order) return <Wait />;
  const way = wayOf(order);
  const at = way.indexOf(order.status);
  const act = work => async text => { await work(text); again(); };
  const buy = async () => {
    const start = await post(`${path}/pay${t}`);
    await pay(start, order.number, order.token, { ...order.address, email: order.email });
    looks.current = 0;
    again();
  };
  const file = i => link(`${path}/files/${i.id}?t=${encodeURIComponent(order.token)}`);
  return (
    <>
      <Head title={order.expired ? 'This order ran out' : order.status === 'PendingPayment' ? (order.isOffer ? 'Our offer for you' : 'Almost done') : order.status === 'Confirmed' ? 'Thank you! Your order is confirmed' : order.status === 'Delivered' && !order.needsDelivery ? 'Thank you! Your files are ready' : STATUS[order.status]}>
        Order number <b>{order.number}</b>, {day(order.createdAt)}. {order.expired ? 'It was not paid in time, so we gave the things back to the shelf. Nothing was taken.' : 'We send its news to your email.'}
      </Head>
      {order.status === 'PendingPayment' && (
        <section className="panel pay">
          <h2>{order.canPay ? `Pay ${rupees(order.total)}` : 'The time to pay is over'}</h2>
          {order.canPay && <p>We keep the things for you until <b>{time(order.payUntil)}</b>. If you have just paid, this page changes by itself in a moment; please don’t pay twice.</p>}
          <Problem error={refused} />
          {order.canPay && <Do work={buy} onError={setRefused}>Pay {rupees(order.total)}</Do>}
        </section>
      )}
      {order.items.some(i => i.canDownload) && (
        <section className="panel pay">
          <h2>Your files</h2>
          <p>Save the file and print it at home, as often as you like for your own family.</p>
          <div className="actions">{order.items.filter(i => i.canDownload).map(i => <a className="button" key={i.id} href={file(i)} download><Icon name="download" />{i.name}</a>)}</div>
        </section>
      )}
      <div className="builder">
        <div className="stack">
          <section className="panel">
            <h2>Where it is now</h2>
            <ol className="way">
              {at < 0
                ? order.history.filter(h => h.to !== 'PendingPayment').map(h => <li key={h.to + h.at} data-done><Icon name={h.to === 'Cancelled' ? 'close' : 'tick'} /><b>{STATUS[h.to]}</b><span>{day(h.at)}</span></li>)
                : way.map((s, i) => { const h = order.history.findLast(x => x.to === s); return <li key={s} data-done={i <= at} aria-current={i === at ? 'step' : undefined}><Icon name={i <= at ? 'tick' : 'minus'} /><b>{STATUS[s]}</b><span>{h ? day(h.at) : i === 0 ? day(order.createdAt) : ''}</span></li>; })}
            </ol>
            {order.returns.map((r, i) => <p className="rule" key={i}><span>Return: <b>{({ Requested: 'we look at it', Approved: 'agreed', Rejected: 'not possible', Received: 'back with us' })[r.status]}</b>. {r.answer}</span></p>)}
            {order.refunds.map((r, i) => <p className="rule ok" key={i}><span>{rupees(r.amount)} {r.status === 'Processed' ? 'went back the way you paid' : 'is on its way back to you'}, {day(r.createdAt)}.</span></p>)}
            <div className="actions">
              {order.invoice && <a className="button small line" href={link(`${path}/invoice?t=${encodeURIComponent(order.token)}`)}><Icon name="download" />Invoice {order.invoice}</a>}
              <a className="button small line" href={`#/request/help/${order.number}`}>Get help</a>
            </div>
            {order.canCancel && <Ask label="Cancel this order" title="Cancel this order?" words={order.paid > 0 ? `We send ${rupees(order.paid - order.refunded)} back the way you paid.` : 'Nothing was paid.'} button="Yes, cancel it" work={act(reason => post(`${path}/cancel${t}`, { reason }))} />}
            {order.canReturn && <Ask label="Return something" title="Return something" words="Tell us what and why. We answer by email, before you send anything." need="What is wrong?" button="Ask for a return" work={act(reason => post(`${path}/return${t}`, { reason }))} />}
          </section>
          {order.parcels.map((p, i) => <Parcel key={i} p={p} />)}
          {['Delivered', 'PartiallyRefunded'].includes(order.status) && (me
            ? <section className="panel"><h2>How do you like it?</h2>{order.items.filter(i => i.productId).map(i => <Review key={i.id} item={i} />)}</section>
            : <p className="hint"><a href="#/login">Sign in</a> with this order’s email address to write a review.</p>)}
        </div>
        <aside className="panel sum-up">
          <h2>What is in it</h2>
          <ul className="mini-lines">{order.items.map(i => <li key={i.id}><span>{i.quantity} × {i.name}{i.variantName && i.variantName !== i.name && `, ${i.variantName}`}</span><b>{rupees(i.unitPrice * i.quantity)}</b></li>)}</ul>
          {order.discount > 0 && <p className="row"><span>Discount {order.couponCode && !order.couponCode.startsWith('AUTO-') && order.couponCode}</span><b>−{rupees(order.discount)}</b></p>}
          <p className="row"><span>Delivery</span><b>{!order.needsDelivery ? 'None' : order.shipping ? rupees(order.shipping) : 'Free'}</b></p>
          <p className="row all"><span>Total</span><b>{rupees(order.total)}</b></p>
          {order.tax > 0 && <p className="hint">With {rupees(order.tax)} GST inside.</p>}
          {order.needsDelivery && <><h3>Goes to</h3><p>{order.address.name}<br />{order.address.line1}{order.address.line2 && <><br />{order.address.line2}</>}<br />{order.address.city}, {order.address.state} {order.address.pin}<br />{order.address.phone}</p></>}
        </aside>
      </div>
    </>
  );
}

const ENQUIRY = { New: 'We have it', Contacted: 'We wrote to you', Sourcing: 'We are looking for it', Quoted: 'Our offer is ready', Accepted: 'You accepted our offer', Declined: 'We can’t offer this', Closed: 'Closed' };

export function Track({ leave }) {
  const [number, setNumber] = useState('');
  const [contact, setContact] = useState('');
  const [found, setFound] = useState();
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const look = async e => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    setFound(undefined);
    try {
      const hit = await post('/orders/track', { number: number.trim(), contact: contact.trim() });
      if (hit.enquiry) setFound(hit.enquiry); else { leave(place(hit.number, hit.token)); return; }
    } catch (x) { setError(x); }
    setBusy(false);
  };
  return (
    <>
      <Head title="Follow your order">Type the number you got, and the phone number or email you gave.</Head>
      <form className="panel narrow" onSubmit={look}>
        <Field label="Order or request number" value={number} onChange={e => setNumber(e.target.value)} placeholder="DR-… or EN-…" autoCapitalize="characters" maxLength="20" />
        <Field label="Phone number or email" value={contact} onChange={e => setContact(e.target.value)} maxLength="200" />
        <button className="button" disabled={busy || !number.trim() || !contact.trim()} aria-busy={busy}>Look</button>
        <Problem error={error} />
        {found && (
          <div className="stack" role="status">
            <p className="rule ok"><Icon name="tick" /><span>Request {found.number}: <b>{ENQUIRY[found.status]}</b></span></p>
            {found.answer && <p>{found.answer}</p>}
            {found.offer && <a className="button" href={place(found.offer, found.offerToken)}>See our offer</a>}
          </div>
        )}
      </form>
    </>
  );
}
export { place };
