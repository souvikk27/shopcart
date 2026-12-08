import { zodResolver } from "@hookform/resolvers/zod";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useFieldArray, useForm, useWatch } from "react-hook-form";
import { Link, useNavigate, useParams } from "react-router-dom";
import type { z } from "zod";
import { getOrder, OrderStatus, updateOrder, type OrderDto } from "@/api/orders";
import { listProducts } from "@/api/products";
import { queryKeys } from "@/api/queryKeys";
import { useAuth } from "@/features/auth/auth";
import { orderLinesSchema } from "./schemas";
import { errorCode, isConflict, money, problemMessage } from "@/shared/format";

type FormValues = z.infer<typeof orderLinesSchema>;

const toFormValues = (order?: OrderDto): FormValues => ({
    items:
        order?.items.map((item) => ({ productId: item.productId, quantity: item.quantity })) ?? [],
    notes: order?.notes ?? "",
});

/** Edits the lines of the signed-in customer's own pending order. New orders are placed from the shop. */
export function OrderFormPage() {
    const { id = "" } = useParams();
    const navigate = useNavigate();
    const client = useQueryClient();
    const { user } = useAuth();
    const order = useQuery({
        queryKey: queryKeys.orders.detail(id),
        queryFn: ({ signal }) => getOrder(id, signal),
    });
    const catalogueParams = { page: 1, pageSize: 100, search: "" };
    const products = useQuery({
        queryKey: queryKeys.products.list(catalogueParams),
        queryFn: ({ signal }) => listProducts(catalogueParams, signal),
    });
    const form = useForm<FormValues>({
        resolver: zodResolver(orderLinesSchema),
        values: toFormValues(order.data),
        resetOptions: { keepDirtyValues: true },
    });
    const fields = useFieldArray({ control: form.control, name: "items" });
    const lines = useWatch({ control: form.control, name: "items" }) ?? [];

    const save = useMutation<OrderDto, Error, FormValues>({
        mutationFn: (values) =>
            updateOrder(
                id,
                { items: values.items, notes: values.notes?.trim() || null },
                order.data?.eTag ?? "",
            ),
        onSuccess: (saved) => {
            client.setQueryData(queryKeys.orders.detail(saved.id), saved);
            void client.invalidateQueries({ queryKey: queryKeys.orders.all });
            void client.invalidateQueries({ queryKey: queryKeys.products.all });
            navigate(`/orders/${saved.id}`);
        },
        onError: (error) => {
            // A stock failure means the catalogue moved on; refresh availability.
            if (isConflict(error) && errorCode(error) !== "concurrency_conflict")
                void client.invalidateQueries({ queryKey: queryKeys.products.all });
        },
    });

    if (order.isPending || products.isPending)
        return <div className="card on-canvas table-state">Loading order…</div>;
    if (order.isError || products.isError)
        return (
            <div className="card on-canvas table-state">
                <strong>Order could not be loaded.</strong>
                <p className="card-note">{problemMessage(order.error ?? products.error)}</p>
                <Link to="/orders">Back to orders</Link>
            </div>
        );
    if (order.data.customerId !== user?.userId || order.data.status !== OrderStatus.Pending)
        return (
            <div className="card on-canvas table-state">
                <strong>This order can no longer be edited.</strong>
                <p className="card-note">Only the customer's own pending orders can be changed.</p>
                <Link to={`/orders/${id}`}>Back to the order</Link>
            </div>
        );

    const catalogue = products.data.items;
    const held = new Map(order.data.items.map((item) => [item.productId, item]));
    // Units this order already holds come back to the customer if they keep the line, so they count as available.
    const availableFor = (productId: string) =>
        (catalogue.find((product) => product.id === productId)?.stockQuantity ?? 0) +
        (held.get(productId)?.quantity ?? 0);
    const priceFor = (productId: string) =>
        held.get(productId)?.unitPrice ??
        catalogue.find((product) => product.id === productId)?.price ??
        0;
    const total = lines.reduce(
        (sum, line) =>
            sum + priceFor(line.productId) * (Number.isFinite(line.quantity) ? line.quantity : 0),
        0,
    );
    const options = [
        ...catalogue.map((product) => ({
            id: product.id,
            label: `${product.name} (${product.sku})`,
        })),
        // Lines for products that were since deactivated stay editable (quantity down or remove).
        ...order.data.items
            .filter((item) => !catalogue.some((product) => product.id === item.productId))
            .map((item) => ({
                id: item.productId,
                label: `${item.description} (${item.sku}, no longer sold)`,
            })),
    ];
    const itemsError = form.formState.errors.items;

    return (
        <section>
            <div className="crumbs">
                <Link to="/orders">My orders</Link> /{" "}
                <Link to={`/orders/${id}`}>{order.data.number}</Link> / <span>Edit</span>
            </div>
            <div className="page-head">
                <div>
                    <h1>Edit {order.data.number}</h1>
                    <p className="page-sub">
                        Stock is re-checked when you save. Prices of existing lines stay as when you
                        ordered.
                    </p>
                </div>
            </div>
            {save.isError && (
                <div className="card on-canvas form-alert" role="alert">
                    {errorCode(save.error) === "concurrency_conflict" ? (
                        <>
                            <strong>
                                This order was changed elsewhere (or decided by an admin).
                            </strong>
                            <p>Your edits were not saved.</p>
                            <button
                                className="btn btn-secondary btn-sm"
                                onClick={() => {
                                    save.reset();
                                    void order.refetch();
                                }}
                            >
                                Load latest
                            </button>
                        </>
                    ) : (
                        problemMessage(save.error)
                    )}
                </div>
            )}
            <form
                className="card on-canvas order-form"
                onSubmit={form.handleSubmit((values) => save.mutate(values))}
            >
                <div className="form-items">
                    <div className="form-items-head">
                        <strong>Items</strong>
                        <button
                            type="button"
                            className="btn btn-secondary btn-sm"
                            onClick={() => fields.append({ productId: "", quantity: 1 })}
                        >
                            Add item
                        </button>
                    </div>
                    {fields.fields.map((field, index) => {
                        const productId = lines[index]?.productId ?? "";
                        const available = productId ? availableFor(productId) : 0;
                        return (
                            <div className="line-grid" key={field.id}>
                                <select
                                    className="text-input"
                                    aria-label={`Product for line ${index + 1}`}
                                    {...form.register(`items.${index}.productId`)}
                                >
                                    <option value="">Choose a product…</option>
                                    {options.map((option) => (
                                        <option key={option.id} value={option.id}>
                                            {option.label}
                                        </option>
                                    ))}
                                </select>
                                <input
                                    className="text-input"
                                    type="number"
                                    min="1"
                                    max={available || undefined}
                                    aria-label={`Quantity for line ${index + 1}`}
                                    {...form.register(`items.${index}.quantity`, {
                                        valueAsNumber: true,
                                    })}
                                />
                                <span className="cell-sub">
                                    {productId
                                        ? `${available} available · ${money(priceFor(productId))}`
                                        : ""}
                                </span>
                                <button
                                    type="button"
                                    className="btn btn-secondary btn-sm"
                                    disabled={fields.fields.length === 1}
                                    onClick={() => fields.remove(index)}
                                >
                                    Remove
                                </button>
                                {form.formState.errors.items?.[index] && (
                                    <small className="field-error line-error">
                                        {form.formState.errors.items[index]?.productId?.message ??
                                            form.formState.errors.items[index]?.quantity?.message}
                                    </small>
                                )}
                            </div>
                        );
                    })}
                    {(itemsError?.root?.message ?? itemsError?.message) && (
                        <small className="field-error">
                            {itemsError?.root?.message ?? itemsError?.message}
                        </small>
                    )}
                </div>
                <label className="form-field">
                    Notes
                    <textarea
                        className="text-input"
                        rows={2}
                        maxLength={500}
                        {...form.register("notes")}
                    />
                </label>
                <div className="cart-total">
                    <span>New total</span>
                    <strong>{money(total)}</strong>
                </div>
                <div className="form-actions">
                    <Link className="btn btn-secondary" to={`/orders/${id}`}>
                        Cancel
                    </Link>
                    <button className="btn btn-primary" disabled={save.isPending} type="submit">
                        {save.isPending ? "Saving…" : "Save changes"}
                    </button>
                </div>
            </form>
        </section>
    );
}
