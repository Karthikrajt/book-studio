/** Something the owner still has to tell us. It shows on the page, so nobody takes a guess for a promise. */
export const Gap = ({ children }) => <span className="gap">To be confirmed: {children}</span>;

export const FACTS = {
  delivery: {
    title: 'Delivery',
    icon: 'truck',
    short: 'PDF books are files, so nothing is sent by post. Toys and gifts are real things that we send.',
    gaps: ['where we deliver, how long it takes and what it costs'],
  },
  payment: {
    title: 'Paying',
    icon: 'card',
    short: 'All prices are in rupees. You see the full amount before you pay.',
    gaps: ['the ways to pay'],
  },
  returns: {
    title: 'Returns and refunds',
    icon: 'back',
    short: 'The rules for PDF files and for toys will be written here.',
    gaps: ['the return and refund rules'],
  },
  privacy: {
    title: 'Privacy',
    icon: 'lock',
    short: 'No ads and no tracking on this website. Your cart is kept only on your own phone or computer.',
    gaps: ['what we keep when you order'],
  },
  contact: {
    title: 'Contact',
    short: 'Ask us about a gift, a book or an order.',
    gaps: ['phone or WhatsApp number', 'email', 'name and address of the business'],
  },
};
