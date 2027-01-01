import { useEffect, useMemo, useRef, useState } from 'react';
import { ApiError, call, link, post } from '../api.js';
import { install, isApp } from './install.js';
import { forgetDevice } from './push.jsx';
import { Card, Desk, Do, Field, Form, Head, Icon, Problem, Tile, Wait, go } from './kit.jsx';
import Dashboard, { Notices, Reports } from './Dashboard.jsx';
import { Books, Categories, Product, Products, Taxes } from './Goods.jsx';
import { Moves, Purchase, Purchases, Stock, Suppliers, Warehouses } from './Stock.jsx';
import { Invoices, Order, Orders, Payments, Refunds, Returns, Shipments } from './Sales.jsx';
import { Places, Towns } from './Places.jsx';
import { Customer, Customers, Enquiries, Reviews, Roles, Team } from './People.jsx';
import { Codes, Connections, Content, Delivery, Emails, Health, Log, SignInRules, Store, Templates } from './Setup.jsx';
import NewYear from './NewYear.jsx';

/** Setup, in the groups its page shows. */
const SETUP = [
  ['Your shop', [
    ['store', 'Store details', Store, 'settings.edit', 'shop', 'Your business, suppliers, open or close'],
    ['delivery', 'Delivery and returns', Delivery, 'settings.edit', 'truck', 'Charges, free delivery, days to return'],
    ['places', 'States, cities and places', Places, 'settings.edit', 'pin', 'The lists every address takes its towns from'],
    ['content', 'Policies and home page', Content, 'content.edit', 'page', 'Your texts, questions and answers'],
    ['new-year', 'New Year', NewYear, 'marketing.edit', 'star', 'The countdown and the celebration on the first screen'],
    ['taxes', 'GST and taxes', Taxes, 'tax.edit', 'percent', 'Codes and rates from your accountant'],
  ]],
  ['Connections and email', [
    ['integrations', 'Connections', Connections, 'integrations.edit', 'plug', 'Razorpay, couriers, Google, email'],
    ['health', 'Health check', Health, 'integrations.edit', 'pulse', 'Is everything working?'],
    ['templates', 'Email texts', Templates, 'content.edit', 'mail', 'What buyers and the team receive'],
    ['emails', 'Emails sent', Emails, 'content.edit', 'list', 'What went out, and what failed'],
  ]],
  ['Team and sign-in', [
    ['team', 'Team', Team, 'users.edit', 'team', 'Invite people and give them roles'],
    ['roles', 'Roles', Roles, 'users.edit', 'key', 'What each role may do'],
    ['sign-in', 'Sign-in rules', SignInRules, 'settings.edit', 'lock', 'Codes and Google addresses'],
    ['log', 'Who changed what', Log, 'audit.view', 'list', 'Every change, with name and time'],
  ]],
];
/** The five rooms, and what is in each: [address, name, page, the permission it needs, icon, one line for the Setup page] */
const ROOMS = [
  ['home', 'Home', 'home', [['', 'Home', Dashboard, 'dashboard.view'], ['notices', 'Notifications', Notices], ['reports', 'Reports', Reports, 'reports.view']]],
  ['orders', 'Orders', 'bag', [['orders', 'Orders', Orders, 'orders.view'], ['returns', 'Returns', Returns, 'orders.view'], ['shipments', 'Parcels', Shipments, 'orders.view'], ['payments', 'Payments', Payments, 'payments.view'], ['refunds', 'Refunds', Refunds, 'payments.view'], ['invoices', 'Invoices', Invoices, 'orders.view']]],
  ['goods', 'Products', 'box', [['products', 'Products', Products, 'catalog.edit'], ['books', 'Books from Book Studio', Books, 'books.review'], ['inventory', 'Stock', Stock, 'inventory.edit'], ['categories', 'Categories', Categories, 'catalog.edit'], ['purchases', 'Purchase orders', Purchases, 'purchasing.edit'], ['suppliers', 'Suppliers', Suppliers, 'purchasing.edit'], ['warehouses', 'Warehouses', Warehouses, 'inventory.edit'], ['moves', 'Stock history', Moves, 'inventory.edit']]],
  ['people', 'Customers', 'people', [['customers', 'Customers', Customers, 'customers.view'], ['enquiries', 'Enquiries', Enquiries, 'customers.view'], ['reviews', 'Reviews', Reviews, 'reviews.edit'], ['coupons', 'Coupons', Codes, 'marketing.edit'], ['promotions', 'Promotions', Codes, 'marketing.edit']]],
  ['setup', 'Setup', 'tools', SETUP.flatMap(([, links]) => links)],
];
/** Only for a shop that also buys from others: a tick in Store details. */
const BUYING = ['suppliers', 'purchases'];
/** Pages behind a page. */
const DEEP = { orders: [Order, 'orders.view'], products: [Product, 'catalog.edit'], purchases: [Purchase, 'purchasing.edit'], customers: [Customer, 'customers.view'], places: [Towns, 'settings.edit'] };
const GOOGLE = {
  expired: 'That took too long. Please try again.', cancelled: 'You didn’t finish signing in with Google.', failed: 'Google’s answer couldn’t be checked. Please try again.', blocked: 'This account is closed.',
  'not-allowed': 'This Google account isn’t on the team. Ask a Super Admin to invite you.', unverified: 'Google hasn’t confirmed this email address yet.', used: 'This Google account belongs to another account here.', link: 'Sign in with your password first.',
};
const pageNow = () => window.location.hash.replace(/^#\/?/, '');

const Gate = ({ title, children }) => <main className="gate"><img src="../pictures/logo-wide.webp" alt="Dhi-Ruv’s Adventure" width="560" height="218" /><Card><h1>{title}</h1>{children}</Card></main>;

function SignIn({ onIn, query }) {
  const [forgot, setForgot] = useState(false);
  const [sent, setSent] = useState(false);
  const [v, setV] = useState({ email: '', password: '' });
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const [google, setGoogle] = useState(false);
  useEffect(() => { call('/admin/auth/options').then(o => setGoogle(o.google), () => {}); }, []);
  // Came in through Book Studio, in another window or app: this one is signed in too, so it goes on by itself.
  useEffect(() => {
    const look = () => { if (document.visibilityState === 'visible') call('/admin/me').then(onIn, () => {}); };
    document.addEventListener('visibilitychange', look);
    return () => document.removeEventListener('visibilitychange', look);
  }, []);
  const send = async e => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try { if (forgot) { await post('/admin/auth/forgot', { email: v.email }); setSent(true); } else { await post('/admin/auth/login', v); await onIn(); return; } } catch (x) { setError(x); }
    setBusy(false);
  };
  return (
    <Gate title={forgot ? 'A new password' : 'Shop admin'}>
      {GOOGLE[query.get('google')] && !error && <p className="error" role="alert">{GOOGLE[query.get('google')]}</p>}
      <form className="form" onSubmit={send}>
        {sent ? <p className="good" role="status">If this address is on the team, a link is on its way.</p> : <>
          <Field label="Email" type="email" autoComplete="username" required value={v.email} onChange={e => setV({ ...v, email: e.target.value })} />
          {!forgot && <Field label="Password" type="password" autoComplete="current-password" required value={v.password} onChange={e => setV({ ...v, password: e.target.value })} />}
          <Problem error={error} />
          <button className="button" disabled={busy} aria-busy={busy}>{forgot ? 'Send the link' : 'Sign in'}</button>
        </>}
      </form>
      {google && !forgot && <a className="button line" href={link('/auth/google/start?for=admin')}>Go on with Google</a>}
      {!forgot && <a className="button line" href="../studio/shop-admin">Owner: come in through Book Studio</a>}
      <button className="plain" onClick={() => { setForgot(!forgot); setSent(false); setError(null); }}>{forgot ? 'Back to signing in' : 'I forgot my password'}</button>
    </Gate>
  );
}

function Code({ onIn, onOut }) {
  const [code, setCode] = useState('');
  const [error, setError] = useState(null);
  return (
    <Gate title="Your code">
      <form className="form" onSubmit={async e => { e.preventDefault(); setError(null); try { await post('/admin/auth/code', { code }); await onIn(); } catch (x) { setError(x); } }}>
        <Field label="The 6 digits from your authenticator app" inputMode="numeric" autoComplete="one-time-code" autoFocus required value={code} onChange={e => setCode(e.target.value)} />
        <Problem error={error} />
        <button className="button">Go on</button>
      </form>
      <button className="plain" onClick={onOut}>Use another account</button>
    </Gate>
  );
}

function Reset({ query }) {
  const [password, setPassword] = useState('');
  const [state, setState] = useState({});
  return (
    <Gate title="Choose your password">
      {state.done ? <><p className="good" role="status">Your password works now.</p><a className="button" href="#/">Sign in</a></> : (
        <form className="form" onSubmit={async e => { e.preventDefault(); try { await post('/admin/auth/reset', { user: query.get('u'), token: query.get('t'), password }); setState({ done: true }); } catch (error) { setState({ error }); } }}>
          <Field label="New password" type="password" autoComplete="new-password" minLength={10} required hint="At least 10 characters." value={password} onChange={e => setPassword(e.target.value)} />
          <Problem error={state.error} />
          <button className="button">Save it</button>
        </form>
      )}
    </Gate>
  );
}

function Own({ me, refresh }) {
  const [setup, setSetup] = useState(null);
  const [error, setError] = useState(null);
  const code = [['code', 'The 6 digits from the app', { inputMode: 'numeric', autoComplete: 'one-time-code', required: true }]];
  return (
    <>
      <Head title="My account" />
      {me.mustSetUpCode && <p className="warnings">This shop asks every team member for an authenticator code. Set yours up here first; the other pages open after that.</p>}
      <div className="cols">
        <Card title="Authenticator app">
          {me.twoFactorEnabled ? <>
            <p className="good">On. Signing in asks for a code from your phone.</p>
            <details><summary>Switch it off</summary><Form fields={code} start={{ code: '' }} button="Switch off" done="Switched off." onSave={v => post('/admin/own/code/off', v)} onDone={refresh} /></details>
          </> : setup ? <>
            <p>Scan this with Google Authenticator or a similar app, then type the code it shows.</p>
            <img className="qr" src={setup.picture} alt="QR code for your authenticator app" />
            <p className="hint">Or type this key: <b>{setup.key}</b></p>
            <Form fields={code} start={{ code: '' }} button="Switch on" done="Your authenticator is on." onSave={v => post('/admin/own/code/confirm', v)} onDone={() => { setSetup(null); refresh(); }} />
          </> : <>
            <p>A code from your phone keeps others out, even if they know your password.</p>
            <Problem error={error} />
            <Do onError={setError} work={async () => setSetup(await post('/admin/own/code/start'))}>Set it up</Do>
          </>}
        </Card>
        <Card title="Password">
          <Form key={me.hasPassword} fields={[me.hasPassword && ['current', 'Present password', { type: 'password', autoComplete: 'current-password', required: true, wide: true }], ['new', 'New password', { type: 'password', autoComplete: 'new-password', required: true, minLength: 10, hint: 'At least 10 characters.', wide: true }]]}
            start={{ current: '', new: '' }} button={me.hasPassword ? 'Change it' : 'Set a password'} done="Your new password works." onSave={v => post('/admin/own/password', v)} onDone={refresh} />
        </Card>
      </div>
    </>
  );
}

/** Everything that is set once, and the way out. On a phone it is also the page behind "Setup" in the bar. */
function Setup({ links, me, out }) {
  const [answer, setAnswer] = useState(null);
  const groups = SETUP.map(([title, all]) => [title, all.filter(l => links.includes(l))]);
  return (
    <>
      <Head title="Setup" />
      {groups.map(([title, pages]) => (title === 'Team and sign-in' || pages.length > 0) && (
        <section className="group" key={title}>
          <h2>{title}</h2>
          <div className="jobs three">
            {pages.map(([to, name, , , icon, line]) => <a className="job" key={to} href={`#/${to}`}><Tile icon={icon} area="setup" /><span>{name}<small>{line}</small></span></a>)}
            {title === 'Team and sign-in' && <a className="job" href="#/me"><Tile icon="person" area="setup" /><span>My account<small>{me.email}</small></span></a>}
          </div>
        </section>
      ))}
      <section className="group">
        <h2>This device</h2>
        <div className="jobs three">
          <a className="job" href="../" target="_blank" rel="noreferrer"><Tile icon="eye" area="goods" /><span>See the shop<small>As your customers see it</small></span></a>
          {!isApp() && <button className="job" onClick={async () => setAnswer(await install())}><Tile icon="download" area="setup" /><span>Install as an app<small>Its own icon on your phone or computer</small></span></button>}
        </div>
        <p role="status" hidden={!answer}>{answer}</p>
      </section>
      <div><button className="button line" onClick={out}><Icon name="out" />Sign out</button></div>
    </>
  );
}

export default function App() {
  const [me, setMe] = useState(undefined);
  const [down, setDown] = useState(null);
  const [page, setPage] = useState(pageNow);
  const [note, setNote] = useState(null);
  const [unread, setUnread] = useState(0);
  const main = useRef(null);
  const refresh = async () => {
    setDown(null);
    try { setMe(await call('/admin/me')); } catch (error) { if (error instanceof ApiError && error.status === 401) setMe(null); else setDown(error); }
  };
  useEffect(() => { refresh(); }, []);
  useEffect(() => {
    const look = () => { setPage(pageNow()); window.scrollTo(0, 0); };
    window.addEventListener('hashchange', look);
    return () => window.removeEventListener('hashchange', look);
  }, []);
  useEffect(() => { if (!note) return undefined; const wait = setTimeout(() => setNote(null), 4000); return () => clearTimeout(wait); }, [note]);
  const inside = me && !me.codeNeeded && !me.mustSetUpCode;
  useEffect(() => {
    if (!inside) return undefined;
    // An expired sign-in shows here too: the next answer is 401.
    const look = () => call('/admin/notices').then(n => setUnread(n.unread), e => { if (e.status === 401) setMe(null); });
    look();
    const every = setInterval(look, 60_000);
    return () => clearInterval(every);
  }, [inside, page]);
  useEffect(() => { document.title = `${main.current?.querySelector('h1')?.textContent ?? 'Shop'} | Shop admin`; });

  const desk = useMemo(() => ({ me, may: p => !p || Boolean(me?.permissions?.includes(p)), say: setNote, refresh, setUnread }), [me]);
  const out = async () => { try { await forgetDevice(); } catch { /* signing out matters more */ } try { await post('/admin/auth/logout'); } catch { /* the cookie is gone or the server is */ } setMe(null); go('/'); };

  const [address, after] = page.split('?');
  const query = new URLSearchParams(after);
  const [name, one] = address.split('/');
  if (name === 'reset') return <Reset query={query} />;
  if (down) return <Gate title="Shop admin"><Problem error={down} /><button className="button" onClick={refresh}>Try again</button></Gate>;
  if (me === undefined) return <Gate title="Shop admin"><Wait /></Gate>;
  if (!me) return <SignIn onIn={refresh} query={query} />;
  if (me.codeNeeded) return <Code onIn={refresh} onOut={out} />;

  const rooms = ROOMS.map(([id, text, icon, links]) => ({ id, text, icon, links: links.filter(l => desk.may(l[3]) && (me.buysFromSuppliers || !BUYING.includes(l[0]))) })).filter(r => r.links.length || r.id === 'setup');
  const start = name === 'login' ? '' : name;
  const room = ROOMS.find(([id, , , links]) => id === start || links.some(l => l[0] === start))?.[0] ?? 'setup';
  const here = rooms.find(r => r.id === room);
  const first = r => (r.id === 'setup' ? 'setup' : r.links[0][0]);
  const draw = () => {
    if (name === 'me' || me.mustSetUpCode) return <Own me={me} refresh={refresh} />;
    if (name === 'setup') return <Setup links={here.links} me={me} out={out} />;
    const [, title, Page, need] = one && DEEP[name] ? ['', '', ...DEEP[name]] : ROOMS.flatMap(r => r[3]).find(l => l[0] === start) ?? [];
    if (!Page) return <><Head title="There is no such page" /><p><a href="#/">Go home</a></p></>;
    if (BUYING.includes(name) && !me.buysFromSuppliers) return <><Head title="Suppliers are switched off" /><p>Everything in the shop counts as your own. To buy from others, tick “We also buy from suppliers” in <a href="#/store">Store details</a>.</p></>;
    if (!desk.may(need)) {
      const other = rooms.flatMap(r => r.links).find(l => l[0]);
      return <><Head title={name ? 'Your role doesn’t open this page' : `Hello, ${me.name}`} />{other && <p><a href={`#/${other[0]}`}>Go to {other[1]}</a></p>}</>;
    }
    return <Page key={page} title={title} name={name} id={one} query={query} />;
  };
  const badge = unread > 0 && <span className="count">{unread}<span className="unseen"> new</span></span>;
  return (
    <Desk.Provider value={desk}>
      <div className="desk" data-area={room}>
        <aside className="side">
          <a href="#/"><img src="../pictures/logo-wide.webp" alt="Dhi-Ruv’s Adventure, to the start" width="560" height="218" /></a>
          <nav aria-label="Admin">{rooms.map(r => (
            <div key={r.id}>
              <a className="room" href={`#/${first(r)}`} aria-current={first(r) === start ? 'page' : r.id === 'setup' && room === 'setup' && name !== 'me' ? 'true' : undefined}><Tile icon={r.icon} area={r.id} />{r.text}</a>
              {r.id !== 'setup' && <ul hidden={r.id !== room}>{r.links.filter(l => l[0] !== first(r)).map(([to, text]) => <li key={to}><a href={`#/${to}`} aria-current={to === start ? 'page' : undefined}>{text}{to === 'notices' && badge}</a></li>)}</ul>}
            </div>
          ))}</nav>
          <div className="foot"><a href="../" target="_blank" rel="noreferrer"><Icon name="eye" />See the shop</a><a href="#/me" aria-current={name === 'me' ? 'page' : undefined}><Icon name="person" />{me.name}</a><button className="plain" onClick={out}>Sign out</button></div>
        </aside>
        <div>
          <header className="top">
            <a href="#/"><img src="../pictures/logo-wide.webp" alt="Dhi-Ruv’s Adventure, to the start" width="560" height="218" /></a>
            <a className="round" href="#/notices" aria-label={unread > 0 ? `Notifications, ${unread} new` : 'Notifications'}><Icon name="bell" />{unread > 0 && <span className="count" aria-hidden="true">{unread}</span>}</a>
            <a className="round face" href="#/me" aria-label={`My account: ${me.name}`}>{(me.name || me.email).trim()[0].toUpperCase()}</a>
          </header>
          <main ref={main}>
            {room !== 'setup' && here?.links.length > 1 && !one && <nav className="rooms" aria-label={here.text}>{here.links.map(([to, text]) => <a key={to} className="chip" href={`#/${to}`} aria-current={to === start ? 'page' : undefined} ref={el => { if (el && to === start) el.parentElement.scrollLeft = el.offsetLeft - 60; }}>{text}</a>)}</nav>}
            {room === 'setup' && !one && !['setup', 'me'].includes(name) && <a className="back" href="#/setup"><Icon name="back" />Setup</a>}
            {draw()}
          </main>
        </div>
        <nav className="dock" aria-label="Main">{rooms.map(r => <a key={r.id} href={`#/${first(r)}`} data-area={r.id} aria-current={r.id === room ? 'page' : undefined}><span><Icon name={r.icon} /></span>{r.text}</a>)}</nav>
      </div>
      <div className="toast" role="status">{note}</div>
    </Desk.Provider>
  );
}
