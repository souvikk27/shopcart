# Cheatsheet

## Add an endpoint

Add the generated operation, wrap it in `src/api/<feature>.ts` with `requestJson`, add a query key, then create a TanStack Query hook. Keep headers such as `If-Match` and `Idempotency-Key` in the feature API boundary.

## Add a realtime event

Register the server method in `useOrdersHub.tsx`, update or invalidate the narrowest query keys, and add a test for the cache effect. Always unregister by stopping the connection on cleanup.

## Add a form field

Update the Zod schema, `FormValues`, default values, RHF registration, backend request type, and the validation/error display. Use `valueAsNumber` for numeric inputs.

## Mutation invalidation

Use `setQueryData` for the detail cache, `invalidateQueries({ queryKey: queryKeys.orders.all })` for lists, and return a snapshot from `onMutate` for rollback.

## Debug SignalR

Check the access token, `/hubs/orders` proxy, CORS origin, WebSocket transport, and browser Network frames. A 401 should trigger the single-flight refresh before reconnecting.

## Regenerate types

Start the API, run `pnpm gen:api`, inspect the generated diff, then run `pnpm build` and `pnpm test`. If the API is down, generation uses the committed snapshot and warns.
