export type AuthUser = { userId: string; displayName: string; tenantId: string; roles: string[] };

export const isAdmin = (user: AuthUser | null) => Boolean(user?.roles.includes("Admin"));
export const isCustomer = (user: AuthUser | null) => Boolean(user?.roles.includes("Customer"));

/** The landing page for a role: admins go to the dashboard, customers to the shop. */
export const homePath = (user: AuthUser | null) => (isAdmin(user) ? "/dashboard" : "/shop");

const roleClaim = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";

/** Reads display data from the access token. Never used for security: the API re-checks every request. */
export function parseUser(token: string | null): AuthUser | null {
    if (!token) return null;
    try {
        const payload = token.split(".")[1] ?? "";
        const binary = atob(payload.replace(/-/g, "+").replace(/_/g, "/"));
        const json = new TextDecoder().decode(
            Uint8Array.from(binary, (char) => char.charCodeAt(0)),
        );
        const claims = JSON.parse(json) as Record<string, unknown>;
        const rolesValue = claims[roleClaim] ?? claims.role;
        const roles = Array.isArray(rolesValue)
            ? rolesValue.map(String)
            : rolesValue
              ? [String(rolesValue)]
              : [];
        return {
            userId: String(claims.sub ?? ""),
            displayName: String(claims.name ?? claims.preferred_username ?? "User"),
            tenantId: String(claims.tenant_id ?? ""),
            roles,
        };
    } catch {
        return null;
    }
}
