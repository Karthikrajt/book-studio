import { useEffect, useRef } from 'react';
import Icon from './Icon.jsx';

/**
 * The button of every product. Before: "Add to cart". After: how many are in the cart, with fewer, more and remove, in the same place.
 * most: how many we have. picture: finds the picture that flies into the cart. before: what stands beside the first button.
 */
export default function Buy({ product: p, cart, most, onAdd, onAmount, picture, n = 1, before, small = true }) {
  const have = cart[p.id] ?? 0;
  const box = useRef(null);
  const pressed = useRef(false);
  useEffect(() => {
    // The pressed button is gone now, so the keyboard goes on with what took its place.
    if (pressed.current) box.current.querySelector('[data-next]')?.focus({ preventScroll: true });
    pressed.current = false;
  }, [have > 0]);
  if (!have)
    return (
      <div className="buy" ref={box}>
        {before}
        <button className={small ? 'button small' : 'button'} data-next aria-label={`Add to cart: ${p.name}`} onClick={() => { pressed.current = true; onAdd(p.id, n, picture?.(box.current)); }}><Icon name="cart" />Add to cart</button>
      </div>
    );
  return (
    <div className="buy has" ref={box} role="group" aria-label={`In your cart: ${p.name}`}>
      {p.pdf
        ? <p className="amount"><Icon name="tick" /><b>1 in cart</b></p>
        : (
          <div className="amount">
            <button aria-label={`One fewer: ${p.name}`} disabled={have <= 1} onClick={() => onAmount(p.id, have - 1)}><Icon name="minus" /></button>
            <b role="status">{have} <span>in cart</span></b>
            <button aria-label={`One more: ${p.name}`} disabled={have >= most} data-next onClick={() => onAmount(p.id, have + 1)}><Icon name="plus" /></button>
          </div>
        )}
      <button className="plain" aria-label={`Remove ${p.name}`} data-next={p.pdf || have >= most ? true : undefined} onClick={() => { pressed.current = true; onAmount(p.id, 0); }}>Remove</button>
    </div>
  );
}
