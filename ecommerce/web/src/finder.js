export const CHILDREN = [
  { id: '10', label: '10', count: 10 },
  { id: '20', label: '20', count: 20 },
  { id: '30', label: '30', count: 30 },
  { id: '50', label: '50 or more', count: 50, more: true },
];

export const BUDGETS = [
  { id: 'low', label: 'Under ₹50', to: 50 },
  { id: 'mid', label: '₹50 to ₹100', from: 50, to: 100 },
  { id: 'high', label: '₹100 to ₹200', from: 100, to: 200 },
];

const rupees = n => `₹${n.toLocaleString('en-IN')}`;

export const buttonText = children => `Show ${children.label} gifts`;

export function totalText(children, budget) {
  const most = rupees(children.count * budget.to);
  const start = children.more ? `For ${children.count} children` : 'In all';
  return budget.from ? `${start}: ${rupees(children.count * budget.from)} to ${most}` : `${start}: under ${most}`;
}
