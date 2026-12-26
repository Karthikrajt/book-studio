// Sample products and prices, to show the layout. The real list comes when the shop opens.
export const PRODUCTS = [
  { id: 'book', name: 'Kaanum Pongal colouring book', price: 79, unit: 'PDF, print at home', kind: 'Book', tile: '#ffcb2e', ages: ['4', '7'] },
  { id: 'teddy', name: 'Brown teddy', price: 199, unit: 'soft toy', kind: 'Toy', tile: '#8fd0f7', ages: ['1', '4', '7'] },
  { id: 'potli', name: 'Silk potli gift bags', price: 60, unit: 'a child', kind: 'Return gift', tile: '#ffb3c4', ages: ['1', '4', '7'] },
  { id: 'rings', name: 'Wooden stacking rings', price: 149, unit: 'wooden toy', kind: 'Toy', tile: '#c9b6f2', ages: ['1'] },
  { id: 'train', name: 'Little wooden train', price: 189, unit: 'wooden toy', kind: 'Toy', tile: '#a9e0b4', ages: ['1', '4'] },
  { id: 'gift', name: 'Ready-packed gift box', price: 99, unit: 'a child', kind: 'Return gift', tile: '#ffd9a8', ages: ['4', '7'] },
];

// Only in the return gift helper.
const SMALL = { id: 'mini-potli', name: 'Small potli bag', price: 45, unit: 'a child', kind: 'Return gift', tile: '#ffe07a', ages: ['1', '4', '7'] };

export const AGES = [
  { id: '1', label: '1 to 3' },
  { id: '4', label: '4 to 6' },
  { id: '7', label: '7 to 10' },
];
export const CHILDREN = [
  { id: '10', label: '10', count: 10 },
  { id: '20', label: '20', count: 20 },
  { id: '30', label: '30', count: 30 },
  { id: '50', label: '50', count: 50 },
];
export const BUDGETS = [
  { id: 'low', label: 'Up to ₹50', to: 50 },
  { id: 'mid', label: 'Up to ₹100', to: 100 },
  { id: 'high', label: 'Up to ₹200', to: 200 },
];

export const rupees = n => `₹${n.toLocaleString('en-IN')}`;

/** The gifts that suit the age and the budget for each child, dearest first. */
export const matches = (age, budget) =>
  [...PRODUCTS, SMALL].filter(p => p.ages.includes(age.id) && p.price <= budget.to).sort((a, b) => b.price - a.price).slice(0, 4);

export const sum = (product, children) => `${rupees(product.price)} × ${children.count} = ${rupees(product.price * children.count)}`;
