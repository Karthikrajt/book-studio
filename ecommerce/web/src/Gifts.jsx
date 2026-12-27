import Icon from './Icon.jsx';

/** The invitation to the return gifts. The gift finder follows right after it. */
export default function Gifts({ go }) {
  return (
    <section className="promo" aria-labelledby="promo-title">
      <img src="./pictures/promo.webp" alt="A party table with ready-packed gift boxes, bright drawstring gift bags, balloons, flags and little lights" width="1400" height="830" loading="lazy" />
      <div className="promo-words">
        <h2 id="promo-title">Make every little guest feel special.</h2>
        <p>Discover colourful and affordable return gifts for birthdays, celebrations and festivals.</p>
        <div className="actions">
          <a className="button" href="#gifts" onClick={go('gifts')}>Explore return gifts<Icon name="arrow" /></a>
          <a className="button clear" href="#party">Plan a party table</a>
        </div>
        <a className="build-link" href="#/gift-builder">Build your own gift pack<Icon name="next" /></a>
      </div>
    </section>
  );
}
