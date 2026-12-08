import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router-dom";
import { OrderStatus } from "@/api/orders";
import { queryKeys } from "@/api/queryKeys";
import { getDashboard } from "@/api/users";
import { money, problemMessage } from "@/shared/format";

export function DashboardPage() {
    const query = useQuery({
        queryKey: queryKeys.dashboard,
        queryFn: ({ signal }) => getDashboard(signal),
    });
    if (query.isPending)
        return <div className="card on-canvas table-state">Loading dashboard…</div>;
    if (query.isError)
        return <div className="card on-canvas table-state">{problemMessage(query.error)}</div>;
    const data = query.data;
    const count = (status: number) => data.orders.find((row) => row.status === status)?.count ?? 0;
    return (
        <section>
            <div className="crumbs">
                Admin / <span>Dashboard</span>
            </div>
            <div className="page-head">
                <div>
                    <h1>Dashboard</h1>
                    <p className="page-sub">
                        Orders awaiting a decision, revenue and stock at a glance.
                    </p>
                </div>
                <Link
                    className="btn btn-primary btn-sm"
                    to={`/orders?status=${OrderStatus.Pending}`}
                >
                    Review pending orders
                </Link>
            </div>
            <div className="stat-grid">
                <Link
                    className="stat-card alt-peach stat-link"
                    to={`/orders?status=${OrderStatus.Pending}`}
                >
                    <div className="stat-label">Pending approval</div>
                    <div className="stat-value">{count(OrderStatus.Pending)}</div>
                    <div className="stat-meta">Stock is reserved for these</div>
                </Link>
                <div className="stat-card alt-mint">
                    <div className="stat-label">Approved revenue</div>
                    <div className="stat-value">{money(data.approvedRevenue)}</div>
                    <div className="stat-meta">{count(OrderStatus.Approved)} approved orders</div>
                </div>
                <div className="stat-card">
                    <div className="stat-label">Customers</div>
                    <div className="stat-value">{data.customers}</div>
                    <div className="stat-meta">
                        {count(OrderStatus.Rejected)} rejected · {count(OrderStatus.Cancelled)}{" "}
                        cancelled orders
                    </div>
                </div>
                <div className="stat-card alt-yellow">
                    <div className="stat-label">Products for sale</div>
                    <div className="stat-value">{data.activeProducts}</div>
                    <div className="stat-meta">{data.lowStock.length} low on stock</div>
                </div>
            </div>
            <div className="dashboard-grid">
                <div className="card on-canvas">
                    <div className="card-title">Top products</div>
                    <RankTable
                        empty="No approved orders yet."
                        headers={["Product", "Units", "Revenue"]}
                        rows={data.topProducts.map((row) => [
                            <>
                                <span className="cell-strong">{row.name}</span>
                                <span className="cell-sub">{row.sku}</span>
                            </>,
                            row.unitsSold,
                            money(row.revenue),
                        ])}
                    />
                </div>
                <div className="card on-canvas">
                    <div className="card-title">Top customers</div>
                    <RankTable
                        empty="No approved orders yet."
                        headers={["Customer", "Orders", "Spent"]}
                        rows={data.topCustomers.map((row) => [
                            <span className="cell-strong">{row.userName}</span>,
                            row.approvedOrders,
                            money(row.totalSpent),
                        ])}
                    />
                </div>
                <div className="card on-canvas">
                    <div className="card-title">Low stock</div>
                    <RankTable
                        empty="Every active product has more than 5 units."
                        headers={["Product", "Available"]}
                        rows={data.lowStock.map((row) => [
                            <>
                                <span className="cell-strong">{row.name}</span>
                                <span className="cell-sub">{row.sku}</span>
                            </>,
                            <span className={row.stockQuantity === 0 ? "text-danger" : "text-warn"}>
                                {row.stockQuantity === 0 ? "Sold out" : row.stockQuantity}
                            </span>,
                        ])}
                    />
                    <Link className="card-note" to="/products">
                        Manage products →
                    </Link>
                </div>
            </div>
        </section>
    );
}

function RankTable({
    headers,
    rows,
    empty,
}: {
    headers: string[];
    rows: React.ReactNode[][];
    empty: string;
}) {
    if (rows.length === 0) return <p className="card-note">{empty}</p>;
    return (
        <table className="data compact">
            <thead>
                <tr>
                    {headers.map((header) => (
                        <th key={header}>{header}</th>
                    ))}
                </tr>
            </thead>
            <tbody>
                {rows.map((cells, index) => (
                    <tr key={index}>
                        {cells.map((cell, cellIndex) => (
                            <td key={cellIndex}>{cell}</td>
                        ))}
                    </tr>
                ))}
            </tbody>
        </table>
    );
}
