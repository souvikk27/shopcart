import {
    createContext,
    useContext,
    useEffect,
    useMemo,
    useState,
    useSyncExternalStore,
    type ReactNode,
} from "react";
import { Navigate, useLocation } from "react-router-dom";
import {
    ApiError,
    authMemory,
    refreshAccessToken,
    requestJson,
    type AccessTokenResponse,
} from "@/api/client";
import { homePath, parseUser, type AuthUser } from "./roles";

type AuthContextValue = {
    user: AuthUser | null;
    /** False until the startup cookie refresh has settled, so a reload does not flash the login page. */
    isReady: boolean;
    login: (userName: string, password: string) => Promise<void>;
    register: (
        userName: string,
        email: string,
        password: string,
        tenantId: string,
    ) => Promise<void>;
    logout: () => Promise<void>;
    error: ApiError | null;
};
const AuthContext = createContext<AuthContextValue | null>(null);

// One startup refresh per page load, shared by React Strict Mode's double-mounted effects.
let bootstrap: Promise<unknown> | null = null;

// Tells other open tabs about sign-out, so they drop their in-memory token at once instead of up to 15 minutes later.
const channel =
    typeof BroadcastChannel === "undefined" ? null : new BroadcastChannel("shopcart-auth");

const toApiError = (reason: unknown) =>
    reason instanceof ApiError ? reason : new ApiError(0, { title: "Unable to reach the API." });

export function AuthProvider({ children }: { children: ReactNode }) {
    const accessToken = useSyncExternalStore(authMemory.subscribe, authMemory.getAccessToken);
    const [isReady, setReady] = useState(() => accessToken !== null);
    const [error, setError] = useState<ApiError | null>(null);

    useEffect(() => {
        if (isReady) return;
        bootstrap ??= refreshAccessToken();
        let cancelled = false;
        void bootstrap.finally(() => {
            if (!cancelled) setReady(true);
        });
        return () => {
            cancelled = true;
        };
    }, [isReady]);

    // Renew a minute before expiry, so requests and the realtime socket never start with a dead token.
    useEffect(() => {
        const expiresAt = authMemory.getExpiresAt();
        if (!accessToken || !expiresAt) return;
        const timer = window.setTimeout(
            () => void refreshAccessToken(),
            Math.max(expiresAt - Date.now() - 60_000, 5_000),
        );
        return () => window.clearTimeout(timer);
    }, [accessToken]);

    useEffect(() => {
        if (!channel) return;
        const onMessage = (event: MessageEvent) => {
            if (event.data === "logout") authMemory.clear();
        };
        channel.addEventListener("message", onMessage);
        return () => channel.removeEventListener("message", onMessage);
    }, []);

    const value = useMemo<AuthContextValue>(() => {
        const signIn = async (path: string, body: unknown) => {
            try {
                const token = await requestJson<AccessTokenResponse>(
                    path,
                    { method: "POST", body: JSON.stringify(body) },
                    false,
                );
                authMemory.setToken(token);
                setError(null);
                authMemory.notify();
            } catch (reason) {
                const apiError = toApiError(reason);
                setError(apiError);
                throw apiError;
            }
        };
        return {
            user: parseUser(accessToken),
            isReady,
            error,
            login: (userName, password) => signIn("/api/v1/auth/login", { userName, password }),
            register: (userName, email, password, tenantId) =>
                signIn("/api/v1/auth/register", { userName, email, password, tenantId }),
            logout: async () => {
                try {
                    // The cookie is sent automatically; the API revokes its token family and clears it.
                    await requestJson<void>("/api/v1/auth/logout", { method: "POST" }, false);
                } finally {
                    authMemory.clear();
                    channel?.postMessage("logout");
                    setError(null);
                }
            },
        };
    }, [accessToken, isReady, error]);
    return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
    const context = useContext(AuthContext);
    if (!context) throw new Error("useAuth must be used inside AuthProvider");
    return context;
}

/**
 * Hides a route from users without the role. This is only UX: the API enforces every rule itself,
 * so a user who edits the bundle still gets 403s.
 */
export function RequireRole({
    role,
    children,
}: {
    role: "Admin" | "Customer";
    children: ReactNode;
}) {
    const { user } = useAuth();
    if (!user?.roles.includes(role)) return <Navigate to={homePath(user)} replace />;
    return <>{children}</>;
}

export function RoleHome() {
    const { user } = useAuth();
    return <Navigate to={homePath(user)} replace />;
}

export function ProtectedRoute({ children }: { children: ReactNode }) {
    const { isReady, user } = useAuth();
    const location = useLocation();
    if (!isReady) return <div className="page-loading">Restoring your session…</div>;
    return user ? (
        <>{children}</>
    ) : (
        <Navigate to="/login" replace state={{ from: location.pathname }} />
    );
}
