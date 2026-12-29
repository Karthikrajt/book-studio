import { useRef, useState } from 'react';
import Icon from '../Icon.jsx';
import { post } from '../api.js';
import { KINDS, byId, isLive, picture } from '../products.js';
import { isCalm } from '../calm.js';
import { POLICIES, chatLink, today, topicOf, wrong } from '../rules.js';
import { Empty, Field, Head, Problem, Safe, Tick, toMistake } from './bits.jsx';

const TITLES = {
  back: ['Tell me when it is back', 'We write to you once, when it is in stock again.'],
  product: ['Ask for this', 'For a larger number, or when you can’t order it yet.'],
  other: ['Have something else in mind?', 'Tell us, and we look for it. This is not an order, and we can’t promise that we find it.'],
  help: ['Get help', 'Ask a question, or tell us what went wrong.'],
};

/** After sending: the number to follow it with. */
export const Sent = ({ number, children }) => (
  <div className="panel narrow thanks" role="status">
    <h1 tabIndex={-1}>Thank you</h1>
    <p>Your request number is <b>{number}</b>. Keep it to follow your request.</p>
    <p>{children ?? 'You pay nothing, and nothing is ordered yet.'}</p>
    <div className="actions"><a className="button" href="#/search">Back to the shop</a><a className="button line" href="#/track">Follow my request</a></div>
  </div>
);

export function Request({ kind, about, cart, me }) {
  const [q, setQ] = useState({ name: me?.name, contact: me?.email });
  const [mistakes, setMistakes] = useState({});
  const [done, setDone] = useState(null);
  const [state, setState] = useState({});
  const form = useRef(null);
  const type = TITLES[kind] ? kind : 'other';
  const product = byId(about);
  const list = about === 'cart' ? Object.entries(cart).map(([id, n]) => `${n} × ${byId(id)?.name}`) : [];
  if (done) return <Sent number={done} />;
  const field = (id, label, more) => <Field label={label} value={q[id] ?? ''} error={mistakes[id]} onChange={e => setQ({ ...q, [id]: e.target.value })} {...more} />;
  const send = async e => {
    e.preventDefault();
    const bad = { ...wrong({}, q, false), ...(['other', 'help'].includes(type) && !q.text?.trim() && { text: 'Please write a few words.' }), ...(q.date && q.date < today() && { date: 'This date has passed.' }) };
    setMistakes(bad);
    if (Object.keys(bad).length) { toMistake(form.current); return; }
    setState({ busy: true });
    try {
      const details = Object.fromEntries(Object.entries({
        Product: product?.name, Order: type === 'help' ? about : undefined, Things: list.length ? list : undefined, Kind: q.category, Link: q.link, 'How many': q.n, 'Budget in rupees': q.budget, For: q.use, 'Needed by': q.date, 'Was a sample': product?.sample || (list.length > 0 && !isLive()) || undefined,
      }).filter(([, v]) => v));
      const { number } = await post('/enquiries', { kind: type, name: q.name, contact: q.contact, text: q.text ?? '', wantsNews: Boolean(q.news), details });
      setDone(number);
      window.scrollTo(0, 0);
    } catch (error) {
      setMistakes(error.field ? { [error.field]: error.message } : {});
      setState({ error: error.field ? null : error });
    }
  };
  return (
    <>
      <Head title={TITLES[type][0]}>{TITLES[type][1]}</Head>
      <form className="panel narrow" ref={form} noValidate onSubmit={send}>
        {product && <p className="asked"><img src={picture(product)} alt="" /><b>{product.name}</b></p>}
        {list.length > 0 && <ul className="plain-list">{list.map(l => <li key={l}>{l}</li>)}</ul>}
        {type === 'help' && about && <p>About order <b>{about}</b></p>}
        {type === 'other' && <Field label="What kind of thing?" as="select" value={q.category ?? ''} onChange={e => setQ({ ...q, category: e.target.value })}><option value="">Not sure</option>{Object.values(KINDS).map(k => <option key={k.name}>{k.name}</option>)}</Field>}
        {type !== 'back' && field('text', type === 'help' ? 'What happened, or what do you want to know?' : type === 'product' ? 'Notes (optional)' : 'What are you looking for?', { as: 'textarea', rows: 4, maxLength: 1000 })}
        {type === 'other' && field('link', 'A link to something like it (optional)', { type: 'url', inputMode: 'url', maxLength: 500 })}
        {(type === 'product' || type === 'other') && <>
          {!list.length && field('n', 'How many? (optional)', { type: 'number', min: 1, inputMode: 'numeric' })}
          {type === 'other' && field('budget', 'Budget for all, in rupees (optional)', { type: 'number', min: 1, inputMode: 'numeric' })}
          {type === 'product' && <Field label="What is it for?" as="select" value={q.use ?? ''} onChange={e => setQ({ ...q, use: e.target.value })}><option value="">Not sure</option><option>Return gifts</option><option>For one child</option></Field>}
          {field('date', 'When do you need it? (optional)', { type: 'date', min: today() })}
        </>}
        {field('name', 'Your name', { autoComplete: 'name', maxLength: 100 })}
        {field('contact', 'Phone number or email', { autoComplete: 'tel', maxLength: 200 })}
        {type !== 'help' && <Tick checked={Boolean(q.news)} onChange={e => setQ({ ...q, news: e.target.checked })}>You may also write to me about new books and gifts (optional).</Tick>}
        <Safe>We use your details only to answer you.</Safe>
        <Problem error={state.error} />
        <button className="button" disabled={state.busy} aria-busy={state.busy}>Send</button>
      </form>
    </>
  );
}

export function Help({ shop }) {
  const [text, setText] = useState('');
  const [topic, setTopic] = useState(null);
  const answers = useRef(null);
  const words = text.toLowerCase().split(/\s+/).filter(Boolean);
  const found = shop.faqs.filter(f => (words.length ? words.every(w => `${f.group} ${f.ask} ${f.answer}`.toLowerCase().includes(w)) : !topic || f.group === topic));
  const groups = [...new Set(found.map(f => f.group))];
  // A tile shows its own questions, and pressed again all of them. A search always looks through everything.
  const choose = group => {
    setText('');
    setTopic(group === topic ? null : group);
    if (group !== topic) requestAnimationFrame(() => answers.current?.scrollIntoView({ block: 'nearest', behavior: isCalm() ? 'instant' : 'smooth' }));
  };
  return (
    <>
      <div className="panel help-top">
        <Head title="How can we help you?">Find answers about books, gifts, orders and more.</Head>
        <search className="help-search"><Icon name="search" /><input type="search" aria-label="Search your question" placeholder="Search your question…" value={text} onChange={e => { setText(e.target.value); setTopic(null); }} /></search>
        <div className="topics" role="group" aria-label="Topics">
          {[...new Set(shop.faqs.map(f => f.group))].map(topicOf).map(t => <button type="button" key={t.group} data-look={t.look} aria-pressed={topic === t.group} onClick={() => choose(t.group)}><Icon name={t.icon} />{t.short}</button>)}
        </div>
      </div>
      <div className="questions" ref={answers}>
        {groups.map(g => <section key={g}><h2>{g}</h2>{found.filter(f => f.group === g).map(f => <details key={f.id}><summary>{f.ask}</summary><p>{f.answer}</p></details>)}</section>)}
        {!groups.length && <p role="status">No question fits these words. Try other words, or ask us below.</p>}
        {topic && <button type="button" className="plain" onClick={() => setTopic(null)}>Show all questions</button>}
      </div>
      <section className="panel help-more">
        <h2>Still have a question?</h2>
        {shop.whatsApp && <a className="button whatsapp" href={chatLink(shop.whatsApp, 'help')} target="_blank" rel="noreferrer"><Icon name="chat" />Chat with us on WhatsApp</a>}
        <div className="actions">
          <a className={shop.whatsApp ? 'button line' : 'button'} href="#/request/help">Ask us or complain</a>
          <a className="button line" href="#/track">Follow my order</a>
          <a className="button line" href="#/request/other">Ask for something else</a>
        </div>
      </section>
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
  const approved = shop.policies[id];
  return (
    <>
      <Head title={title} />
      <div className="panel policy">
        {!approved && <p className="rule"><Icon name="lock" /><span><b>Draft.</b> The owner has not approved this text yet, so it is not a promise.</span></p>}
        {(approved ?? text).split('\n').filter(Boolean).map((line, i) => <p key={i}>{line}</p>)}
        {!approved && <p className="hint">Still to be decided: {open}</p>}
      </div>
      <nav className="all-policies" aria-label="All policies">{Object.entries(POLICIES).map(([key, [name]]) => <a key={key} href={`#/policy/${key}`} aria-current={key === id ? 'page' : undefined}>{name}</a>)}</nav>
    </>
  );
}
