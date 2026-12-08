import { requestJson } from "./client";
import type { PagedResult } from "./orders";

export type ProductDto = {
    id: string;
    sku: string;
    name: string;
    description: string;
    price: number;
    stockQuantity: number;
    isActive: boolean;
    unitsSold: number;
    reservedUnits: number;
    version: string;
    eTag: string;
};
export type ProductRequest = {
    sku: string;
    name: string;
    description: string;
    price: number;
    stockQuantity: number;
    isActive: boolean;
};
export type ProductStatusFilter = "Active" | "Inactive";
export type StockFilter = "InStock" | "Low" | "SoldOut";
export type ProductListParams = {
    page: number;
    pageSize: number;
    search: string;
    includeInactive?: boolean;
    sort?: string;
    direction?: "asc" | "desc";
    /** Admin only; the API ignores it for customers. */
    status?: ProductStatusFilter | null;
    stock?: StockFilter | null;
};

export function listProducts(params: ProductListParams, signal?: AbortSignal) {
    const query = new URLSearchParams({
        page: String(params.page),
        pageSize: String(params.pageSize),
        sort: params.sort ?? "name",
        direction: params.direction ?? "asc",
    });
    if (params.search) query.set("search", params.search);
    if (params.includeInactive) query.set("includeInactive", "true");
    if (params.status) query.set("status", params.status);
    if (params.stock) query.set("stock", params.stock);
    return requestJson<PagedResult<ProductDto>>(`/api/v1/products?${query.toString()}`, { signal });
}
export function createProduct(request: ProductRequest) {
    return requestJson<ProductDto>("/api/v1/products", {
        method: "POST",
        body: JSON.stringify(request),
    });
}
export function updateProduct(id: string, request: ProductRequest, eTag: string) {
    return requestJson<ProductDto>(`/api/v1/products/${id}`, {
        method: "PUT",
        headers: { "If-Match": eTag },
        body: JSON.stringify(request),
    });
}
export function deleteProduct(id: string, eTag: string) {
    return requestJson<void>(`/api/v1/products/${id}`, {
        method: "DELETE",
        headers: { "If-Match": eTag },
    });
}
