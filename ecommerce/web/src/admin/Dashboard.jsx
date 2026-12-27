import { useState } from 'react';
import { call, link, post } from '../api.js';
import { Card, Do, Field, Head, Load, Problem, Table, Wait, money, time, today, useAnswer, useDesk, words } from './kit.jsx';

const SPANS = [['0', 'Today', 0, 0], ['7', 'Last 7 days', 6, 0], ['30', 'Last 30 days', 29, 0], ['90', 'Last 90 days', 89, 0], ['365', 'Last 365 days', 364, 0], ['own', 'Choose the days']];
/** Chooses a time. Gives [from, to]. */
export function useSpan() {
  const [span, setSpan] = useState('30');
  const [own, setOwn] = useState([today(29), today()]);
  const at = SPANS.find(s => s[0] === span);
  const days = span === 'own' ? own : [today(at[2]), today(at[3])];
  const picker = (
    <div className="tools">
      <Field label="Time" as="select" value={span} onChange={e => { setOwn(days); setSpan(e.target.value); }}>{SPANS.map(([id, name]) => <option key={id} value={id}>{name}</option>)}</Field>
      {span === 'own' && <><Field label="From" type="date" max={own[1]} value={own[0]} onChange={e => e.target.value && setOwn([e.target.value, own[1]])} /><Field label="To" type="date" min={own[0]} value={own[1]} onChange={e => e.target.value && setOwn([own[0], e.target.value])} /></>}
    </div>
  );
  return [days, picker];
}

const short = d => new Date(`${d}T00:00`).toLocaleDateString('en-IN', { day: 'numeric', month: 'short' });
/** Long times are shown in weeks, so that every bar can still be seen. */
const inGroups = days => {
  const size = days.length > 92 ? 7 : 1;
  const groups = [];
  for (let i = 0; i < days.length; i += size) {
    const part = days.slice(i, i + size);
    groups.push({ name: size === 1 ? short(part[0].day) : `${short(part[0].day)} to ${short(part.at(-1).day)}`, value: part.reduce((n, d) => n + d.value, 0), orders: part.reduce((n, d) => n + d.orders, 0) });
  }
  return groups;
};
/** A round number at or above the highest bar. */
const roof = n => { if (n <= 0) return 1; const step = 10 ** Math.floor(Math.log10(n)); return [1, 2, 2.5, 5, 10].map(f => f * step).find(f => f >= n); };
export function Bars({ days, title }) {
  const [on, setOn] = useState(null);
  const groups = inGroups(days);
  const top = roof(Math.max(...groups.map(g => g.value), 0));
  if (!groups.some(g => g.value > 0)) return <p className="none">No sales in this time.</p>;
  return (
    <>
      <div className="plot" role="group" aria-label={title}>
        {[[0, 1], [50, 0.5], [100, 0]].map(([y, part]) => <span key={y} className="axis" style={{ top: 190 * (y / 100) }} aria-hidden="true">{money(Math.round(top * part))}</span>)}
        <div className="bars" onMouseLeave={() => setOn(null)}>
          {groups.map((g, i) => (
            <button key={g.name} type="button" className="bar-hit" aria-label={`${g.name}: ${money(g.value)}, ${g.orders} orders`} onMouseEnter={() => setOn(i)} onFocus={() => setOn(i)} onBlur={() => setOn(null)} onClick={() => setOn(i)}>
              <i style={{ height: g.value > 0 ? `max(2px, ${(g.value / top) * 100}%)` : 0 }} />
            </button>
          ))}
          {on !== null && groups[on] && <span className="tip" style={{ left: `clamp(60px, ${((on + 0.5) / groups.length) * 100}%, calc(100% - 60px))` }}>{groups[on].name}: <b>{money(groups[on].value)}</b>, {groups[on].orders === 1 ? '1 order' : `${groups[on].orders} orders`}</span>}
        </div>
        <div className="ends" aria-hidden="true"><span>{groups[0].name}</span>{groups.length > 1 && <span>{groups.at(-1).name}</span>}</div>
      </div>
      <details><summary>Show as a table</summary><Table label={title} head={['Time', 'Sales', 'Orders']} rows={groups.map(g => [g.name, money(g.value), g.orders])} /></details>
    </>
  );
}
const Ranks = ({ list, empty, show = money, name = n => n }) => {
  const top = Math.max(...list.map(l => l.value), 1);
  return list.length ? <ul className="ranks">{list.map(l => <li key={l.name}><p><span>{name(l.name)}</span><b>{show(l.value)}</b></p><i style={{ width: `${(l.value / top) * 100}%` }} /></li>)}</ul> : <p className="none">{empty}</p>;
};

export default function Dashboard() {
  const { may } = useDesk();
  const [[from, to], picker] = useSpan();
  const [data, error, reload] = useAnswer(() => call(`/admin/dashboard?from=${from}&to=${to}`), [from, to]);
  const n = data?.numbers;
  const tile = (name, value, to_, need) => (may(need) && to_ ? <a className="tile" href={`#/${to_}`}><span>{name}</span><b>{value}</b></a> : <div className="tile"><span>{name}</span><b>{value}</b></div>);
  return (
    <>
      <Head title="Dashboard">{picker}</Head>
      {error ? <><Problem error={error} /><button className="button line" onClick={reload}>Try again</button></> : !n ? <Wait /> : <>
        {!data.open && (
          <Card title="The shop isn’t open for orders yet">
            {data.missing.length > 0 ? <><p>Still missing:</p><ul className="log">{data.missing.map(m => <li key={m}>{m}</li>)}</ul></> : <p>Everything needed is there.</p>}
            {may('settings.edit') && <a className="button line" href="#/store">Store settings</a>}
          </Card>
        )}
        <div className="tiles">
          {tile('Sales, paid', money(n.sales), 'orders', 'orders.view')}{tile('Orders', n.orders, 'orders', 'orders.view')}{tile('One order, on average', money(n.averageOrder))}{tile('Money sent back', money(n.refunds), 'refunds', 'payments.view')}{tile('New customers', n.newCustomers, 'customers', 'customers.view')}
        </div>
        <Card title="Sales by day"><Bars days={n.byDay} title="Sales by day" /></Card>
        <Card title="To do now">
          <div className="tiles">
            {tile('Orders to pack', n.toPack, 'orders?status=Confirmed', 'orders.view')}{tile('Waiting for payment', n.waitingForPayment, 'orders?status=PendingPayment', 'orders.view')}{tile('On the way', n.onTheWay, 'orders?status=Shipped', 'orders.view')}{tile('Returns asked for', n.returnRequests, 'returns?status=Requested', 'orders.view')}
            {tile('Failed payments', n.failedPayments, 'payments?status=Failed', 'payments.view')}{tile('Low stock', n.lowStock, 'inventory?only=low', 'inventory.edit')}{tile('Out of stock', n.outOfStock, 'inventory?only=out', 'inventory.edit')}{tile('New books to look at', n.newBooks, 'books?decision=Waiting', 'books.review')}
            {tile('New enquiries', n.newEnquiries, 'enquiries?status=New', 'customers.view')}{tile('Reviews to look at', n.reviewsWaiting, 'reviews?status=Waiting', 'reviews.edit')}
          </div>
        </Card>
        <div className="cols">
          <Card title="Best sellers"><Ranks list={n.topProducts} empty="Nothing sold in this time." /></Card>
          <Card title="Sales by category"><Ranks list={n.byCategory} empty="Nothing sold in this time." /></Card>
          <Card title="Orders by status"><Ranks list={n.byStatus} empty="No orders in this time." show={v => v} name={words} /></Card>
        </div>
      </>}
    </>
  );
}

export function Notices() {
  const { setUnread } = useDesk();
  return (
    <Load path="/admin/notices">{(data, reload) => (
      <>
        <Head title="Notifications">{data.unread > 0 && <Do className="button line" work={async () => { await post('/admin/notices/read'); setUnread(0); reload(); }}>Mark all as read</Do>}</Head>
        <Card>{data.items.length ? <ul className="log">{data.items.map(n => <li key={n.id} style={n.readAt ? undefined : { borderColor: 'var(--primary)' }}><b>{n.kind}{!n.readAt && ' (new)'}</b><span>{n.message} {n.link?.startsWith('#/') && <a href={n.link}>Open</a>}</span><small>{time(n.at)}</small></li>)}</ul> : <p className="none">Nothing yet. New orders, failed payments and low stock show here.</p>}</Card>
      </>
    )}</Load>
  );
}

const cell = v => (typeof v === 'number' ? v.toLocaleString('en-IN', { maximumFractionDigits: 2 }) : /^\d{4}-\d\d-\d\dT/.test(v ?? '') ? time(v) : words(v ?? '–'));
export function Reports({ query }) {
  const [kind, setKind] = useState(query.get('kind') ?? 'sales');
  const [[from, to], picker] = useSpan();
  const [kinds] = useAnswer(() => call('/admin/reports'), []);
  const [data, error, reload] = useAnswer(() => call(`/admin/reports/${kind}?from=${from}&to=${to}`), [kind, from, to]);
  return (
    <>
      <Head title="Reports"><a className="button line" href={link(`/admin/reports/${kind}/csv?from=${from}&to=${to}`)}>Download for Excel (CSV)</a></Head>
      <Card>
        <div className="tools"><Field label="Report" as="select" value={kind} onChange={e => setKind(e.target.value)}>{(kinds ?? []).map(k => <option key={k.key} value={k.key}>{k.title}</option>)}</Field>{picker}</div>
        {error ? <><Problem error={error} /><button className="button line" onClick={reload}>Try again</button></> : !data ? <Wait /> : <>
          {data.note && <p className="hint">{data.note}</p>}
          <Table label={data.title} head={data.columns} rows={data.rows.map(r => r.map(cell))} empty="Nothing in this report for this time." />
        </>}
      </Card>
    </>
  );
}
