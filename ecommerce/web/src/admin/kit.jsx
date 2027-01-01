// The parts every admin page is made of: lists, forms, dialogs, and the words for the server's names.
import { createContext, useContext, useEffect, useRef, useState } from 'react';
import Icon from './Icon.jsx';
import { call } from '../api.js';
import { Choose } from './Choose.jsx';
import { Do, Field, Problem, Stars, Tick, Wait, useAnswer } from '../pages/bits.jsx';

export { Choose, Do, Field, Icon, Problem, Stars, Tick, Wait, useAnswer };

/** { me, may(permission), say(text) } */
export const Desk = createContext(null);
export const useDesk = () => useContext(Desk);

export const money = n => (n === null || n === undefined ? '–' : `₹${Number(n).toLocaleString('en-IN', { minimumFractionDigits: Number.isInteger(Number(n)) ? 0 : 2, maximumFractionDigits: 2 })}`);
const INDIA = { timeZone: 'Asia/Kolkata' };
export const date = at => (at ? new Date(at).toLocaleDateString('en-IN', { day: 'numeric', month: 'short', year: 'numeric', ...INDIA }) : '–');
export const time = at => (at ? new Date(at).toLocaleString('en-IN', { day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit', ...INDIA }) : '–');
/** Today in India, as "2027-01-31". */
export const today = (back = 0) => new Date(Date.now() - back * 864e5).toLocaleDateString('en-CA', INDIA);

const WORDS = {
  PendingPayment: 'Waiting for payment', AwbGenerated: 'Number given', RtoInitiated: 'Coming back undelivered', RtoDelivered: 'Back undelivered', CancelledSale: 'Sale cancelled', TransferOut: 'Moved out', TransferIn: 'Moved in', Reconciled: 'Counted',
  PhysicalBook: 'Printed book', DigitalBook: 'PDF book', Active: 'On sale', Inactive: 'Off sale', Shown: 'Shown', Percent: 'Percent off', Fixed: 'Rupees off', FreeShipping: 'Free delivery', gift: 'Gift pack', back: 'Tell me when it is back', product: 'About a product', other: 'Something else', help: 'Help or complaint',
};
/** "PartlyReceived" becomes "Partly received". */
export const words = name => WORDS[name] ?? String(name ?? '–').replace(/([a-z])([A-Z])/g, (_, a, b) => `${a} ${b.toLowerCase()}`);
const TONE = {
  ok: ['Active', 'Confirmed', 'Delivered', 'Captured', 'Processed', 'Sent', 'Shown', 'Approved', 'Received', 'Connected', 'Accepted'],
  warn: ['PendingPayment', 'Waiting', 'ReturnRequested', 'Requested', 'New', 'Not tested', 'PartlyReceived', 'DeliveryFailed', 'Pending', 'Draft', 'Quoted'],
  bad: ['Failed', 'Cancelled', 'Rejected', 'Problem', 'RtoInitiated', 'RtoDelivered', 'Declined'],
  info: ['Processing', 'Packed', 'Shipped', 'InTransit', 'OutForDelivery', 'Ordered', 'Contacted', 'Sourcing', 'ShipmentCreated', 'AwbGenerated', 'PickupScheduled', 'Created'],
};
export const Tag = ({ of, children }) => <span className={`tag ${Object.keys(TONE).find(t => TONE[t].includes(of)) ?? 'idle'}`}>{children ?? words(of)}</span>;
export const options = (names, all) => [...(all ? [['', all]] : []), ...names.map(n => [n, words(n)])];

export const Head = ({ title, children, back, tag }) => (
  <div className="head">
    <div>{back && <a className="back" href={back[0]}><Icon name="back" />{back[1]}</a>}<div className="name"><h1 tabIndex={-1}>{title}</h1>{tag}</div></div>
    {children && <div className="actions">{children}</div>}
  </div>
);
export const Tile = ({ icon, area }) => <span className="tile" data-area={area}><Icon name={icon} /></span>;
/** A few choices as buttons, instead of a list that has to be opened. */
export const Chips = ({ label, options: list, value, onChange, children }) => (
  <div className="chips" role="group" aria-label={label}>{list.map(([id, name]) => <button key={id} type="button" className="chip" aria-pressed={id === value} onClick={() => onChange(id)}>{name}</button>)}{children}</div>
);
export const Empty = ({ children, picture = 'friend-girl' }) => <div className="empty"><img src={`../pictures/${picture}.webp`} alt="" /><p>{children}</p></div>;
export const Card = ({ title, children, className = '', ...rest }) => <section className={`card ${className}`} {...rest}>{title && <h2>{title}</h2>}{children}</section>;
/** Names and values below each other. */
export const Facts = ({ rows }) => <dl className="facts">{rows.filter(r => r && r[1] !== null && r[1] !== undefined && r[1] !== '').map(([k, v]) => <div key={k}><dt>{k}</dt><dd>{v}</dd></div>)}</dl>;
/** Where a cell stands when a phone shows the row as a slip: its title, its state at the right, its buttons below, the rest between. */
const PLACE = { Status: 'side-cell', State: 'side-cell', Decision: 'side-cell', Account: 'side-cell', Do: 'do', '': 'do', Pick: 'pick', Picture: 'pic' };
const place = (title, i, all) => PLACE[title] ?? (i === all.findIndex(t => PLACE[t] === undefined) ? 'main' : '');
/** A small table inside a page. plain: many columns of numbers stay a table on a phone too. */
export const Table = ({ head, rows, empty = 'Nothing here yet.', label, plain }) => (rows.length ? (
  <div className="table-box" tabIndex={plain ? 0 : undefined} role={plain ? 'region' : undefined} aria-label={plain ? label ?? head.join(', ') : undefined}><table className={plain ? undefined : 'slips'} aria-label={label}><thead><tr>{head.map(h => <th key={h}>{h}</th>)}</tr></thead><tbody>{rows.map((r, i) => <tr key={i}>{r.map((c, n) => <td key={n} data-label={head[n]} className={place(head[n], n, head)}>{c}</td>)}</tr>)}</tbody></table></div>
) : <p className="none">{empty}</p>);

export function Dialog({ title, onClose, children, wide }) {
  const box = useRef(null);
  useEffect(() => { const it = box.current; it.showModal(); return () => it.close(); }, []);
  return (
    <dialog ref={box} className={wide ? 'wide' : undefined} aria-label={title} onCancel={e => { e.preventDefault(); onClose(); }}>
      <div className="dialog-head"><h2>{title}</h2><button className="round" aria-label="Close" onClick={onClose}><Icon name="close" /></button></div>
      {children}
    </dialog>
  );
}
/** A button that first asks. work gets the text when "ask" is set. */
export function Sure({ label, title, text, yes = label, ask, must, work, done, className = 'button line', danger }) {
  const { say } = useDesk();
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState('');
  const [error, setError] = useState(null);
  return (
    <>
      <button type="button" className={className} onClick={() => { setError(null); setReason(''); setOpen(true); }}>{label}</button>
      {open && (
        <Dialog title={title ?? `${label}?`} onClose={() => setOpen(false)}>
          {text && <p>{text}</p>}
          {ask && <Field label={ask} as="textarea" rows="3" value={reason} onChange={e => setReason(e.target.value)} />}
          <Problem error={error} />
          <div className="actions"><Do className={danger ? 'button danger' : 'button'} disabled={must && !reason.trim()} onError={setError} work={async () => { await work(reason.trim()); setOpen(false); say(done ?? 'Done.'); }}>{yes}</Do><button className="button line" onClick={() => setOpen(false)}>Back</button></div>
        </Dialog>
      )}
    </>
  );
}
/** A button that opens a form in a dialog. children: close => form. */
export function Open({ label, title = label, icon = /^(New|Add|Invite) /.test(label) && 'plus', className = 'button', wide, children }) {
  const [open, setOpen] = useState(false);
  return <><button type="button" className={className} onClick={() => setOpen(true)}>{icon && <Icon name={icon} />}{label}</button>{open && <Dialog title={title} wide={wide} onClose={() => setOpen(false)}>{children(() => setOpen(false))}</Dialog>}</>;
}

const local = at => { if (!at) return ''; const d = new Date(at); return new Date(d - d.getTimezoneOffset() * 6e4).toISOString().slice(0, 16); };
/** The towns of a state, from the master list under Setup. */
function useTowns(state) {
  const [towns] = useAnswer(() => (state ? call(`/admin/towns/names?state=${state}`) : Promise.resolve([])), [state]);
  return towns ?? [];
}
const TownField = ({ state, ...more }) => <Choose free maxLength={80} options={useTowns(state).map(t => [t.name, t.name])} {...more} />;
/** A PIN code. When the town has areas in the master list, they can be chosen here. */
function PinField({ state, town, ...more }) {
  const areas = useTowns(state).find(t => t.name === town)?.areas ?? [];
  return areas.length ? <Choose free maxLength={40} options={areas.map(a => [a.pin, `${a.name}, ${a.pin}`])} {...more} /> : <Field inputMode="numeric" maxLength={6} {...more} value={more.value ?? ''} onChange={e => more.onChange(e.target.value)} />;
}

/** One field of a form. f: [key, label, { type, options, hint, wide, ... }] */
export function Input({ f: [key, label, { type = 'text', options: list, wide, hint, optional, ...more } = {}], value, error, onChange }) {
  const send = v => onChange(v);
  const common = { label, hint, error, ...more };
  let field;
  if (type === 'part') return <h3 className="part wide">{label}</h3>;
  if (type === 'tick') field = <><Tick checked={Boolean(value)} onChange={e => send(e.target.checked)} {...more}>{label}</Tick>{(error || hint) && <p className={error ? 'error' : 'hint'}>{error || hint}</p>}</>;
  else if (type === 'select') field = <Choose {...common} options={list} value={value} onChange={v => send(v || null)} />;
  else if (type === 'town') field = <TownField {...common} value={value} onChange={send} />;
  else if (type === 'pin') field = <PinField {...common} value={value} onChange={send} />;
  else if (type === 'many') field = <fieldset className="many"><legend>{label}</legend>{list.map(([id, name]) => <Tick key={id} checked={(value ?? []).includes(id)} onChange={e => send(e.target.checked ? [...(value ?? []), id] : value.filter(v => v !== id))}>{name}</Tick>)}{(error || hint) && <p className={error ? 'error' : 'hint'}>{error || hint}</p>}</fieldset>;
  else if (type === 'textarea') field = <Field as="textarea" rows="4" {...common} value={value ?? ''} onChange={e => send(e.target.value)} />;
  else if (type === 'number') field = <Field type="number" inputMode="decimal" step="any" min="0" {...common} value={value ?? ''} onChange={e => send(e.target.value === '' ? null : Number(e.target.value))} />;
  else if (type === 'moment') field = <Field type="datetime-local" {...common} value={local(value)} onChange={e => send(e.target.value ? new Date(e.target.value).toISOString() : null)} />;
  else field = <Field type={type} {...common} value={value ?? ''} onChange={e => send(type === 'date' ? e.target.value || null : e.target.value)} />;
  return <div className={wide || ['textarea', 'many'].includes(type) ? 'wide' : undefined}>{field}</div>;
}
/** A whole form. onSave(value) throws what the server refuses. children(value, set) may add more parts. */
export function Form({ fields, start, onSave, button = 'Save', done = 'Saved.', onDone, children }) {
  const { say } = useDesk();
  const [value, setValue] = useState(start);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const here = useRef(true);
  useEffect(() => { here.current = true; return () => { here.current = false; }; }, []);
  const set = part => setValue(now => ({ ...now, ...part }));
  const send = async e => {
    e.preventDefault();
    e.stopPropagation(); // a form in a dialog stands inside another one
    setBusy(true);
    setError(null);
    try {
      const answer = await onSave(value);
      say(done);
      onDone?.(answer);
    } catch (x) { setError(x); }
    if (here.current) setBusy(false);
  };
  const shown = fields.filter(f => f && !(f[2]?.when && !f[2].when(value)));
  const given = more => ({ ...more, ...(typeof more.state === 'function' && { state: more.state(value) }), ...(typeof more.town === 'function' && { town: more.town(value) }) });
  const own = error?.field && shown.some(f => f[0].toLowerCase() === error.field.toLowerCase());
  return (
    <form className="form" onSubmit={send}>
      <div className="fields">{shown.map(([key, label, { when, ...more } = {}]) => <Input key={key} f={[key, label, given(more)]} value={value[key]} error={own && key.toLowerCase() === error.field.toLowerCase() ? error.message : undefined} onChange={v => set({ [key]: v })} />)}</div>
      {children?.(value, set)}
      {!own && <Problem error={error} />}
      <div className="actions"><button className="button" disabled={busy} aria-busy={busy}>{button}</button></div>
    </form>
  );
}

/** A long list from the server: search, filters, pages. columns: [title, (row, reload) => node, className?]; filters: [key, name, choices, buttons?]. A few choices, or buttons = true, show as buttons. */
export function List({ path, columns, filters = [], search, empty = 'Nothing here yet.', query, label, top }) {
  const [ask, setAsk] = useState(() => ({ q: query?.get('q') ?? '', page: 1, ...Object.fromEntries(filters.map(f => [f[0], query?.get(f[0]) ?? ''])) }));
  const [typed, setTyped] = useState(ask.q);
  useEffect(() => { const wait = setTimeout(() => setAsk(a => (a.q === typed ? a : { ...a, q: typed, page: 1 })), 300); return () => clearTimeout(wait); }, [typed]);
  const address = `${path}${path.includes('?') ? '&' : '?'}${new URLSearchParams(Object.entries(ask).filter(([, v]) => v !== ''))}`;
  const [data, error, reload] = useAnswer(() => call(address), [address]);
  const plain = Array.isArray(data);
  const rows = plain ? data.filter(r => !ask.q || JSON.stringify(r).toLowerCase().includes(ask.q.toLowerCase())) : data?.items ?? [];
  const pages = plain || !data ? 1 : Math.max(1, Math.ceil(data.total / data.size));
  const narrowed = ask.q || filters.some(f => ask[f[0]]);
  // A filter's fourth part: its rarer choices, behind "More".
  const [first, ...others] = filters[0]?.[3] || filters[0]?.[2].length <= 6 ? filters : [null, ...filters];
  const pick = key => v => setAsk({ ...ask, [key]: v, page: 1 });
  return (
    <section className="list">
      {(search || filters.length > 0 || top) && (
        <search className="tools">
          {search && <div className="find"><Icon name="search" /><input type="search" aria-label={search} placeholder={search} value={typed} onChange={e => setTyped(e.target.value)} /></div>}
          {first && <Chips label={first[1]} options={first[2]} value={ask[first[0]]} onChange={pick(first[0])}>{first[3]?.length && <Choose pill label="More" options={first[3]} value={first[3].some(([id]) => id === ask[first[0]]) ? ask[first[0]] : ''} onChange={pick(first[0])} />}</Chips>}
          {others.map(([key, name, list]) => <Choose key={key} pill label={name} options={list} value={ask[key]} onChange={pick(key)} />)}
          {top?.(reload)}
        </search>
      )}
      {error ? <div className="none"><Problem error={error} /><button className="button line" onClick={reload}>Try again</button></div>
        : !data ? <Wait />
          : rows.length === 0 ? <Empty picture={narrowed ? 'friend-little' : undefined}>{narrowed ? 'Nothing fits this search.' : empty}</Empty> : (
            <div className="table-box"><table className="slips" aria-label={label}>
              <thead><tr>{columns.map(([title]) => <th key={title}>{title}</th>)}</tr></thead>
              <tbody>{rows.map((row, i) => <tr key={row.id ?? i}>{columns.map(([title, draw, kind], n) => <td key={title} data-label={title} className={`${place(title, n, columns.map(c => c[0]))} ${kind ?? ''}`}>{draw(row, reload)}</td>)}</tr>)}</tbody>
            </table></div>
          )}
      {pages > 1 && <nav className="pager" aria-label="Pages"><button className="button line small" disabled={ask.page <= 1} onClick={() => setAsk({ ...ask, page: ask.page - 1 })}>Back</button><span>Page {ask.page} of {pages}, {data.total} in all</span><button className="button line small" disabled={ask.page >= pages} onClick={() => setAsk({ ...ask, page: ask.page + 1 })}>Next</button></nav>}
    </section>
  );
}
/** Draws a page once its data is here. */
export function Load({ path, keys = [], children }) {
  const [data, error, reload] = useAnswer(() => call(path), [path, ...keys]);
  if (error && !data) return <div className="none"><Problem error={error} /><button className="button line" onClick={reload}>Try again</button></div>;
  if (!data) return <Wait />;
  return children(data, reload);
}
export const go = to => { window.location.hash = to; };
/** Copies a text, for webhook addresses and links. */
export function Copy({ text, label = 'Copy' }) {
  const { say } = useDesk();
  return <button type="button" className="plain" onClick={async () => { try { await navigator.clipboard.writeText(text); say('Copied.'); } catch { say('Copy it by hand, please.'); } }}>{label}</button>;
}
