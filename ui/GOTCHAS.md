# Gotchas

- SignalR needs `/hubs` proxy support in Vite and explicit credential-safe CORS in production. Do not use wildcard origins with credentials.
- Refresh is single-flight. Without that guard, several simultaneous 401 responses rotate the same refresh token and revoke the family.
- A 409 is a concurrency decision, not a retry instruction. Reload server values or deliberately re-apply client changes.
- Keep `staleTime` short enough for collaborative screens; `gcTime` only controls inactive cache retention.
- Regenerating OpenAPI output can remove custom additions. Put custom behavior in `src/api/client.ts` and feature modules, never generated files.
- Tailwind v4 uses CSS-first configuration; this project keeps the admin design tokens in `styles.css`.
- React Router lazy routes load modules only when visited; route-level errors still need the global error boundary.
- The backend currently emits `OrderChanged` and `OrderDeleted`; the hub wrapper also listens to the documented `ReceiveOrder...` names for forward compatibility.
- The current API does not yet expose DELETE in its controller. The UI mutation targets the documented `DELETE /api/v1/orders/{id}` contract and will show the backend's 404/405 until that endpoint is present.
