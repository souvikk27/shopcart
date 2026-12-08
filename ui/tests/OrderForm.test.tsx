import { describe, expect, it } from "vitest";
import { orderLinesSchema } from "@/features/orders/schemas";
import { productSchema } from "@/features/products/schema";
import { statusLabel, statusTone, OrderStatus } from "@/api/orders";

describe("order lines contract (mirrors PlaceOrderRequestValidator)", () => {
    const a = "11111111-1111-1111-1111-111111111111";
    const b = "22222222-2222-2222-2222-222222222222";

    it("requires at least one line", () => {
        expect(orderLinesSchema.safeParse({ items: [] }).success).toBe(false);
    });
    it("accepts distinct products with positive quantities", () => {
        const result = orderLinesSchema.safeParse({
            items: [
                { productId: a, quantity: 1 },
                { productId: b, quantity: 3 },
            ],
        });
        expect(result.success).toBe(true);
    });
    it("rejects the same product twice", () => {
        const result = orderLinesSchema.safeParse({
            items: [
                { productId: a, quantity: 1 },
                { productId: a, quantity: 2 },
            ],
        });
        expect(result.success).toBe(false);
    });
    it("rejects zero, fractional and missing quantities", () => {
        for (const quantity of [0, 1.5, Number.NaN])
            expect(
                orderLinesSchema.safeParse({ items: [{ productId: a, quantity }] }).success,
            ).toBe(false);
    });
});

describe("product form contract (mirrors ProductRequestValidator)", () => {
    const valid = {
        sku: "KB-100",
        name: "Keyboard",
        description: "",
        price: 10,
        stockQuantity: 0,
        isActive: true,
    };
    it("accepts a valid product", () => {
        expect(productSchema.safeParse(valid).success).toBe(true);
    });
    it("rejects negative stock and invalid SKU characters", () => {
        expect(productSchema.safeParse({ ...valid, stockQuantity: -1 }).success).toBe(false);
        expect(productSchema.safeParse({ ...valid, sku: "KB 100" }).success).toBe(false);
    });
});

describe("order status presentation", () => {
    it("labels every backend status", () => {
        expect(Object.values(OrderStatus).map(statusLabel)).toEqual([
            "Pending",
            "Approved",
            "Rejected",
            "Cancelled",
        ]);
        expect(statusTone(OrderStatus.Approved)).toBe("mint");
        expect(statusTone(OrderStatus.Rejected)).toBe("coral");
    });
});
