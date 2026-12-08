import { zodResolver } from "@hookform/resolvers/zod";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Plus, RefreshCw, Search } from "lucide-react";
import { useCallback, useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { useSearchParams } from "react-router-dom";
import { Pager } from "@/shared/components/Pager";
import type { z } from "zod";
import { ApiError } from "@/api/client";
import {
    createProduct,
    deleteProduct,
    listProducts,
    updateProduct,
    type ProductDto,
    type ProductListParams,
    type ProductStatusFilter,
    type StockFilter,
} from "@/api/products";
import { queryKeys } from "@/api/queryKeys";
import { Modal } from "@/shared/components/Modal";
import { productSchema } from "./schema";
import { errorCode, money, problemMessage } from "@/shared/format";

type ProductForm = z.infer<typeof productSchema>;

const statusFilters: { label: string; value: ProductStatusFilter | null }[] = [
    { label: "All", value: null },
    { label: "Active", value: "Active" },
    { label: "Inactive", value: "Inactive" },
];
const stockFilters: { label: string; value: StockFilter | "" }[] = [
    { label: "Any stock", value: "" },
    { label: "In stock", value: "InStock" },
    { label: "Low stock (1-5)", value: "Low" },
    { label: "Sold out", value: "SoldOut" },
];

type ProductPageParams = Required<Omit<ProductListParams, "includeInactive" | "direction">> & {
    order: "asc" | "desc";
};

function parseParams(searchParams: URLSearchParams): ProductPageParams {
    const status = searchParams.get("status");
    const stock = searchParams.get("stock");
    return {
        page: Math.max(1, Number(searchParams.get("page") ?? 1) || 1),
        pageSize: Math.max(1, Number(searchParams.get("pageSize") ?? 20) || 20),
        sort: searchParams.get("sort") ?? "name",
        order: searchParams.get("order") === "desc" ? "desc" : "asc",
        search: searchParams.get("search") ?? "",
        status: status === "Active" || status === "Inactive" ? status : null,
        stock: stock === "InStock" || stock === "Low" || stock === "SoldOut" ? stock : null,
    };
}

export function ProductsPage() {
    const client = useQueryClient();
    const [searchParams, setSearchParams] = useSearchParams();
    const params = parseParams(searchParams);
    const [search, setSearch] = useState(params.search);
    const [editing, setEditing] = useState<ProductDto | "new" | null>(null);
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

    const apiParams: ProductListParams = {
        ...params,
        search: params.search.trim(),
        direction: params.order,
        includeInactive: true,
    };
    const query = useQuery({
        queryKey: queryKeys.products.list({ ...apiParams, scope: "admin" }),
        queryFn: ({ signal }) => listProducts(apiParams, signal),
        placeholderData: keepPreviousData,
    });
    const remove = useMutation<void, Error, ProductDto>({
        mutationFn: (product) => deleteProduct(product.id, product.eTag),
        onSettled: () => {
            void client.invalidateQueries({ queryKey: queryKeys.products.all });
            void client.invalidateQueries({ queryKey: queryKeys.dashboard });
        },
    });

    const total = query.data?.totalCount ?? 0;
    const filtered = Boolean(params.search || params.status || params.stock);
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
        const nextOrder = params.sort === column && params.order === "asc" ? "desc" : "asc";
        setSearchParams((current) => {
            current.set("sort", column);
            current.set("order", nextOrder);
            return current;
        });
    };
    const sortMark = (column: string) =>
        params.sort === column ? (params.order === "asc" ? " ↑" : " ↓") : "";
    const clearFilters = () => {
        setSearch("");
        setSearchParams(new URLSearchParams());
    };

    return (
        <section>
            <div className="crumbs">
                Admin / <span>Products</span>
            </div>
            <div className="page-head">
                <div>
                    <h1>Products</h1>
                    <p className="page-sub">
                        Stock shown is what is still available; pending orders have already reserved
                        theirs.
                    </p>
                </div>
                <button className="btn btn-primary btn-sm" onClick={() => setEditing("new")}>
                    <Plus size={16} /> New product
                </button>
            </div>
            <div className="filter-tabs" role="tablist" aria-label="Filter by status">
                {statusFilters.map((filter) => (
                    <button
                        key={filter.label}
                        role="tab"
                        aria-selected={params.status === filter.value}
                        className={params.status === filter.value ? "is-active" : ""}
                        onClick={() => update("status", filter.value ?? "")}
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
                        placeholder="Search name, SKU or description..."
                        aria-label="Search products"
                    />
                </label>
                <select
                    className="text-input compact-select"
                    value={params.stock ?? ""}
                    onChange={(event) => update("stock", event.target.value)}
                    aria-label="Filter by stock"
                >
                    {stockFilters.map((filter) => (
                        <option key={filter.label} value={filter.value}>
                            {filter.label}
                        </option>
                    ))}
                </select>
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
            {remove.isError && (
                <div className="card on-canvas form-alert" role="alert">
                    {problemMessage(remove.error)}
                </div>
            )}
            {query.isPending ? (
                <div className="card on-canvas table-state">Loading products…</div>
            ) : query.isError ? (
                <div className="card on-canvas table-state">
                    <strong>Products could not be loaded.</strong>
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
                    <strong>No products found.</strong>
                    {filtered ? (
                        <button className="btn btn-secondary btn-sm" onClick={clearFilters}>
                            Clear search and filters
                        </button>
                    ) : (
                        <p className="card-note">Create the first product to start selling.</p>
                    )}
                </div>
            ) : (
                <>
                    <div className="table-wrap">
                        <table className="data">
                            <thead>
                                <tr>
                                    <th>
                                        <button className="th-sort" onClick={() => sortBy("name")}>
                                            Product{sortMark("name")}
                                        </button>
                                    </th>
                                    <th>
                                        <button className="th-sort" onClick={() => sortBy("sku")}>
                                            SKU{sortMark("sku")}
                                        </button>
                                    </th>
                                    <th>
                                        <button className="th-sort" onClick={() => sortBy("price")}>
                                            Price{sortMark("price")}
                                        </button>
                                    </th>
                                    <th>
                                        <button className="th-sort" onClick={() => sortBy("stock")}>
                                            Available{sortMark("stock")}
                                        </button>
                                    </th>
                                    <th>Reserved</th>
                                    <th>Sold</th>
                                    <th>Status</th>
                                    <th aria-label="Actions" />
                                </tr>
                            </thead>
                            <tbody>
                                {query.data.items.map((product) => (
                                    <tr key={product.id}>
                                        <td>
                                            <span className="cell-strong">{product.name}</span>
                                            <span className="cell-sub">{product.description}</span>
                                        </td>
                                        <td>
                                            <code>{product.sku}</code>
                                        </td>
                                        <td>{money(product.price)}</td>
                                        <td>
                                            <span
                                                className={
                                                    product.stockQuantity === 0
                                                        ? "text-danger"
                                                        : product.stockQuantity <= 5
                                                          ? "text-warn"
                                                          : undefined
                                                }
                                            >
                                                {product.stockQuantity === 0
                                                    ? "Sold out"
                                                    : product.stockQuantity}
                                            </span>
                                        </td>
                                        <td>{product.reservedUnits}</td>
                                        <td>{product.unitsSold}</td>
                                        <td>
                                            <span
                                                className={`badge ${product.isActive ? "mint" : ""}`}
                                            >
                                                {product.isActive ? "Active" : "Inactive"}
                                            </span>
                                        </td>
                                        <td className="row-actions">
                                            <button
                                                className="btn btn-secondary btn-sm"
                                                onClick={() => setEditing(product)}
                                            >
                                                Edit
                                            </button>
                                            <button
                                                className="btn btn-secondary btn-sm"
                                                disabled={remove.isPending}
                                                onClick={() => {
                                                    if (
                                                        window.confirm(
                                                            `Delete ${product.name}? Past orders keep their lines.`,
                                                        )
                                                    )
                                                        remove.mutate(product);
                                                }}
                                            >
                                                Delete
                                            </button>
                                        </td>
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                    <Pager
                        page={params.page}
                        pageSize={params.pageSize}
                        total={total}
                        itemLabel="product"
                        onPageChange={goToPage}
                    />
                </>
            )}
            {editing && (
                <ProductFormModal
                    product={editing === "new" ? null : editing}
                    onClose={() => setEditing(null)}
                />
            )}
        </section>
    );
}

function ProductFormModal({
    product,
    onClose,
}: {
    product: ProductDto | null;
    onClose: () => void;
}) {
    const client = useQueryClient();
    const form = useForm<ProductForm>({
        resolver: zodResolver(productSchema),
        defaultValues: product
            ? {
                  sku: product.sku,
                  name: product.name,
                  description: product.description,
                  price: product.price,
                  stockQuantity: product.stockQuantity,
                  isActive: product.isActive,
              }
            : { sku: "", name: "", description: "", price: 0, stockQuantity: 0, isActive: true },
    });
    const [current, setCurrent] = useState(product);
    const save = useMutation<ProductDto, Error, ProductForm>({
        mutationFn: (values) =>
            current ? updateProduct(current.id, values, current.eTag) : createProduct(values),
        onSuccess: () => {
            void client.invalidateQueries({ queryKey: queryKeys.products.all });
            void client.invalidateQueries({ queryKey: queryKeys.dashboard });
            onClose();
        },
    });
    const conflict = errorCode(save.error) === "concurrency_conflict";
    const errors = form.formState.errors;
    return (
        <Modal title={product ? `Edit ${product.name}` : "New product"} onClose={onClose}>
            <form
                className="order-form"
                onSubmit={form.handleSubmit((values) => save.mutate(values))}
            >
                {save.isError && (
                    <div className="error-banner" role="alert">
                        {conflict ? (
                            <>
                                Stock or details changed since you opened this (an order may have
                                been placed).{" "}
                                <button
                                    type="button"
                                    className="link-button"
                                    onClick={() => {
                                        const latest =
                                            save.error instanceof ApiError
                                                ? (save.error.problem.serverValues as
                                                      | ProductDto
                                                      | undefined)
                                                : undefined;
                                        if (latest) {
                                            setCurrent(latest);
                                            form.reset({
                                                ...form.getValues(),
                                                stockQuantity: latest.stockQuantity,
                                            });
                                        }
                                        save.reset();
                                    }}
                                >
                                    Use the latest stock and keep my other edits
                                </button>
                            </>
                        ) : (
                            problemMessage(save.error)
                        )}
                    </div>
                )}
                <div className="form-row">
                    <label className="form-field">
                        SKU
                        <input className="text-input" {...form.register("sku")} />
                        {errors.sku && <small className="field-error">{errors.sku.message}</small>}
                    </label>
                    <label className="form-field">
                        Name
                        <input className="text-input" {...form.register("name")} />
                        {errors.name && (
                            <small className="field-error">{errors.name.message}</small>
                        )}
                    </label>
                </div>
                <label className="form-field">
                    Description
                    <textarea className="text-input" rows={2} {...form.register("description")} />
                </label>
                <div className="form-row">
                    <label className="form-field">
                        Price
                        <input
                            className="text-input"
                            type="number"
                            step="0.01"
                            min="0"
                            {...form.register("price", { valueAsNumber: true })}
                        />
                        {errors.price && (
                            <small className="field-error">{errors.price.message}</small>
                        )}
                    </label>
                    <label className="form-field">
                        Available stock
                        <input
                            className="text-input"
                            type="number"
                            min="0"
                            {...form.register("stockQuantity", { valueAsNumber: true })}
                        />
                        {errors.stockQuantity && (
                            <small className="field-error">{errors.stockQuantity.message}</small>
                        )}
                    </label>
                </div>
                <label className="checkbox-field">
                    <input type="checkbox" {...form.register("isActive")} /> For sale (customers can
                    see and order it)
                </label>
                <div className="form-actions">
                    <button type="button" className="btn btn-secondary" onClick={onClose}>
                        Cancel
                    </button>
                    <button className="btn btn-primary" disabled={save.isPending}>
                        {save.isPending ? "Saving…" : product ? "Save changes" : "Create product"}
                    </button>
                </div>
            </form>
        </Modal>
    );
}
