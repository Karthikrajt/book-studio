# Implementation Plan: The shop at the main address, Book Studio at /studio

- **One place decides**: `src/BookStudio.Web/SiteAddress.cs` answers the shop's requests from plain files, sends old links on, and lets only
  Book Studio's requests through, with `/studio` as their base.
- **Why the web app and not Nginx**: a deploy can't change the server's Nginx settings, so the owner would have to run a command there as root.
  Nginx sends everything to the web app already. When the shop gets its own domain, it can move to Nginx or another host without changes,
  because its files use relative addresses.
- **Release**: `deploy.yml` builds the shop in its own job, away from the server's SSH key, and puts it in the release as `web/shop`.
  A shop-only change now deploys too, which restarts Book Studio for a few seconds.
- **No new packages, no database change, no AI cost.**

## Constitution check

Gates, spending guards and store rules are not touched. Sign-in still covers every Book Studio page: the fallback policy is unchanged.
