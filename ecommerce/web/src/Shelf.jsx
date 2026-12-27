import Icon from './Icon.jsx';
import { isCalm } from './calm.js';
import { KINDS, PRODUCTS, format, rupees } from './products.js';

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

export default function Shelf({ show, setShow, onLook, onAdd }) {
  const shown = PRODUCTS.filter(p => show === 'all' || p.kind === show);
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
      <ul className="products">
        {shown.map(p => (
          <li key={p.id} className={`product ${p.kind}`}>
            <span className="sample">Sample</span>
            <button className="stand" aria-label={`Look at ${p.name}`} onClick={() => onLook(p.id)} onPointerMove={tilt} onPointerLeave={rest}>
              <img src={`./pictures/${p.id}.webp`} alt="" style={{ '--tall': p.tall }} loading="lazy" />
            </button>
            <div className="product-words">
              <Format product={p} />
              <h3>{p.name}</h3>
              <p className="price"><b>{rupees(p.price)}</b>{p.each && ' a child'}</p>
              <button className="button small" aria-label={`Add to cart: ${p.name}`} onClick={e => onAdd(p.id, 1, e.currentTarget.closest('.product').querySelector('img'))}>Add to cart</button>
            </div>
          </li>
        ))}
        {(show === 'all' || show === 'gifts') && (
          <li className="product to-party">
            <a href="#party">
              <Icon name="gift" />
              <strong>Having a party?</strong>
              <span>Tell us the age, the number of children and the budget.</span>
              <span className="button small">Find return gifts<Icon name="arrow" /></span>
            </a>
          </li>
        )}
      </ul>
    </section>
  );
}
