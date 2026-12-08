import { createBrowserRouter } from "react-router-dom";
import { App } from "./App";
import { LoginPage } from "./features/auth/LoginPage";
import { RegisterPage } from "./features/auth/RegisterPage";
import { ProtectedRoute, RequireRole, RoleHome } from "./features/auth/auth";

export const router = createBrowserRouter([
    {
        path: "/",
        element: (
            <ProtectedRoute>
                <App />
            </ProtectedRoute>
        ),
        HydrateFallback: () => null,
        children: [
            { index: true, element: <RoleHome /> },
            {
                path: "shop",
                lazy: async () => {
                    const { ShopPage } = await import("./features/shop/ShopPage");
                    return {
                        Component: () => (
                            <RequireRole role="Customer">
                                <ShopPage />
                            </RequireRole>
                        ),
                    };
                },
            },
            {
                path: "orders",
                lazy: async () => ({
                    Component: (await import("./features/orders/OrdersPage")).OrdersPage,
                }),
            },
            {
                path: "orders/:id",
                lazy: async () => ({
                    Component: (await import("./features/orders/OrderDetailPage")).OrderDetailPage,
                }),
            },
            {
                path: "orders/:id/edit",
                lazy: async () => {
                    const { OrderFormPage } = await import("./features/orders/OrderFormPage");
                    return {
                        Component: () => (
                            <RequireRole role="Customer">
                                <OrderFormPage />
                            </RequireRole>
                        ),
                    };
                },
            },
            {
                path: "dashboard",
                lazy: async () => {
                    const { DashboardPage } = await import("./features/dashboard/DashboardPage");
                    return {
                        Component: () => (
                            <RequireRole role="Admin">
                                <DashboardPage />
                            </RequireRole>
                        ),
                    };
                },
            },
            {
                path: "products",
                lazy: async () => {
                    const { ProductsPage } = await import("./features/products/ProductsPage");
                    return {
                        Component: () => (
                            <RequireRole role="Admin">
                                <ProductsPage />
                            </RequireRole>
                        ),
                    };
                },
            },
            {
                path: "users",
                lazy: async () => {
                    const { UsersPage } = await import("./features/users/UsersPage");
                    return {
                        Component: () => (
                            <RequireRole role="Admin">
                                <UsersPage />
                            </RequireRole>
                        ),
                    };
                },
            },
            { path: "*", element: <RoleHome /> },
        ],
    },
    { path: "/login", element: <LoginPage /> },
    { path: "/register", element: <RegisterPage /> },
]);
