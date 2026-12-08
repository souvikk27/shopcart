/**
 * Auth model: the access token lives only in this module's memory (never localStorage), and the refresh token
 * lives only in an HttpOnly cookie that JavaScript cannot read. A page reload loses the access token, and
 * `refreshAccessToken()` exchanges the cookie for a new one, so the user stays signed in.
 */
export type AccessTokenResponse = { accessToken: string; expiresAtUtc: string };

export type ProblemDetails = {
    title?: string;
    detail?: string;
    status?: number;
    traceId?: string;
    errorCode?: string;
    errors?: string[] | Record<string, string[]>;
    serverValues?: unknown;
};

export class ApiError extends Error {
    constructor(
        public readonly status: number,
        public readonly problem: ProblemDetails,
        public readonly retryAfterSeconds?: number,
    ) {
        super(problem.detail ?? problem.title ?? `Request failed with status ${status}`);
        this.name = "ApiError";
    }
}

let accessToken: string | null = null;
let expiresAt: number | null = null;
const authListeners = new Set<() => void>();

export const authMemory = {
    getAccessToken: () => accessToken,
    /** Epoch milliseconds when the in-memory access token expires. */
    getExpiresAt: () => expiresAt,
    setToken: (token: AccessTokenResponse) => {
        accessToken = token.accessToken;
        expiresAt = Date.parse(token.expiresAtUtc);
    },
    clear: () => {
        accessToken = null;
        expiresAt = null;
        authListeners.forEach((listener) => listener());
    },
    subscribe: (listener: () => void) => {
        authListeners.add(listener);
        return () => authListeners.delete(listener);
    },
    notify: () => authListeners.forEach((listener) => listener()),
};

const baseUrl = (import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5000").replace(/\/$/, "");

// Required by the API on refresh/logout. A custom header forces a CORS preflight, so other origins cannot
// trigger a cookie-authenticated refresh. Sent on every request for simplicity (bearer calls preflight anyway).
const csrfHeader = ["X-Requested-With", "shopcart"] as const;

async function parseProblem(response: Response): Promise<ProblemDetails> {
    try {
        return (await response.json()) as ProblemDetails;
    } catch {
        return { title: response.statusText };
    }
}

function postRefresh() {
    return fetch(`${baseUrl}/api/v1/auth/refresh`, {
        method: "POST",
        credentials: "include",
        headers: { [csrfHeader[0]]: csrfHeader[1] },
    });
}

let refreshInFlight: Promise<AccessTokenResponse | null> | null = null;

/**
 * Exchanges the HttpOnly refresh cookie for a new access token. Concurrent callers in this tab share one request,
 * because each refresh rotates the cookie and a second request with the old cookie would be rejected.
 */
export function refreshAccessToken(): Promise<AccessTokenResponse | null> {
    refreshInFlight ??= (async () => {
        try {
            let response = await postRefresh();
            if (response.status === 401) {
                // Another tab may have rotated the shared cookie a moment ago (the API rejects the stale one
                // without ending the session). By now the browser holds the new cookie, so retry once.
                await new Promise((resolve) => setTimeout(resolve, 400));
                response = await postRefresh();
            }
            if (!response.ok) {
                authMemory.clear();
                return null;
            }
            const token = (await response.json()) as AccessTokenResponse;
            authMemory.setToken(token);
            authMemory.notify();
            return token;
        } catch {
            // Network failure: keep any token we still have, so a blip does not sign the user out.
            return null;
        } finally {
            refreshInFlight = null;
        }
    })();
    return refreshInFlight;
}

export async function requestJson<T>(
    path: string,
    init: RequestInit = {},
    canRefresh = true,
): Promise<T> {
    const headers = new Headers(init.headers);
    headers.set("Accept", "application/json");
    headers.set(csrfHeader[0], csrfHeader[1]);
    if (init.body && !headers.has("Content-Type")) headers.set("Content-Type", "application/json");
    const token = authMemory.getAccessToken();
    if (token) headers.set("Authorization", `Bearer ${token}`);
    let response: Response;
    try {
        // credentials: include lets login/logout set and clear the refresh cookie on the API's origin.
        response = await fetch(`${baseUrl}${path}`, { ...init, headers, credentials: "include" });
    } catch (reason) {
        if (reason instanceof DOMException && reason.name === "AbortError") throw reason;
        throw new ApiError(0, { title: "Unable to reach the API." });
    }
    if (response.status === 401 && canRefresh && !path.startsWith("/api/v1/auth/")) {
        if (await refreshAccessToken()) return requestJson<T>(path, init, false);
        authMemory.clear();
    }
    if (!response.ok) {
        const problem = await parseProblem(response);
        const retryAfter = response.headers.get("Retry-After");
        throw new ApiError(response.status, problem, retryAfter ? Number(retryAfter) : undefined);
    }
    if (response.status === 204) return undefined as T;
    return (await response.json()) as T;
}

export { baseUrl };
