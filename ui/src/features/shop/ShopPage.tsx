import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Minus, Plus, Search, ShoppingCart, Trash2 } from "lucide-react";
import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { placeOrder, type OrderDto } from "@/api/orders";
import { listProducts } from "@/api/products";
import { queryKeys } from "@/api/queryKeys";
import { errorCode, money, problemMessage } from "@/shared/format";
import { useCart } from "./cart";

export function ShopPage() {
    const navigate = useNavigate();
    const client = useQueryClient();
    const cart = useCart();
    const [search, setSearch] = useState("");
    const [debounced, setDebounced] = useState("");
    const [notes, setNotes] = useState("");
    useEffect(() => {
        const timer = window.setTimeout(() => setDebounced(search.trim()), 300);
        return () => window.clearTimeout(timer);
    }, [search]);

    const params = { page: 1, pageSize: 100, search: debounced };
    const products = useQuery({
        queryKey: queryKeys.products.list(params),
        queryFn: ({ signal }) => listProducts(params, signal),
        placeholderData: keepPreviousData,
    });

    const checkout = useMutation<OrderDto, Error>({
        mutationFn: () =>
            placeOrder(
                {
                    items: cart.lines.map((line) => ({
                        productId: line.productId,
                        quantity: line.quantity,
                    })),
                    notes: notes.trim() || null,
                },
                cart.idempotencyKey,
            ),
        onSuccess: (order) => {
            cart.clear();
            setNotes("");
            client.setQueryData(queryKeys.orders.detail(order.id), order);
            void client.invalidateQueries({ queryKey: queryKeys.orders.all });
            void client.invalidateQueries({ queryKey: queryKeys.products.all });
            navigate(`/orders/${order.id}`, { state: { placed: true } });
        },
        onError: (error) => {
            // Someone else may have bought the stock first: refresh what is actually available.
            if (
                errorCode(error) === "insufficient_stock" ||
                errorCode(error) === "product_unavailable"
            )
                void client.invalidateQueries({ queryKey: queryKeys.products.all });
        },
    });

    const inCart = (id: string) => cart.lines.find((line) => line.productId === id)?.quantity ?? 0;

    return (
        <section>
            <div className="crumbs">
                Workspace / <span>Shop</span>
            </div>
            <div className="page-head">
                <div>
                    <h1>Shop</h1>
                    <p className="page-sub">
                        Pick products, then place an order. Admins approve orders before they ship.
                    </p>
                </div>
            </div>
            <div className="shop-layout">
                <div>
                    <div className="toolbar">
                        <label className="search-control">
                            <Search size={16} />
                            <input
                                className="text-input"
                                value={search}
                                onChange={(event) => setSearch(event.target.value)}
                                placeholder="Search products..."
                                aria-label="Search products"
                            />
                        </label>
                    </div>
                    {products.isPending ? (
                        <div className="card on-canvas table-state">Loading products…</div>
                    ) : products.isError ? (
                        <div className="card on-canvas table-state">
                            <strong>Products could not be loaded.</strong>
                            <p className="card-note">{problemMessage(products.error)}</p>
                        </div>
                    ) : products.data.items.length === 0 ? (
                        <div className="card on-canvas table-state">
                            No products match your search.
                        </div>
                    ) : (
                        <div className="product-grid">
                            {products.data.items.map((product) => {
                                const soldOut = product.stockQuantity === 0;
                                const atLimit = inCart(product.id) >= product.stockQuantity;
                                return (
                                    <article className="product-card" key={product.id}>
                                        <div className="product-card-head">
                                            <span className="cell-sub">{product.sku}</span>
                                            <span
                                                className={`badge ${soldOut ? "coral" : product.stockQuantity <= 5 ? "peach" : "mint"}`}
                                            >
                                                {soldOut
                                                    ? "Sold out"
                                                    : `${product.stockQuantity} in stock`}
                                            </span>
                                        </div>
                                        <h3>{product.name}</h3>
                                        <p className="card-note">{product.description}</p>
                                        <div className="product-card-foot">
                                            <strong>{money(product.price)}</strong>
                                            <button
                                                className="btn btn-primary btn-sm"
                                                disabled={soldOut || atLimit}
                                                onClick={() => cart.add(product)}
                                            >
                                                <Plus size={15} />{" "}
                                                {atLimit && !soldOut ? "Max in cart" : "Add"}
                                            </button>
                                        </div>
                                    </article>
                                );
                            })}
                        </div>
                    )}
                </div>

                <aside className="card on-canvas cart-panel" aria-label="Cart">
                    <div className="card-title">
                        <ShoppingCart size={18} /> Cart{cart.count ? ` · ${cart.count}` : ""}
                    </div>
                    {cart.lines.length === 0 ? (
                        <p className="card-note">Your cart is empty.</p>
                    ) : (
                        <>
                            <ul className="cart-lines">
                                {cart.lines.map((line) => (
                                    <li key={line.productId}>
                                        <div>
                                            <span className="cell-strong">{line.name}</span>
                                            <span className="cell-sub">
                                                {money(line.price)} · {line.available} available
                                            </span>
                                        </div>
                                        <div className="qty-stepper">
                                            <button
                                                aria-label={`Fewer ${line.name}`}
                                                onClick={() =>
                                                    cart.setQuantity(
                                                        line.productId,
                                                        line.quantity - 1,
                                                    )
                                                }
                                            >
                                                <Minus size={14} />
                                            </button>
                                            <span aria-live="polite">{line.quantity}</span>
                                            <button
                                                aria-label={`More ${line.name}`}
                                                disabled={line.quantity >= line.available}
                                                onClick={() =>
                                                    cart.setQuantity(
                                                        line.productId,
                                                        line.quantity + 1,
                                                    )
                                                }
                                            >
                                                <Plus size={14} />
                                            </button>
                                            <button
                                                aria-label={`Remove ${line.name}`}
                                                onClick={() => cart.remove(line.productId)}
                                            >
                                                <Trash2 size={14} />
                                            </button>
                                        </div>
                                    </li>
                                ))}
                            </ul>
                            <label className="form-field">
                                Notes (optional)
                                <textarea
                                    className="text-input"
                                    rows={2}
                                    maxLength={500}
                                    value={notes}
                                    onChange={(event) => setNotes(event.target.value)}
                                />
                            </label>
                            <div className="cart-total">
                                <span>Total</span>
                                <strong>{money(cart.total)}</strong>
                            </div>
                            {checkout.isError && (
                                <div className="error-banner" role="alert">
                                    {problemMessage(checkout.error)}
                                    {errorCode(checkout.error) === "insufficient_stock" &&
                                        " Stock was refreshed; adjust your cart and try again."}
                                </div>
                            )}
                            <button
                                className="btn btn-primary"
                                disabled={checkout.isPending}
                                onClick={() => checkout.mutate()}
                            >
                                {checkout.isPending ? "Placing order…" : "Place order"}
                            </button>
                        </>
                    )}
                </aside>
            </div>
        </section>
    );
}
