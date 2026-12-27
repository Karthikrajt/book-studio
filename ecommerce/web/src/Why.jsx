import { PRODUCTS, rupees } from './products.js';

const highest = rupees(Math.max(...PRODUCTS.map(p => p.price)));

// Each reason says only what a visitor can check on this page.
const REASONS = [
  ['book', 'Fun and creative learning', 'A Pongal picnic to colour, rings to stack and a train to drive.'],
  ['potli', 'Thoughtfully selected gifts', 'The gift finder matches the children’s age and your budget.'],
  ['mini-potli', 'Affordable choices', `Nothing on our shelf costs more than ${highest}.`],
  ['gift', 'Easy shopping', 'One page, prices in rupees, and a cart that adds up for you.'],
  ['teddy', 'Special moments', 'A friend to hug, a page to finish, a little bag to take home.'],
];

/** Five reasons as stops on an adventure trail. */
export default function Why() {
  return (
    <section className="why" id="why" aria-labelledby="why-title">
      <h2 id="why-title">Why choose <span className="brand-name">Dhi-Ruv’s</span> Adventure?</h2>
      <ol>
        {REASONS.map(([picture, title, text]) => (
          <li key={title}>
            <span className="stop"><img src={`./pictures/${picture}.webp`} alt="" loading="lazy" /></span>
            <h3>{title}</h3>
            <p>{text}</p>
          </li>
        ))}
      </ol>
    </section>
  );
}
