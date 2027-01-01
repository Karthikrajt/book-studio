import { call, drop, post, put } from '../api.js';
import { Card, Facts, Field, Form, Head, Input, List, Load, Open, Problem, Stars, Sure, Table, Tag, Wait, date, money, options, time, useAnswer, useDesk, words } from './kit.jsx';

export function Customers({ query }) {
  const { may } = useDesk();
  return (
    <>
      <Head title="Customers" />
      <List path="/admin/customers" label="Customers" search="Name, email or phone" query={query} empty="Nobody has made an account yet. People can also order without one."
        columns={[
          ['Name', c => <><a href={`#/customers/${c.id}`}><b>{c.displayName || c.email}</b></a><small>since {date(c.createdAt)}</small></>], ['Email', c => <>{c.email}{!c.emailConfirmed && <small>not confirmed</small>}</>], ['Phone', c => c.phoneNumber ?? '–'], ['Orders', c => (may('orders.view') ? <a href={`#/orders?customer=${c.id}`}>{c.orders}</a> : c.orders), 'num'], ['Spent', c => money(c.spent), 'num'],
          ['Account', c => <Tag of={c.blocked ? 'Rejected' : 'Active'}>{c.blocked ? 'Closed' : 'Open'}</Tag>],
        ]} />
    </>
  );
}

/** The server gives customers as a list only, so this looks for the one in it. */
async function findCustomer(id) {
  for (let page = 1; ; page += 1) {
    const { items, total, size } = await call(`/admin/customers?size=100&page=${page}`);
    const one = items.find(c => c.id === id);
    if (one || page * size >= total) return one ?? null;
  }
}
export function Customer({ id }) {
  const { may } = useDesk();
  const [c, error, reload] = useAnswer(() => findCustomer(id), [id]);
  if (error) return <><Head title="Customer" back={['#/customers', 'Customers']} /><Problem error={error} /></>;
  if (c === null) return <Head title="There is no such customer" back={['#/customers', 'Customers']} />;
  if (!c) return <Wait />;
  return (
    <>
      <Head title={c.displayName || c.email} back={['#/customers', 'Customers']} tag={<Tag of={c.blocked ? 'Rejected' : 'Active'}>{c.blocked ? 'Closed' : 'Open'}</Tag>} />
      <div className="cols">
        <Card title="Who"><Facts rows={[['Email', <span key="e"><a href={`mailto:${c.email}`}>{c.email}</a>{!c.emailConfirmed && ' (not confirmed)'}</span>], ['Phone', c.phoneNumber && <a key="p" href={`tel:${c.phoneNumber}`}>{c.phoneNumber}</a>], ['Customer since', date(c.createdAt)], ['Last signed in', c.lastSignInAt && date(c.lastSignInAt)]]} /></Card>
        <Card title="Orders"><Facts rows={[['Paid orders', c.orders], ['Spent', money(c.spent)]]} />{may('orders.view') && <p><a href={`#/orders?customer=${c.id}`}>See the orders</a></p>}</Card>
        {may('customers.edit') && (
          <Card title="Account">
            <p>{c.blocked ? 'This account is closed: they can’t sign in.' : 'If you close the account, they are signed out at once and can’t sign in. Their orders stay.'}</p>
            <div><Sure className="button small line" label={c.blocked ? 'Open it again' : 'Close the account'} text={c.blocked ? undefined : 'They are signed out at once and can’t sign in. Their orders stay.'} work={async () => { await post(`/admin/customers/${c.id}/${c.blocked ? 'unblock' : 'block'}`); reload(); }} /></div>
          </Card>
        )}
      </div>
    </>
  );
}

const STEPS = ['New', 'Contacted', 'Sourcing', 'Quoted', 'Accepted', 'Declined', 'Closed'];
const show = v => (Array.isArray(v) ? v.join(', ') : v === true ? 'Yes' : String(v));
function Offer({ e, close, reload }) {
  const [settings, e1] = useAnswer(() => call('/admin/settings'), []);
  const [taxes, e2] = useAnswer(() => call('/admin/taxes'), []);
  const { say } = useDesk();
  if (e1 ?? e2) return <Problem error={e1 ?? e2} />;
  if (!settings || !taxes) return null;
  const mail = e.contact.includes('@');
  const address = (key, label, more) => ['address.' + key, label, more];
  const gst = Boolean(settings.store.gstin);
  return (
    <Form button="Make the offer and email it" done="The offer is on its way." start={{ email: mail ? e.contact : '', 'address.name': e.name, 'address.phone': mail ? '' : e.contact, 'address.line1': '', 'address.line2': '', 'address.city': '', 'address.stateCode': settings.store.stateCode, 'address.pin': '', delivery: 0, daysToPay: 5, note: '', lines: [{ name: e.kind === 'gift' ? 'Return gift pack' : '', quantity: e.details?.Packs ?? 1, unitPrice: null, taxCategoryId: null }] }}
      onSave={v => post(`/admin/enquiries/${e.id}/offer`, { email: v.email, delivery: v.delivery ?? 0, daysToPay: Math.round(v.daysToPay ?? 5), note: v.note, address: Object.fromEntries(Object.entries(v).filter(([k]) => k.startsWith('address.')).map(([k, x]) => [k.slice(8), x])), lines: v.lines.map(l => ({ ...l, unitPrice: l.unitPrice ?? 0 })) })}
      onDone={r => { say(`Order ${r.number} waits for payment.`); close(); reload(); }} fields={[
        ['email', 'Email', { type: 'email', required: true }], address('name', 'Name', { required: true }), address('phone', 'Mobile number', { type: 'tel', required: true }), address('line1', 'House and street', { required: true }), address('line2', 'Area or landmark'), address('stateCode', 'State', { type: 'select', options: settings.states.map(s => [s.code, s.name]) }), address('city', 'Town or city', { type: 'town', required: true, state: v => v['address.stateCode'] }), address('pin', 'PIN code', { type: 'pin', required: true, state: v => v['address.stateCode'], town: v => v['address.city'] }),
        ['delivery', 'Delivery (₹)', { type: 'number' }], ['daysToPay', 'Days to pay', { type: 'number', step: 1, min: 1, max: 30 }], ['note', 'Note for the buyer', { type: 'textarea', rows: 2 }],
      ]}>{(v, set) => (
        <div className="stack"><h3>What you offer</h3>
          {v.lines.map((l, i) => {
            const change = part => set({ lines: v.lines.map((x, n) => (n === i ? { ...x, ...part } : x)) });
            return (
              <div className="stack" key={i}>
                <div className="line-row"><Field label="Thing" value={l.name} maxLength="200" onChange={x => change({ name: x.target.value })} /><Input f={['q', 'How many', { type: 'number', step: 1, min: 1 }]} value={l.quantity} onChange={quantity => change({ quantity })} /><Input f={['p', 'Price of one (₹)', { type: 'number' }]} value={l.unitPrice} onChange={unitPrice => change({ unitPrice })} />{v.lines.length > 1 ? <button type="button" className="plain" onClick={() => set({ lines: v.lines.filter((_, n) => n !== i) })}>Remove</button> : <span />}</div>
                {gst && <Input f={['t', 'Tax category', { type: 'select', options: [['', 'Choose'], ...taxes.filter(t => t.active).map(t => [t.id, `${t.name} (${t.ratePercent}%)`])] }]} value={l.taxCategoryId} onChange={taxCategoryId => change({ taxCategoryId })} />}
              </div>
            );
          })}
          <div className="actions"><button type="button" className="button line small" onClick={() => set({ lines: [...v.lines, { name: '', quantity: 1, unitPrice: null, taxCategoryId: null }] })}>Add a thing</button><b>Total {money(v.lines.reduce((n, l) => n + (l.quantity ?? 0) * (l.unitPrice ?? 0), 0) + (v.delivery ?? 0))}</b></div>
          <p className="hint">These things don’t come out of the stock by themselves.</p>
        </div>
      )}</Form>
  );
}
export function Enquiries({ query }) {
  const { may, say } = useDesk();
  return (
    <>
      <Head title="Enquiries" />
      <List path="/admin/enquiries" label="Enquiries" search="Number, name, contact or words" query={query} filters={[['status', 'Status', options(STEPS, 'All')]]} empty="No enquiry yet. Gift packs, questions and wishes from the shop show here."
        columns={[
          ['Enquiry', e => <><b>{e.number}</b><small>{words(e.kind)}, {date(e.createdAt)}</small></>], ['From', e => <>{e.name}<small>{e.contact}</small>{e.wantsNews && <small>wants news</small>}</>],
          ['What', e => <>{e.text}{Object.keys(e.details ?? {}).length > 0 && <details><summary>Details</summary><ul className="log">{Object.entries(e.details).filter(([, v]) => v !== null && v !== false && v !== '').map(([k, v]) => <li key={k}><small>{k}</small>{show(v)}</li>)}</ul></details>}</>],
          ['Status', e => <><Tag of={e.status} />{e.answer && <small>We said: {e.answer}</small>}{e.note && <small>Note: {e.note}</small>}</>],
          ['Do', (e, reload) => (
            <div className="actions">
              {may('customers.edit') && <Open label="Answer" className="button small" title={`${e.number}, ${e.name}`}>{close => <Form start={{ status: e.status === 'New' ? 'Contacted' : e.status, answer: e.answer ?? '', note: e.note ?? '' }} fields={[['answer', 'Answer', { type: 'textarea', maxLength: 1900, hint: e.contact.includes('@') ? 'We email it, and it shows under “Follow your order”.' : 'It shows under “Follow your order”. They gave no email, so please call them too.' }], ['status', 'Status', { type: 'select', options: options(STEPS) }], ['note', 'Our own note', { type: 'textarea', rows: 2, hint: 'Only the team sees it.' }]]} onSave={v => post(`/admin/enquiries/${e.id}`, v)} done="Saved." onDone={r => { if (r?.mailed) say('Saved, and the email is on its way.'); close(); reload(); }} />}</Open>}
              {e.orderId ? may('orders.view') && <a href={`#/orders/${e.orderId}`}>Its order</a> : may('orders.edit') && may('customers.edit') && e.kind !== 'help' && <Open label="Make an offer" className="button small line" wide>{close => <Offer e={e} close={close} reload={reload} />}</Open>}
            </div>
          )],
        ]} />
    </>
  );
}

export const Reviews = ({ query }) => (
  <>
    <Head title="Reviews" />
    <p className="hint">Only buyers can write one. It shows in the shop once you allow it. Please don’t hide a review only because it is bad: buyers must be able to trust them.</p>
    <List path="/admin/reviews" label="Reviews" query={query} filters={[['status', 'Status', options(['Waiting', 'Shown', 'Hidden'], 'All')]]} empty="No review yet."
      columns={[
        ['Product', r => <><b>{r.product}</b><small>{date(r.createdAt)}</small></>], ['Review', r => <><Stars n={r.stars} /> {r.authorName}<small>{r.text}</small>{r.reply && <small>We said: {r.reply}</small>}</>], ['Status', r => <Tag of={r.status} />],
        ['Do', (r, reload) => {
          const set = status => async () => { await post(`/admin/reviews/${r.id}`, { status, reply: r.reply }); reload(); };
          return <div className="actions">{r.status !== 'Shown' && <Sure className="button small" label="Show it" work={set('Shown')} />}{r.status !== 'Hidden' && <Sure className="button small line" label="Hide it" work={set('Hidden')} />}<Open label="Reply" className="plain">{close => <Form fields={[['reply', 'Our reply, shown under it', { type: 'textarea', maxLength: 1900 }]]} start={{ reply: r.reply ?? '' }} onSave={v => post(`/admin/reviews/${r.id}`, { status: r.status, ...v })} onDone={() => { close(); reload(); }} />}</Open></div>;
        }],
      ]} />
  </>
);

export function Team() {
  return (
    <Load path="/admin/staff">{({ people, roles }, reload) => {
      const pick = ['roles', 'Roles', { type: 'many', options: roles.map(r => [r.name, r.name]) }];
      return (
        <>
          <Head title="Team"><Open label="Invite someone">{close => <Form fields={[['email', 'Email', { type: 'email', required: true }], ['name', 'Name'], pick]} start={{ email: '', name: '', roles: [] }} button="Invite" done="They are on the team, and the invitation is on its way." onSave={v => post('/admin/staff', v)} onDone={() => { close(); reload(); }}>{() => <p className="hint">They get an email to choose a password. With Google, they sign in with this same address. Nobody else’s Google account opens this portal.</p>}</Form>}</Open></Head>
          <Card><Table label="Team" head={['Name', 'Roles', 'Signs in with', 'Last here', 'Do']} rows={people.map(p => [
            <span key="n"><b>{p.name}</b>{p.me && ' (you)'}<small>{p.email}</small></span>, p.roles.join(', ') || 'None', <span key="s">{[p.hasPassword && 'password', p.google && 'Google'].filter(Boolean).join(', ') || 'not yet'}<small>{p.twoFactorEnabled ? 'with a code' : 'without a code'}</small></span>, p.lastSignInAt ? time(p.lastSignInAt) : 'Never',
            <div className="actions" key="d"><Open label="Change" className="button line small" title={p.email}>{close => <Form fields={[['name', 'Name', { wide: true }], pick]} start={p} onSave={v => put(`/admin/staff/${p.id}`, { name: v.name, roles: v.roles })} onDone={() => { close(); reload(); }} />}</Open>
              {!p.hasPassword && <Sure className="plain" label="Send the invitation again" work={() => post(`/admin/staff/${p.id}/invite`)} />}{!p.me && <Sure className="plain" label="Remove" danger text="They are signed out at once. What they did stays in the log." work={async () => { await drop(`/admin/staff/${p.id}`); reload(); }} />}</div>,
          ])} /></Card>
        </>
      );
    }}</Load>
  );
}
export function Roles() {
  return (
    <Load path="/admin/staff">{({ roles, permissions }, reload) => {
      const START = ['Super Admin', 'Admin', 'Inventory Manager', 'Order Manager', 'Content Manager', 'Customer Support'];
      const edit = r => close => <Form fields={[['name', 'Name', { required: true, disabled: START.includes(r.name), wide: true }], ['permissions', 'May', { type: 'many', options: permissions.map(p => [p.key, p.name]) }]]} start={r} onSave={v => (r.id ? put(`/admin/roles/${r.id}`, v) : post('/admin/roles', v))} onDone={() => { close(); reload(); }} />;
      return (
        <>
          <Head title="Roles"><Open label="New role" wide>{edit({ name: '', permissions: [] })}</Open></Head>
          <div className="cols">{roles.map(r => (
            <Card key={r.id} title={r.name}>
              <p className="hint">{r.people === 1 ? '1 person' : `${r.people} people`}</p>
              {r.name === 'Super Admin' ? <p>Everything, always.</p> : <ul>{permissions.filter(p => r.permissions.includes(p.key)).map(p => <li key={p.key}>{p.name}</li>)}</ul>}
              {r.name !== 'Super Admin' && <div className="actions"><Open label="Change" className="button line small" title={r.name} wide>{edit(r)}</Open>{!START.includes(r.name) && r.people === 0 && <Sure className="plain" label="Delete" danger work={async () => { await drop(`/admin/roles/${r.id}`); reload(); }} />}</div>}
            </Card>
          ))}</div>
        </>
      );
    }}</Load>
  );
}
