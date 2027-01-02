import { useEffect, useRef, useState } from 'react';
import { Sent } from './Info.jsx';
import Icon from '../Icon.jsx';
import { post } from '../api.js';
import { byId, isLive, picture, rupees } from '../products.js';
import { CHARGES, CUSTOM_FROM, EMPTY_GIFT, MOST_BOOKS, THEMES, addOns, fit, giftBooks, giftDetails, giftWrong, left, packing, priceGift, surpriseText, today, wrong } from '../rules.js';
import { Field, Head, Pick, Problem, Safe, Tick, day, toMistake } from './bits.jsx';

const DRAFT = 'dhiruv-gift';
const STEPS = ['Books', 'Design', 'Add-ons', 'Packing', 'Dates', 'Check'];
const readDraft = () => {
  try { return fit({ ...EMPTY_GIFT, ...JSON.parse(sessionStorage.getItem(DRAFT)) }).gift; } catch { return EMPTY_GIFT; }
};

/** The most add-ons that fit a budget for one pack, dearest first. */
function advise(shop, start, budget) {
  let gift = { ...start, addons: [], surprise: 'none', pouch: true };
  if (priceGift(shop, gift).each > budget) gift = { ...gift, pouch: false };
  for (const p of addOns().filter(a => left(shop, a.id) >= start.books).sort((a, b) => b.price - a.price))
    if (priceGift(shop, { ...gift, addons: [...gift.addons, p.id] }).each <= budget) gift = { ...gift, addons: [...gift.addons, p.id] };
  return priceGift(shop, gift).each <= budget ? gift : null;
}

export default function Builder({ shop }) {
  const [gift, setGift] = useState(readDraft);
  const [at, setAt] = useState(0);
  const [told, setTold] = useState([]);
  const [budget, setBudget] = useState('');
  const [who, setWho] = useState({});
  const [mistakes, setMistakes] = useState({});
  const top = useRef(null);
  const bar = useRef(null);
  const form = useRef(null);
  const moved = useRef(false);
  const [sending, setSending] = useState(false);
  const [refused, setRefused] = useState(null);
  const [done, setDone] = useState(null);
  useEffect(() => { try { sessionStorage.setItem(DRAFT, JSON.stringify(gift)); } catch { /* the pack then lasts until the page closes */ } }, [gift]);
  useEffect(() => { if (moved.current) { bar.current.scrollIntoView(); top.current.focus({ preventScroll: true }); } }, [at]);

  const books = giftBooks();
  if (!books.length) return <><Head title="Build a gift pack">Our gift books are not ready yet.</Head><a className="button" href="#/request/other">Tell us what you need</a></>;
  const set = part => {
    const next = fit({ ...gift, ...part });
    setGift(next.gift);
    setTold(next.told);
    setMistakes({});
  };
  const price = priceGift(shop, gift);
  const free = gift.books >= CUSTOM_FROM;
  const go = to => { moved.current = true; setAt(to); };
  const next = () => {
    const bad = giftWrong(shop, gift);
    const here = at === 4 ? { event: bad.event, need: bad.need } : at === 0 || at === 2 ? { stock: bad.stock } : {};
    const real = Object.fromEntries(Object.entries(here).filter(([, v]) => v));
    setMistakes(real);
    if (Object.keys(real).length) toMistake(form.current); else go(at + 1);
  };
  const send = async () => {
    const bad = { ...giftWrong(shop, gift), ...wrong(shop, who, true) };
    setMistakes(bad);
    if (Object.keys(bad).length) { toMistake(form.current); return; }
    setSending(true);
    setRefused(null);
    try {
      const { number } = await post('/enquiries', { kind: 'gift', name: who.name, contact: who.contact, text: gift.notes || `${gift.books} gift packs, needed by ${day(gift.need)}`, details: giftDetails(shop, gift, who) });
      try { sessionStorage.removeItem(DRAFT); } catch { /* nothing was kept */ }
      setDone(number);
    } catch (error) { setRefused(error); }
    setSending(false);
  };
  const help = () => {
    const idea = advise(shop, { ...gift, book: gift.book }, Number(budget));
    if (idea) { setGift(fit(idea).gift); setTold(['We chose a pack that fits your budget. Change anything you like.']); }
    else setTold(['No pack fits this budget yet. Try a little more, or tell us what you need.']);
  };
  const person = (id, label, more) => <Field label={label} value={who[id] ?? ''} error={mistakes[id]} onChange={e => setWho({ ...who, [id]: e.target.value })} {...more} />;

  const look = <div className="pack-look" aria-hidden="true">
    {gift.pouch && <img src="./pictures/mini-potli.webp" alt="" />}<img src={picture(byId(gift.book))} alt="" />{gift.addons.map(id => <img key={id} src={picture(byId(id))} alt="" />)}
  </div>;

  if (done) return <Sent number={done}>We check the things and the date, then send you an offer with the real price. You pay only when you accept it.</Sent>;
  return (
    <>
      <Head title="Build a gift pack">One pack for every guest. You see the price change as you choose.</Head>
      <ol ref={bar} className="steps-bar" aria-label="Steps">
        {STEPS.map((name, i) => <li key={name} data-done={i < at}><button aria-current={i === at ? 'step' : undefined} disabled={i > at} onClick={() => go(i)}><i>{i + 1}</i><span>{name}</span></button></li>)}
      </ol>
      <div className="builder">
        <form ref={form} className="panel" noValidate onSubmit={e => { e.preventDefault(); if (at < 5) next(); else send(); }}>
          <h2 ref={top} tabIndex={-1}>{['How many books?', 'Make it your own', 'Pick little add-ons', 'How shall we pack it?', 'When is the party?', 'Is everything right?'][at]}</h2>
          <p className="told" role="status">{told.join(' ')}</p>
          {at === 0 && <>
            <Field label="Number of books, one for each guest" type="number" inputMode="numeric" min="1" max={MOST_BOOKS} key={gift.books} defaultValue={gift.books} onBlur={e => Number(e.target.value) !== gift.books && set({ books: Number(e.target.value) })} onKeyDown={e => e.key === 'Enter' && set({ books: Number(e.target.value) })} />
            <div className="quick">{[10, 20, 26, 30, 50].map(n => <button type="button" key={n} aria-pressed={gift.books === n} onClick={() => set({ books: n })}>{n}</button>)}</div>
            <Pick wide legend="Which book?" name="book" value={gift.book} onChange={book => set({ book })} options={books.map(b => [b.id, b.name, `${rupees(b.price)} each`, picture(b)])} />
            <details className="help-me"><summary>Help me choose by budget</summary>
              <Field label="Budget for one pack, in rupees" type="number" inputMode="numeric" min="1" value={budget} onChange={e => setBudget(e.target.value)} />
              <button type="button" className="button small line" disabled={!(Number(budget) > 0)} onClick={help}>Choose for me</button>
            </details>
          </>}
          {at === 1 && <>
            <p className={free ? 'rule ok' : 'rule'}><Icon name={free ? 'tick' : 'lock'} /><span>Available for orders of {CUSTOM_FROM} books or more. {free ? 'Your order qualifies.' : `You have ${gift.books}. Your books come with our standard design and blank lines for the birthday child’s name and the guest’s name.`}</span></p>
            <Pick legend={CHARGES.theme[0]} name="theme" disabled={!free} value={gift.theme} onChange={theme => set({ theme })} options={[['', 'Standard design', 'no extra charge'], ...THEMES.map(t => [t, t, `+ ${rupees(shop.charges.theme)}`])]} />
            <fieldset className="ticks" disabled={!free}><legend>Print on the book</legend>
              <Tick checked={gift.name} onChange={e => set({ name: e.target.checked })}>{CHARGES.name[0]} (+ {rupees(shop.charges.name)})</Tick>
              <Tick checked={gift.photo} onChange={e => set({ photo: e.target.checked })}>{CHARGES.photo[0]} (+ {rupees(shop.charges.photo)})</Tick>
            </fieldset>
            {(gift.name || gift.photo) && <p className="hint">We ask for the name and the photo only after we accept your order, and only with a parent’s permission.</p>}
          </>}
          {at === 2 && <fieldset className="ticks pictures"><legend>Each pack gets one of these (you can skip this)</legend>
            {addOns().map(p => {
              const short = left(shop, p.id) < gift.books;
              return <Tick key={p.id} checked={gift.addons.includes(p.id)} disabled={short && !gift.addons.includes(p.id)} onChange={e => set({ addons: e.target.checked ? [...gift.addons, p.id] : gift.addons.filter(a => a !== p.id) })}>
                <img src={picture(p)} alt="" /><b>{p.name}</b><em>{short ? `Only ${left(shop, p.id)} left` : `+ ${rupees(p.price)}`}</em></Tick>;
            })}
          </fieldset>}
          {at === 3 && <>
            <Pick legend="Packing" name="pouch" value={gift.pouch} onChange={pouch => set({ pouch })} options={[[true, CHARGES.pouch[0], `+ ${rupees(shop.charges.pouch)}`], [false, CHARGES.cover[0], `+ ${rupees(shop.charges.cover)}`]]} />
            {look}
            <p className="hint">{packing(gift)} The real packing may look a little different.</p>
            <Pick wide legend={`${CHARGES.wrap[0]} (+ ${rupees(shop.charges.wrap)})`} name="surprise" value={gift.surprise} onChange={surprise => set({ surprise })} options={[['none', 'No surprise'], ['us', 'Dhi-Ruv chooses'], ...[gift.book, ...gift.addons].map(id => [id, `Wrap: ${byId(id).name}`])]} />
            <p className="hint">We wrap one thing that is already in the pack. It is not an extra gift.</p>
          </>}
          {at === 4 && <>
            <Field label="Date of the party (if there is one)" type="date" min={today()} value={gift.event} error={mistakes.event} onChange={e => set({ event: e.target.value })} />
            <Field label="Date you need the gifts" type="date" min={today()} value={gift.need} error={mistakes.need} onChange={e => set({ need: e.target.value })} hint="We check this date before we make you an offer." />
            <Field label="Anything else? (optional)" as="textarea" rows="3" maxLength="600" value={gift.notes} onChange={e => set({ notes: e.target.value })} />
          </>}
          {at === 5 && <>
            <dl className="facts">
              {[['Books', `${gift.books} × ${byId(gift.book).name}`], ['Design', gift.theme || 'Standard design'], ['Printed on it', ['', 'Name', 'Photo', 'Name and photo'][gift.name + 2 * gift.photo] || 'Blank lines for the names'], ['Add-ons', gift.addons.map(id => byId(id).name).join(', ') || 'None'], ['Packing', packing(gift)], ['Surprise', surpriseText(gift)], ['Party', gift.event ? day(gift.event) : 'No date'], ['Needed by', gift.need ? day(gift.need) : '']].map(([name, value]) => <div key={name}><dt>{name}</dt><dd>{value}</dd></div>)}
            </dl>
            <Safe>We use your details only to answer you and to make the offer.</Safe>
            <div className="grid-fields">
              {person('name', 'Your name', { autoComplete: 'name' })}
              {person('contact', 'Phone number or email', { autoComplete: 'tel' })}
            </div>
            {person('address', 'Address', { as: 'textarea', rows: 3, autoComplete: 'street-address' })}
            {person('pin', 'PIN code', { inputMode: 'numeric', maxLength: 6, autoComplete: 'postal-code' })}
            <p className="hint">This is an enquiry, not an order. You pay nothing now. We check the stock and the date, then make you an offer.</p>
          </>}
          <Problem error={refused} />
          {mistakes.stock && <p className="error" role="alert">{mistakes.stock}</p>}
          {/* On a phone this stays at the bottom of the screen, with the price; on a computer the price stands on the right. */}
          <div className="buy-bar pack-bar">
            <p className="price"><span><b>{rupees(price.each)}</b> a pack</span>{gift.books} packs {rupees(price.goods)}</p>
            {at > 0 && <button type="button" className="button line" onClick={() => go(at - 1)}>Back</button>}
            <button className="button" disabled={sending} aria-busy={sending}>{at < 5 ? 'Next' : 'Send enquiry'}</button>
          </div>
        </form>
        <aside className="panel sum-up" aria-label="Price">
          <h2>One pack{!isLive() && <> <span className="sample">Sample prices</span></>}</h2>
          {look}
          <ul>{price.rows.map(([name, each]) => <li key={name}><span>{name}</span><b>{rupees(each)}</b></li>)}</ul>
          <p className="row"><span>One pack</span><b>{rupees(price.each)}</b></p>
          <p className="row all" role="status"><span>{gift.books} packs</span><b>{rupees(price.goods)}</b></p>
          <p className="hint">Our estimate, without delivery. Our offer has the exact price.</p>
        </aside>
      </div>
    </>
  );
}
