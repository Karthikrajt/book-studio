import Buy from './Buy.jsx';
import Icon from './Icon.jsx';
import { isCalm } from './calm.js';
import { KINDS, format, onSale, picture, rupees } from './products.js';
import { left } from './rules.js';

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

function Product({ product: p, onLook, buying }) {
  const most = left(buying.shop, p.id);
  return (
    <li className={`product ${p.kind}`}>
      <div className="stage">
        {p.sample && <span className="sample">Sample</span>}
        <button className="stand" aria-label={`Look at ${p.name}`} onClick={() => onLook(p.id)} onPointerMove={tilt} onPointerLeave={rest}>
          <img src={picture(p)} alt="" style={{ '--tall': p.tall }} loading="lazy" />
        </button>
        <p className="price"><b>{rupees(p.price)}</b>{p.each && ' a child'}</p>
      </div>
      <div className="product-words">
        <h3>{p.name}</h3>
        {most === 0 && !buying.cart[p.id]
          ? <a className="button small line" href={`#/request/back/${p.id}`}>Tell me when it is back</a>
          : <Buy product={p} most={most} {...buying} picture={box => box.closest('.product').querySelector('img')} />}
      </div>
    </li>
  );
}

/** How many stand on the home page. The pages of each kind show them all. */
const FEW = 4;
/** One of each kind in turn, so the shelf shows a bit of everything. */
function few(all) {
  const kinds = Object.keys(KINDS).map(kind => all.filter(p => p.kind === kind));
  return Array.from({ length: all.length }, (_, i) => kinds.map(k => k[i])).flat().filter(Boolean).slice(0, FEW);
}

/** A few products. without: the product that has its own part of the home page, so nothing shows twice; when it is the only one, it stands here too. */
export default function Shelf({ without, onLook, buying }) {
  const all = onSale();
  const others = all.filter(p => p.id !== without);
  return (
    <section className="shelf" id="shop" aria-labelledby="shop-title">
      <h2 id="shop-title" tabIndex={-1}>Pick your little gifts</h2>
      <ul className="products">
        {few(others.length ? others : all).map(p => <Product key={p.id} product={p} onLook={onLook} buying={buying} />)}
      </ul>
      <a className="button line see-all" href="#/search">{all.length > FEW ? `See all ${all.length} gifts` : 'See all gifts'}<Icon name="next" /></a>
    </section>
  );
}
