import { useRef, useState } from 'react';
import Buy from './Buy.jsx';
import Icon from './Icon.jsx';
import { AGES, BUDGETS, CHILDREN, MOST_CHILDREN, matches, picture, places, rupees } from './products.js';
import { left } from './rules.js';

function Choice({ step, legend, name, options, value, onChange }) {
  return (
    <fieldset>
      <legend><i aria-hidden="true">{step}</i>{legend}</legend>
      <div className="choice">
        {options.map(o => (
          <label key={o.id}>
            <input type="radio" name={name} checked={value === o.id} onChange={() => onChange(o.id)} />
            <span>{o.label}</span>
          </label>
        ))}
      </div>
    </fieldset>
  );
}

/** The return gift helper. The chosen gift is laid on the party table, one for each guest. */
export default function Party({ buying }) {
  const [age, setAge] = useState('4');
  const [children, setChildren] = useState(20);
  const [budget, setBudget] = useState('mid');
  const [wanted, setWanted] = useState('potli');
  const table = useRef(null);
  const found = matches(AGES.find(a => a.id === age), BUDGETS.find(b => b.id === budget));
  // Keeps the visitor's gift while it still fits; if not, the first one that fits.
  const gift = found.find(p => p.id === wanted) ?? found[0];
  const have = gift ? buying.cart[gift.id] ?? 0 : 0;
  const most = gift ? left(buying.shop, gift.id) : 0;
  const change = n => setChildren(Math.max(1, Math.min(MOST_CHILDREN, n)));

  return (
    <section className="party" id="party">
      <div className="party-head">
        <div>
          <h2>Find return gifts for a party</h2>
          <p>Choose for one child, and see a gift for every guest on the table.</p>
          <a className="build-link" href="#/gift-builder">Or build your own gift pack<Icon name="next" /></a>
        </div>
        <img src="./pictures/friend-girl.webp" alt="" width="295" height="620" loading="lazy" />
      </div>
      <form className="party-ask" onSubmit={e => e.preventDefault()}>
        <Choice step="1" legend="How old are the children?" name="age" options={AGES} value={age} onChange={setAge} />
        <fieldset>
          <legend><i aria-hidden="true">2</i>How many children?</legend>
          <div className="choice" style={{ '--n': CHILDREN.length }}>
            {CHILDREN.map(n => (
              <label key={n}>
                <input type="radio" name="children" checked={children === n} onChange={() => setChildren(n)} />
                <span>{n}</span>
              </label>
            ))}
          </div>
          <div className="exact">
            <span>Exact number</span>
            <div className="stepper" role="group" aria-label="Exact number of children">
              <button type="button" aria-label="One child fewer" disabled={children <= 1} onClick={() => change(children - 1)}><Icon name="minus" /></button>
              <b>{children}</b>
              <button type="button" aria-label="One child more" disabled={children >= MOST_CHILDREN} onClick={() => change(children + 1)}><Icon name="plus" /></button>
            </div>
          </div>
        </fieldset>
        <Choice step="3" legend="Budget for each child" name="budget" options={BUDGETS} value={budget} onChange={setBudget} />
        <fieldset className="gifts">
          <legend>{!gift ? 'No gift fits yet. Try another age or budget' : found.length === 1 ? 'This gift fits' : `${found.length} gifts fit. Tap one to lay the table`}</legend>
          {found.map(p => (
            <label key={p.id}>
              <input type="radio" name="gift" checked={gift?.id === p.id} onChange={() => setWanted(p.id)} />
              <span>
                <img src={picture(p)} alt="" loading="lazy" />
                <strong>{p.name}</strong>
                <em>{rupees(p.price)} a child</em>
                <span className="tick"><Icon name="tick" /></span>
              </span>
            </label>
          ))}
        </fieldset>
      </form>
      <div className="party-table">
        <div className="table" ref={table} aria-hidden="true" data-gifts={children}>
          <img src="./pictures/party.webp" alt="" width="1200" height="860" loading="lazy" />
          {gift && places(children).map((at, i) => (
            <i key={`${gift.id}-${i}`} style={{ left: `${at.across * 100}%`, top: `${at.down * 100}%`, width: `${at.size * 100}%`, '--late': `${(i % 20) * 18}ms` }}>
              <img src={gift.singles ? `./pictures/${gift.singles[i % gift.singles.length]}.webp` : picture(gift)} alt="" loading="lazy" />
            </i>
          ))}
        </div>
        <div className="bill">
          {!gift && <><p role="status">Tell us what you need, and we look for it.</p><a className="button" href="#/request/other">Tell us</a></>}
          {gift && <p role="status"><strong>{rupees(gift.price * children)}</strong> for {children} × {gift.name}</p>}
          {gift && have === 0 && (children <= most
            ? <button className="button" onClick={() => buying.onAdd(gift.id, children, table.current.querySelector('i img'))}>Add {children} to cart</button>
            : <a className="button" href={`#/request/product/${gift.id}`}>We have {most} now. Ask for {children}</a>)}
          {have > 0 && (
            <div className="bill-has">
              <Buy product={gift} most={most} {...buying} />
              {have !== children && children <= most && <button className="button small line" onClick={() => buying.onAmount(gift.id, children)}>Make it {children}</button>}
            </div>
          )}
        </div>
      </div>
    </section>
  );
}
