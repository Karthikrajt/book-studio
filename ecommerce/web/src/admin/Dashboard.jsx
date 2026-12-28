import { useState } from 'react';
import { call, link, post } from '../api.js';
import { PushCard } from './push.jsx';
import { Card, Chips, Choose, Do, Empty, Field, Head, Icon, Load, Problem, Table, Tile, Wait, money, time, today, useAnswer, useDesk, words } from './kit.jsx';

const SPANS = [['0', 'Today', 0, 0], ['7', '7 days', 6, 0], ['30', '30 days', 29, 0], ['90', '90 days', 89, 0], ['365', 'A year', 364, 0], ['own', 'Other days']];
/** Chooses a time. Gives [from, to]. */
export function useSpan() {
  const [span, setSpan] = useState('30');
  const [own, setOwn] = useState([today(29), today()]);
  const at = SPANS.find(s => s[0] === span);
  const days = span === 'own' ? own : [today(at[2]), today(at[3])];
  const picker = (
    <div className="stack">
      <Chips label="Time" options={SPANS} value={span} onChange={id => { setOwn(days); setSpan(id); }} />
      {span === 'own' && <div className="fields"><Field label="From" type="date" max={own[1]} value={own[0]} onChange={e => e.target.value && setOwn([e.target.value, own[1]])} /><Field label="To" type="date" min={own[0]} value={own[1]} onChange={e => e.target.value && setOwn([own[0], e.target.value])} /></div>}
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
const orders = n => (n === 1 ? '1 order' : `${n} orders`);
/** Sales with their total; touching a bar shows that day instead. */
export function Bars({ days, title, total, count }) {
  const [on, setOn] = useState(null);
  const groups = inGroups(days);
  const top = roof(Math.max(...groups.map(g => g.value), 0));
  const day = on !== null && groups[on];
  return (
    <>
      <div className="sum"><p>{day ? day.name : 'Paid sales'}<strong>{money(day ? day.value : total)}</strong></p><p>{orders(day ? day.orders : count)}</p></div>
      {groups.some(g => g.value > 0) && <>
        <div className="plot" role="group" aria-label={title}>
          {[[0, 1], [50, 0.5], [100, 0]].map(([y, part]) => <span key={y} className="axis" style={{ top: 170 * (y / 100) }} aria-hidden="true">{money(Math.round(top * part))}</span>)}
          <div className="bars" onMouseLeave={() => setOn(null)}>
            {groups.map((g, i) => (
              <button key={g.name} type="button" className="bar-hit" data-on={on === i || undefined} aria-label={`${g.name}: ${money(g.value)}, ${orders(g.orders)}`} onMouseEnter={() => setOn(i)} onFocus={() => setOn(i)} onBlur={() => setOn(null)} onClick={() => setOn(i)}>
                <i style={{ height: g.value > 0 ? `max(3px, ${(g.value / top) * 100}%)` : 0 }} />
              </button>
            ))}
          </div>
          <div className="ends" aria-hidden="true"><span>{groups[0].name}</span>{groups.length > 1 && <span>{groups.at(-1).name}</span>}</div>
        </div>
        <details><summary>Show as a table</summary><Table label={title} head={['Time', 'Sales', 'Orders']} rows={groups.filter(g => g.orders || g.value).map(g => [g.name, money(g.value), g.orders])} /></details>
      </>}
    </>
  );
}
const Ranks = ({ list, empty, show = money, name = n => n }) => {
  const top = Math.max(...list.map(l => l.value), 1);
  return list.length ? <ul className="ranks">{list.map(l => <li key={l.name}><p><span>{name(l.name)}</span><b>{show(l.value)}</b></p><i style={{ width: `${(l.value / top) * 100}%` }} /></li>)}</ul> : <p className="none">{empty}</p>;
};

/** The board on the shop's door. */
export const Sign = ({ open, href }) => { const Tag = href ? 'a' : 'span'; return <Tag className={`sign ${open ? 'open' : ''}`} href={href}><b>{open ? 'Open' : 'Closed'}</b></Tag>; };
const hello = () => { const hour = Number(new Date().toLocaleString('en-GB', { hour: 'numeric', timeZone: 'Asia/Kolkata' })); return hour < 12 ? 'Good morning' : hour < 17 ? 'Good afternoon' : 'Good evening'; };

/** What the owner still has to do before the first sale, each with the page for it. */
function Opening({ missing }) {
  const { may } = useDesk();
  const [connections] = useAnswer(() => (may('integrations.edit') ? call('/admin/integrations') : Promise.resolve(null)), []);
  const [settings] = useAnswer(() => (may('settings.edit') ? call('/admin/settings') : Promise.resolve(null)), []);
  const texts = missing.filter(m => m.includes('policy page')).length;
  const other = missing.filter(m => !m.includes('policy page') && !m.includes('product'));
  const works = key => connections?.items.find(i => i.key === key)?.state === 'Connected';
  const steps = [
    [other.length === 0, 'Type your business details', other.length ? `Missing: ${other.map(m => m.replace(/^(The|An) /, '').toLowerCase()).join('; ')}` : '', 'store', 'settings.edit'],
    settings && [settings.store.deliveryCharge !== null && settings.store.deliveryCharge !== undefined, 'Decide the delivery charge', 'Without it, nothing with a parcel can be ordered', 'delivery', 'settings.edit'],
    [texts === 0, 'Check your policy texts', `${texts} of 7 still ${texts === 1 ? 'needs' : 'need'} your own text. Our drafts are there to start from`, 'content', 'content.edit'],
    connections && [works('razorpay'), 'Connect Razorpay', 'So that people can pay', 'integrations', 'integrations.edit'],
    connections && [works('email'), 'Connect your email', 'So that buyers hear about their order', 'integrations', 'integrations.edit'],
    [!missing.some(m => m.includes('product')), 'Put a product on sale', 'One real thing, with its price and picture', 'products/new', 'catalog.edit'],
  ].filter(Boolean);
  const done = steps.filter(s => s[0]).length;
  return (
    <Card title="The shop isn’t open for orders yet">
      <p className="hint">{done} of {steps.length} steps done. Tap one to do it.</p>
      <div className="meter" aria-hidden="true"><i style={{ width: `${(done / steps.length) * 100}%` }} /></div>
      <ol className="steps">{steps.map(([ok, name, why, to, need]) => {
        const text = <><i>{ok && <Icon name="tick" />}</i><span>{name}{ok ? <span className="unseen"> (done)</span> : <small>{why}</small>}</span></>;
        return <li key={name} className={ok ? 'done' : undefined}>{may(need) && !ok ? <a href={`#/${to}`}>{text}<Icon name="next" /></a> : <p>{text}</p>}</li>;
      })}</ol>
      {missing.length === 0 && may('settings.edit') && <a className="button" href="#/store">Open the shop</a>}
    </Card>
  );
}

export default function Dashboard() {
  const { me, may } = useDesk();
  const [[from, to], picker] = useSpan();
  const [data, error, reload] = useAnswer(() => call(`/admin/dashboard?from=${from}&to=${to}`), [from, to]);
  const n = data?.numbers;
  if (error && !n) return <><Head title="Home" /><Problem error={error} /><button className="button line" onClick={reload}>Try again</button></>;
  const jobs = n ? [
    [n.toPack, 'order to pack', 'orders to pack', 'box', 'orders', 'orders?status=Confirmed', 'orders.view'], [n.returnRequests, 'return asked for', 'returns asked for', 'back', 'orders', 'returns?status=Requested', 'orders.view'],
    [n.failedPayments, 'failed payment', 'failed payments', 'card', 'orders', 'payments?status=Failed', 'payments.view'], [n.newEnquiries, 'new enquiry', 'new enquiries', 'chat', 'people', 'enquiries?status=New', 'customers.view'],
    [n.outOfStock, 'product is out of stock', 'products are out of stock', 'alert', 'goods', 'inventory?only=out', 'inventory.edit'], [n.lowStock, 'product is running low', 'products are running low', 'box', 'goods', 'inventory?only=low', 'inventory.edit'],
    [n.newBooks, 'new book to look at', 'new books to look at', 'book', 'goods', 'books?decision=Waiting', 'books.review'], [n.reviewsWaiting, 'review to look at', 'reviews to look at', 'star', 'people', 'reviews?status=Waiting', 'reviews.edit'],
    [n.waitingForPayment, 'order waits for its payment', 'orders wait for their payment', 'clock', 'home', 'orders?status=PendingPayment', 'orders.view'], [n.onTheWay, 'parcel on the way', 'parcels on the way', 'truck', 'setup', 'orders?status=Shipped', 'orders.view'],
  ].filter(j => j[0] > 0 && may(j[6])) : [];
  return (
    <>
      <div className="front">
        <div><h1 tabIndex={-1}>{hello()}, {me.name}</h1><p>{new Date().toLocaleDateString('en-IN', { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'Asia/Kolkata' })}</p>{n && <Sign open={data.open} href={may('settings.edit') ? '#/store' : undefined} />}</div>
        <img src="../pictures/friend-little.webp" alt="" width="354" height="520" />
      </div>
      {!n ? <Wait /> : <>
        {!data.open && <Opening missing={data.missing} />}
        <h2>To do now</h2>
        {jobs.length ? <div className="jobs">{jobs.map(([count, single, many, icon, area, to_]) => <a key={single} className="job" href={`#/${to_}`}><Tile icon={icon} area={area} /><span>{count} {count === 1 ? single : many}</span><Icon name="next" /></a>)}</div> : <Empty picture="friend-boy">Nothing is waiting for you. New orders, questions and low stock show here.</Empty>}
        <h2>Sales</h2>
        {picker}
        <Card>
          <Bars days={n.byDay} title="Sales by day" total={n.sales} count={n.orders} />
          {(n.orders > 0 || n.refunds > 0 || n.newCustomers > 0) && <dl className="facts">
            {[['One order, on average', money(n.averageOrder)], ['Sent back', money(n.refunds)], ['New customers', n.newCustomers]].map(([name, value]) => <div key={name}><dt>{name}</dt><dd>{value}</dd></div>)}
          </dl>}
        </Card>
        {n.topProducts.length > 0 && <div className="cols">
          <Card title="Best sellers"><Ranks list={n.topProducts} /></Card>
          <Card title="Sales by category"><Ranks list={n.byCategory} empty="Nothing sold in this time." /></Card>
          <Card title="Orders by status"><Ranks list={n.byStatus} empty="No orders in this time." show={v => v} name={words} /></Card>
        </div>}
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
        <PushCard />
        {data.items.length ? <Card><ul className="log">{data.items.map(n => <li key={n.id} className={n.readAt ? undefined : 'new'}><b>{n.kind}{!n.readAt && ' (new)'}</b><span>{n.message} {n.link?.startsWith('#/') && <a href={n.link}>Open</a>}</span><small>{time(n.at)}</small></li>)}</ul></Card> : <Empty picture="friend-boy">Nothing yet. New orders, failed payments and low stock show here.</Empty>}
      </>
    )}</Load>
  );
}

const cell = v => (typeof v === 'number' ? v.toLocaleString('en-IN', { maximumFractionDigits: 2 }) : /^\d{4}-\d\d-\d\dT/.test(v ?? '') ? time(v) : words(v ?? '–'));
export function Reports({ query }) {
  const { me } = useDesk();
  const [kind, setKind] = useState(query.get('kind') ?? 'sales');
  const [[from, to], picker] = useSpan();
  const [kinds] = useAnswer(() => call('/admin/reports'), []);
  const [data, error, reload] = useAnswer(() => call(`/admin/reports/${kind}?from=${from}&to=${to}`), [kind, from, to]);
  return (
    <>
      <Head title="Reports"><a className="button line" download href={link(`/admin/reports/${kind}/csv?from=${from}&to=${to}`)}>Download for Excel</a></Head>
      <Choose label="Report" value={kind} onChange={setKind} options={(kinds ?? []).filter(k => me.buysFromSuppliers || k.key !== 'suppliers').map(k => [k.key, k.title])} />
      {picker}
      <Card>
        {error ? <><Problem error={error} /><button className="button line" onClick={reload}>Try again</button></> : !data ? <Wait /> : <>
          {data.note && <p className="hint">{data.note}</p>}
          <Table plain label={data.title} head={data.columns} rows={data.rows.map(r => r.map(cell))} empty="Nothing in this report for this time." />
        </>}
      </Card>
    </>
  );
}
