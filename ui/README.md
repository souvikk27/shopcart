# Shopcart Admin UI

React 19 + Vite 7 + TypeScript strict SPA for the `api/` backend. It follows `admin.html`'s cream canvas, dark navigation rail, mint/peach status cards, compact tables, and rounded action controls.

## Run

Prerequisites: Node 26 (the repository includes `.nvmrc`), pnpm, and the backend running at `http://localhost:5000`.

```powershell
nvm use 26
pnpm install
pnpm dev
```

Set `VITE_API_BASE_URL` only when the API is not on the default URL. Run `pnpm build` and `pnpm test` for verification.

## OpenAPI generation

`pnpm gen:api` downloads `/openapi/v1.json` and runs `@hey-api/openapi-ts`. If the backend is unavailable, the committed `src/api/generated/openapi.snapshot.json` is used and a warning is printed. Generated output is disposable; the hand-written API boundary contains only the small fallback contract needed by the current snapshot.

## Auth and request flow

Login/register -> the API returns the access token in the body and sets the refresh token as an `HttpOnly; SameSite=Strict; Path=/api/v1/auth` cookie -> the access token is kept in memory only -> bearer requests -> on 401, one shared cookie refresh, then a single retry. On page load the app calls `POST /api/v1/auth/refresh` before rendering protected routes ("Restoring your session…"), so a reload keeps you signed in. The token is also renewed a minute before it expires. Sign-out revokes the cookie's token family and tells other open tabs through a `BroadcastChannel`.

JavaScript never sees the refresh token, so an XSS bug can steal at most a 15-minute access token. Refresh and logout require an `X-Requested-With` header, which forces a CORS preflight that only the configured UI origins pass. Two tabs refreshing at the same moment are handled: the API rejects the stale cookie without revoking the session, and the client retries once with the cookie the other tab received.

Orders use TanStack Query, URL-synced offset paging, RHF/Zod validation, `Idempotency-Key` on create, `If-Match` on edit/delete, optimistic detail updates with rollback, and a SignalR cache bridge.

## Decisions & Trade-offs

- TanStack Query over Redux/SWR: it models cache invalidation and mutation rollback directly without a second global state model.
- shadcn-style local primitives over a full component library: the design stays identical to `admin.html` and adds no theme override work.
- In-memory access token plus an HttpOnly refresh cookie, rather than localStorage: XSS cannot read a long-lived token, and reloads restore the session from the cookie. The UI and API must share a site (localhost:5173 and localhost:5000 do) for the `SameSite=Strict` cookie; across different domains, use `SameSite=None; Secure` or serve both behind one origin.
- Optimistic updates over unconditional refetch: edits feel immediate and rollback preserves correctness when the server rejects them.
- No MSW by default: this companion is meant to prove the real backend contract; offline demos can add an optional module-boundary mock.
- URL-synced list state over client state: searches and pages are shareable and browser navigation works naturally.

## Components used

The UI uses local shadcn-compatible primitives rather than a generated component package: buttons, inputs, cards, badges, table, and pager styles are in `src/styles.css`.
