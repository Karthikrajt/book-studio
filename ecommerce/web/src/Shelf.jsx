import Icon from './Icon.jsx';
import { isCalm } from './calm.js';
import { KINDS, format, onSale, rupees } from './products.js';

// The sign above each shelf.
const SIGNS = { books: 'PDF to print', toys: 'Little add-ons to play with', gifts: 'Gifts for every guest' };
const ICONS = { books: 'download', toys: 'toy', gifts: 'gift' };

export const Format = ({ product }) => <span className={`format ${product.kind}`}><Icon name={ICONS[product.kind]} />{format(product)}</span>;

/** With a mouse, a product on the shelf turns a little towards the visitor. */
const tilt = e => {
  if (e.pointerType !== 'mouse' || isCalm()) return;
  const box = e.currentTarget.getBoundingClientRect();
  e.currentTarget.style.setProperty('--x', ((e.clientX - box.left) / box.width - 0.5).toFixed(3));
  e.currentTarget.style.setProperty('--y', ((e.clientY - box.top) / box.height - 0.5).toFixed(3));
};
const rest = e => { e.currentTarget.style.removeProperty('--x'); e.currentTarget.style.removeProperty('--y'); };

function Product({ product: p, onLook, onAdd }) {
  return (
    <li className="product">
      <div className="stage">
        <span className="sample">Sample</span>
        <button className="stand" aria-label={`Look at ${p.name}`} onClick={() => onLook(p.id)} onPointerMove={tilt} onPointerLeave={rest}>
          <img src={`./pictures/${p.id}.webp`} alt="" style={{ '--tall': p.tall }} loading="lazy" />
        </button>
        <p className="price"><b>{rupees(p.price)}</b>{p.each && ' a child'}</p>
      </div>
      <div className="product-words">
        <h4>{p.name}</h4>
        <p className="about">{p.about}</p>
        <button className="button small" aria-label={`Add to cart: ${p.name}`} onClick={e => onAdd(p.id, 1, e.currentTarget.closest('.product').querySelector('img'))}><Icon name="cart" />Add to cart</button>
      </div>
    </li>
  );
}

/** All products, on one shelf for each kind. The buttons above show one shelf alone. */
export default function Shelf({ show, setShow, onLook, onAdd }) {
  const kinds = Object.keys(KINDS).filter(kind => (show === 'all' || show === kind) && onSale().some(p => p.kind === kind));
  return (
    <section className="shelf" id="shop" aria-labelledby="shop-title">
      <div className="shelf-head">
        <h2 id="shop-title" tabIndex={-1}>{show === 'all' ? 'All our little gifts' : KINDS[show].name}</h2>
        <div className="tabs" role="group" aria-label="Show">
          {[['all', 'All'], ...Object.entries(KINDS).map(([id, k]) => [id, k.name])].map(([id, name]) => (
            <button key={id} aria-pressed={show === id} onClick={() => setShow(id)}>{name}</button>
          ))}
        </div>
      </div>
      <div className="racks">
        {kinds.map(kind => (
          <div className={`rack ${kind}`} key={kind}>
            <h3><Icon name={ICONS[kind]} />{SIGNS[kind]}</h3>
            <ul className="products">
              {onSale().filter(p => p.kind === kind).map(p => <Product key={p.id} product={p} onLook={onLook} onAdd={onAdd} />)}
            </ul>
          </div>
        ))}
        {(show === 'all' || show === 'gifts') && (
          <a className="to-party" href="#party">
            <img src="./pictures/friend-boy.webp" alt="" width="466" height="560" loading="lazy" />
            <strong>Having a party?</strong>
            <span>Tell us the age, the number of children and the budget.</span>
            <span className="button small">Find return gifts</span>
          </a>
        )}
      </div>
    </section>
  );
}
