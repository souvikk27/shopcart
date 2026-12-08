import { requestJson } from "./client";

/** Mirrors the backend OrderStatus enum (serialized as numbers). */
export const OrderStatus = { Pending: 1, Approved: 2, Rejected: 3, Cancelled: 4 } as const;
export type OrderStatusValue = (typeof OrderStatus)[keyof typeof OrderStatus];

export type OrderItem = {
    productId: string;
    sku: string;
    description: string;
    quantity: number;
    unitPrice: number;
    lineTotal: number;
};
export type OrderDto = {
    id: string;
    number: string;
    status: OrderStatusValue;
    totalAmount: number;
    notes: string | null;
    customerId: string;
    customerName: string;
    customerEmail: string | null;
    createdAtUtc: string;
    decidedByName: string | null;
    decidedAtUtc: string | null;
    rejectionReason: string | null;
    version: string;
    eTag: string;
    items: OrderItem[];
};
export type PagedResult<T> = {
    items: T[];
    page: number;
    pageSize: number;
    totalCount: number | null;
    nextCursor: string | null;
};
export type OrderListParams = {
    page: number;
    pageSize: number;
    sort: string;
    order: "asc" | "desc";
    search: string;
    status: OrderStatusValue | null;
};
export type OrderLine = { productId: string; quantity: number };
export type PlaceOrderRequest = { items: OrderLine[]; notes?: string | null };
export type UpdateOrderRequest = { items: OrderLine[]; notes?: string | null };

export function listOrders(params: OrderListParams, signal?: AbortSignal) {
    const query = new URLSearchParams({
        page: String(params.page),
        pageSize: String(params.pageSize),
        sort: params.sort,
        direction: params.order,
    });
    if (params.search) query.set("search", params.search);
    if (params.status) query.set("status", String(params.status));
    return requestJson<PagedResult<OrderDto>>(`/api/v1/orders?${query.toString()}`, { signal });
}

const labels: Record<OrderStatusValue, string> = {
    1: "Pending",
    2: "Approved",
    3: "Rejected",
    4: "Cancelled",
};
export function statusLabel(status: OrderStatusValue) {
    return labels[status] ?? "Unknown";
}
export function statusTone(status: OrderStatusValue) {
    if (status === OrderStatus.Approved) return "mint";
    if (status === OrderStatus.Pending) return "peach";
    if (status === OrderStatus.Rejected) return "coral";
    return "";
}

export function getOrder(id: string, signal?: AbortSignal) {
    return requestJson<OrderDto>(`/api/v1/orders/${id}`, { signal });
}

/**
 * The idempotency key must stay the same when the same checkout is retried (double click, network retry),
 * so the caller owns it and only rotates it when the cart changes or the order succeeds.
 */
export function placeOrder(request: PlaceOrderRequest, idempotencyKey: string) {
    return requestJson<OrderDto>("/api/v1/orders", {
        method: "POST",
        headers: { "Idempotency-Key": idempotencyKey },
        body: JSON.stringify(request),
    });
}
export function updateOrder(id: string, request: UpdateOrderRequest, eTag: string) {
    return requestJson<OrderDto>(`/api/v1/orders/${id}`, {
        method: "PUT",
        headers: { "If-Match": eTag },
        body: JSON.stringify(request),
    });
}
export function approveOrder(id: string, eTag: string) {
    return requestJson<OrderDto>(`/api/v1/orders/${id}/approve`, {
        method: "POST",
        headers: { "If-Match": eTag },
    });
}
export function rejectOrder(id: string, reason: string, eTag: string) {
    return requestJson<OrderDto>(`/api/v1/orders/${id}/reject`, {
        method: "POST",
        headers: { "If-Match": eTag },
        body: JSON.stringify({ reason }),
    });
}
export function cancelOrder(id: string, eTag: string) {
    return requestJson<OrderDto>(`/api/v1/orders/${id}/cancel`, {
        method: "POST",
        headers: { "If-Match": eTag },
    });
}
export function deleteOrder(id: string, eTag: string) {
    return requestJson<void>(`/api/v1/orders/${id}`, {
        method: "DELETE",
        headers: { "If-Match": eTag },
    });
}
