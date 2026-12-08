import { Plus, RefreshCw, Search } from "lucide-react";
import { useCallback, useEffect, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { Pager } from "@/shared/components/Pager";
import {
    OrderStatus,
    statusLabel,
    statusTone,
    type OrderListParams,
    type OrderStatusValue,
} from "@/api/orders";
import { useAuth } from "@/features/auth/auth";
import { isAdmin, isCustomer } from "@/features/auth/roles";
import { dateTime, money, problemMessage } from "@/shared/format";
import { useOrders } from "./useOrders";

const statusFilters: { label: string; value: OrderStatusValue | null }[] = [
    { label: "All", value: null },
    { label: "Pending", value: OrderStatus.Pending },
    { label: "Approved", value: OrderStatus.Approved },
    { label: "Rejected", value: OrderStatus.Rejected },
    { label: "Cancelled", value: OrderStatus.Cancelled },
];

function parseParams(searchParams: URLSearchParams): OrderListParams {
    const order = searchParams.get("order");
    const status = Number(searchParams.get("status"));
    return {
        page: Math.max(1, Number(searchParams.get("page") ?? 1)),
        pageSize: Math.max(1, Number(searchParams.get("pageSize") ?? 20)),
        sort: searchParams.get("sort") ?? "createdAt",
        order: order === "asc" ? "asc" : "desc",
        search: searchParams.get("search") ?? "",
        status: status >= 1 && status <= 4 ? (status as OrderStatusValue) : null,
    };
}

export function OrdersPage() {
    const { user } = useAuth();
    const admin = isAdmin(user);
    const navigate = useNavigate();
    const [searchParams, setSearchParams] = useSearchParams();
    const params = parseParams(searchParams);
    const [search, setSearch] = useState(params.search);
    const query = useOrders(params);
    useEffect(() => {
        const timer = window.setTimeout(() => {
            if (search !== params.search)
                setSearchParams(
                    (current) => {
                        current.set("search", search);
                        current.set("page", "1");
                        return current;
                    },
                    { replace: true },
                );
        }, 300);
        return () => window.clearTimeout(timer);
    }, [search, params.search, setSearchParams]);
    const total = query.data?.totalCount ?? 0;
    const goToPage = useCallback(
        (page: number) =>
            setSearchParams((current) => {
                current.set("page", String(page));
                return current;
            }),
        [setSearchParams],
    );
    const update = (key: string, value: string) =>
        setSearchParams((current) => {
            if (value) current.set(key, value);
            else current.delete(key);
            if (key !== "page") current.set("page", "1");
            return current;
        });
    const sortBy = (column: string) => {
        const nextOrder = params.sort === column && params.order === "desc" ? "asc" : "desc";
        setSearchParams((current) => {
            current.set("sort", column);
            current.set("order", nextOrder);
            return current;
        });
    };
    const sortMark = (column: string) =>
        params.sort === column ? (params.order === "asc" ? " ↑" : " ↓") : "";

    return (
        <section>
            <div className="crumbs">
                Workspace / <span>{admin ? "All orders" : "My orders"}</span>
            </div>
            <div className="page-head">
                <div>
                    <h1>{admin ? "Orders" : "My orders"}</h1>
                    <p className="page-sub">
                        {admin
                            ? "Review every customer's orders and approve or reject pending ones."
                            : "Track your orders. Pending orders can still be edited or cancelled."}
                    </p>
                </div>
                {isCustomer(user) && (
                    <Link className="btn btn-primary btn-sm" to="/shop">
                        <Plus size={16} /> New order
                    </Link>
                )}
            </div>
            <div className="filter-tabs" role="tablist" aria-label="Filter by status">
                {statusFilters.map((filter) => (
                    <button
                        key={filter.label}
                        role="tab"
                        aria-selected={params.status === filter.value}
                        className={params.status === filter.value ? "is-active" : ""}
                        onClick={() => update("status", filter.value ? String(filter.value) : "")}
                    >
                        {filter.label}
                    </button>
                ))}
            </div>
            <div className="toolbar">
                <label className="search-control">
                    <Search size={16} />
                    <input
                        className="text-input"
                        value={search}
                        onChange={(event) => setSearch(event.target.value)}
                        placeholder={
                            admin
                                ? "Search number, customer, SKU..."
                                : "Search number or product..."
                        }
                        aria-label="Search orders"
                    />
                </label>
                <select
                    className="text-input compact-select"
                    value={params.pageSize}
                    onChange={(event) => update("pageSize", event.target.value)}
                    aria-label="Page size"
                >
                    <option value="10">10 / page</option>
                    <option value="20">20 / page</option>
                    <option value="50">50 / page</option>
                </select>
                <button
                    className="btn btn-secondary btn-sm"
                    onClick={() => void query.refetch()}
                    disabled={query.isFetching}
                >
                    <RefreshCw size={15} className={query.isFetching ? "spin" : ""} /> Refresh
                </button>
            </div>
            {query.isPending ? (
                <div className="card on-canvas table-state">Loading orders…</div>
            ) : query.isError ? (
                <div className="card on-canvas table-state">
                    <strong>Orders could not be loaded.</strong>
                    <p className="card-note">{problemMessage(query.error)}</p>
                    <button
                        className="btn btn-secondary btn-sm"
                        onClick={() => void query.refetch()}
                    >
                        Try again
                    </button>
                </div>
            ) : total === 0 ? (
                <div className="card on-canvas table-state">
                    <strong>No orders found.</strong>
                    <p className="card-note">
                        {isCustomer(user) && !params.search && !params.status ? (
                            <>
                                You have not placed an order yet.{" "}
                                <Link to="/shop">Go to the shop</Link>.
                            </>
                        ) : (
                            "Try a different search or status filter."
                        )}
                    </p>
                </div>
            ) : (
                <>
                    <div className="table-wrap">
                        <table className="data">
                            <thead>
                                <tr>
                                    <th>
                                        <button
                                            className="th-sort"
                                            onClick={() => sortBy("number")}
                                        >
                                            Order{sortMark("number")}
                                        </button>
                                    </th>
                                    {admin && (
                                        <th>
                                            <button
                                                className="th-sort"
                                                onClick={() => sortBy("customer")}
                                            >
                                                Customer{sortMark("customer")}
                                            </button>
                                        </th>
                                    )}
                                    <th>
                                        <button
                                            className="th-sort"
                                            onClick={() => sortBy("status")}
                                        >
                                            Status{sortMark("status")}
                                        </button>
                                    </th>
                                    <th>
                                        <button className="th-sort" onClick={() => sortBy("total")}>
                                            Total{sortMark("total")}
                                        </button>
                                    </th>
                                    <th>Items</th>
                                    <th>
                                        <button
                                            className="th-sort"
                                            onClick={() => sortBy("createdAt")}
                                        >
                                            Placed{sortMark("createdAt")}
                                        </button>
                                    </th>
                                </tr>
                            </thead>
                            <tbody>
                                {query.data.items.map((order) => (
                                    <tr
                                        key={order.id}
                                        className="clickable-row"
                                        tabIndex={0}
                                        onClick={() => navigate(`/orders/${order.id}`)}
                                        onKeyDown={(event) => {
                                            if (event.key === "Enter")
                                                navigate(`/orders/${order.id}`);
                                        }}
                                    >
                                        <td>
                                            <span className="cell-strong">{order.number}</span>
                                            <span className="cell-sub">
                                                {order.items
                                                    .map((item) => item.description)
                                                    .join(", ")}
                                            </span>
                                        </td>
                                        {admin && (
                                            <td>
                                                <span className="cell-strong">
                                                    {order.customerName}
                                                </span>
                                                <span className="cell-sub">
                                                    {order.customerEmail}
                                                </span>
                                            </td>
                                        )}
                                        <td>
                                            <span className={`badge ${statusTone(order.status)}`}>
                                                {statusLabel(order.status)}
                                            </span>
                                        </td>
                                        <td>
                                            <span className="cell-strong">
                                                {money(order.totalAmount)}
                                            </span>
                                        </td>
                                        <td>
                                            {order.items.reduce(
                                                (sum, item) => sum + item.quantity,
                                                0,
                                            )}
                                        </td>
                                        <td>{dateTime(order.createdAtUtc)}</td>
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                    <Pager
                        page={params.page}
                        pageSize={params.pageSize}
                        total={total}
                        itemLabel="order"
                        onPageChange={goToPage}
                    />
                </>
            )}
        </section>
    );
}
