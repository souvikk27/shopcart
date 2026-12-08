import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { listOrders, type OrderListParams } from "@/api/orders";
import { queryKeys } from "@/api/queryKeys";

export function useOrders(params: OrderListParams) {
    return useQuery({
        queryKey: queryKeys.orders.list(params),
        queryFn: ({ signal }) => listOrders(params, signal),
        placeholderData: keepPreviousData,
    });
}
