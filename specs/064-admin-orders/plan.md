# Plan 064

- `admin/steps.js`: chooses the next step from what the server already sends (`next`, `steps`, `say`). It decides nothing about what is allowed.
- `Sales.jsx`: the card (`Next`), and one place that lists what can be done with a parcel (`parcelActs`), used by the card and by other parcels.
- `kit.jsx`: a filter can have rarer choices behind "More".
- `People.jsx`: the page of one customer. The server has no address for one customer, so the page looks through the list, 100 at a time. With many
  thousands of customers a small server address would be faster.
- Going back: revert the pull request.
