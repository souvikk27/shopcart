import { useQueryClient } from "@tanstack/react-query";
import { LayoutDashboard, ListOrdered, LogOut, Package, ShoppingBag, Users } from "lucide-react";
import { NavLink, Outlet } from "react-router-dom";
import { useAuth } from "./features/auth/auth";
import { isAdmin, isCustomer } from "./features/auth/roles";
import { OrdersHubProvider, useOrdersHub } from "./features/realtime/useOrdersHub";
import { CartProvider, useCart } from "./features/shop/cart";

export function App() {
    return (
        <OrdersHubProvider>
            <CartProvider>
                <AppShell />
            </CartProvider>
        </OrdersHubProvider>
    );
}

function AppShell() {
    const { user, logout } = useAuth();
    const queryClient = useQueryClient();
    const hub = useOrdersHub();
    const cart = useCart();
    const admin = isAdmin(user);
    const displayName = user?.displayName || "User";
    const initials = displayName
        .split(/\s+/)
        .map((part) => part[0])
        .join("")
        .slice(0, 2)
        .toUpperCase();
    return (
        <>
            <header className="top-nav">
                <div className="brand">
                    <span className="brand-mark">S</span>
                    <span>Shopcart</span>
                </div>
                <div className="nav-actions">
                    <span className="health-dot">
                        <span />{" "}
                        {hub === "connected"
                            ? "Live connected"
                            : hub === "connecting"
                              ? "Live connecting"
                              : "Live offline"}
                    </span>
                    <div className="user-badge" title={displayName}>
                        <span className="avatar" aria-hidden="true">
                            {initials || "U"}
                        </span>
                        <span className="user-meta">
                            <span className="user-name">{displayName}</span>
                            <span className="user-role">{admin ? "Admin" : "Customer"}</span>
                        </span>
                    </div>
                </div>
            </header>
            <div className="shell">
                <aside className="sidebar">
                    {admin && (
                        <>
                            <div className="rail-label">ADMIN</div>
                            <NavLink className="rail-item" to="/dashboard">
                                <LayoutDashboard size={18} /> Dashboard
                            </NavLink>
                            <NavLink className="rail-item" to="/orders">
                                <ListOrdered size={18} /> Orders
                            </NavLink>
                            <NavLink className="rail-item" to="/products">
                                <Package size={18} /> Products
                            </NavLink>
                            <NavLink className="rail-item" to="/users">
                                <Users size={18} /> Users
                            </NavLink>
                        </>
                    )}
                    {isCustomer(user) && (
                        <>
                            <div className="rail-label">SHOPPING</div>
                            <NavLink className="rail-item" to="/shop">
                                <ShoppingBag size={18} /> Shop
                                {cart.count > 0 && <span className="rail-count">{cart.count}</span>}
                            </NavLink>
                            <NavLink className="rail-item" to="/orders">
                                <ListOrdered size={18} /> My orders
                            </NavLink>
                        </>
                    )}
                    <button
                        className="rail-item rail-logout"
                        onClick={() =>
                            void logout().then(() => {
                                cart.clear();
                                queryClient.clear();
                            })
                        }
                    >
                        <LogOut size={18} /> Sign out
                    </button>
                </aside>
                <main className="main">
                    <Outlet />
                </main>
            </div>
        </>
    );
}
