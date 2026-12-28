import { call, drop, post, put } from '../api.js';
import { Field, Form, Head, List, Load, Open, Sure, Tag, useDesk } from './kit.jsx';
import { saveStore } from './Setup.jsx';

/** The master list of places: the states are fixed by law, their towns and areas are the owner's. */
export function Places({ title }) {
  const { say } = useDesk();
  const deliver = async (s, yes) => {
    const { store } = await call('/admin/settings');
    await saveStore({ noDeliveryStates: yes ? store.noDeliveryStates.filter(c => c !== s.id) : [...new Set([...store.noDeliveryStates, s.id])] });
    say(yes ? `You deliver to ${s.name} again.` : `No delivery to ${s.name} now.`);
  };
  return (
    <>
      <Head title={title} />
      <p className="hint">Every address in this admin takes its states, towns and PIN codes from here. The states and their codes are the government’s GST list. Tap a state to add, change or delete its towns.</p>
      <List path="/admin/towns/states" label="States" search="State" columns={[
        ['Place', s => <><a href={`#/places/${s.id}`}><b>{s.name}</b></a><small>GST code {s.id}, {s.towns === 1 ? '1 town' : `${s.towns} towns`}</small></>],
        ['Status', s => <Tag of={s.delivers ? 'Active' : 'x'}>{s.delivers ? 'We deliver' : 'No delivery'}</Tag>],
        ['Do', (s, reload) => <Sure className="plain" label={s.delivers ? 'Stop delivery' : 'Deliver again'} title={`${s.delivers ? 'Stop delivery to' : 'Deliver again to'} ${s.name}?`} text={s.delivers ? 'Customers there can’t order parcels any more. They can still buy PDFs. Orders already made go on.' : 'Customers there can order parcels again.'} work={async () => { await deliver(s, !s.delivers); reload(); }} />],
      ]} />
    </>
  );
}

const Town = ({ t, close, reload }) => (
  <Form start={t} onSave={v => (t.id ? put(`/admin/towns/${t.id}`, v) : post('/admin/towns', v))} onDone={() => { close(); reload(); }} fields={[['name', 'Town or city', { required: true, maxLength: 80, wide: true }]]}>{(v, set) => (
    <div className="stack"><h3>Areas and their PIN codes</h3>
      <p className="hint">Optional. In an address, choosing the area fills in its PIN code.</p>
      {v.areas.map((a, i) => {
        const change = part => set({ areas: v.areas.map((x, n) => (n === i ? { ...x, ...part } : x)) });
        return <div className="line-row" key={i}><Field label="Area" value={a.name} maxLength="80" onChange={e => change({ name: e.target.value })} /><Field label="PIN code" inputMode="numeric" maxLength="6" value={a.pin} onChange={e => change({ pin: e.target.value })} /><span /><button type="button" className="plain" onClick={() => set({ areas: v.areas.filter((_, n) => n !== i) })}>Remove</button></div>;
      })}
      <div><button type="button" className="button line small" onClick={() => set({ areas: [...v.areas, { name: '', pin: '' }] })}>Add an area</button></div>
    </div>
  )}</Form>
);
export function Towns({ id }) {
  return (
    <Load path="/admin/towns/states" keys={[id]}>{(states, reload) => {
      const s = states.find(x => x.id === id);
      if (!s) return <Head title="There is no such state" back={['#/places', 'All states']} />;
      return (
        <>
          <Head title={s.name} back={['#/places', 'All states']} tag={!s.delivers && <Tag of="x">No delivery</Tag>} />
          <p className="hint">GST code {s.id}, {s.towns === 1 ? '1 town' : `${s.towns} towns`}</p>
          <List path={`/admin/towns?state=${id}`} label="Towns" search="Town or city" empty="No town yet."
            top={again => <Open label="New town">{close => <Town t={{ stateCode: id, name: '', areas: [] }} close={close} reload={() => { again(); reload(); }} />}</Open>}
            columns={[
              ['Town or city', t => <b>{t.name}</b>], ['Areas', t => t.areas.map(a => `${a.name} ${a.pin}`).join(', ')],
              ['Do', (t, again) => <div className="actions"><Open label="Change" title={t.name} className="button line small">{close => <Town t={t} close={close} reload={again} />}</Open><Sure className="plain" label="Delete" title={`Delete ${t.name}?`} text="It leaves the lists. Addresses that already use it stay as they are." danger work={async () => { await drop(`/admin/towns/${t.id}`); again(); reload(); }} /></div>],
            ]} />
          <p className="hint">The first list of towns comes from <a href="https://www.geonames.org" target="_blank" rel="noreferrer">GeoNames</a> (CC BY 4.0).</p>
        </>
      );
    }}</Load>
  );
}
