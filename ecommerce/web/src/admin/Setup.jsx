import { useState } from 'react';
import { call, drop, post, put } from '../api.js';
import { Sign } from './Dashboard.jsx';
import { CHARGES, POLICIES, QUESTIONS, SECTIONS, START } from '../rules.js';
import { Card, Copy, Do, Facts, Field, Form, Head, List, Load, Open, Problem, Sure, Table, Tag, Tick, Tile, Wait, money, options, time, useAnswer, useDesk, words } from './kit.jsx';

/* Coupons and promotions: the same thing, with a code or without */
const KINDS = ['Percent', 'Fixed', 'FreeShipping'];
const saves = c => (c.kind === 'FreeShipping' ? 'Free delivery' : c.kind === 'Percent' ? `${c.value}% off${c.maximumDiscount ? `, at most ${money(c.maximumDiscount)}` : ''}` : `${money(c.value)} off`);
export function Codes({ name, title }) {
  const automatic = name === 'promotions';
  const [products] = useAnswer(() => call('/admin/products/variants'), []);
  const [cats] = useAnswer(() => call('/admin/categories'), []);
  const things = [...new Map((products ?? []).map(p => [p.productId, p.product]))];
  const edit = (c, reload) => close => (
    <Form start={{ ...c, minimumCart: c.minimumCart ?? 0 }} onSave={v => { const body = { ...v, automatic, value: v.value ?? 0, minimumCart: v.minimumCart ?? 0 }; return c.id ? put(`/admin/coupons/${c.id}`, body) : post('/admin/coupons', body); }} onDone={() => { close(); reload(); }} fields={[
      !automatic && ['code', 'Code', { required: true, maxLength: 30, placeholder: 'PONGAL10', autoCapitalize: 'characters' }], ['name', automatic ? 'Name the buyer sees' : 'Name for us', { required: automatic, maxLength: 80, wide: automatic }],
      ['kind', 'What it does', { type: 'select', options: options(KINDS) }], ['value', 'How much', { type: 'number', required: true, when: v => v.kind !== 'FreeShipping', hint: 'Percent or rupees, as chosen beside it.' }], ['maximumDiscount', 'At most (₹, optional)', { type: 'number', when: v => v.kind === 'Percent' }], ['minimumCart', 'From a cart of (₹)', { type: 'number' }],
      ['startsAt', 'Starts (optional)', { type: 'moment' }], ['endsAt', 'Ends (optional)', { type: 'moment' }], ['usageLimit', 'Times it can be used in all (optional)', { type: 'number', step: 1 }], ['perCustomerLimit', 'Times for one buyer (optional)', { type: 'number', step: 1 }],
      !automatic && ['customerEmail', 'Only for this email address (optional)', { type: 'email' }], ['firstOrderOnly', 'Only for a first order', { type: 'tick' }], ['active', 'Switched on', { type: 'tick' }],
      ['categoryIds', 'Only in these categories (none ticked: all)', { type: 'many', options: (cats ?? []).map(x => [x.id, x.name]) }], things.length > 0 && ['productIds', 'Only for these products (none ticked: all)', { type: 'many', options: things }],
    ]} />
  );
  const fresh = { code: '', name: '', kind: 'Percent', value: null, minimumCart: 0, perCustomerLimit: automatic ? null : 1, firstOrderOnly: false, active: true, categoryIds: [], productIds: [] };
  return (
    <Load path={`/admin/coupons?automatic=${automatic}`} keys={[name]}>{(all, reload) => (
      <>
        <Head title={title}><Open label={automatic ? 'New promotion' : 'New coupon'} wide>{edit(fresh, reload)}</Open></Head>
        <p className="hint">{automatic ? 'A promotion works by itself, without a code. A cart gets one discount: the buyer’s code, or else the promotion that saves them most.' : 'The buyer types the code at the checkout. One code for one order.'}</p>
        <Card><Table label={title} empty={automatic ? 'No promotion yet.' : 'No coupon yet.'} head={[automatic ? 'Promotion' : 'Code', 'Saves', 'When', 'Used', 'State', 'Do']} rows={all.map(({ coupon: c, uses }) => [
          <span key="c"><b>{automatic ? c.name : c.code}</b>{!automatic && c.name !== c.code && <small>{c.name}</small>}</span>, <span key="s">{saves(c)}{c.minimumCart > 0 && <small>from {money(c.minimumCart)}</small>}</span>, [c.startsAt && `from ${time(c.startsAt)}`, c.endsAt && `until ${time(c.endsAt)}`].filter(Boolean).join(' ') || 'Always',
          `${uses}${c.usageLimit ? ` of ${c.usageLimit}` : ''}`, <Tag key="t" of={!c.active || (c.endsAt && new Date(c.endsAt) < new Date()) ? 'x' : 'Active'}>{!c.active ? 'Off' : c.endsAt && new Date(c.endsAt) < new Date() ? 'Over' : c.startsAt && new Date(c.startsAt) > new Date() ? 'Soon' : 'On'}</Tag>,
          <div className="actions" key="d"><Open label="Change" className="button line small" wide title={c.name || c.code}>{edit(c, reload)}</Open>{uses === 0 && <Sure className="plain" label="Delete" danger work={async () => { await drop(`/admin/coupons/${c.id}`); reload(); }} />}</div>,
        ])} /></Card>
      </>
    )}</Load>
  );
}

/* Store settings. Three pages change parts of the same settings, so each one sends the newest rest along. */
export const saveStore = async part => { const { store } = await call('/admin/settings'); return put('/admin/settings', { ...store, ...part }); };
const only = (fields, from) => Object.fromEntries(fields.filter(Boolean).map(f => [f[0], from[f[0]]]));

export function Store() {
  const { refresh } = useDesk();
  return (
    <Load path="/admin/settings">{({ store, missing, states }, reload) => {
      const fields = [
        ['part1', 'Your business', { type: 'part' }], ['legalName', 'Legal name of the business', { wide: true, maxLength: 150, hint: 'On invoices and at the end of every page.' }], ['address', 'Address', { wide: true, maxLength: 280 }], ['stateCode', 'State', { type: 'select', options: states.map(s => [s.code, s.name]) }], ['city', 'Town or city', { type: 'town', state: v => v.stateCode }], ['pin', 'PIN code', { type: 'pin', state: v => v.stateCode, town: v => v.city }], ['gstin', 'GSTIN', { maxLength: 15, hint: 'Empty: not registered, and no tax is shown or collected.' }],
        ['part2', 'How customers reach you', { type: 'part' }], ['email', 'Email for customers', { type: 'email' }], ['phone', 'Phone for customers', { type: 'tel' }], ['whatsApp', 'WhatsApp number for customers', { type: 'tel', placeholder: '98765 43210', wide: true, hint: 'The shop then shows a WhatsApp button that opens a chat with you. Everyone can see this number. Empty: no button.' }], ['siteUrl', 'Web address of the shop', { type: 'url', placeholder: 'https://', wide: true, hint: 'For links in emails and for sign-in with Google.' }], ['part3', 'Orders', { type: 'part' }], ['invoicePrefix', 'Letters before invoice numbers', { maxLength: 5 }], ['minutesToPay', 'Minutes to pay', { type: 'number', step: 1, min: 10, hint: 'The things are kept that long.' }], ['guestCheckout', 'People can order without an account', { type: 'tick' }],
        ['part4', 'Your products', { type: 'part' }], ['buysFromSuppliers', 'We also buy from suppliers', { type: 'tick', wide: true, hint: 'Off: everything is your own. On: Suppliers and Purchase orders show under Products.' }],
      ];
      return (
        <>
          <Head title="Store details">
            {store.open ? <Sure label="Close the shop" text="Nobody can order until you open it again. Orders already made go on." work={async () => { await saveStore({ open: false }); reload(); }} /> : <Sure className="button" label="Open the shop" text="From now on customers can order and pay. Is everything checked?" work={async () => { await saveStore({ open: true }); reload(); }} />}
          </Head>
          <Card title={store.open ? 'The shop is open' : 'The shop is closed'}><div><Sign open={store.open} /></div>{store.open ? <p>Customers can order.</p> : missing.length ? <><p>Before it can open:</p><ul className="log">{missing.map(m => <li key={m}>{m}</li>)}</ul></> : <p>Everything needed is there. Open it when you are ready.</p>}</Card>
          <Card><Form fields={fields} start={only(fields, store)} onSave={saveStore} onDone={() => { reload(); refresh(); }} /></Card>
        </>
      );
    }}</Load>
  );
}
export function Delivery() {
  return (
    <Load path="/admin/settings">{({ store }, reload) => {
      const fields = [
        ['deliveryCharge', 'Delivery charge for one order (₹)', { type: 'number', hint: 'Empty: not decided, so nothing with a parcel can be ordered. 0: always free.' }], ['freeDeliveryFrom', 'Free from (₹, optional)', { type: 'number' }], ['shippingTaxPercent', 'GST on the delivery charge (%)', { type: 'number', hint: 'Ask your accountant. Used only with a GSTIN.' }],
        ['liveRatesFrom', 'Real courier prices at the checkout', { type: 'select', options: [['', 'No, use my charge'], ['shiprocket', 'From Shiprocket'], ['delhivery', 'From Delhivery']], hint: 'If the courier doesn’t answer, your charge above is used.' }], ['noDeliveryPins', 'PIN codes we don’t deliver to', { hint: 'How they start, with commas: 19, 744. Whole states: Setup, States, cities and places.', wide: true }], ['returnDays', 'Days to ask for a return', { type: 'number', step: 1, hint: '0: no limit is shown or used.' }],
      ];
      return (
        <>
          <Head title="Delivery and returns" />
          <Card><Form fields={fields} start={only(fields, store)} onSave={v => saveStore({ ...v, shippingTaxPercent: v.shippingTaxPercent ?? 0, returnDays: Math.round(v.returnDays ?? 0) })} onDone={reload} /></Card>
          <Card title="Extra charges for one return gift pack (₹)"><p className="hint">The gift pack builder adds these to its estimate. A box you empty goes back to the price that came with the shop.</p><Form fields={Object.entries(CHARGES).map(([k, [label]]) => [k, label, { type: 'number' }])} start={{ ...START.charges, ...store.giftCharges }} onSave={v => saveStore({ giftCharges: Object.fromEntries(Object.entries(v).filter(([, n]) => n !== null && n !== undefined)) })} onDone={reload} /></Card>
        </>
      );
    }}</Load>
  );
}
export function SignInRules() {
  const { me } = useDesk();
  return (
    <Load path="/admin/settings">{({ store }, reload) => (
      <>
        <Head title="Sign-in rules" />
        <div className="cols">
          <Card title="The team">
            <Form fields={[['adminsNeedCode', 'Everyone on the team needs an authenticator code', { type: 'tick', wide: true, hint: me.twoFactorEnabled ? 'Whoever has none yet sets it up at the next sign-in.' : 'First switch on your own, under “My account”.' }], ['domains', 'Google addresses that may sign in', { type: 'textarea', rows: 3, hint: 'One domain on each line, such as example.com. Empty: any address you invited. An address that isn’t on the team never gets in.' }]]}
              start={{ adminsNeedCode: store.adminsNeedCode, domains: store.adminGoogleDomains.join('\n') }} onSave={v => saveStore({ adminsNeedCode: v.adminsNeedCode, adminGoogleDomains: v.domains.split(/[\s,]+/).map(d => d.trim().replace(/^@/, '').toLowerCase()).filter(Boolean) })} onDone={reload} />
          </Card>
          <Card title="Always so">
            <ul className="log">
              <li>Passwords have at least 10 characters.</li><li>Five wrong tries lock an account for 15 minutes.</li><li>The team is signed out after 10 hours without use, customers after 30 days.</li><li>A changed password, a closed account or a taken role counts at once, on every device.</li><li>A Google account never becomes part of the team by itself. You invite people under <a href="#/team">Team</a>.</li>
            </ul>
          </Card>
        </div>
      </>
    )}</Load>
  );
}

/** The questions that come with the shop, in the shape the server keeps. */
const OUR_QUESTIONS = QUESTIONS.map(([group, ask, answer]) => ({ group, ask, answer }));
export function Content() {
  return (
    <Load path="/admin/settings">{({ store }, reload) => {
      const order = [...new Set([...store.homeSections.filter(id => SECTIONS[id]), ...Object.keys(SECTIONS)])];
      const start = { policies: store.policies, questions: store.questions.length ? store.questions : OUR_QUESTIONS, homeSections: order, hiddenSections: store.hiddenSections };
      return (
        <>
          <Head title="Policies and home page" />
          <Form fields={[]} start={start} onSave={v => put('/admin/settings/content', v)} onDone={reload}>{(v, set) => {
            const ask = (i, part) => set({ questions: v.questions.map((q, n) => (n === i ? { ...q, ...part } : q)) });
            const move = (i, by) => { const list = [...v.homeSections]; [list[i], list[i + by]] = [list[i + by], list[i]]; set({ homeSections: list }); };
            return (
              <>
                <Card title="Policies"><p className="hint">A page counts as yours once you write and save its text here. Until then the shop shows our draft, marked as a draft.</p>
                  {Object.entries(POLICIES).map(([id, [name, draft, open]]) => (
                    <details key={id}><summary>{name} {v.policies[id] ? '' : '(draft)'}</summary>
                      <div className="stack">
                        <Field label="Text" as="textarea" rows="8" maxLength="30000" value={v.policies[id] ?? ''} placeholder={draft} hint={`To decide: ${open}`} onChange={e => set({ policies: { ...v.policies, [id]: e.target.value } })} />
                        {!v.policies[id] && <div><button type="button" className="button line small" onClick={() => set({ policies: { ...v.policies, [id]: draft } })}>Start from the draft</button></div>}
                      </div>
                    </details>
                  ))}</Card>
                <Card title="Questions and answers"><p className="hint">The help page shows one tile for each group, in this order.</p>
                  {JSON.stringify(v.questions) !== JSON.stringify(OUR_QUESTIONS) && <div className="stack"><div><button type="button" className="button line small" onClick={() => set({ questions: OUR_QUESTIONS })}>Use our {OUR_QUESTIONS.length} questions</button></div><p className="hint">This replaces the whole list below. The shop changes only when you press Save.</p></div>}
                  {v.questions.map((q, i) => (
                    <details key={i}><summary>{q.ask || 'New question'}</summary><div className="stack">
                      <Field label="Group" value={q.group} maxLength="60" onChange={e => ask(i, { group: e.target.value })} /><Field label="Question" value={q.ask} maxLength="300" onChange={e => ask(i, { ask: e.target.value })} /><Field label="Answer" as="textarea" rows="3" maxLength="3000" value={q.answer} onChange={e => ask(i, { answer: e.target.value })} />
                      <button type="button" className="plain" onClick={() => set({ questions: v.questions.filter((_, n) => n !== i) })}>Remove</button></div></details>
                  ))}
                  <div><button type="button" className="button line small" onClick={() => set({ questions: [...v.questions, { group: v.questions.at(-1)?.group ?? '', ask: '', answer: '' }] })}>Add a question</button></div>
                </Card>
                <Card title="Parts of the home page">
                  <ul>{v.homeSections.map((id, i) => (
                    <li key={id} className="actions"><Tick checked={!v.hiddenSections.includes(id)} onChange={e => set({ hiddenSections: e.target.checked ? v.hiddenSections.filter(x => x !== id) : [...v.hiddenSections, id] })}>{SECTIONS[id]}</Tick>
                      {i > 0 && <button type="button" className="plain" aria-label={`Move up: ${SECTIONS[id]}`} onClick={() => move(i, -1)}>Up</button>}{i < v.homeSections.length - 1 && <button type="button" className="plain" aria-label={`Move down: ${SECTIONS[id]}`} onClick={() => move(i, 1)}>Down</button>}</li>
                  ))}</ul>
                </Card>
              </>
            );
          }}</Form>
        </>
      );
    }}</Load>
  );
}

/* Emails */
function Template({ t, close, reload }) {
  const [html, setHtml] = useState(null);
  const [error, setError] = useState(null);
  return (
    <Form start={t} fields={[['subject', 'Subject', { required: true, maxLength: 200, wide: true }], ['body', 'Text', { type: 'textarea', rows: 9, hint: 'Words in {{double brackets}} are filled in for each email.' }], !t.always && ['enabled', 'Send this email', { type: 'tick' }]]} onSave={v => put(`/admin/emails/templates/${t.key}`, { subject: v.subject, body: v.body, enabled: v.enabled })} onDone={() => { close(); reload(); }}>{v => (
      <>
        <div className="actions"><Do className="button line" onError={setError} work={async () => setHtml((await post(`/admin/emails/templates/${t.key}/preview`, { subject: v.subject, body: v.body, enabled: true })).html)}>See it</Do>{t.changed && <Do className="plain" onError={setError} work={async () => { await drop(`/admin/emails/templates/${t.key}`); close(); reload(); }}>Go back to the built-in text</Do>}</div>
        <Problem error={error} />
        {html && <iframe className="mail" title="The email" sandbox="" srcDoc={html} />}
      </>
    )}</Form>
  );
}
export const Templates = () => (
  <Load path="/admin/emails/templates">{(all, reload) => (
    <>
      <Head title="Email texts" />
      {[['To customers', all.filter(t => !t.forTeam)], ['To the team', all.filter(t => t.forTeam)]].filter(([, l]) => l.length).map(([name, list]) => (
        <Card key={name} title={name}><Table label={name} head={['Email', 'Subject', 'State', 'Do']} rows={list.map(t => [<b key="n">{t.name}</b>, t.subject, <span key="s"><Tag of={t.enabled ? 'Active' : 'x'}>{t.always ? 'Always sent' : t.enabled ? 'On' : 'Off'}</Tag>{t.changed && <small>your own text</small>}</span>, <Open key="d" label="Change" className="button line small" title={t.name} wide>{close => <Template t={t} close={close} reload={reload} />}</Open>])} /></Card>
      ))}
    </>
  )}</Load>
);
export const Emails = ({ query }) => {
  const { say } = useDesk();
  return (
    <>
      <Head title="Emails sent" />
      <List path="/admin/emails" label="Emails" search="Address or subject" query={query} filters={[['status', 'Status', options(['Waiting', 'Sent', 'Failed'], 'All')]]} empty="No email yet."
        columns={[['When', e => time(e.sentAt ?? e.createdAt)], ['To', e => e.to], ['Subject', e => e.subject], ['Status', e => <><Tag of={e.status} />{e.error && <small className="error">{e.error}</small>}</>], ['Do', (e, reload) => <div className="actions">{e.status === 'Failed' && <Do className="button line small" onError={x => x && say(x.message)} work={async () => { await post(`/admin/emails/${e.id}/retry`); say('We try again in a minute.'); reload(); }}>Send again</Do>}{e.orderId && <a href={`#/orders/${e.orderId}`}>Order</a>}</div>]]} />
    </>
  );
};

/* Connections to other companies */
const HELP = {
  google: 'Customers and invited team members sign in with their Google account. Google asks for a web address with a name; it doesn’t accept a bare IP address.', razorpay: 'Customers pay with UPI, card or net banking. Start in test mode with the rzp_test_ keys.', shiprocket: 'Makes labels, pickups and tracking. Use the API user you make in Shiprocket’s settings, not your own sign-in.',
  delhivery: 'The same with Delhivery directly.', email: 'Order news and password links. Either connect a Gmail address or type the details of an SMTP service.',
};
const FACE = { google: 'key', razorpay: 'card', shiprocket: 'truck', delhivery: 'truck', email: 'mail' };
function Connection({ i, site, callback, reload }) {
  const { say } = useDesk();
  const [result, setResult] = useState(null);
  const [error, setError] = useState(null);
  const gmail = i.key === 'email' && i.fields.find(f => f.name === 'Provider')?.value !== 'smtp';
  const fields = i.fields.filter(f => f.name !== 'GmailRefreshToken').map(f => (f.name === 'Provider'
    ? [f.name, f.label, { type: 'select', options: [['gmail', 'Gmail'], ['smtp', 'SMTP service']] }]
    : [f.name, f.label, { type: f.secret ? 'password' : 'text', autoComplete: f.secret ? 'new-password' : 'off', hint: [f.hint, f.secret && f.saved && `Saved (${f.value}). Leave it empty to keep it.`].filter(Boolean).join('. ') || undefined, when: v => !f.name.startsWith('Smtp') || v.Provider === 'smtp' }]));
  return (
    <Card>
      <div className="with-tile"><Tile icon={FACE[i.key]} area={i.state === 'Connected' ? 'setup' : i.state === 'Problem' ? 'orders' : 'home'} /><h2>{i.name}</h2></div>
      <p><Tag of={i.state} /> {i.hasModes && i.configured && <Tag of={i.live ? 'Active' : 'Waiting'}>{i.live ? 'Live' : 'Test mode'}</Tag>}</p>
      <p className="hint">{HELP[i.key]}</p>
      <Facts rows={[['Last worked', i.lastOkAt && time(i.lastOkAt)], i.state === 'Problem' && ['Problem', <span key="e" className="error">{i.lastError} ({time(i.lastErrorAt)})</span>], ['Last message', i.lastWebhookAt && time(i.lastWebhookAt)]]} />
      {(i.webhookPath || i.key === 'google') && <details><summary>Address to paste there</summary><p className="actions"><span className="address">{i.webhookPath ? site + i.webhookPath : callback}</span><Copy text={i.webhookPath ? site + i.webhookPath : callback} /></p></details>}
      {i.key === 'google' && /^https?:\/\/\d+\.\d+\.\d+\.\d+/.test(callback) && <p className="warnings">This address is a bare IP address. Google refuses those, so sign-in with Google needs your own domain first.</p>}
      {result && <p className={result.ok ? 'good' : 'error'} role="status">{result.message}</p>}
      <Problem error={error} />
      <div className="actions">
        <Open label={i.configured ? 'Change' : 'Set it up'} title={i.name} className={i.configured ? 'button line' : 'button'} wide>{close => (
          <Form start={{ enabled: i.configured ? i.enabled : true, live: i.live, ...Object.fromEntries(i.fields.map(f => [f.name, f.secret ? '' : f.value ?? (f.name === 'Provider' ? 'gmail' : '')])) }} fields={[...fields, i.hasModes && ['live', 'Live: real money and real parcels', { type: 'tick' }], ['enabled', 'Switched on', { type: 'tick' }]]}
            onSave={({ enabled, live, ...values }) => put(`/admin/integrations/${i.key}`, { enabled, live: Boolean(live), values })} done="Saved. Now test it." onDone={() => { close(); setResult(null); reload(); }}>{() => <p className="hint">Secrets are stored encrypted and are never shown again.</p>}</Form>
        )}</Open>
        {gmail && <a className="button line" href="/api/v1/auth/google/start?for=mailbox">Connect Gmail</a>}
        {i.configured && <Do onError={setError} work={async () => { const r = await post(`/admin/integrations/${i.key}/test`); setResult(r); say(r.ok ? 'It answered.' : 'It didn’t work.'); reload(); }}>Test the connection</Do>}
      </div>
    </Card>
  );
}
export function Connections({ query }) {
  const mailbox = query.get('mailbox');
  return (
    <Load path="/admin/integrations">{(d, reload) => (
      <>
        <Head title="Connections"><a className="button line" href="#/health">Health check</a></Head>
        {mailbox && <p className={mailbox === 'connected' ? 'good' : 'warnings'} role="status">{mailbox === 'connected' ? 'Gmail is connected. Press “Test the connection” to send yourself an email.' : 'Gmail wasn’t connected. Set up “Google sign-in” first, then try again and allow sending emails.'}</p>}
        <div className="cols">{d.items.map(i => <Connection key={i.key} i={i} site={d.site} callback={d.googleCallback} reload={reload} />)}</div>
      </>
    )}</Load>
  );
}
export function Health({ query }) {
  const { say } = useDesk();
  const [parts, error, again] = useAnswer(() => call('/admin/integrations/health'), []);
  const [d] = useAnswer(() => call('/admin/integrations'), []);
  return (
    <>
      <Head title="Health check"><button className="button line" onClick={again}>Check again</button></Head>
      <div className="cols">
        <Card title="The shop’s own server">{error ? <Problem error={error} /> : !parts ? <Wait /> : <Table head={['Part', 'State', 'Answer']} rows={parts.map(p => [p.name, <Tag key="t" of={p.ok ? 'Connected' : 'Problem'}>{p.ok ? 'Works' : 'Problem'}</Tag>, <span key="m">{p.message}<small>{p.ms} ms</small></span>])} />}</Card>
        <Card title="Other companies">{!d ? <Wait /> : <Table head={['Company', 'State', 'Last worked', 'Last message']} rows={d.items.map(i => [<a key="n" href="#/integrations">{i.name}</a>, <span key="s"><Tag of={i.state} />{i.state === 'Problem' && <small className="error">{i.lastError}</small>}</span>, i.lastOkAt ? time(i.lastOkAt) : '–', i.webhookPath ? (i.lastWebhookAt ? time(i.lastWebhookAt) : '–') : ''])} />}<p className="hint">“Connected” shows only after a real test or a real answer.</p></Card>
      </div>
      <h2>Messages from Razorpay and the couriers</h2>
      <List path="/admin/integrations/webhooks" label="Messages" query={query} filters={[['status', 'Status', options(['Received', 'Processed', 'Ignored', 'Failed'], 'All')]]} empty="No message has arrived yet."
        columns={[['When', w => time(w.receivedAt)], ['From', w => words(w.source)], ['About', w => w.type], ['Status', w => <><Tag of={w.status} />{w.error && <small className="error">{w.error}</small>}</>], ['Tries', w => w.attempts, 'num'], ['Do', (w, reload) => w.status === 'Failed' && w.canRetry && <Do className="button line small" onError={x => x && say(x.message)} work={async () => { await post(`/admin/integrations/webhooks/${w.id}/retry`); reload(); }}>Try again</Do>]]} />
    </>
  );
}
export const Log = ({ query }) => (
  <>
    <Head title="Who changed what" />
    <p className="hint">Who changed what. Nobody can change or delete these lines here.</p>
    <List path="/admin/audit" label="Audit log" search="Who, what or which" query={query} columns={[['When', a => time(a.at)], ['Who', a => a.by], ['What', a => <b>{a.action}</b>], ['Which', a => a.target], ['Details', a => a.details ?? ''], ['From', a => a.ip ?? '']]} />
  </>
);
