import { useRef, useState } from 'react';
import Icon from '../Icon.jsx';
import { KINDS, byId } from '../products.js';
import { POLICIES, askRequest, today, wrong } from '../rules.js';
import { Demo, Empty, Field, Head, Tick, toMistake } from './bits.jsx';

const TITLES = {
  back: ['Tell me when it is back', 'We write to you once, when it is in stock again.'],
  product: ['Request this product', 'For a larger number, or when it is out of stock.'],
  other: ['Have something else in mind?', 'Tell us, and we look for it. This is not an order, and we can’t promise that we find it.'],
  help: ['Get help', 'Ask a question, or tell us what went wrong.'],
};

export function Request({ kind, about, shop, change }) {
  const [q, setQ] = useState({});
  const [mistakes, setMistakes] = useState({});
  const [done, setDone] = useState(null);
  const form = useRef(null);
  const type = TITLES[kind] ? kind : 'other';
  const product = byId(about);
  if (done) return (
    <div className="panel narrow thanks" role="status">
      <h1 tabIndex={-1}>Thank you</h1>
      <p>Your request number is <b>{done}</b>. You pay nothing, and nothing is ordered yet.</p>
      <div className="actions"><a className="button" href="#/search">Back to the shop</a><a className="button line" href="#/track">Follow my request</a></div>
    </div>
  );
  const field = (id, label, more) => <Field label={label} value={q[id] ?? ''} error={mistakes[id]} onChange={e => setQ({ ...q, [id]: e.target.value })} {...more} />;
  const send = e => {
    e.preventDefault();
    const bad = { ...wrong(shop, q, false), ...(['other', 'help'].includes(type) && !q.text?.trim() && { text: 'Please write a few words.' }), ...(q.date && q.date < today() && { date: 'This date has passed.' }) };
    setMistakes(bad);
    if (Object.keys(bad).length) { toMistake(form.current); return; }
    const sent = askRequest(shop, { ...q, kind: type, about: product?.id ?? about ?? '' });
    change(() => sent.shop);
    setDone(sent.id);
    window.scrollTo(0, 0);
  };
  return (
    <>
      <Head title={TITLES[type][0]}>{TITLES[type][1]}</Head>
      <form className="panel narrow" ref={form} noValidate onSubmit={send}>
        {product && <p className="asked"><img src={`./pictures/${product.picture ?? product.id}.webp`} alt="" /><b>{product.name}</b></p>}
        {type === 'help' && about && <p>About order <b>{about}</b></p>}
        <Demo>This is a demo. Please use made-up details: they stay in this browser and are not sent to us.</Demo>
        {type === 'other' && <Field label="What kind of thing?" as="select" value={q.category ?? ''} onChange={e => setQ({ ...q, category: e.target.value })}><option value="">Not sure</option>{Object.values(KINDS).map(k => <option key={k.name}>{k.name}</option>)}</Field>}
        {type !== 'back' && field('text', type === 'help' ? 'What happened, or what do you want to know?' : type === 'product' ? 'Notes (optional)' : 'What are you looking for?', { as: 'textarea', rows: 4, maxLength: 1000 })}
        {type === 'other' && field('link', 'A link to something like it (optional)', { type: 'url', inputMode: 'url' })}
        {(type === 'product' || type === 'other') && <>
          {field('n', 'How many? (optional)', { type: 'number', min: 1, inputMode: 'numeric' })}
          {type === 'other' && field('budget', 'Budget for all, in rupees (optional)', { type: 'number', min: 1, inputMode: 'numeric' })}
          {type === 'product' && <Field label="What is it for?" as="select" value={q.use ?? ''} onChange={e => setQ({ ...q, use: e.target.value })}><option value="">Not sure</option><option>Return gifts</option><option>For one child</option></Field>}
          {field('date', 'When do you need it? (optional)', { type: 'date', min: today() })}
        </>}
        {field('name', 'Your name', { autoComplete: 'name' })}
        {field('contact', 'Phone number or email', { autoComplete: 'tel' })}
        {type !== 'help' && <Tick checked={Boolean(q.news)} onChange={e => setQ({ ...q, news: e.target.checked })}>You may also write to me about new books and gifts (optional).</Tick>}
        <button className="button">Send</button>
      </form>
    </>
  );
}

export function Help({ shop }) {
  const [text, setText] = useState('');
  const words = text.toLowerCase().split(/\s+/).filter(Boolean);
  const found = shop.faqs.filter(f => words.every(w => `${f.group} ${f.ask} ${f.answer}`.toLowerCase().includes(w)));
  const groups = [...new Set(found.map(f => f.group))];
  return (
    <>
      <Head title="Help and questions">Short answers for parents.</Head>
      <search className="filters"><label className="search">Search the questions<input type="search" value={text} onChange={e => setText(e.target.value)} /></label></search>
      <div className="questions">
        {groups.map(g => <section key={g}><h2>{g}</h2>{found.filter(f => f.group === g).map(f => <details key={f.id}><summary>{f.ask}</summary><p>{f.answer}</p></details>)}</section>)}
        {!groups.length && <p role="status">No question fits these words.</p>}
      </div>
      <div className="actions help-ways">
        <a className="button" href="#/request/help">Ask us or complain</a>
        <a className="button line" href="#/track">Follow my order</a>
        <a className="button line" href="#/request/other">Ask for something else</a>
      </div>
    </>
  );
}

export const About = () => (
  <>
    <Head title="About us">Two little brothers. Endless adventures!</Head>
    <div className="about-us">
      <img src="./pictures/brothers.webp" alt="Dishu holds a gift, and Ruva reads a book" width="540" height="760" />
      <div>
        <p>Dhi-Ruv’s Adventure makes books about two little brothers, Dishu and Ruva. In our first book they go on a Kaanum Pongal picnic with their family.</p>
        <p>We are also getting return gifts ready for birthdays and festivals, so every little guest goes home happy.</p>
        <h2>What matters to us</h2>
        <ul className="gets"><li>Our own characters, never borrowed ones</li><li>Paper, crayons and play, away from the screen</li><li>Prices you can see before you choose</li></ul>
        <div className="actions"><a className="button" href="#/books">See our books</a><a className="button line" href="#/gift-builder">Build a gift pack</a></div>
      </div>
    </div>
  </>
);

export function Policy({ id, shop }) {
  if (!POLICIES[id]) return <Empty title="We can’t find this page"><a className="button" href="#/help">Go to help</a></Empty>;
  const [title, text, open] = POLICIES[id];
  return (
    <>
      <Head title={title} trail={[['Help', '#/help']]} />
      <div className="panel policy">
        <p className="rule"><Icon name="lock" /><span><b>Draft.</b> The owner has not approved this text yet, so it is not a promise.</span></p>
        {(shop.policies[id] ?? text).split('\n').filter(Boolean).map((line, i) => <p key={i}>{line}</p>)}
        {!shop.policies[id] && <p className="hint">Still to be decided: {open}</p>}
      </div>
      <nav className="all-policies" aria-label="All policies">{Object.entries(POLICIES).map(([key, [name]]) => <a key={key} href={`#/policy/${key}`} aria-current={key === id ? 'page' : undefined}>{name}</a>)}</nav>
    </>
  );
}
