export function OrdersPlaceholder() {
    return (
        <section>
            <div className="crumbs">
                Workspace / <span>Orders</span>
            </div>
            <div className="page-head">
                <div>
                    <h1>Orders</h1>
                    <p className="page-sub">Manage orders, fulfillment, and live updates.</p>
                </div>
                <button className="btn btn-primary btn-sm">+ New order</button>
            </div>
            <div className="stat-grid">
                <div className="stat-card">
                    <div className="stat-label">Open orders</div>
                    <div className="stat-value">—</div>
                    <div className="stat-meta">Waiting for API</div>
                </div>
                <div className="stat-card alt-mint">
                    <div className="stat-label">Fulfilled today</div>
                    <div className="stat-value">—</div>
                    <div className="stat-meta">Live data loads in Stage 3</div>
                </div>
                <div className="stat-card alt-peach">
                    <div className="stat-label">Revenue</div>
                    <div className="stat-value">—</div>
                    <div className="stat-meta">Backend-connected</div>
                </div>
                <div className="stat-card alt-yellow">
                    <div className="stat-label">Connection</div>
                    <div className="stat-value">Ready</div>
                    <div className="stat-meta">SignalR arrives in Stage 5</div>
                </div>
            </div>
            <div className="card on-canvas">
                <div className="card-title">Order workspace</div>
                <div className="card-note">
                    The generated API client and authenticated order queries are added in the next
                    stages.
                </div>
            </div>
        </section>
    );
}
