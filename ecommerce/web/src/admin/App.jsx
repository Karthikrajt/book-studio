import { useEffect, useMemo, useRef, useState } from 'react';
import { ApiError, call, link, post } from '../api.js';
import { Card, Desk, Do, Field, Form, Head, Icon, Problem, Wait, go } from './kit.jsx';
import Dashboard, { Notices, Reports } from './Dashboard.jsx';
import { Books, Categories, Product, Products, Taxes } from './Goods.jsx';
import { Moves, Purchase, Purchases, Stock, Suppliers, Warehouses } from './Stock.jsx';
import { Invoices, Order, Orders, Payments, Refunds, Returns, Shipments } from './Sales.jsx';
import { Customers, Enquiries, Reviews, Roles, Team } from './People.jsx';
import { Codes, Connections, Content, Delivery, Emails, Health, Log, SignInRules, Store, Templates } from './Setup.jsx';

/** The menu. [address, name, page, the permission it needs] */
const MENU = {
  Today: [['', 'Dashboard', Dashboard, 'dashboard.view'], ['notices', 'Notifications', Notices], ['reports', 'Reports', Reports, 'reports.view']],
  Sales: [['orders', 'Orders', Orders, 'orders.view'], ['returns', 'Returns', Returns, 'orders.view'], ['shipments', 'Shipments', Shipments, 'orders.view'], ['payments', 'Payments', Payments, 'payments.view'], ['refunds', 'Refunds', Refunds, 'payments.view'], ['invoices', 'Invoices', Invoices, 'orders.view']],
  Catalogue: [['books', 'Books from Book Studio', Books, 'books.review'], ['products', 'Products', Products, 'catalog.edit'], ['categories', 'Categories', Categories, 'catalog.edit']],
  Stock: [['inventory', 'Inventory', Stock, 'inventory.edit'], ['moves', 'Stock transactions', Moves, 'inventory.edit'], ['warehouses', 'Warehouses', Warehouses, 'inventory.edit'], ['suppliers', 'Suppliers', Suppliers, 'purchasing.edit'], ['purchases', 'Purchase orders', Purchases, 'purchasing.edit']],
  Customers: [['customers', 'Customers', Customers, 'customers.view'], ['enquiries', 'Enquiries', Enquiries, 'customers.view'], ['reviews', 'Reviews', Reviews, 'reviews.edit'], ['coupons', 'Coupons', Codes, 'marketing.edit'], ['promotions', 'Promotions', Codes, 'marketing.edit']],
  Setup: [['store', 'Store settings', Store, 'settings.edit'], ['delivery', 'Shipping charges', Delivery, 'settings.edit'], ['taxes', 'GST and taxes', Taxes, 'tax.edit'], ['content', 'Policies and home page', Content, 'content.edit'], ['templates', 'Email templates', Templates, 'content.edit'], ['emails', 'Emails sent', Emails, 'content.edit'],
    ['integrations', 'Integration settings', Connections, 'integrations.edit'], ['health', 'Integration health', Health, 'integrations.edit'], ['sign-in', 'Authentication settings', SignInRules, 'settings.edit'], ['team', 'User management', Team, 'users.edit'], ['roles', 'Roles and permissions', Roles, 'users.edit'], ['log', 'Audit log', Log, 'audit.view']],
};
const DEEP = { orders: [Order, 'orders.view'], products: [Product, 'catalog.edit'], purchases: [Purchase, 'purchasing.edit'] };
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

export default function App() {
  const [me, setMe] = useState(undefined);
  const [down, setDown] = useState(null);
  const [page, setPage] = useState(pageNow);
  const [open, setOpen] = useState(false);
  const [note, setNote] = useState(null);
  const [unread, setUnread] = useState(0);
  const main = useRef(null);
  const refresh = async () => {
    setDown(null);
    try { setMe(await call('/admin/me')); } catch (error) { if (error instanceof ApiError && error.status === 401) setMe(null); else setDown(error); }
  };
  useEffect(() => { refresh(); }, []);
  useEffect(() => {
    const look = () => { setPage(pageNow()); setOpen(false); window.scrollTo(0, 0); };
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
  const out = async () => { try { await post('/admin/auth/logout'); } catch { /* the cookie is gone or the server is */ } setMe(null); go('/'); };

  const [address, after] = page.split('?');
  const query = new URLSearchParams(after);
  const [name, one] = address.split('/');
  if (name === 'reset') return <Reset query={query} />;
  if (down) return <Gate title="Shop admin"><Problem error={down} /><button className="button" onClick={refresh}>Try again</button></Gate>;
  if (me === undefined) return <Gate title="Shop admin"><Wait /></Gate>;
  if (!me) return <SignIn onIn={refresh} query={query} />;
  if (me.codeNeeded) return <Code onIn={refresh} onOut={out} />;

  const menu = Object.entries(MENU).map(([group, links]) => [group, links.filter(l => desk.may(l[3]))]).filter(([, links]) => links.length);
  const all = Object.values(MENU).flat();
  const draw = () => {
    if (name === 'me' || me.mustSetUpCode) return <Own me={me} refresh={refresh} />;
    const [, title, Page, need] = one && DEEP[name] ? ['', '', ...DEEP[name]] : all.find(l => l[0] === (name === 'login' ? '' : name)) ?? [];
    if (!Page) return <><Head title="There is no such page" /><a href="#/">Go to the start</a></>;
    if (!desk.may(need)) {
      const first = menu.flatMap(([, links]) => links).find(l => l[0]);
      return <><Head title={name ? 'Your role doesn’t open this page' : `Hello, ${me.name}`} />{first && <p><a href={`#/${first[0]}`}>Go to {first[1]}</a></p>}</>;
    }
    return <Page key={page} title={title} name={name} id={one} query={query} />;
  };
  return (
    <Desk.Provider value={desk}>
      <div className="desk">
        <aside className="side" data-open={open} id="side">
          <a className="brand" href="#/">Dhi-Ruv’s shop<small>Admin</small></a>
          <nav aria-label="Admin">{menu.map(([group, links]) => (
            <div key={group}><h2>{group}</h2>{links.map(([to, text]) => <a key={to} href={`#/${to}`} aria-current={to === name || (to === '' && name === 'login') ? 'page' : undefined}>{text}{to === 'notices' && unread > 0 && <span className="count">{unread}</span>}</a>)}</div>
          ))}</nav>
        </aside>
        {open && <button className="shade" aria-label="Close the menu" onClick={() => setOpen(false)} />}
        <div>
          <header className="bar">
            <button className="icon-button burger" aria-label="Menu" aria-expanded={open} aria-controls="side" onClick={() => setOpen(!open)}><Icon name={open ? 'close' : 'menu'} /></button>
            <b>{me.name}</b>
            <a className="plain" href="../" target="_blank" rel="noreferrer">See the shop</a>
            <a className="icon-button" href="#/me" aria-label="My account"><Icon name="person" /></a>
            <button className="plain" onClick={out}>Sign out</button>
          </header>
          <main ref={main}>{draw()}</main>
        </div>
      </div>
      <div className="toast" role="status">{note}</div>
    </Desk.Provider>
  );
}
