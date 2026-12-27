// Smart pricing (requirement 08 of the owner's document): only sums and advice. A price changes only when the owner approves it.
export const NO_COST = { pack: 1, buy: '', freight: 0, packaging: 0, labour: 0, overhead: 0, wastage: 0, fee: 2.36, fixed: 0, margin: 20, least: 0 };
export const STALE_DAYS = 30;
export const ENOUGH = 3; // offers needed before the market range counts

const n = value => Math.max(0, Number(value) || 0);
/** All costs of one piece. Wastage: of 100 bought, some can't be sold, and the good ones carry them. */
export const unitCost = c => (n(c.buy) + n(c.freight)) / Math.max(1, n(c.pack)) / (1 - Math.min(90, n(c.wastage)) / 100) + n(c.packaging) + n(c.labour) + n(c.overhead) + n(c.fixed);

/** Break-even = C / (1 − f). Suggested = C / (1 − f − m), but never less than the smallest profit in rupees. Null when no price can work. */
export const recommend = c => {
  const [cost, fee, margin] = [unitCost(c), n(c.fee) / 100, n(c.margin) / 100];
  if (c.buy === '' || !Number.isFinite(Number(c.buy)) || 1 - fee - margin <= 0) return null;
  return {
    cost,
    breakEven: Math.ceil(cost / (1 - fee) - 1e-9),
    price: Math.ceil(Math.max(cost / (1 - fee - margin), (cost + n(c.least)) / (1 - fee)) - 1e-9),
  };
};
/** The profit of one piece at a price, worked out again after rounding. */
export const profit = (c, price) => {
  const left = price * (1 - n(c.fee) / 100) - unitCost(c);
  return { rupees: left, margin: price > 0 ? (left / price) * 100 : 0, markup: unitCost(c) > 0 ? (left / unitCost(c)) * 100 : 0 };
};

/** Other shops' prices for one delivered piece. Wholesale, old and sold-out offers and doubles don't count. */
export const market = (offers, now = Date.now()) => {
  const day = at => (now - new Date(at).getTime()) / 864e5;
  const retail = offers.filter(o => o.kind === 'retail');
  const fresh = retail.filter(o => o.available && day(o.date) <= STALE_DAYS);
  const once = [...new Map(fresh.map(o => [`${o.seller}|${o.link}|${o.price}|${o.pack}`.toLowerCase(), o])).values()];
  const each = once.map(o => (n(o.price) + n(o.shipping)) / Math.max(1, n(o.pack))).sort((a, b) => a - b);
  const count = each.length;
  const middle = Math.floor(count / 2);
  return {
    count,
    stale: retail.filter(o => day(o.date) > STALE_DAYS).length,
    low: each[0], high: each[count - 1],
    average: count ? each.reduce((a, b) => a + b, 0) / count : undefined,
    median: count % 2 ? each[middle] : (each[middle - 1] + each[middle]) / 2 || undefined,
    confidence: count >= 6 ? 'good' : count >= ENOUGH ? 'fair' : 'too few offers',
  };
};

/** What the owner should know before approving a price. */
export const warnings = (c, price, found) => {
  const best = recommend(c);
  if (!best) return ['Type the supplier’s price, and keep the fee and margin under 100% together.'];
  const at = profit(c, price);
  return [
    at.rupees < 0 && `This price loses ₹${Math.abs(at.rupees).toFixed(2)} on each piece.`,
    at.rupees >= 0 && (at.margin < n(c.margin) - 0.005 || at.rupees < n(c.least)) && 'The profit is below your target.',
    found.count >= ENOUGH && best.price > found.high && 'Your costs don’t fit the market. Look for a cheaper supplier or lower costs, rather than less profit.',
    found.count >= ENOUGH && price > found.high && 'This is more than other shops ask.',
    found.count < ENOUGH && 'There are too few fresh prices from other shops to compare.',
    found.stale > 0 && `${found.stale === 1 ? '1 price from another shop is' : `${found.stale} prices from other shops are`} older than ${STALE_DAYS} days.`,
  ].filter(Boolean);
};
