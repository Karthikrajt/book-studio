# Plan 060

- `pages/Catalogue.jsx`: filter buttons and the "More filters" part in `Catalogue`; `.ready` and `.buy-bar` in `Product`. `Buy.jsx` is reused as it is.
- `pages/Pages.jsx`: the lists and products get the small way back (`.crumbs`); all other pages keep their buttons.
- `pages.css`: one layout for the bar. It is part of the page on computers and fixed below 860 px, where the page has one column.
- The server, the database and the shop's rules are not touched.
- Going back: revert the pull request.
