import { useEffect, useRef } from 'react';
import Buy from './Buy.jsx';
import Icon from './Icon.jsx';
import { Format } from './Shelf.jsx';
import { FACTS } from './facts.jsx';
import { bigPicture, byId, byKind, count, isLive, pageOf, picture, rupees, total } from './products.js';
import { left } from './rules.js';

function Look({ product: p, buying, onCart, leave }) {
  return (
    <div className="look">
      <div className="look-picture"><img src={bigPicture(p)} alt={p.name} /></div>
      <div className="look-words">
        <p className="kind"><Format product={p} />{p.sample && <span className="sample">Sample</span>}</p>
        <h2 id="sheet-title">{p.name}</h2>
        <p className="price"><b>{rupees(p.price)}</b>{p.each && ' a child'}</p>
        <p>{p.about}{p.age && ` For ages ${p.age}.`}</p>
        {p.gets.length > 0 && <><h3>What you get</h3>
        <ul className="gets">
          {p.gets.map(g => <li key={g}>{g}</li>)}
        </ul></>}
        {left(buying.shop, p.id) === 0 && !buying.cart[p.id]
          ? <a className="button line" href={`#/request/back/${p.id}`} onClick={e => { e.preventDefault(); leave(`#/request/back/${p.id}`); }}>Tell me when it is back</a>
          : <Buy product={p} most={left(buying.shop, p.id)} {...buying} small={false} />}
        {buying.cart[p.id] > 0 && <button className="button line" onClick={onCart}>View cart</button>}
        <a className="more" href={pageOf(p)} onClick={e => { e.preventDefault(); leave(pageOf(p)); }}>{p.variants?.length ? 'All sizes and details' : 'All details'}</a>
      </div>
    </div>
  );
}

function Cart({ buying: { cart, shop, onAmount }, onClose, leave }) {
  const groups = byKind(cart);
  if (!groups.length)
    return (
      <>
        <h2 id="sheet-title">Your cart is empty</h2>
        <p>Pick a book, an add-on or a return gift, and it will wait for you here.</p>
        <button className="button" onClick={onClose}>Back to the shop</button>
      </>
    );
  const posted = groups.some(g => g.lines.some(([p]) => !p.pdf));
  return (
    <>
      <h2 id="sheet-title">Your cart</h2>
      {groups.map(g => (
        <section className={`cart-group ${g.kind}`} key={g.kind} aria-label={g.name}>
          <h3><Icon name={g.icon} />{g.name}</h3>
          <ul className="lines">
            {g.lines.map(([p, n]) => (
              <li key={p.id}>
                <img src={picture(p)} alt="" />
                <div>
                  <strong>{p.name}</strong>
                  <span>{p.pdf ? 'PDF file' : `${rupees(p.price)} each`}</span>
                  {!p.pdf && (
                    <div className="stepper" role="group" aria-label={`Number of ${p.name}`}>
                      <button aria-label={`One fewer: ${p.name}`} disabled={n <= 1} onClick={() => onAmount(p.id, n - 1)}><Icon name="minus" /></button>
                      <b>{n}</b>
                      <button aria-label={`One more: ${p.name}`} disabled={n >= left(shop, p.id)} onClick={() => onAmount(p.id, n + 1)}><Icon name="plus" /></button>
                    </div>
                  )}
                </div>
                <div className="line-end">
                  <b>{rupees(p.price * n)}</b>
                  <button className="plain" aria-label={`Remove ${p.name}`} onClick={() => onAmount(p.id, 0)}>Remove</button>
                </div>
              </li>
            ))}
          </ul>
        </section>
      ))}
      <p className="sum" role="status"><span>{count(cart) === 1 ? '1 item' : `${count(cart)} items`}</span><b>{rupees(total(cart))}</b></p>
      <p>{posted ? 'You see the delivery charge before you pay.' : 'No delivery charge: a PDF is a file.'}</p>
      {shop.open && isLive()
        ? <a className="button" href="#/checkout" onClick={e => { e.preventDefault(); leave('#/checkout'); }}>Checkout</a>
        : <>
          <p className="not-yet"><strong>Ordering is not open yet.</strong> {isLive() ? 'Your cart waits here for you.' : 'These are sample products, to show you the shop.'}</p>
          <a className="button" href="#/request/product/cart" onClick={e => { e.preventDefault(); leave('#/request/product/cart'); }}>Ask us about these</a>
        </>}
    </>
  );
}

function Fact({ id, shop }) {
  const f = FACTS[id];
  return (
    <>
      <h2 id="sheet-title">{f.title}</h2>
      <p>{typeof f.short === 'function' ? f.short(shop) : f.short}</p>
      {f.more?.map(line => <p key={line}>{line}</p>)}
    </>
  );
}

/** The cart, a product's details, or one of the shop's facts. It rises from the bottom on a phone. */
export default function Sheet({ sheet, buying, onCart, onClose, leave }) {
  const box = useRef(null);
  useEffect(() => {
    if (sheet && !box.current.open) box.current.showModal();
    if (!sheet && box.current.open) box.current.close();
    box.current.scrollTop = 0;
  }, [sheet]);
  return (
    <dialog ref={box} className={sheet?.look ? 'wide' : ''} onClose={onClose} aria-labelledby="sheet-title" onClick={e => { if (e.target === box.current) box.current.close(); }}>
      <div className="sheet">
        <button className="round close" aria-label="Close" onClick={() => box.current.close()}><Icon name="close" /></button>
        {sheet?.look && <Look product={byId(sheet.look)} buying={buying} onCart={onCart} leave={leave} />}
        {sheet?.cart && <Cart buying={buying} onClose={() => box.current.close()} leave={leave} />}
        {sheet?.fact && <Fact id={sheet.fact} shop={buying.shop} />}
      </div>
    </dialog>
  );
}
