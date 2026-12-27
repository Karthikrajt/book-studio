import { useState } from 'react';
import { call, link, post } from '../api.js';
import { STATUS as SHOWN } from '../rules.js';
import { Card, Do, Facts, Field, Form, Head, Icon, Input, List, Load, Open, Problem, Sure, Table, Tag, date, money, options, time, useAnswer, useDesk, words } from './kit.jsx';

const STATUS = Object.keys(SHOWN);
const PARCEL = ['Pending', 'ShipmentCreated', 'AwbGenerated', 'PickupScheduled', 'Shipped', 'InTransit', 'OutForDelivery', 'Delivered', 'DeliveryFailed', 'ReturnRequested', 'ReturnInTransit', 'Returned', 'RtoInitiated', 'RtoDelivered', 'Cancelled'];

/** What the team looks for most stands first. */
const NAMES = { Confirmed: 'To pack', Packed: 'Packed', Shipped: 'On the way', PendingPayment: 'Not paid', ReturnRequested: 'Returns' };
const CHOOSE = [['', 'All'], ...Object.entries(NAMES), ...options(STATUS.filter(s => !NAMES[s]))];
export function Orders({ query }) {
  const customer = query.get('customer');
  return (
    <>
      <Head title="Orders">{customer && <a className="button line" href="#/orders">Show all</a>}</Head>
      <List path={`/admin/orders${customer ? `?customer=${encodeURIComponent(customer)}` : ''}`} label="Orders" search="Number, name, email or phone" query={query} filters={[['status', 'Status', CHOOSE, true]]} empty="No orders yet. The first one shows here, and in your notifications."
        columns={[
          ['Order', o => <><a href={`#/orders/${o.id}`}><b>{o.number}</b></a><small>{time(o.createdAt)}</small></>], ['Buyer', o => <>{o.name}<small>{o.email}</small></>, 'bare'], ['Status', o => <Tag of={o.status} />],
          ['Pieces', o => o.pieces, 'num'], ['Total', o => <>{money(o.total)}{o.refunded > 0 && <small>{money(o.refunded)} sent back</small>}</>, 'num'], ['Goes to', o => (o.needsDelivery ? o.city : 'Download')],
        ]} />
    </>
  );
}

const STEP = { send: 'Send to the courier again', awb: 'Get a tracking number', label: 'Make the label', manifest: 'Make the handover list', track: 'Ask where it is' };
function Parcel({ p, reload }) {
  const { may, say } = useDesk();
  const [error, setError] = useState(null);
  const step = (name, body) => async () => { try { await post(`/admin/shipments/${p.id}/${name}`, body); say('Done.'); } finally { reload(); } };
  return (
    <Card title={`${p.isReturn ? 'Return parcel' : 'Parcel'}: ${p.courierName || p.providerName}`}>
      <p><Tag of={p.status} /></p>
      {p.lastError && <p className="error">{p.lastError}</p>}
      <Facts rows={[['Tracking number', p.awb], ['Follow it', p.trackingUrl && <a key="t" href={p.trackingUrl} target="_blank" rel="noreferrer">At the courier</a>], ['Papers', (p.labelUrl || p.manifestUrl) && <span key="p" className="actions">{p.labelUrl && <a href={p.labelUrl} target="_blank" rel="noreferrer">Label</a>}{p.manifestUrl && <a href={p.manifestUrl} target="_blank" rel="noreferrer">Handover list</a>}</span>], ['Pickup', p.pickupAt && date(p.pickupAt)], ['Packed size', `${p.weightGrams} g, ${p.lengthCm} × ${p.widthCm} × ${p.heightCm} cm`], ['Cost', p.cost && money(p.cost)], ['From', p.warehouse]]} />
      {may('shipping.edit') && (
        <div className="actions">
          {p.steps.filter(s => STEP[s]).map(s => <Do key={s} className="button small" onError={setError} work={step(s, s === 'awb' ? { courierId: null } : undefined)}>{STEP[s]}</Do>)}
          {p.steps.includes('pickup') && <Open label="Order the pickup" className="button small">{close => <Form fields={[['at', 'When', { type: 'moment', required: true, wide: true }]]} start={{ at: new Date(Date.now() + 864e5).toISOString() }} button="Order it" onSave={v => post(`/admin/shipments/${p.id}/pickup`, v)} onDone={() => { close(); reload(); }} />}</Open>}
          {p.say.map(s => <Do key={s} className="button small line" onError={setError} work={step('say', { status: s })}>Mark: {words(s)}</Do>)}
          {p.steps.includes('cancel') && <Sure className="plain" label="Cancel the parcel" work={async () => { await post(`/admin/shipments/${p.id}/cancel`); reload(); }} />}
        </div>
      )}
      <Problem error={error} />
      {p.news.length > 0 && <details><summary>News from the courier</summary><ul className="log">{p.news.map((n, i) => <li key={i}><span>{n.words}{n.place && `, ${n.place}`}</span><small>{time(n.at)}</small></li>)}</ul></details>}
    </Card>
  );
}

function NewParcel({ o, back, close, reload }) {
  const { say } = useDesk();
  const [ways, error] = useAnswer(() => call('/admin/shipments/ways'), []);
  const [rates, setRates] = useState(null);
  const [refused, setRefused] = useState(null);
  if (error) return <Problem error={error} />;
  if (!ways) return null;
  const goods = o.items.filter(i => !i.isDigital);
  const ready = ways.ways.filter(w => w.ready && (!back || w.returns || w.key === 'manual'));
  const body = v => ({ ...v, isReturn: back, weightGrams: Math.round(v.weightGrams ?? 0), lengthCm: v.lengthCm ?? 0, widthCm: v.widthCm ?? 0, heightCm: v.heightCm ?? 0, items: v.items.filter(i => i.quantity > 0) });
  return (
    <Form start={{ provider: ready[0]?.key, warehouseId: ways.warehouses[0]?.id, weightGrams: goods.reduce((n, i) => n + i.weightGrams * i.quantity, 0) || null, lengthCm: null, widthCm: null, heightCm: null, courierId: null, courierName: '', awb: '', trackingUrl: '', cost: null, items: goods.map(i => ({ orderItemId: i.id, quantity: i.quantity })) }}
      button="Make the parcel" onSave={v => post(`/admin/shipments/for/${o.id}`, body(v))} onDone={() => { say('The parcel is made.'); close(); reload(); }} fields={[
        ['provider', 'How', { type: 'select', options: ready.map(w => [w.key, w.name]), hint: ways.ways.some(w => !w.ready) ? `Not connected yet: ${ways.ways.filter(w => !w.ready).map(w => w.name).join(', ')}` : undefined }], ['warehouseId', back ? 'Goes to' : 'Leaves from', { type: 'select', options: ways.warehouses.map(w => [w.id, w.name]) }],
        ['weightGrams', 'Weight when packed (grams)', { type: 'number', step: 1, required: true }], ['lengthCm', 'Length (cm)', { type: 'number', required: true }], ['widthCm', 'Width (cm)', { type: 'number', required: true }], ['heightCm', 'Height (cm)', { type: 'number', required: true }],
        ['courierName', 'Courier', { when: v => v.provider === 'manual', required: true, placeholder: 'India Post' }], ['awb', 'Tracking number', { when: v => v.provider === 'manual' }], ['trackingUrl', 'Link to follow it (optional)', { type: 'url', when: v => v.provider === 'manual' }], ['cost', 'It cost (₹)', { type: 'number', when: v => v.provider === 'manual' }],
      ]}>{(v, set) => (
        <div className="stack">
          {goods.length + goods.reduce((n, i) => n + i.quantity, 0) > 2 && <><h3>In this parcel</h3>{goods.map((i, n) => <Input key={i.id} f={['q', `${i.name}${i.variantName ? `, ${i.variantName}` : ''} (of ${i.quantity})`, { type: 'number', step: 1, max: i.quantity }]} value={v.items[n].quantity} onChange={quantity => set({ items: v.items.map((x, k) => (k === n ? { ...x, quantity: quantity ?? 0 } : x)) })} />)}</>}
          {ready.find(w => w.key === v.provider)?.rates && <>
            <div><Do className="button line" onError={setRefused} work={async () => setRates(await post(`/admin/shipments/rates/${o.id}`, body(v)))}>Ask for prices</Do></div>
            <Problem error={refused} />
            {rates && (rates.length ? <Field label="Courier" as="select" value={v.courierId ?? ''} onChange={e => set({ courierId: e.target.value || null })}><option value="">The one they suggest</option>{rates.map(r => <option key={r.courierId} value={r.courierId}>{r.courierName}, {money(r.price)}{r.days ? `, ${r.days} days` : ''}</option>)}</Field> : <p className="hint">No courier serves this address with this parcel.</p>)}
          </>}
        </div>
      )}</Form>
  );
}

function ReturnDo({ r, o, reload }) {
  const { may } = useDesk();
  if (!may('orders.edit')) return null;
  if (r.status === 'Requested') return (
    <div className="actions">
      <Sure className="button small" label="Agree" ask="What shall the buyer do now? This goes into the email." must work={async answer => { await post(`/admin/returns/${r.id}/answer`, { approve: true, answer }); reload(); }} />
      <Sure className="button small line" label="Say no" ask="Why not? This goes into the email." must work={async answer => { await post(`/admin/returns/${r.id}/answer`, { approve: false, answer }); reload(); }} />
    </div>
  );
  if (r.status !== 'Approved') return null;
  return o
    ? <Open label="The goods are back" className="button small">{close => <Form fields={o.pieces.filter(p => p.status === 'Committed').map(p => [p.variantId, `${p.name}: damaged, of ${p.quantity}`, { type: 'number', step: 1, max: p.quantity, wide: true }])} start={{}} button="Book them in" onSave={v => post(`/admin/returns/${r.id}/receive`, { damaged: Object.fromEntries(Object.entries(v).filter(([, n]) => n > 0)) })} onDone={() => { close(); reload(); }}>{() => <p className="hint">The rest goes back on the shelf. You send the money back yourself, on this page.</p>}</Form>}</Open>
    : <a href={`#/orders/${r.orderId}`}>Go on in the order</a>;
}

/** How far the order is. A cancelled or returned one shows only its status. */
const WAY = [['Ordered', ['PendingPayment']], ['Paid', ['Confirmed', 'Processing']], ['Packed', ['Packed']], ['Sent', ['Shipped']], ['Delivered', ['Delivered']]];
function Track({ o }) {
  const way = o.needsDelivery ? WAY : [WAY[0], WAY[1], WAY[4]];
  const at = way.findIndex(([, all]) => all.includes(o.status));
  return at < 0 ? null : <ol className="track" aria-label="How far it is">{way.map(([name], i) => <li key={name} className={i <= at ? 'done' : undefined} aria-current={i === at ? 'step' : undefined}><i>{i <= at && <Icon name="tick" />}</i>{name}</li>)}</ol>;
}

export function Order({ id }) {
  const { may, say } = useDesk();
  return (
    <Load path={`/admin/orders/${id}`}>{(o, reload) => {
      const a = o.address;
      const agreed = o.status === 'ReturnRequested' && o.returns.some(r => r.status === 'Approved');
      return (
        <>
          <Head title={`Order ${o.number}`} back={['#/orders', 'Orders']} tag={<Tag of={o.status} />}>
            {may('orders.edit') && o.next.map(s => <Do key={s} className="button" onError={e => e && say(e.message)} work={async () => { await post(`/admin/orders/${id}/move`, { to: s }); reload(); }}>Mark: {words(s)}</Do>)}
            {may('shipping.edit') && o.needsDelivery && ['Confirmed', 'Processing', 'Packed'].includes(o.status) && <Open label="New parcel" wide className={o.parcels.some(p => p.status !== 'Cancelled') ? 'button line' : 'button'}>{close => <NewParcel o={o} back={false} close={close} reload={reload} />}</Open>}
            {may('shipping.edit') && agreed && <Open label="Fetch the return" wide className="button line">{close => <NewParcel o={o} back close={close} reload={reload} />}</Open>}
            {o.refundable > 0 && <Open label="Send money back" className="button line">{close => <Form start={{ amount: o.refundable, reason: '' }} fields={[['amount', 'Amount (₹)', { type: 'number', step: 0.01, max: o.refundable, required: true, hint: `At most ${money(o.refundable)}` }], ['reason', 'Why', { required: true, wide: true, maxLength: 400 }]]} button="Send it back" done="The refund is on its way." onSave={async v => { const r = await post(`/admin/orders/${id}/refund`, v); if (r.error) throw new Error(`Razorpay said: ${r.error}. We try again by ourselves.`); }} onDone={() => { close(); reload(); }} />}</Open>}
            {may('orders.edit') && o.canCancel && <Sure label="Cancel" title="Cancel this order?" ask="Why? The buyer reads this." must danger yes="Cancel the order" text={o.paid - o.refunded > 0 ? `${money(o.paid - o.refunded)} goes back to the buyer.` : 'Nothing was paid.'} work={async reason => { await post(`/admin/orders/${id}/cancel`, { reason }); reload(); }} />}
          </Head>
          <Track o={o} />
          {o.cancelReason && <p className="warnings">Cancelled: {o.cancelReason}</p>}
          <div className="cols main-side">
            <div className="stack">
              <Card title="What was ordered">
                <Table head={['Thing', 'How many', 'Price', 'Off', 'GST', 'Total']} rows={o.items.map(i => [<span key="n">{i.name}<small>{[i.variantName, i.sku, i.isDigital && 'file', i.hsnCode && `HSN ${i.hsnCode}`].filter(Boolean).join(', ')}</small></span>, i.quantity, money(i.unitPrice), i.discount ? money(i.discount) : '', i.taxRate ? `${i.taxRate}%` : '', money(i.total)])} />
                <Facts rows={[['Things', money(o.subtotal)], o.discount > 0 && ['Discount', `−${money(o.discount)}${o.couponCode ? ` (${o.couponCode.startsWith('AUTO-') ? 'promotion' : o.couponCode})` : ''}`], ['Delivery', `${money(o.shipping)}${o.shippingOption ? `, ${words(o.shippingOption)}` : ''}`], o.tax > 0 && ['GST inside', money(o.tax)], ['Total', <b key="t">{money(o.total)}</b>], ['Paid', money(o.paid)], o.refunded > 0 && ['Sent back', money(o.refunded)]]} />
              </Card>
              {o.returns.length > 0 && <Card title="Returns">{o.returns.map(r => <div className="stack" key={r.id}><p><Tag of={r.status} /> {date(r.createdAt)}</p><p>“{r.reason}”</p>{r.answer && <p className="hint">Our answer: {r.answer}</p>}<ReturnDo r={r} o={o} reload={reload} /></div>)}</Card>}
              {o.parcels.map(p => <Parcel key={p.id} p={p} reload={reload} />)}
              {o.payments.length > 0 && <Card title="Payments"><Table head={['When', 'Amount', 'Way', 'Status', 'Razorpay']} rows={o.payments.map(p => [time(p.createdAt), money(p.amount), p.method, <span key="s"><Tag of={p.status} />{!p.live && <small>test mode</small>}{p.error && <small className="error">{p.error}</small>}</span>, p.providerPaymentId ?? p.providerOrderId])} /></Card>}
              {o.refunds.length > 0 && <Card title="Money sent back"><Table head={['When', 'Amount', 'Why', 'Status', 'By']} rows={o.refunds.map(r => [time(r.createdAt), money(r.amount), r.reason, <span key="s"><Tag of={r.status} />{r.error && <small className="error">{r.error}</small>}</span>, r.by])} /></Card>}
            </div>
            <div className="stack">
              <Card title="Buyer"><Facts rows={[['Name', a.name], ['Email', <a key="e" href={`mailto:${o.email}`}>{o.email}</a>], ['Phone', a.phone && <a key="p" href={`tel:${a.phone}`}>{a.phone}</a>], o.needsDelivery && ['Address', [a.line1, a.line2, a.city, a.state, a.pin].filter(Boolean).join(', ')], ['GSTIN', o.buyerGstin], ['Note', o.customerNote], ['Account', o.userId ? <a key="u" href={`#/orders?customer=${o.userId}`}>All orders of this buyer</a> : 'Ordered without an account']]} /></Card>
              {o.papers.length > 0 && <Card title="Papers"><ul className="log">{o.papers.map(p => <li key={p.id}><a href={link(`/admin/orders/${id}/papers/${p.id}`)}>{p.kind === 'CreditNote' ? 'Credit note' : 'Invoice'} {p.number}</a><small>{money(p.amount)}, {date(p.issuedAt)}</small></li>)}</ul></Card>}
              <Card title="What happened"><ul className="log">{[...o.history].reverse().map((h, i) => <li key={i}><b>{words(h.to)}</b>{h.note && <span>{h.note}</span>}<small>{time(h.at)}, {h.by}</small></li>)}</ul></Card>
              {o.pieces.length > 0 && <Card title="Stock kept for it"><ul className="log">{o.pieces.map((p, i) => <li key={i}>{p.quantity} × {p.name}<small>{({ Held: 'kept', Committed: 'sold', Released: 'given back' })[p.status]}</small></li>)}</ul></Card>}
              {o.emails.length > 0 && <Card title="Emails"><ul className="log">{o.emails.map(e => <li key={e.id}>{e.subject}<small><Tag of={e.status} /> {time(e.sentAt ?? e.createdAt)}</small></li>)}</ul></Card>}
            </div>
          </div>
        </>
      );
    }}</Load>
  );
}

export const Returns = ({ query }) => (
  <>
    <Head title="Returns" />
    <List path="/admin/returns" label="Returns" query={query} filters={[['status', 'Status', options(['Requested', 'Approved', 'Rejected', 'Received'], 'All')]]} empty="Nobody asked for a return."
      columns={[['Order', r => <><a href={`#/orders/${r.orderId}`}><b>{r.number}</b></a><small>{date(r.createdAt)}</small></>], ['Buyer', r => r.name], ['Why', r => r.reason, 'bare'], ['Status', r => <><Tag of={r.status} />{r.answer && <small>{r.answer}</small>}</>], ['Do', (r, reload) => <ReturnDo r={r} reload={reload} />]]} />
  </>
);
export const Shipments = ({ query }) => (
  <>
    <Head title="Parcels" />
    <p className="hint">You make a parcel on the page of its order.</p>
    <List path="/admin/shipments" label="Shipments" search="Tracking number, order or name" query={query} filters={[['status', 'Status', options(PARCEL, 'All')], ['provider', 'Courier', [['', 'All'], ['manual', 'By hand'], ['shiprocket', 'Shiprocket'], ['delhivery', 'Delhivery']]]]} empty="No parcel yet."
      columns={[
        ['Order', s => <><a href={`#/orders/${s.orderId}`}><b>{s.number}</b></a><small>{date(s.parcel.createdAt)}</small></>], ['To', s => <>{s.name}<small>{s.city} {s.pin}</small></>], ['Courier', s => s.parcel.courierName || s.parcel.providerName],
        ['Tracking number', s => (s.parcel.trackingUrl ? <a href={s.parcel.trackingUrl} target="_blank" rel="noreferrer">{s.parcel.awb}</a> : s.parcel.awb ?? '–')], ['Status', s => <><Tag of={s.parcel.status} />{s.parcel.isReturn && <small>return</small>}{s.parcel.lastError && <small className="error">{s.parcel.lastError}</small>}</>], ['Last news', s => s.parcel.news[0] && <>{s.parcel.news[0].words}<small>{time(s.parcel.news[0].at)}</small></>],
      ]} />
  </>
);
export function Payments({ query }) {
  const { say } = useDesk();
  const [error, setError] = useState(null);
  return (
    <>
      <Head title="Payments" />
      <Problem error={error} />
      <List path="/admin/payments" label="Payments" search="Order, email or Razorpay number" query={query} filters={[['status', 'Status', options(['Created', 'Captured', 'Failed', 'PartiallyRefunded', 'Refunded'], 'All')]]} empty="No payment yet."
        top={reload => <Do className="button line" onError={setError} work={async () => { await post('/admin/payments/check'); reload(); say('Compared with Razorpay.'); }}>Compare with Razorpay now</Do>}
        columns={[['Order', p => <><a href={`#/orders/${p.orderId}`}><b>{p.number}</b></a><small>{time(p.createdAt)}</small></>], ['Buyer', p => <>{p.name}<small>{p.email}</small></>], ['Amount', p => <>{money(p.amount)}{p.refunded > 0 && <small>{money(p.refunded)} sent back</small>}</>, 'num'], ['Way', p => p.method ?? '–'], ['Status', p => <><Tag of={p.status} />{!p.live && <small>test mode</small>}{p.error && <small className="error">{p.error}</small>}</>], ['Razorpay number', p => p.providerPaymentId ?? p.providerOrderId]]} />
    </>
  );
}
export const Refunds = ({ query }) => (
  <>
    <Head title="Refunds" />
    <p className="hint">You send money back on the page of its order.</p>
    <List path="/admin/refunds" label="Refunds" query={query} filters={[['status', 'Status', options(['Waiting', 'Pending', 'Processed', 'Failed'], 'All')]]} empty="No money was sent back."
      columns={[['Order', r => <><a href={`#/orders/${r.orderId}`}><b>{r.number}</b></a><small>{time(r.createdAt)}</small></>], ['Amount', r => money(r.amount), 'num'], ['Why', r => r.reason], ['Status', r => <><Tag of={r.status} />{r.error && <small className="error">{r.error}</small>}</>], ['By', r => r.by], ['Razorpay number', r => r.providerRefundId ?? '–']]} />
  </>
);
export const Invoices = ({ query }) => (
  <>
    <Head title="Invoices" />
    <List path="/admin/invoices" label="Invoices" search="Number" query={query} empty="No invoice yet. One is made when an order is paid."
      columns={[['Number', i => <a href={link(`/admin/orders/${i.orderId}/papers/${i.id}`)}><b>{i.number}</b></a>], ['Kind', i => words(i.kind)], ['Order', i => <a href={`#/orders/${i.orderId}`}>{i.order}</a>], ['Buyer', i => i.buyer], ['Amount', i => money(i.amount), 'num'], ['Date', i => date(i.issuedAt)]]} />
  </>
);
