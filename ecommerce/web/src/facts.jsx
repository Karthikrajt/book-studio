/** Something the cart can't know yet. It is shown there, so nobody takes a guess for a promise. */
export const Gap = ({ children }) => <span className="gap">To be confirmed: {children}</span>;

// Only what is true today. The page and the footer show every fact in this list, and nothing that is missing.
// Still to come from the owner, each as one more entry here: contact (phone or WhatsApp, email, name and address), delivery of toys and gifts
// (where, how long, how much), ways to pay, returns and refunds, and terms and conditions.
export const FACTS = {
  pdf: {
    title: 'PDF books',
    icon: 'download',
    short: 'A PDF book is a file that you print at home. Print it again when the crayons have been busy.',
  },
  delivery: {
    title: 'Delivery',
    icon: 'truck',
    short: 'PDF books need no delivery: nothing is sent by post, so there is no delivery charge.',
  },
  prices: {
    title: 'Prices',
    icon: 'rupee',
    short: 'Every price is in rupees, and the cart adds them up for you. You can’t order or pay yet.',
  },
  privacy: {
    title: 'Privacy policy',
    icon: 'lock',
    short: 'No ads and no tracking on this website. Your cart is kept only on your own phone or computer.',
    more: ['We don’t ask for your name, phone number, email or payment details on this page.', 'Like most websites, our server notes the internet address and time of each visit, to keep the site working and safe.'],
  },
};
