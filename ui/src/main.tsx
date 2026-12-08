import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { RouterProvider } from "react-router-dom";
import { router } from "./router";
import { AuthProvider } from "./features/auth/auth";
import { ErrorBoundary } from "./shared/components/ErrorBoundary";
import { NetworkStatus } from "./shared/components/NetworkStatus";
import "./styles.css";

const queryClient = new QueryClient({
    defaultOptions: { queries: { staleTime: 15_000, gcTime: 5 * 60_000, retry: 1 } },
});

createRoot(document.getElementById("root")!).render(
    <StrictMode>
        <ErrorBoundary>
            <NetworkStatus />
            <QueryClientProvider client={queryClient}>
                <AuthProvider>
                    <RouterProvider router={router} />
                </AuthProvider>
            </QueryClientProvider>
        </ErrorBoundary>
    </StrictMode>,
);
