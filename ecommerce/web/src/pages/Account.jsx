import { useEffect, useState } from 'react';
import Icon from '../Icon.jsx';
import { call, drop, link, post, put } from '../api.js';
import { onSale, rupees } from '../products.js';
import { STATUS, addressWrong } from '../rules.js';
import { Tile } from './Catalogue.jsx';
import { Do, Empty, Field, Head, Problem, Tick, Wait, day, toMistake, useAnswer } from './bits.jsx';

export const NO_ADDRESS = { name: '', phone: '', line1: '', line2: '', city: '', stateCode: '', pin: '' };

export const AddressFields = ({ value, onChange, mistakes, states }) => {
  const field = (id, label, more) => <Field label={label} value={value[id] ?? ''} error={mistakes[id]} onChange={e => onChange({ ...value, [id]: e.target.value })} {...more} />;
  return (
    <>
      {field('name', 'Name', { autoComplete: 'name', maxLength: 100 })}
      {field('phone', 'Mobile number', { type: 'tel', autoComplete: 'tel', inputMode: 'tel', maxLength: 16, hint: 'For the courier.' })}
      {field('line1', 'House and street', { autoComplete: 'address-line1', maxLength: 200 })}
      {field('line2', 'Area or landmark (optional)', { autoComplete: 'address-line2', maxLength: 200 })}
      <div className="grid-fields">
        {field('pin', 'PIN code', { inputMode: 'numeric', autoComplete: 'postal-code', maxLength: 6 })}
        {field('city', 'Town or city', { autoComplete: 'address-level2', maxLength: 80 })}
      </div>
      {field('stateCode', 'State', { as: 'select', children: [<option key="" value="">Choose</option>, ...states.map(s => <option key={s.code} value={s.code}>{s.name}</option>)] })}
    </>
  );
};

const GOOGLE = {
  expired: 'That took too long. Please try again.', cancelled: 'You didn’t finish signing in with Google.', failed: 'Google’s answer couldn’t be checked. Please try again.', blocked: 'This account is closed. Please write to us.',
  used: 'This Google account already belongs to another account here.', unverified: 'Google hasn’t confirmed this email address yet.', link: 'There is already an account with this email address. Sign in with its password first, then connect Google under “My details”.',
};

const Password = ({ label = 'Password', ...rest }) => {
  const [seen, setSeen] = useState(false);
  return <div className="secret"><Field label={label} type={seen ? 'text' : 'password'} maxLength="200" {...rest} /><button type="button" className="plain" aria-pressed={seen} onClick={() => setSeen(!seen)}>{seen ? 'Hide' : 'Show'}</button></div>;
};

/** Signing in, a new account, and asking for a new password: one form. */
export function Login({ query, shop, me, onMe, leave }) {
  const [way, setWay] = useState('in');
  const [v, setV] = useState({ name: '', email: '', password: '' });
  const [stay, setStay] = useState(true);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState(false);
  const to = ['checkout', 'account'].includes(query.get('to')) ? query.get('to') : 'account';
  useEffect(() => { if (me) leave(`#/${to}`); }, [me]);
  const field = id => ({ value: v[id], error: error?.field === id ? error.message : undefined, onChange: e => setV({ ...v, [id]: e.target.value }) });
  const send = async e => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      if (way === 'forgot') { await post('/auth/forgot', { email: v.email }); setSent(true); } else await onMe(await post(way === 'in' ? '/auth/login' : '/auth/register', way === 'in' ? { email: v.email, password: v.password, remember: stay } : v));
    } catch (x) { setError(x); }
    setBusy(false);
  };
  const turn = next => { setWay(next); setError(null); setSent(false); };
  return (
    <>
      <Head title={{ in: 'Sign in', new: 'Make an account', forgot: 'A new password' }[way]}>{{ in: 'See your orders, saved addresses and wish list.', new: 'So your orders and addresses are kept for next time.', forgot: 'We send you a link to choose a new one.' }[way]}</Head>
      <form className="panel narrow" onSubmit={send}>
        {GOOGLE[query.get('google')] && <p className="error" role="alert">{GOOGLE[query.get('google')]}</p>}
        {sent ? <p className="rule ok" role="status"><Icon name="tick" /><span>If there is an account with this address, the link is on its way. Look in the spam folder too.</span></p> : <>
          {way === 'new' && <Field label="Your name" autoComplete="name" required maxLength="100" {...field('name')} />}
          <Field label="Email" type="email" autoComplete="email" required maxLength="200" {...field('email')} />
          {way !== 'forgot' && <Password autoComplete={way === 'in' ? 'current-password' : 'new-password'} required minLength={way === 'new' ? 10 : undefined} hint={way === 'new' ? 'At least 10 characters. A few words together are easy to remember.' : undefined} {...field('password')} />}
          {way === 'in' && <Tick checked={stay} onChange={e => setStay(e.target.checked)}>Stay signed in on this device</Tick>}
          {error && !error.field && <Problem error={error} />}
          <button className="button" disabled={busy} aria-busy={busy}>{{ in: 'Sign in', new: 'Make my account', forgot: 'Send the link' }[way]}</button>
        </>}
        {shop.google && way !== 'forgot' && <a className="button line" href={link('/auth/google/start')}>Go on with Google</a>}
        <div className="actions">
          {way !== 'in' && <button type="button" className="plain" onClick={() => turn('in')}>I have an account</button>}
          {way !== 'new' && <button type="button" className="plain" onClick={() => turn('new')}>Make an account</button>}
          {way === 'in' && <button type="button" className="plain" onClick={() => turn('forgot')}>I forgot my password</button>}
        </div>
      </form>
    </>
  );
}

export function Reset({ query }) {
  const [password, setPassword] = useState('');
  const [error, setError] = useState(null);
  const [done, setDone] = useState(false);
  if (done) return <Empty title="Your new password works"><a className="button" href="#/login">Sign in</a></Empty>;
  return (
    <>
      <Head title="Choose a new password" />
      <form className="panel narrow" onSubmit={async e => { e.preventDefault(); setError(null); try { await post('/auth/reset', { user: query.get('u'), token: query.get('t'), password }); setDone(true); } catch (x) { setError(x); } }}>
        <Password label="New password" autoComplete="new-password" required minLength={10} hint="At least 10 characters." value={password} onChange={e => setPassword(e.target.value)} />
        <Problem error={error} />
        <button className="button">Save it</button>
      </form>
    </>
  );
}

export function Verify({ query, me, onMe }) {
  const [done, error] = useAnswer(() => post('/auth/verify', { user: query.get('u'), token: query.get('t') }).then(() => true), []);
  useEffect(() => { if (done && me) onMe({ ...me, emailConfirmed: true }); }, [done]);
  if (error) return <Empty title="This link doesn’t work"><p>{error.message}</p><a className="button" href="#/account/details">My details</a></Empty>;
  if (!done) return <Wait />;
  return <Empty title="Thank you, your email address is confirmed"><p>Orders you made with this address before now show in your account too.</p><a className="button" href="#/account">My orders</a></Empty>;
}

function Orders() {
  const [page, setPage] = useState(1);
  const [data, error] = useAnswer(() => call(`/account/orders?size=10&page=${page}`), [page]);
  if (error) return <Problem error={error} />;
  if (!data) return <Wait />;
  if (!data.total) return <Empty as="h2" title="No orders yet"><p>When you order something, you find it here.</p><a className="button" href="#/search">See all products</a></Empty>;
  const pages = Math.ceil(data.total / data.size);
  return (
    <>
      <ul className="cards-list">{data.items.map(o => (
        <li className="panel" key={o.number}>
          <h2>{STATUS[o.status]}</h2>
          <p>{o.items.map(i => `${i.quantity} × ${i.name}`).join(', ')}</p>
          <p className="hint">{o.number}, {day(o.createdAt)}</p>
          <div className="actions"><b className="big">{rupees(o.total)}</b><a className="button small line" href={`#/order/${o.number}`} aria-label={`Open order ${o.number}`}>Open</a></div>
        </li>
      ))}</ul>
      {pages > 1 && <nav className="actions pages" aria-label="Pages"><button className="button small line" disabled={page <= 1} onClick={() => setPage(page - 1)}>Newer</button><span>{page} of {pages}</span><button className="button small line" disabled={page >= pages} onClick={() => setPage(page + 1)}>Older</button></nav>}
    </>
  );
}

function Wishes({ shop, buying, wishes, onWish }) {
  const list = onSale().filter(p => wishes.includes(p.productId));
  return list.length
    ? <ul className="tiles">{list.map(p => <Tile key={p.id} p={p} shop={shop} buying={buying} wishes={wishes} onWish={onWish} />)}</ul>
    : <Empty as="h2" title="Your wish list is empty"><p>Tap the heart on a product to keep it here.</p><a className="button" href="#/search">See all products</a></Empty>;
}

function Addresses({ shop }) {
  const [list, error, again] = useAnswer(() => call('/account/addresses'), []);
  const [edit, setEdit] = useState(null);
  const [mistakes, setMistakes] = useState({});
  const [refused, setRefused] = useState(null);
  if (error) return <Problem error={error} />;
  if (!list) return <Wait />;
  const save = async e => {
    e.preventDefault();
    const form = e.currentTarget;
    const bad = addressWrong(edit.address);
    setMistakes(bad);
    if (Object.keys(bad).length) { toMistake(form); return; }
    try {
      await (edit.id ? put(`/account/addresses/${edit.id}`, edit) : post('/account/addresses', edit));
      setEdit(null);
      again();
    } catch (x) { setRefused(x); }
  };
  if (edit) return (
    <form className="panel narrow" noValidate onSubmit={save}>
      <h2>{edit.id ? 'Change the address' : 'A new address'}</h2>
      <Field label="A name for it (optional)" placeholder="Home" maxLength="40" value={edit.label} onChange={e => setEdit({ ...edit, label: e.target.value })} />
      <AddressFields value={edit.address} onChange={address => setEdit({ ...edit, address })} mistakes={mistakes} states={shop.states} />
      <Tick checked={edit.isDefault} onChange={e => setEdit({ ...edit, isDefault: e.target.checked })}>Use this one first</Tick>
      <Problem error={refused} />
      <div className="actions"><button className="button">Save</button><button type="button" className="button line" onClick={() => { setEdit(null); setMistakes({}); }}>Back</button></div>
    </form>
  );
  return (
    <>
      {!list.length && <p className="none">No address saved yet.</p>}
      <ul className="cards-list two">{list.map(a => (
        <li className="panel" key={a.id}>
          <h2>{a.label || a.address.name}{a.isDefault && <span className="sample">First</span>}</h2>
          <p>{a.address.name}<br />{a.address.line1}{a.address.line2 && `, ${a.address.line2}`}<br />{a.address.city}, {a.address.state} {a.address.pin}<br />{a.address.phone}</p>
          <div className="actions"><button className="button small line" onClick={() => setEdit(a)}>Change</button><Do className="plain" onError={setRefused} work={async () => { await drop(`/account/addresses/${a.id}`); again(); }}>Remove</Do></div>
        </li>
      ))}</ul>
      <Problem error={refused} />
      <button className="button add" onClick={() => setEdit({ label: '', isDefault: !list.length, address: NO_ADDRESS })}>Add an address</button>
    </>
  );
}

function Details({ me, onMe, onOut, shop, leave }) {
  const [who, setWho] = useState({ name: me.name, phone: me.phone ?? '' });
  const [secret, setSecret] = useState({ current: '', new: '' });
  const [said, setSaid] = useState({});
  const [sure, setSure] = useState(false);
  const told = (id, words) => setSaid({ [id]: words });
  const result = id => said[id] && (said[id] instanceof Error ? <Problem error={said[id]} /> : <p className="told" role="status">{said[id]}</p>);
  const form = (id, work, words) => async e => { e.preventDefault(); try { await work(); told(id, words); } catch (x) { told(id, x); } };
  return (
    <div className="cards-list two">
      <form className="panel" onSubmit={form('who', async () => onMe(await put('/account/profile', who)), 'Saved.')}>
        <h2>My details</h2>
        <p>{me.email}</p>
        {!me.emailConfirmed && <div className="rule"><span>This email address isn’t confirmed yet. <Do className="plain" work={async () => { await post('/account/verify'); told('who', 'The link is on its way. Look in the spam folder too.'); }} onError={x => x && told('who', x)}>Send the link again</Do></span></div>}
        <Field label="Name" value={who.name} autoComplete="name" maxLength="100" onChange={e => setWho({ ...who, name: e.target.value })} />
        <Field label="Mobile number" type="tel" value={who.phone} autoComplete="tel" maxLength="16" onChange={e => setWho({ ...who, phone: e.target.value })} />
        {result('who')}
        <button className="button small">Save</button>
      </form>
      <form className="panel" onSubmit={form('secret', async () => { await post('/account/password', secret); setSecret({ current: '', new: '' }); onMe({ ...me, hasPassword: true }); }, 'Your new password works. Other devices are signed out.')}>
        <h2>Password</h2>
        {me.hasPassword && <Password label="Present password" autoComplete="current-password" required value={secret.current} onChange={e => setSecret({ ...secret, current: e.target.value })} />}
        <Password label="New password" autoComplete="new-password" required minLength={10} hint="At least 10 characters." value={secret.new} onChange={e => setSecret({ ...secret, new: e.target.value })} />
        {result('secret')}
        <button className="button small">{me.hasPassword ? 'Change it' : 'Set a password'}</button>
      </form>
      {(shop.google || me.google) && (
        <section className="panel">
          <h2>Google</h2>
          <p>{me.google ? 'You can sign in with your Google account.' : 'Connect your Google account, so you can sign in with it.'}</p>
          {result('google')}
          {me.google ? <Do className="button small line" work={async () => onMe(await post('/account/google/unlink'))} onError={x => told('google', x)}>Take it off</Do> : <a className="button small line" href={link('/auth/google/start')}>Connect Google</a>}
        </section>
      )}
      <section className="panel">
        <h2>Leave</h2>
        <Do className="button small line" work={async () => { await post('/auth/logout'); onOut(); leave('#/login'); }}>Sign out</Do>
        {!sure ? <button className="plain" onClick={() => setSure(true)}>Delete my account</button> : (
          <div className="ask" role="group" aria-label="Delete my account">
            <p>Your account, addresses, wish list and reviews are deleted for good. Orders and their invoices stay with us, because tax law asks for them.</p>
            {result('leave')}
            <div className="actions"><Do className="button small" work={async () => { await post('/account/delete'); onOut(); leave('#/login'); }} onError={x => told('leave', x)}>Yes, delete it</Do><button className="button small line" onClick={() => setSure(false)}>No, keep it</button></div>
          </div>
        )}
      </section>
    </div>
  );
}

const TABS = { orders: ['Orders', Orders], wishes: ['Wish list', Wishes], addresses: ['Addresses', Addresses], details: ['My details', Details] };
export function Account({ tab, ...all }) {
  const { me } = all;
  if (me === undefined) return <Wait />;
  if (!me && tab !== 'wishes') return <Login query={new URLSearchParams()} {...all} />;
  const now = TABS[tab] ? tab : 'orders';
  const Now = TABS[now][1];
  return (
    <>
      <Head title={me ? `Hello, ${me.name.split(' ')[0]}` : 'My wish list'} />
      {me && <nav className="tabs" aria-label="My account">{Object.entries(TABS).map(([id, [name]]) => <a key={id} href={`#/account/${id}`} aria-current={id === now ? 'page' : undefined}>{name}</a>)}</nav>}
      <Now {...all} />
    </>
  );
}
