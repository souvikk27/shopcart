import { z } from "zod";

/** Mirrors the API's ProductRequestValidator. */
export const productSchema = z.object({
    sku: z
        .string()
        .trim()
        .min(1, "SKU is required")
        .max(80)
        .regex(/^[A-Za-z0-9_-]+$/, "Letters, digits, '-' and '_' only"),
    name: z.string().trim().min(1, "Name is required").max(200),
    description: z.string().max(1000),
    price: z.number({ message: "Enter a price" }).min(0).max(1_000_000),
    stockQuantity: z.number({ message: "Enter a stock level" }).int().min(0).max(1_000_000),
    isActive: z.boolean(),
});
