import {
    HubConnectionBuilder,
    HubConnectionState,
    LogLevel,
    type HubConnection,
} from "@microsoft/signalr";
import { useQueryClient } from "@tanstack/react-query";
import { createContext, useContext, useEffect, useState } from "react";
import { authMemory, baseUrl, refreshAccessToken } from "@/api/client";
import type { OrderDto } from "@/api/orders";
import { queryKeys } from "@/api/queryKeys";
type ConnectionStatus = "connected" | "connecting" | "disconnected";
const HubContext = createContext<ConnectionStatus>("disconnected");
export function OrdersHubProvider({ children }: { children: React.ReactNode }) {
    const client = useQueryClient();
    const [status, setStatus] = useState<ConnectionStatus>("disconnected");
    useEffect(() => {
        if (!authMemory.getAccessToken()) return;
        let connection: HubConnection | undefined;
        let disposed = false;
        const start = async () => {
            setStatus("connecting");
            connection = new HubConnectionBuilder()
                .withUrl(`${baseUrl}/hubs/orders`, {
                    accessTokenFactory: async () =>
                        authMemory.getAccessToken() ??
                        (await refreshAccessToken())?.accessToken ??
                        "",
                })
                .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
                .configureLogging(LogLevel.Warning)
                .build();
            // Order events change stock and dashboard figures too, so refresh those views as well.
            const refreshDerived = () => {
                void client.invalidateQueries({ queryKey: queryKeys.orders.all });
                void client.invalidateQueries({ queryKey: queryKeys.products.all });
                void client.invalidateQueries({ queryKey: queryKeys.dashboard });
            };
            const update = (order: OrderDto) => {
                client.setQueryData(queryKeys.orders.detail(order.id), order);
                refreshDerived();
            };
            const remove = (id: string) => {
                client.removeQueries({ queryKey: queryKeys.orders.detail(id) });
                refreshDerived();
            };
            connection.on("OrderChanged", update);
            connection.on("ReceiveOrderCreated", update);
            connection.on("ReceiveOrderUpdated", update);
            connection.on("OrderDeleted", remove);
            connection.on("ReceiveOrderDeleted", remove);
            connection.onreconnecting(() => setStatus("connecting"));
            connection.onreconnected(() => setStatus("connected"));
            connection.onclose(async (error) => {
                setStatus("disconnected");
                if (!disposed && error) {
                    await refreshAccessToken();
                    if (!disposed) void start();
                }
            });
            try {
                // The server routes events itself: customers get their own orders, admins get all of them.
                // Clients never pick groups, so a customer cannot subscribe to someone else's orders.
                await connection.start();
                if (!disposed)
                    setStatus(
                        connection.state === HubConnectionState.Connected
                            ? "connected"
                            : "disconnected",
                    );
            } catch {
                if (!disposed) setStatus("disconnected");
            }
        };
        void start();
        return () => {
            disposed = true;
            if (
                connection &&
                (connection.state === HubConnectionState.Connected ||
                    connection.state === HubConnectionState.Reconnecting)
            ) {
                // TRADE-OFF: leave negotiation alone during Strict Mode's probe unmount.
                // This prevents a false "stopped during negotiation" error while preserving cleanup for active sockets.
                void connection.stop();
            }
        };
    }, [client]);
    return <HubContext.Provider value={status}>{children}</HubContext.Provider>;
}
export function useOrdersHub() {
    return useContext(HubContext);
}
