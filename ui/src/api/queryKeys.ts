export const queryKeys = {
    orders: {
        all: ["orders"] as const,
        list: (params: Record<string, string | number | null | undefined>) =>
            ["orders", "list", params] as const,
        detail: (id: string) => ["orders", "detail", id] as const,
    },
    products: {
        all: ["products"] as const,
        list: (params: Record<string, string | number | boolean | null | undefined>) =>
            ["products", "list", params] as const,
    },
    users: {
        all: ["users"] as const,
        list: (params: Record<string, string | number | null>) =>
            ["users", "list", params] as const,
    },
    dashboard: ["dashboard"] as const,
    health: ["health", "ready"] as const,
};
