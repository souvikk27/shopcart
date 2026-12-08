import { requestJson } from "./client";
import type { OrderStatusValue, PagedResult } from "./orders";

export type Role = "Admin" | "Customer";
export type UserDto = {
    id: string;
    userName: string;
    email: string | null;
    roles: Role[];
    isActive: boolean;
    createdAtUtc: string;
    orderCount: number;
    pendingOrderCount: number;
    totalSpent: number;
    lastOrderAtUtc: string | null;
};
export type CreateUserRequest = { userName: string; email: string; password: string; role: Role };
export type UpdateUserRequest = { email: string; role: Role; isActive: boolean };

export type UserStatusFilter = "Active" | "Inactive";
export type OrderActivityFilter = "HasOrders" | "HasPending" | "NoOrders";
export type UserListParams = {
    page: number;
    pageSize: number;
    search: string;
    role: Role | null;
    status: UserStatusFilter | null;
    activity: OrderActivityFilter | null;
    sort: string;
    order: "asc" | "desc";
};

export function listUsers(params: UserListParams, signal?: AbortSignal) {
    const query = new URLSearchParams({
        page: String(params.page),
        pageSize: String(params.pageSize),
        sort: params.sort,
        direction: params.order,
    });
    if (params.search) query.set("search", params.search);
    if (params.role) query.set("role", params.role);
    if (params.status) query.set("status", params.status);
    if (params.activity) query.set("activity", params.activity);
    return requestJson<PagedResult<UserDto>>(`/api/v1/users?${query.toString()}`, { signal });
}
export function createUser(request: CreateUserRequest) {
    return requestJson<UserDto>("/api/v1/users", { method: "POST", body: JSON.stringify(request) });
}
export function updateUser(id: string, request: UpdateUserRequest) {
    return requestJson<UserDto>(`/api/v1/users/${id}`, {
        method: "PUT",
        body: JSON.stringify(request),
    });
}
export function deleteUser(id: string) {
    return requestJson<void>(`/api/v1/users/${id}`, { method: "DELETE" });
}

export type DashboardDto = {
    orders: { status: OrderStatusValue; count: number; amount: number }[];
    approvedRevenue: number;
    activeProducts: number;
    customers: number;
    topProducts: {
        productId: string;
        sku: string;
        name: string;
        unitsSold: number;
        revenue: number;
    }[];
    topCustomers: {
        customerId: string;
        userName: string;
        approvedOrders: number;
        totalSpent: number;
    }[];
    lowStock: { productId: string; sku: string; name: string; stockQuantity: number }[];
};
export function getDashboard(signal?: AbortSignal) {
    return requestJson<DashboardDto>("/api/v1/dashboard", { signal });
}
