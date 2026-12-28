import { useState } from 'react';
import { call, post, put } from '../api.js';
import { Card, Choose, Facts, Field, Form, Head, Input, List, Load, Open, Problem, Sure, Table, Tag, date, go, money, options, time, today, useAnswer, words } from './kit.jsx';

const useAll = path => useAnswer(() => call(path), [path]);
const choices = (list, first = 'Choose') => [['', first], ...(list ?? []).map(x => [x.id, x.name])];

/** Every way to change a stock number. Each one is written down as a transaction. */
const CHANGES = {
  opening: ['First stock', 'How many are there', 'The pieces you have when you start.'], made: ['New pieces made', 'How many new ones', 'Pieces you made or had printed. They are added to the stock.'], count: ['Counted', 'How many you counted', 'After counting the shelf. The difference is written down.'], adjust: ['Adjustment', 'Change, such as 3 or -2', 'For anything else. Say why.'],
  damage: ['Damaged', 'How many are damaged', 'They leave the free stock.'], transfer: ['Move to another warehouse', 'How many', 'From one warehouse to another.'],
};
function Change({ item, warehouses, close, reload }) {
  const [how, setHow] = useState(item.places.length ? 'count' : 'opening');
  return (
    <>
      <Choose label="What happened?" value={how} onChange={setHow} options={Object.entries(CHANGES).map(([id, [name]]) => [id, name])} />
      <p className="hint">{CHANGES[how][2]}</p>
      <Form key={how} start={{ warehouseId: item.places[0]?.warehouseId ?? warehouses.find(w => w.isDefault)?.id, quantity: null, remarks: '', toWarehouseId: null }} done="Written down."
        fields={[['warehouseId', how === 'transfer' ? 'From' : 'Warehouse', { type: 'select', options: choices(warehouses) }], how === 'transfer' && ['toWarehouseId', 'To', { type: 'select', options: choices(warehouses) }], ['quantity', CHANGES[how][1], { type: 'number', step: 1, min: how === 'adjust' ? undefined : how === 'made' ? 1 : 0, required: true }], ['remarks', how === 'adjust' ? 'Why?' : 'Note (optional)', { required: how === 'adjust', maxLength: 280, wide: true }]]}
        onSave={v => post(`/admin/stock/${how === 'made' ? 'adjust' : how}`, { ...v, remarks: v.remarks || (how === 'made' ? 'New pieces made' : ''), variantId: item.id })} onDone={() => { close(); reload(); }} />
    </>
  );
}
function Place({ item, warehouses, close, reload }) {
  const places = item.places.map(p => [p, warehouses.find(w => w.id === p.warehouseId)]).filter(([, w]) => w?.locations.length);
  if (!places.length) return <p className="none">Add shelves to the warehouse first, under Warehouses.</p>;
  return places.map(([p, w]) => (
    <Form key={w.id} start={{ locationId: p.locationId }} fields={[['locationId', `Shelf in ${w.name}`, { type: 'select', wide: true, options: [['', 'None'], ...w.locations.map(l => [l.id, [l.code, l.name].filter(Boolean).join(', ')])] }]]} onSave={v => post('/admin/stock/place', { variantId: item.id, warehouseId: w.id, ...v })} onDone={() => { close(); reload(); }} />
  ));
}

export function Stock({ query }) {
  const [warehouses, error] = useAll('/admin/warehouses');
  if (error) return <Problem error={error} />;
  if (!warehouses) return null;
  const shelf = p => { const l = warehouses.find(w => w.id === p.warehouseId)?.locations.find(x => x.id === p.locationId); return l ? `, shelf ${l.code}` : ''; };
  return (
    <>
      <Head title="Stock" />
      <List path="/admin/stock" label="Inventory" search="Product or SKU" query={query} empty="Nothing to count yet. Printed books and gifts show here once they are products."
        filters={[['only', 'Show', [['', 'Everything'], ['low', 'Low stock'], ['out', 'Out of stock']]], ['warehouse', 'Warehouse', choices(warehouses, 'All')]]}
        columns={[
          ['Product', i => <><a href={`#/products/${i.productId}`}><b>{i.product}</b></a><small>{i.name}, {i.sku}</small></>],
          ['Free to sell', i => <b className={i.free <= 0 ? 'error' : undefined}>{i.free}{i.free > 0 && i.free <= i.lowStockAt && <> <Tag of="Waiting">Low</Tag></>}</b>, 'num'],
          ['In the warehouse', i => i.onHand, 'num'], ['Kept for orders', i => i.reserved, 'num'], ['Damaged', i => i.damaged, 'num'],
          ['Where', i => i.places.map(p => <small key={p.warehouseId}>{p.warehouse}: {p.onHand}{shelf(p)}</small>)],
          ['Do', (i, reload) => (
            <div className="actions">
              <Open label="Change" className="button small" title={`${i.product}, ${i.name}`}>{close => <Change item={i} warehouses={warehouses.filter(w => w.active)} close={close} reload={reload} />}</Open>
              {i.places.length > 0 && <Open label="Shelf" className="plain" title="Where it lies">{close => <Place item={i} warehouses={warehouses} close={close} reload={reload} />}</Open>}
              <a href={`#/moves?variant=${i.id}`}>History</a>
            </div>
          )],
        ]} />
    </>
  );
}

const MOVES = ['Opening', 'Received', 'Adjustment', 'Reserved', 'Released', 'Sold', 'CancelledSale', 'Damaged', 'Returned', 'TransferOut', 'TransferIn', 'Reconciled'];
export function Moves({ query }) {
  const one = query.get('variant');
  return (
    <>
      <Head title="Stock history" back={one ? ['#/inventory', 'Stock'] : undefined}>{one && <a className="button line" href="#/moves">Show all</a>}</Head>
      <List path={`/admin/stock/moves${one ? `?variant=${one}` : ''}`} label="Stock transactions" search="Product, SKU or number" query={query} filters={[['type', 'Kind', options(MOVES, 'All')]]} empty="No stock has moved yet."
        columns={[
          ['When', m => time(m.at)], ['Product', m => <><b>{m.product}</b><small>{m.name}, {m.sku}</small></>], ['What', m => <Tag of="x">{words(m.type)}</Tag>], ['Warehouse', m => m.warehouse],
          ['Change', m => <b>{m.change > 0 ? `+${m.change}` : m.change}</b>, 'num'], ['Before and after', m => `${m.before} → ${m.after}`, 'num'], ['Why', m => <>{m.reference}{m.remarks && <small>{m.remarks}</small>}</>], ['By', m => m.by],
        ]} />
    </>
  );
}

const Warehouse = ({ w, states, close, reload }) => (
  <Form start={w} onSave={v => (w.id ? put(`/admin/warehouses/${w.id}`, v) : post('/admin/warehouses', v))} onDone={() => { close(); reload(); }} fields={[
    ['name', 'Name', { required: true }], ['code', 'Short code', { required: true, maxLength: 20 }], ['contactName', 'Contact'], ['phone', 'Phone', { type: 'tel' }], ['address', 'Address', { wide: true }], ['state', 'State', { type: 'select', options: [['', 'Choose'], ...states.map(s => [s.name, s.name])] }], ['city', 'Town or city', { type: 'town', state: v => states.find(s => s.name === v.state)?.code }], ['pin', 'PIN code', { type: 'pin', state: v => states.find(s => s.name === v.state)?.code, town: v => v.city, hint: 'Parcels leave from here.' }],
    ['shiprocketPickup', 'Pickup name at Shiprocket', { hint: 'Exactly as you typed it there.' }], ['delhiveryPickup', 'Pickup name at Delhivery', { hint: 'Exactly as you typed it there.' }], ['isDefault', 'Main warehouse', { type: 'tick' }], ['active', 'In use', { type: 'tick' }],
  ]}>{(v, set) => (
    <div className="stack"><h3>Shelves</h3>
      {(v.locations ?? []).map((l, i) => {
        const change = part => set({ locations: v.locations.map((x, n) => (n === i ? { ...x, ...part } : x)) });
        return <div className="line-row" key={l.id ?? i}><Field label="Code" value={l.code} onChange={e => change({ code: e.target.value })} /><Field label="Name" value={l.name ?? ''} onChange={e => change({ name: e.target.value })} /><span /><button type="button" className="plain" onClick={() => set({ locations: v.locations.filter((_, n) => n !== i) })}>Remove</button></div>;
      })}
      <div><button type="button" className="button line small" onClick={() => set({ locations: [...(v.locations ?? []), { code: '', name: '' }] })}>Add a shelf</button></div>
    </div>
  )}</Form>
);
export function Warehouses() {
  const [settings] = useAll('/admin/settings');
  const states = settings?.states ?? [];
  return (
    <Load path="/admin/warehouses">{(all, reload) => (
      <>
        <Head title="Warehouses"><Open label="New warehouse" wide>{close => <Warehouse states={states} w={{ name: '', code: '', active: true, isDefault: false, locations: [] }} close={close} reload={reload} />}</Open></Head>
        <div className="cols">{all.map(w => (
          <Card key={w.id} title={`${w.name} (${w.code})`}>
            <p>{w.isDefault && <Tag of="Active">Main</Tag>} {!w.active && <Tag of="x">Not in use</Tag>}</p>
            <Facts rows={[['Contact', [w.contactName, w.phone].filter(Boolean).join(', ')], ['Address', [w.address, w.city, w.state, w.pin].filter(Boolean).join(', ') || 'Not typed yet. The courier needs it.'], ['Shelves', w.locations.map(l => l.code).join(', ')]]} />
            <div className="actions"><Open label="Change" title={w.name} className="button line" wide>{close => <Warehouse states={states} w={w} close={close} reload={reload} />}</Open><a href={`#/inventory?warehouse=${w.id}`}>What is in it</a></div>
          </Card>
        ))}</div>
      </>
    )}</Load>
  );
}

export function Suppliers() {
  const fields = [['name', 'Name', { required: true, maxLength: 120 }], ['contactName', 'Contact'], ['phone', 'Phone', { type: 'tel' }], ['email', 'Email', { type: 'email' }], ['address', 'Address', { wide: true }], ['gstin', 'GSTIN'], ['active', 'In use', { type: 'tick' }], ['notes', 'Notes', { type: 'textarea' }]];
  return (
    <Load path="/admin/suppliers">{(all, reload) => {
      const edit = s => close => <Form fields={fields} start={s} onSave={v => (s.id ? put(`/admin/suppliers/${s.id}`, v) : post('/admin/suppliers', v))} onDone={() => { close(); reload(); }} />;
      return (
        <>
          <Head title="Suppliers"><Open label="New supplier">{edit({ name: '', active: true })}</Open></Head>
          <Card><Table label="Suppliers" empty="No supplier yet." head={['Name', 'Contact', 'GSTIN', 'Orders', 'In use', 'Do']} rows={all.map(s => [<b key="n">{s.name}</b>, [s.contactName, s.phone, s.email].filter(Boolean).join(', '), s.gstin, <a key="o" href={`#/purchases?supplier=${s.id}`}>{s.orders}</a>, s.active ? 'Yes' : 'No', <Open key="d" label="Change" className="button line small" title={s.name}>{edit(s)}</Open>])} /></Card>
        </>
      );
    }}</Load>
  );
}

const PO = ['Draft', 'Ordered', 'PartlyReceived', 'Received', 'Cancelled'];
function NewPurchase() {
  const [suppliers, e1] = useAll('/admin/suppliers');
  const [warehouses, e2] = useAll('/admin/warehouses');
  const [things, e3] = useAll('/admin/products/variants');
  if (e1 ?? e2 ?? e3) return <Problem error={e1 ?? e2 ?? e3} />;
  if (!suppliers || !warehouses || !things) return null;
  const list = things.filter(t => !t.isDigital && !t.isBundle);
  if (!suppliers.some(s => s.active)) return <p className="none">Add a <a href="#/suppliers">supplier</a> first.</p>;
  if (!list.length) return <p className="none">Add a <a href="#/products">product</a> first.</p>;
  return (
    <Form start={{ supplierId: null, warehouseId: warehouses.find(w => w.isDefault)?.id, expectedOn: null, notes: '', items: [{ variantId: '', quantity: 1, unitCost: null }] }} button="Save as a draft"
      onSave={v => post('/admin/purchases', { ...v, items: v.items.filter(i => i.variantId).map(i => ({ ...i, unitCost: i.unitCost ?? 0 })) })} onDone={r => go(`/purchases/${r.id}`)}
      fields={[['supplierId', 'Supplier', { type: 'select', required: true, options: choices(suppliers.filter(s => s.active)) }], ['warehouseId', 'Goes to', { type: 'select', options: choices(warehouses.filter(w => w.active)) }], ['expectedOn', 'Expected on', { type: 'date', min: today() }], ['notes', 'Notes', { type: 'textarea', rows: 2 }]]}>{(v, set) => (
        <div className="stack"><h3>Things</h3>
          {v.items.map((item, i) => {
            const change = part => set({ items: v.items.map((x, n) => (n === i ? { ...x, ...part } : x)) });
            return (
              <div className="line-row" key={i}>
                <Choose label="Thing" value={item.variantId} onChange={id => change({ variantId: id, unitCost: item.unitCost ?? list.find(t => t.id === id)?.costPrice ?? null })} options={[['', 'Choose'], ...list.map(t => [t.id, `${t.product}, ${t.name}`])]} />
                <Input f={['quantity', 'How many', { type: 'number', step: 1, min: 1 }]} value={item.quantity} onChange={quantity => change({ quantity })} />
                <Input f={['unitCost', 'Cost of one (₹)', { type: 'number' }]} value={item.unitCost} onChange={unitCost => change({ unitCost })} />
                <button type="button" className="plain" onClick={() => set({ items: v.items.filter((_, n) => n !== i) })}>Remove</button>
              </div>
            );
          })}
          <div className="actions"><button type="button" className="button line small" onClick={() => set({ items: [...v.items, { variantId: '', quantity: 1, unitCost: null }] })}>Add a thing</button><b>Total {money(v.items.reduce((n, i) => n + (i.quantity ?? 0) * (i.unitCost ?? 0), 0))}</b></div>
        </div>
      )}</Form>
  );
}
export function Purchases({ query }) {
  const supplier = query.get('supplier');
  return (
    <>
      <Head title="Purchase orders"><Open label="New purchase order" wide>{() => <NewPurchase />}</Open></Head>
      <List path={`/admin/purchases${supplier ? `?supplier=${supplier}` : ''}`} label="Purchase orders" search="Number or supplier" query={query} filters={[['status', 'Status', options(PO, 'All')]]} empty="No purchase order yet."
        columns={[['Number', p => <a href={`#/purchases/${p.id}`}><b>{p.number}</b></a>], ['Supplier', p => p.supplier], ['Status', p => <Tag of={p.status} />], ['Arrived', p => `${p.received} of ${p.pieces}`, 'num'], ['Total', p => money(p.total), 'num'], ['Paid', p => money(p.paid), 'num'], ['Expected', p => date(p.expectedOn)], ['Made', p => date(p.createdAt)]]} />
    </>
  );
}
const Receive = ({ p, close, reload }) => {
  const [rows, setRows] = useState(p.items.filter(i => i.received < i.quantity).map(i => ({ ...i, good: i.quantity - i.received, damaged: 0 })));
  const change = (i, part) => setRows(rows.map((r, n) => (n === i ? { ...r, ...part } : r)));
  return (
    <Form fields={[['notes', 'Note (optional)', { maxLength: 280, wide: true }]]} start={{ notes: '' }} button="Book them in" done="The goods are in stock." onDone={() => { close(); reload(); }}
      onSave={v => post(`/admin/purchases/${p.id}/receive`, { ...v, items: rows.map(r => ({ variantId: r.variantId, good: r.good ?? 0, damaged: r.damaged ?? 0 })) })}>{() => rows.map((r, i) => (
        <div className="line-row short" key={r.variantId}><p><b>{r.name}</b><br /><span className="hint">{r.quantity - r.received} still to come</span></p><Input f={['good', 'Good', { type: 'number', step: 1 }]} value={r.good} onChange={good => change(i, { good })} /><Input f={['damaged', 'Damaged', { type: 'number', step: 1 }]} value={r.damaged} onChange={damaged => change(i, { damaged })} /></div>
      ))}</Form>
  );
};
export function Purchase({ id }) {
  return (
    <Load path={`/admin/purchases/${id}`}>{(p, reload) => {
      const paid = p.payments.reduce((n, x) => n + x.amount, 0);
      const open = ['Ordered', 'PartlyReceived'].includes(p.status);
      const name = v => p.items.find(i => i.variantId === v)?.name;
      return (
        <>
          <Head title={p.number} back={['#/purchases', 'Purchase orders']} tag={<Tag of={p.status} />}>
            {p.status === 'Draft' && <Sure className="button" label="Mark as ordered" text="Do this after you sent the order to the supplier. It can’t be changed after that." work={async () => { await post(`/admin/purchases/${id}/order`); reload(); }} />}
            {open && <Open label="Goods arrived" wide>{close => <Receive p={p} close={close} reload={reload} />}</Open>}
            {['Draft', 'Ordered', 'PartlyReceived'].includes(p.status) && <Sure label={p.status === 'PartlyReceived' ? 'Nothing more will come' : 'Cancel it'} text="What already arrived stays in stock." work={async () => { await post(`/admin/purchases/${id}/cancel`); reload(); }} />}
          </Head>
          <div className="cols main-side">
            <div className="stack">
              <Card title="Things"><Table head={['Thing', 'Ordered', 'Arrived', 'Cost of one', 'Total']} rows={p.items.map(i => [<span key="n">{i.name}<small>{i.sku}</small></span>, i.quantity, i.received, money(i.unitCost), money(i.quantity * i.unitCost)])} /></Card>
              <Card title="Goods receipts"><Table empty="Nothing has arrived yet." head={['Number', 'When', 'What', 'By']} rows={p.receipts.map(r => [r.number, time(r.at), <span key="w">{r.items.map(i => `${name(i.variantId)}: ${i.good} good${i.damaged ? `, ${i.damaged} damaged` : ''}`).join('; ')}{r.notes && <small>{r.notes}</small>}</span>, r.by])} /></Card>
            </div>
            <div className="stack">
              <Card><Facts rows={[['Supplier', p.supplier], ['Goes to', p.warehouse], ['Expected', p.expectedOn && date(p.expectedOn)], ['Made', `${date(p.createdAt)}, ${p.createdBy}`], ['Notes', p.notes], ['Total', <b key="t">{money(p.total)}</b>], ['Paid', money(paid)], ['Still to pay', money(p.total - paid)]]} /></Card>
              <Card title="Payments to the supplier">
                <Table empty="Nothing paid yet." head={['Paid on', 'Amount', 'Reference']} rows={p.payments.map(x => [date(x.paidOn), money(x.amount), x.reference])} />
                {!['Draft', 'Cancelled'].includes(p.status) && paid < p.total && <Open label="Write down a payment" className="button line">{close => <Form start={{ amount: Math.round((p.total - paid) * 100) / 100, paidOn: today(), reference: '' }} fields={[['amount', 'Amount (₹)', { type: 'number', required: true }], ['paidOn', 'Paid on', { type: 'date', max: today(), required: true }], ['reference', 'UPI or bank number', { wide: true }]]} onSave={v => post(`/admin/purchases/${id}/pay`, v)} onDone={() => { close(); reload(); }} />}</Open>}
              </Card>
            </div>
          </div>
        </>
      );
    }}</Load>
  );
}
