import { useState } from 'react';
import { call, drop, post, put } from '../api.js';
import { Card, Do, Facts, Field, Form, Head, Icon, Input, List, Load, Open, Problem, Sure, Table, Tag, date, go, money, options, today, useAnswer, useDesk, words } from './kit.jsx';
import { NO_COST, market, profit, recommend, warnings } from './pricing.js';

const TYPES = ['PhysicalBook', 'DigitalBook', 'ActivityBook', 'StoryBook', 'GiftItem', 'Toy', 'Stationery', 'ActivityKit', 'Bundle', 'Custom'];
const STATES = ['Draft', 'Active', 'Inactive', 'Archived'];

export function Books({ query }) {
  const { say } = useDesk();
  const [error, setError] = useState(null);
  return (
    <>
      <Head title="Books from Book Studio" />
      <p className="hint">Every book you approved at Gate 3 shows here by itself. Approving it makes a product as a draft; you then add the price and put it on sale.</p>
      <Problem error={error} />
      <List path="/admin/books" label="Books" search="Title" query={query} empty="No finished book yet. A book shows here once it has passed Gate 3 in Book Studio." filters={[['decision', 'Show', options(['Waiting', 'Approved', 'Rejected'], 'All')]]}
        top={reload => <Do className="button line" onError={setError} work={async () => { await post('/admin/books/sync'); reload(); say('Looked in Book Studio.'); }}>Look for new books</Do>}
        columns={[
          ['Book', r => <><b>{r.book.title}</b><small>{[words(r.book.bookType), r.book.ageRange && `ages ${r.book.ageRange}`, r.book.language].filter(Boolean).join(', ')}</small></>],
          ['In Book Studio', r => <>{words(r.book.bookStatus)}{!r.book.published && <small>No longer published there, so it is off sale here</small>}{r.changed && <small>Changed since you approved it</small>}{r.book.syncError && <small className="error">{r.book.syncError}</small>}</>],
          ['Decision', r => <><Tag of={r.book.decision} />{r.book.decisionNote && <small>{r.book.decisionNote}</small>}</>],
          ['Product', r => (r.product ? <a href={`#/products/${r.product.id}`}>{words(r.product.status)}</a> : '–')],
          ['Do', (r, reload) => (
            <div className="actions">
              {r.book.published && (r.book.decision !== 'Approved' || r.changed) && <Do className="button small" onError={setError} work={async () => { const { productId } = await post(`/admin/books/${r.book.bookId}/approve`); say('Approved.'); if (r.product) reload(); else go(`/products/${productId}`); }}>{r.changed ? 'Take over the changes' : 'Approve'}</Do>}
              {r.book.decision !== 'Rejected' && <Sure className="button small line" label="Reject" ask="Why?" must work={async reason => { await post(`/admin/books/${r.book.bookId}/reject`, { reason }); reload(); }} text={r.product ? 'Its product goes off sale. Past orders stay.' : undefined} />}
            </div>
          )],
        ]} />
    </>
  );
}

export function Products({ query }) {
  const { say } = useDesk();
  const [picked, setPicked] = useState([]);
  const [problems, setProblems] = useState([]);
  const [cats] = useAnswer(() => call('/admin/categories'), []);
  const set = (status, reload) => async () => { const r = await post('/admin/products/status', { status, ids: picked }); setProblems(r.problems); setPicked([]); reload(); if (!r.problems.length) say('Done.'); };
  return (
    <>
      <Head title="Products"><a className="button" href="#/products/new"><Icon name="plus" />New product</a></Head>
      {problems.length > 0 && <ul className="warnings" role="alert">{problems.map(p => <li key={p}>{p}</li>)}</ul>}
      <List path="/admin/products" label="Products" search="Name, SKU or ISBN" query={query} empty="No products yet. Approve a book, or make a new product."
        filters={[['status', 'Status', options(STATES, 'All but archived')], ['type', 'Type', options(TYPES, 'All')], ['category', 'Category', [['', 'All'], ...(cats ?? []).map(c => [c.id, c.name])]]]}
        top={reload => picked.length > 0 && <div className="actions"><b>{picked.length} picked:</b><Do className="button small" work={set('Active', reload)}>Put on sale</Do><Do className="button small line" work={set('Inactive', reload)}>Take off sale</Do><Do className="button small line" work={set('Archived', reload)}>Archive</Do></div>}
        columns={[
          ['Pick', p => <input type="checkbox" aria-label={`Pick ${p.name}`} checked={picked.includes(p.id)} onChange={e => setPicked(e.target.checked ? [...picked, p.id] : picked.filter(i => i !== p.id))} />],
          ['Picture', p => p.image && <img src={p.image} alt="" loading="lazy" />],
          ['Product', p => <><a href={`#/products/${p.id}`}><b>{p.name}</b></a><small>{words(p.type)}, {p.category}{p.variants > 1 && `, ${p.variants} kinds`}</small></>],
          ['Status', p => <><Tag of={p.status} />{p.status !== 'Active' && p.missing.length > 0 && <small>Missing: {p.missing.join('; ')}</small>}</>],
          ['Price', p => (p.from === null ? '–' : `${p.variants > 1 ? 'from ' : ''}${money(p.from)}`), 'num'],
          ['Free to sell', p => (p.hasGoods ? p.free : 'File'), 'num'],
          ['Changed', p => date(p.updatedAt)],
        ]} />
    </>
  );
}

const NEW = () => ({ name: 'Standard', sku: '', isbn: '', price: null, salePrice: null, costPrice: null, weightGrams: null, lengthCm: null, widthCm: null, heightCm: null, isDigital: false, active: true, lowStockAt: 5, pricingJson: null, parts: [] });
/** Phone photos are far too big for a shop page: at most 1800 pixels, as a light JPG. */
async function shrink(file) {
  const picture = await createImageBitmap(file, { imageOrientation: 'from-image' });
  const size = Math.min(1, 1800 / Math.max(picture.width, picture.height));
  if (size === 1 && file.size < 900_000) return file;
  const canvas = document.createElement('canvas');
  [canvas.width, canvas.height] = [Math.round(picture.width * size), Math.round(picture.height * size)];
  const pen = canvas.getContext('2d');
  pen.fillStyle = '#fff';
  pen.fillRect(0, 0, canvas.width, canvas.height);
  pen.drawImage(picture, 0, 0, canvas.width, canvas.height);
  return new Promise(done => canvas.toBlob(blob => done(blob ?? file), 'image/jpeg', 0.88));
}
const send = async (path, file) => { const form = new FormData(); form.append('file', file, file.name ?? 'picture.jpg'); return call(path, { form }); };

function Pictures({ list, onChange }) {
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const add = async e => {
    const files = [...e.target.files];
    e.target.value = '';
    setBusy(true);
    setError(null);
    const done = [];
    try { for (const file of files) { const r = await send('/admin/products/images', await shrink(file).catch(() => file)); done.push({ url: r.url, address: r.address, alt: '' }); } } catch (x) { setError(x); }
    onChange([...list, ...done]);
    setBusy(false);
  };
  const move = (i, by) => { const next = [...list]; [next[i], next[i + by]] = [next[i + by], next[i]]; onChange(next); };
  return (
    <>
      {list.length > 0 && <ul className="shots">{list.map((p, i) => (
        <li key={p.url}><img src={p.address} alt={p.alt} />
          <Field label="What it shows" value={p.alt} maxLength="200" onChange={e => onChange(list.map((x, n) => (n === i ? { ...x, alt: e.target.value } : x)))} />
          <div className="actions">{i > 0 && <button type="button" className="plain" onClick={() => move(i, -1)}>Move first</button>}<button type="button" className="plain" onClick={() => onChange(list.filter((_, n) => n !== i))}>Remove</button></div>
        </li>
      ))}</ul>}
      <Field label={busy ? 'Sending…' : 'Add pictures (JPG or PNG)'} type="file" accept="image/jpeg,image/png" multiple disabled={busy} onChange={add} hint="The first picture is the one on the shelf." />
      <Problem error={error} />
    </>
  );
}

const COSTS = [['buy', 'Supplier or printing price for one lot (₹)'], ['pack', 'Pieces in one lot'], ['freight', 'Freight for one lot (₹)'], ['packaging', 'Packaging for one piece (₹)'], ['labour', 'Work for one piece (₹)'], ['overhead', 'Other costs for one piece (₹)'], ['wastage', 'Wastage (%)'], ['fee', 'Payment fee (%)'], ['fixed', 'Fixed fee for one sale (₹)'], ['margin', 'Profit I want (% of the price)'], ['least', 'Smallest profit for one piece (₹)']];
const NEW_OFFER = () => ({ seller: '', link: '', price: null, shipping: 0, pack: 1, kind: 'retail', available: true, date: today() });
/** Smart pricing: what one piece costs, what others ask, and a suggestion. Nothing changes until the button is pressed. */
function Pricing({ v, set }) {
  const saved = (() => { try { return JSON.parse(v.pricingJson) ?? {}; } catch { return {}; } })();
  const [offer, setOffer] = useState(NEW_OFFER);
  const costs = { ...NO_COST, ...saved.costs };
  const offers = saved.offers ?? [];
  const keep = part => set({ pricingJson: JSON.stringify({ costs, offers, ...part }) });
  const best = recommend(costs);
  const found = market(offers);
  const price = Number(v.salePrice || v.price || best?.price || 0);
  const mine = profit(costs, price);
  return (
    <details><summary>Work out the price</summary>
      <div className="stack">
        <div className="fields">{COSTS.map(([key, label]) => <Input key={key} f={[key, label, { type: 'number' }]} value={costs[key]} onChange={n => keep({ costs: { ...costs, [key]: n ?? '' } })} />)}</div>
        {best ? <Facts rows={[['Cost of one piece', money(best.cost)], ['No profit, no loss', money(best.breakEven)], ['Suggested price', <b key="p">{money(best.price)}</b>], ['Other shops', found.count ? `${money(found.low)} to ${money(found.high)} (${found.count}, ${found.confidence})` : 'No prices typed yet'], ['Profit at your price', price > 0 ? `${money(mine.rupees)} (${mine.margin.toFixed(1)}%)` : null]]} /> : <p className="hint">Type the supplier’s price first.</p>}
        {best && price > 0 && warnings(costs, price, found).length > 0 && <ul className="warnings">{warnings(costs, price, found).map(w => <li key={w}>{w}</li>)}</ul>}
        {best && <button type="button" className="button line" onClick={() => set({ price: best.price, costPrice: Math.round(best.cost * 100) / 100 })}>Use the suggested price</button>}
        <h3>Prices in other shops</h3>
        {offers.length > 0 && <Table head={['Shop', 'Price', 'Seen', '']} rows={offers.map((o, i) => [o.seller, `${money(o.price)} + ${money(o.shipping)} for ${o.pack}${o.kind === 'wholesale' ? ', wholesale' : ''}${o.available ? '' : ', sold out'}`, date(o.date), <button key="x" type="button" className="plain" onClick={() => keep({ offers: offers.filter((_, n) => n !== i) })}>Remove</button>])} />}
        <div className="fields">
          {[['seller', 'Shop'], ['link', 'Link', { type: 'url' }], ['price', 'Price (₹)', { type: 'number' }], ['shipping', 'Delivery (₹)', { type: 'number' }], ['pack', 'Pieces in the pack', { type: 'number' }], ['date', 'Seen on', { type: 'date', max: today() }], ['kind', 'Kind of price', { type: 'select', options: [['retail', 'Shop price'], ['wholesale', 'Wholesale (not compared)']] }], ['available', 'In stock there', { type: 'tick' }]].map(f => <Input key={f[0]} f={f} value={offer[f[0]]} onChange={x => setOffer({ ...offer, [f[0]]: x })} />)}
        </div>
        <button type="button" className="button line" disabled={!offer.seller || !offer.price} onClick={() => { keep({ offers: [...offers, offer] }); setOffer(NEW_OFFER()); }}>Add this shop’s price</button>
      </div>
    </details>
  );
}

function Variant({ v, set, remove, bundle, saved, onFile }) {
  const [error, setError] = useState(null);
  const [things] = useAnswer(() => (bundle ? call('/admin/products/variants') : Promise.resolve([])), [bundle]);
  const field = (key, label, more) => <Input key={key} f={[key, label, more]} value={v[key]} onChange={x => set({ [key]: x })} />;
  return (
    <div className="variant">
      <div className="fields">
        {field('name', 'Kind', { hint: 'Such as “Paperback A4” or “PDF to print”.', maxLength: 100 })}
        {field('price', 'Price, with tax (₹)', { type: 'number', required: true })}
        {!v.isDigital && field('weightGrams', 'Weight when packed (grams)', { type: 'number', step: 1 })}
        {!bundle && field('isDigital', 'This is a file to download', { type: 'tick' })}
        {field('active', 'Can be bought', { type: 'tick' })}
      </div>
      <details><summary>Offer price, size and codes</summary><div className="fields">
        {field('salePrice', 'Lower price for now (₹, optional)', { type: 'number' })}
        {field('costPrice', 'It costs us (₹)', { type: 'number', hint: 'Only the team sees this.' })}
        {field('isbn', 'ISBN (optional)', { inputMode: 'numeric' })}
        {field('sku', 'SKU', { hint: 'Your own short code. Leave it empty and we make one.', maxLength: 60 })}
        {!v.isDigital && <>
          {!bundle && field('lowStockAt', 'Warn me when this few are left', { type: 'number', step: 1 })}
          {field('lengthCm', 'Length (cm)', { type: 'number' })}{field('widthCm', 'Width (cm)', { type: 'number' })}{field('heightCm', 'Height (cm)', { type: 'number' })}
        </>}
      </div></details>
      {bundle && (
        <div className="stack"><h3>What is in this set</h3>
          {(v.parts ?? []).map((p, i) => (
            <div className="line-row" key={i}>
              <Field label="Thing" as="select" value={p.variantId} onChange={e => set({ parts: v.parts.map((x, n) => (n === i ? { ...x, variantId: e.target.value } : x)) })}><option value="">Choose</option>{(things ?? []).filter(t => !t.isDigital && !t.isBundle).map(t => <option key={t.id} value={t.id}>{t.product}, {t.name}</option>)}</Field>
              <Field label="How many" type="number" min="1" value={p.quantity} onChange={e => set({ parts: v.parts.map((x, n) => (n === i ? { ...x, quantity: Number(e.target.value) } : x)) })} />
              <span /><button type="button" className="plain" onClick={() => set({ parts: v.parts.filter((_, n) => n !== i) })}>Remove</button>
            </div>
          ))}
          <button type="button" className="button line" onClick={() => set({ parts: [...(v.parts ?? []), { variantId: '', quantity: 1 }] })}>Add a thing</button>
        </div>
      )}
      {v.isDigital && (saved ? <>
        <Field label={v.hasFile ? 'Replace the PDF file' : 'The PDF file to download'} type="file" accept="application/pdf" hint={v.hasFile ? 'A file is here. Buyers who already paid keep the file they bought.' : 'At most 45 MB. Without it this kind can’t go on sale.'} onChange={async e => { const file = e.target.files[0]; if (!file) return; setError(null); try { await send(`/admin/products/variants/${v.id}/file`, file); onFile(); } catch (x) { setError(x); } }} />
        <Problem error={error} />
      </> : <p className="hint">Save the product first, then add the PDF file here.</p>)}
      <Pricing v={v} set={set} />
      {remove && <button type="button" className="plain" onClick={remove}>Remove this kind</button>}
    </div>
  );
}

const code = name => `${name.toUpperCase().replace(/[^A-Z0-9]+/g, '-').replace(/^-|-$/g, '').slice(0, 20) || 'ITEM'}-${Math.random().toString(36).slice(2, 6).toUpperCase()}`;
function Editor({ p, reload, cats, taxes }) {
  const { say } = useDesk();
  const [problems, setProblems] = useState([]);
  const status = (to, done) => async () => { const r = await post('/admin/products/status', { status: to, ids: [p.id] }); setProblems(r.problems); if (!r.problems.length) { say(done); reload(); } };
  const save = async v => {
    const body = { ...v, contents: String(v.contents ?? '').split('\n').map(l => l.trim()).filter(Boolean), images: v.images.map(({ url, alt }) => ({ url, alt })),
      variants: v.variants.map(x => ({ ...x, sku: x.sku?.trim() || code(`${v.name} ${v.variants.length > 1 ? x.name : ''}`), price: x.price ?? 0, salePrice: x.salePrice || null, weightGrams: Math.round(x.weightGrams ?? 0), lengthCm: x.lengthCm ?? 0, widthCm: x.widthCm ?? 0, heightCm: x.heightCm ?? 0, lowStockAt: Math.round(x.lowStockAt ?? 0), parts: v.type === 'Bundle' ? (x.parts ?? []).filter(q => q.variantId) : [] })) };
    return p.id ? put(`/admin/products/${p.id}`, body) : post('/admin/products', body);
  };
  const fields = [
    ['name', 'Name', { required: true, maxLength: 200, wide: true }], ['type', 'Type', { type: 'select', options: options(TYPES) }], ['categoryId', 'Category', { type: 'select', required: true, options: [['', 'Choose'], ...cats.map(c => [c.id, c.name])] }],
    ['shortDescription', 'One sentence, for the shelf', { maxLength: 300, wide: true }], ['description', 'Description', { type: 'textarea', rows: 6 }], ['contents', 'What the buyer gets, one thing on each line', { type: 'textarea' }],
    ['ageRange', 'Ages', { placeholder: '4-8' }], ['taxCategoryId', 'Tax category', { type: 'select', options: [['', 'None'], ...taxes.map(t => [t.id, `${t.name} (${t.ratePercent}%)`])] }],
  ];
  const more = [['language', 'Language'], ['theme', 'Theme'], ['brand', 'Brand']];
  return (
    <>
      <Head title={p.id ? p.name : 'New product'} back={['#/products', 'Products']} tag={p.id && <Tag of={p.status} />}>
        {p.id && <>
          {p.status !== 'Active' ? <Do work={status('Active', 'It is on sale.')}>Put on sale</Do> : <><a className="button line" href={`/product/${p.slug}`} target="_blank" rel="noreferrer">See it in the shop</a><Do className="button line" work={status('Inactive', 'It is off sale.')}>Take off sale</Do></>}
          <Do className="button line" work={async () => { const { id } = await post(`/admin/products/${p.id}/copy`); go(`/products/${id}`); }}>Copy</Do>
          {p.status !== 'Archived' && <Sure label="Archive" text="It leaves the shop and the lists. Past orders keep it, and you can bring it back." work={async () => { await status('Archived', 'Archived.')(); }} />}
        </>}
      </Head>
      {problems.length > 0 && <ul className="warnings" role="alert">{problems.map(x => <li key={x}>{x}</li>)}</ul>}
      {p.id && p.status !== 'Active' && p.missing.length > 0 && <p className="warnings">Before it can go on sale: {p.missing.join('; ')}.</p>}
      <Form fields={[]} start={{ ...p, contents: (p.contents ?? []).join?.('\n') ?? p.contents }} onSave={save} button={p.id ? 'Save' : 'Save as a draft'} onDone={({ id }) => { if (p.id) reload(); else go(`/products/${id}`); }}>{(v, set) => (
        <>
          <div className="cols main-side">
            <Card title="About it"><div className="fields">{fields.map(f => <Input key={f[0]} f={f} value={v[f[0]]} onChange={x => set({ [f[0]]: x })} />)}</div>
              {p.bookId && <p className="hint">From Book Studio. {p.aiDisclosure && <>Always shown with it: “{p.aiDisclosure}”</>}</p>}</Card>
            <div className="stack">
              <Card title="Pictures"><Pictures list={v.images} onChange={images => set({ images })} /></Card>
              <Card title="More, if you like"><details><summary>Language, theme and brand</summary><div className="fields">{more.map(f => <Input key={f[0]} f={f} value={v[f[0]]} onChange={x => set({ [f[0]]: x })} />)}</div></details>
                <details><summary>How Google shows it</summary><div className="fields">
                <Input f={['slug', 'Web address', { hint: 'Empty: made from the name.', wide: true }]} value={v.slug} onChange={slug => set({ slug })} />
                <Input f={['seoTitle', 'Title (optional)', { maxLength: 120, wide: true }]} value={v.seoTitle} onChange={seoTitle => set({ seoTitle })} />
                <Input f={['seoDescription', 'Description (optional)', { type: 'textarea', maxLength: 300, rows: 3 }]} value={v.seoDescription} onChange={seoDescription => set({ seoDescription })} /></div></details></Card>
            </div>
          </div>
          <Card title="Kinds and prices">
            {v.variants.map((x, i) => <Variant key={x.id ?? x.key ?? i} v={x} bundle={v.type === 'Bundle'} saved={Boolean(x.id) && p.variants.find(o => o.id === x.id)?.isDigital} onFile={() => { say('The file is saved.'); set({ variants: v.variants.map((y, n) => (n === i ? { ...y, hasFile: true } : y)) }); }}
              set={part => set({ variants: v.variants.map((y, n) => (n === i ? { ...y, ...part } : y)) })} remove={v.variants.length > 1 ? () => set({ variants: v.variants.filter((_, n) => n !== i) }) : undefined} />)}
            <div><button type="button" className="button line" onClick={() => set({ variants: [...v.variants, { ...NEW(), key: Date.now(), name: '' }] })}>Add another kind</button></div>
          </Card>
        </>
      )}</Form>
    </>
  );
}
export function Product({ id }) {
  const [cats, e1] = useAnswer(() => call('/admin/categories'), []);
  const [taxes, e2] = useAnswer(() => call('/admin/taxes'), []);
  if (e1 || e2) return <Problem error={e1 ?? e2} />;
  if (!cats || !taxes) return null;
  if (id === 'new') return <Editor p={{ type: 'PhysicalBook', name: '', brand: 'Dhi-Ruv’s Adventure', images: [], variants: [NEW()], contents: [] }} cats={cats} taxes={taxes} />;
  return <Load path={`/admin/products/${id}`}>{(p, reload) => <Editor key={p.updatedAt + p.status} p={p} reload={reload} cats={cats} taxes={taxes} />}</Load>;
}

export function Categories() {
  return (
    <Load path="/admin/categories">{(all, reload) => {
      const tops = all.filter(c => !c.parentId);
      const fields = c => [['name', 'Name', { required: true, maxLength: 80 }], ['parentId', 'Inside', { type: 'select', options: [['', 'Nothing, it stands alone'], ...tops.filter(t => t.id !== c.id).map(t => [t.id, t.name])] }], ['slug', 'Web address', { hint: 'Empty: made from the name.' }], ['sort', 'Place in the list', { type: 'number', step: 1 }], ['description', 'One sentence', { maxLength: 280, wide: true }], ['active', 'Shown in the shop', { type: 'tick' }]];
      const edit = c => close => <Form fields={fields(c)} start={c} onSave={v => { const body = { ...v, sort: v.sort ?? 0 }; return c.id ? put(`/admin/categories/${c.id}`, body) : post('/admin/categories', body); }} onDone={() => { close(); reload(); }} />;
      const sorted = tops.flatMap(t => [t, ...all.filter(c => c.parentId === t.id)]);
      return (
        <>
          <Head title="Categories"><Open label="New category">{edit({ name: '', slug: '', description: '', parentId: null, sort: 0, active: true })}</Open></Head>
          <p className="hint">Books, Add-ons and Return gifts are the three shelves of the landing page. Put other categories inside them.</p>
          <Card><Table label="Categories" head={['Name', 'Web address', 'Products', 'Shown', 'Do']} rows={sorted.map(c => [<span key="n">{c.parentId && '— '}<b>{c.name}</b></span>, c.slug, c.products, c.active ? 'Yes' : 'No', <div className="actions" key="d"><Open label="Change" className="button line small" title={c.name}>{edit(c)}</Open>{c.products === 0 && !['books', 'toys', 'gifts'].includes(c.slug) && <Sure className="plain" label="Delete" danger work={async () => { await drop(`/admin/categories/${c.id}`); reload(); }} />}</div>])} /></Card>
        </>
      );
    }}</Load>
  );
}

export function Taxes() {
  const fields = [['name', 'Name', { required: true, hint: 'Such as “Children’s books”.', wide: true }], ['hsnCode', 'HSN or SAC code', { required: true, inputMode: 'numeric', hint: '4, 6 or 8 digits.' }], ['ratePercent', 'GST rate (%)', { type: 'number', required: true }], ['active', 'In use', { type: 'tick' }]];
  return (
    <Load path="/admin/taxes">{(all, reload) => {
      const edit = t => close => <Form fields={fields} start={t} onSave={v => (t.id ? put(`/admin/taxes/${t.id}`, v) : post('/admin/taxes', v))} onDone={() => { close(); reload(); }} />;
      return (
        <>
          <Head title="GST and taxes"><Open label="New tax category">{edit({ name: '', hsnCode: '', ratePercent: null, active: true })}</Open></Head>
          <p className="hint">Ask your accountant for the codes and rates; none is built in. Prices in the shop always have the tax inside. Your GSTIN goes in <a href="#/store">Store details</a>; without it no tax is shown or collected. A new rate counts for new orders only.</p>
          <Card><Table label="Tax categories" empty="No tax category yet." head={['Name', 'HSN or SAC', 'Rate', 'Products', 'In use', 'Do']} rows={all.map(t => [<b key="n">{t.name}</b>, t.hsnCode, `${t.ratePercent}%`, t.products, t.active ? 'Yes' : 'No', <div className="actions" key="d"><Open label="Change" className="button line small" title={t.name}>{edit(t)}</Open>{t.products === 0 && <Sure className="plain" label="Delete" danger work={async () => { await drop(`/admin/taxes/${t.id}`); reload(); }} />}</div>])} /></Card>
        </>
      );
    }}</Load>
  );
}
