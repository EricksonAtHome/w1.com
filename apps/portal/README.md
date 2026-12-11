# DIRACO product portal

One SvelteKit app that serves every DIRACO product (insure.diraco.com, car.diraco.com, …) on its own domains.
Nothing about products or domains is in this code: on every request the portal asks the **product registry** in the
API (`GET /api/v1/products/resolve?host=`) which live product owns the host, and renders that product.

| The registry says                         | The portal                                                    |
|-------------------------------------------|---------------------------------------------------------------|
| No live product for this host             | 404 page “Nothing here yet”                                   |
| A secondary domain set to redirect        | 308 to the same path on the primary domain                    |
| The product is in maintenance             | 503 page with the product's maintenance message               |
| The product is live                       | The product's website (content module), or its name and description |
| The registry can't be reached             | 503 page, retried after a minute (nothing is cached)          |

Answers are cached for 30 seconds per host (unknown hosts too), and parallel lookups for one host are combined.

## Domain check

The admin's **Check now** (and a background check every few hours) calls
`https://<host>/.well-known/diraco-portal?challenge=<random>` without following redirects. The portal echoes the
challenge and the host, which proves the domain's DNS reaches this portal. Private network addresses are never checked
in production.

## Run locally

```bash
pnpm install                         # at the repository root
pnpm -C packages/arabicdiraco-sdk-typescript build
cd apps/portal
ARABICDIRACO_API_URL=http://localhost:5000 pnpm dev    # http://<product host>.localhost:3002
```

In the API's development settings, `Products:AllowLocalHosts` is on and domain checks go to `http://<host>:3002`, so
a product with the domain `insure.localhost` can be checked and opened at http://insure.localhost:3002.

## Production

`pnpm build && node build`, behind a proxy that sends every product domain to the portal. Set `HOST_HEADER` and
`PROTOCOL_HEADER` (for example `x-forwarded-host` and `x-forwarded-proto`) when the proxy rewrites them, and
`ARABICDIRACO_API_URL` to the API's internal address. Point each product domain's DNS at the portal
(`Products:PortalTarget` in the API settings, shown in the admin next to every domain).

Themes and templates per product, sign-in through auth.diraco.com and customer dashboards are later phases; see
`docs/products/progress.md`.
