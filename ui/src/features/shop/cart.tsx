import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from "react";
import type { ProductDto } from "@/api/products";

export type CartLine = {
    productId: string;
    sku: string;
    name: string;
    price: number;
    quantity: number;
    available: number;
};

type CartContextValue = {
    lines: CartLine[];
    total: number;
    count: number;
    /** Stable while the cart is unchanged, so a retried checkout replays instead of ordering twice. */
    idempotencyKey: string;
    add: (product: ProductDto, quantity?: number) => void;
    setQuantity: (productId: string, quantity: number) => void;
    remove: (productId: string) => void;
    clear: () => void;
};

const CartContext = createContext<CartContextValue | null>(null);

export function CartProvider({ children }: { children: ReactNode }) {
    const [lines, setLinesState] = useState<CartLine[]>([]);
    const [idempotencyKey, setKey] = useState(() => crypto.randomUUID());

    // Any change to the cart is a different request, so it gets a new idempotency key.
    const setLines = useCallback((update: (current: CartLine[]) => CartLine[]) => {
        setLinesState(update);
        setKey(crypto.randomUUID());
    }, []);

    const value = useMemo<CartContextValue>(
        () => ({
            lines,
            idempotencyKey,
            total: lines.reduce((sum, line) => sum + line.price * line.quantity, 0),
            count: lines.reduce((sum, line) => sum + line.quantity, 0),
            add: (product, quantity = 1) =>
                setLines((current) => {
                    const existing = current.find((line) => line.productId === product.id);
                    if (existing)
                        return current.map((line) =>
                            line.productId === product.id
                                ? {
                                      ...line,
                                      available: product.stockQuantity,
                                      quantity: Math.min(
                                          line.quantity + quantity,
                                          product.stockQuantity,
                                      ),
                                  }
                                : line,
                        );
                    return [
                        ...current,
                        {
                            productId: product.id,
                            sku: product.sku,
                            name: product.name,
                            price: product.price,
                            available: product.stockQuantity,
                            quantity: Math.min(quantity, product.stockQuantity),
                        },
                    ];
                }),
            setQuantity: (productId, quantity) =>
                setLines((current) =>
                    current
                        .map((line) =>
                            line.productId === productId
                                ? { ...line, quantity: Math.max(0, Math.floor(quantity)) }
                                : line,
                        )
                        .filter((line) => line.quantity > 0),
                ),
            remove: (productId) =>
                setLines((current) => current.filter((line) => line.productId !== productId)),
            clear: () => setLines(() => []),
        }),
        [lines, idempotencyKey, setLines],
    );
    return <CartContext.Provider value={value}>{children}</CartContext.Provider>;
}

export function useCart() {
    const context = useContext(CartContext);
    if (!context) throw new Error("useCart must be used inside CartProvider");
    return context;
}
