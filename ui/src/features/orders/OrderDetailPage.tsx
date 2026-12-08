import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Check, Pencil, Trash2, X } from "lucide-react";
import { useState } from "react";
import { Link, useLocation, useNavigate, useParams } from "react-router-dom";
import {
    approveOrder,
    cancelOrder,
    deleteOrder,
    getOrder,
    OrderStatus,
    rejectOrder,
    statusLabel,
    statusTone,
    type OrderDto,
} from "@/api/orders";
import { queryKeys } from "@/api/queryKeys";
import { useAuth } from "@/features/auth/auth";
import { isAdmin } from "@/features/auth/roles";
import { Modal } from "@/shared/components/Modal";
import { dateTime, isConflict, money, problemMessage } from "@/shared/format";

type Action = "approve" | "reject" | "cancel" | "delete";

export function OrderDetailPage() {
    const { id = "" } = useParams();
    const navigate = useNavigate();
    const location = useLocation();
    const client = useQueryClient();
    const { user } = useAuth();
    const admin = isAdmin(user);
    const [rejecting, setRejecting] = useState(false);
    const [reason, setReason] = useState("");
    const query = useQuery({
        queryKey: queryKeys.orders.detail(id),
        queryFn: ({ signal }) => getOrder(id, signal),
    });

    const action = useMutation<OrderDto | void, Error, Action>({
        mutationFn: (kind) => {
            const eTag = query.data?.eTag ?? "";
            if (kind === "approve") return approveOrder(id, eTag);
            if (kind === "reject") return rejectOrder(id, reason.trim(), eTag);
            if (kind === "cancel") return cancelOrder(id, eTag);
            return deleteOrder(id, eTag);
        },
        onSuccess: (result, kind) => {
            void client.invalidateQueries({ queryKey: queryKeys.orders.all });
            void client.invalidateQueries({ queryKey: queryKeys.products.all });
            void client.invalidateQueries({ queryKey: queryKeys.dashboard });
            if (kind === "delete") {
                client.removeQueries({ queryKey: queryKeys.orders.detail(id) });
                navigate("/orders");
                return;
            }
            if (result) client.setQueryData(queryKeys.orders.detail(id), result);
            setRejecting(false);
            setReason("");
        },
        onError: (error) => {
            // Someone else changed the order: show their version so the user decides with current data.
            if (isConflict(error)) void query.refetch();
        },
    });

    if (query.isPending) return <div className="card on-canvas table-state">Loading order…</div>;
    if (query.isError)
        return (
            <div className="card on-canvas table-state">
                <strong>Order could not be loaded.</strong>
                <p className="card-note">{problemMessage(query.error)}</p>
                <Link to="/orders">Back to orders</Link>
            </div>
        );

    const order = query.data;
    const owner = order.customerId === user?.userId;
    const pending = order.status === OrderStatus.Pending;
    const canEdit = owner && pending;
    const canCancel = owner && pending;
    const canDecide = admin && pending;
    const canDelete = (owner || admin) && order.status !== OrderStatus.Approved;
    const busy = action.isPending;
    const confirmThen = (message: string, kind: Action) => {
        if (window.confirm(message)) action.mutate(kind);
    };

    return (
        <section>
            <div className="crumbs">
                <Link to="/orders">{admin ? "Orders" : "My orders"}</Link> /{" "}
                <span>{order.number}</span>
            </div>
            <div className="page-head">
                <div>
                    <h1>
                        {order.number}{" "}
                        <span className={`badge ${statusTone(order.status)}`}>
                            {statusLabel(order.status)}
                        </span>
                    </h1>
                    <p className="page-sub">
                        Placed {dateTime(order.createdAtUtc)}
                        {admin && ` by ${order.customerName}`}
                    </p>
                </div>
                <div className="form-actions">
                    {canDecide && (
                        <>
                            <button
                                className="btn btn-primary btn-sm"
                                disabled={busy}
                                onClick={() => confirmThen(`Approve ${order.number}?`, "approve")}
                            >
                                <Check size={15} /> Approve
                            </button>
                            <button
                                className="btn btn-secondary btn-sm"
                                disabled={busy}
                                onClick={() => setRejecting(true)}
                            >
                                <X size={15} /> Reject
                            </button>
                        </>
                    )}
                    {canEdit && (
                        <Link className="btn btn-primary btn-sm" to={`/orders/${order.id}/edit`}>
                            <Pencil size={15} /> Edit
                        </Link>
                    )}
                    {canCancel && (
                        <button
                            className="btn btn-secondary btn-sm"
                            disabled={busy}
                            onClick={() =>
                                confirmThen(
                                    "Cancel this order? Its items go back into stock.",
                                    "cancel",
                                )
                            }
                        >
                            Cancel order
                        </button>
                    )}
                    {canDelete && (
                        <button
                            className="btn btn-secondary btn-sm"
                            disabled={busy}
                            onClick={() =>
                                confirmThen(
                                    pending
                                        ? "Delete this pending order? It is cancelled and its stock released."
                                        : "Delete this order from the list?",
                                    "delete",
                                )
                            }
                        >
                            <Trash2 size={15} /> Delete
                        </button>
                    )}
                </div>
            </div>

            {(location.state as { placed?: boolean } | null)?.placed && pending && (
                <div className="card on-canvas form-alert success-alert">
                    <strong>Order placed.</strong> Your stock is reserved while an admin reviews it.
                </div>
            )}
            {action.isError && (
                <div className="card on-canvas form-alert" role="alert">
                    <strong>
                        {isConflict(action.error) ? "The order changed. " : "Action failed. "}
                    </strong>
                    {problemMessage(action.error)}
                    {isConflict(action.error) && " The latest version is shown below."}
                </div>
            )}

            <div className="detail-grid">
                <div className="card on-canvas">
                    <table className="data">
                        <thead>
                            <tr>
                                <th>Product</th>
                                <th>Qty</th>
                                <th>Unit price</th>
                                <th>Line total</th>
                            </tr>
                        </thead>
                        <tbody>
                            {order.items.map((item) => (
                                <tr key={item.productId}>
                                    <td>
                                        <span className="cell-strong">{item.description}</span>
                                        <span className="cell-sub">{item.sku}</span>
                                    </td>
                                    <td>{item.quantity}</td>
                                    <td>{money(item.unitPrice)}</td>
                                    <td>{money(item.lineTotal)}</td>
                                </tr>
                            ))}
                        </tbody>
                        <tfoot>
                            <tr>
                                <td colSpan={3}>
                                    <strong>Total</strong>
                                </td>
                                <td>
                                    <strong>{money(order.totalAmount)}</strong>
                                </td>
                            </tr>
                        </tfoot>
                    </table>
                </div>
                <div className="card on-canvas">
                    <div className="meta-grid">
                        <div>
                            <div className="k">Customer</div>
                            <div className="v">{order.customerName}</div>
                        </div>
                        <div>
                            <div className="k">Email</div>
                            <div className="v">{order.customerEmail ?? "—"}</div>
                        </div>
                        <div>
                            <div className="k">
                                {order.status === OrderStatus.Cancelled ? "Cancelled" : "Decided"}
                            </div>
                            <div className="v">{dateTime(order.decidedAtUtc)}</div>
                        </div>
                        <div>
                            <div className="k">Decided by</div>
                            <div className="v">{order.decidedByName ?? "—"}</div>
                        </div>
                        {order.rejectionReason && (
                            <div className="span-2">
                                <div className="k">Rejection reason</div>
                                <div className="v">{order.rejectionReason}</div>
                            </div>
                        )}
                        {order.notes && (
                            <div className="span-2">
                                <div className="k">Notes</div>
                                <div className="v">{order.notes}</div>
                            </div>
                        )}
                    </div>
                </div>
            </div>

            {rejecting && (
                <Modal title={`Reject ${order.number}`} onClose={() => setRejecting(false)}>
                    <form
                        className="order-form"
                        onSubmit={(event) => {
                            event.preventDefault();
                            if (reason.trim()) action.mutate("reject");
                        }}
                    >
                        <label className="form-field">
                            Reason (shown to the customer)
                            <textarea
                                className="text-input"
                                rows={3}
                                maxLength={500}
                                required
                                autoFocus
                                value={reason}
                                onChange={(event) => setReason(event.target.value)}
                            />
                        </label>
                        <div className="form-actions">
                            <button
                                type="button"
                                className="btn btn-secondary"
                                onClick={() => setRejecting(false)}
                            >
                                Back
                            </button>
                            <button className="btn btn-primary" disabled={busy || !reason.trim()}>
                                {busy ? "Rejecting…" : "Reject order"}
                            </button>
                        </div>
                    </form>
                </Modal>
            )}
        </section>
    );
}
