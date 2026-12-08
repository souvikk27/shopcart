import { z } from "zod";

/** Mirrors the API's PlaceOrderRequestValidator / UpdateOrderRequestValidator. */
export const orderLinesSchema = z.object({
    items: z
        .array(
            z.object({
                productId: z.string().min(1, "Choose a product"),
                quantity: z.number({ message: "Enter a quantity" }).int().min(1).max(1000),
            }),
        )
        .min(1, "An order needs at least one line")
        .max(100)
        .refine(
            (items) => new Set(items.map((item) => item.productId)).size === items.length,
            "Each product may appear only once",
        ),
    notes: z.string().max(500).optional(),
});
