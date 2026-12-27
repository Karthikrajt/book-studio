// Only what is true today. The footer shows every fact in this list, and nothing that is missing. short may depend on the shop's state.
export const FACTS = {
  pdf: {
    title: 'PDF books',
    icon: 'download',
    short: 'A PDF book is a file that you print at home. Print it again when the crayons have been busy.',
  },
  delivery: {
    title: 'Delivery',
    icon: 'truck',
    short: 'PDF books need no delivery: nothing is sent by post, so there is no delivery charge. For everything else you see the charge before you pay.',
  },
  prices: {
    title: 'Prices',
    icon: 'rupee',
    short: shop => (shop.open
      ? 'Every price is in rupees, and the cart adds them up for you. Any tax is already inside the price.'
      : 'Every price is in rupees, and the cart adds them up for you. Ordering is not open yet, so you can’t pay for anything.'),
  },
  privacy: {
    title: 'Privacy policy',
    icon: 'lock',
    short: 'No ads and no tracking on this website. Your cart is kept on your own phone or computer, and in your account when you sign in.',
    more: ['What you type into a form is sent to us, so that we can answer you or send your order. You pay in the window of a payment company, so we never see your card number, UPI PIN or OTP.', 'Like most websites, our server notes the internet address and time of each visit, to keep the site working and safe.'],
  },
};
