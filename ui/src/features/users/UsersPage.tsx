import { zodResolver } from "@hookform/resolvers/zod";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Plus, RefreshCw, Search } from "lucide-react";
import { useCallback, useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { Link, useSearchParams } from "react-router-dom";
import { z } from "zod";
import { queryKeys } from "@/api/queryKeys";
import {
    createUser,
    deleteUser,
    listUsers,
    updateUser,
    type Role,
    type OrderActivityFilter,
    type UserDto,
    type UserListParams,
    type UserStatusFilter,
} from "@/api/users";
import { useAuth } from "@/features/auth/auth";
import { Modal } from "@/shared/components/Modal";
import { Pager } from "@/shared/components/Pager";
import { dateTime, money, problemMessage } from "@/shared/format";

const roleSchema = z.enum(["Admin", "Customer"]);
const createSchema = z.object({
    userName: z
        .string()
        .trim()
        .min(1, "User name is required")
        .max(64)
        .regex(/^[A-Za-z0-9._-]+$/, "Letters, digits, '.', '_' and '-' only"),
    email: z.email("Enter a valid email"),
    password: z
        .string()
        .min(8, "At least 8 characters")
        .regex(/[0-9]/, "Include a digit")
        .regex(/[A-Z]/, "Include an uppercase letter")
        .regex(/[a-z]/, "Include a lowercase letter"),
    role: roleSchema,
});
const updateSchema = z.object({
    email: z.email("Enter a valid email"),
    role: roleSchema,
    isActive: z.boolean(),
});

const roleFilters: { label: string; value: Role | null }[] = [
    { label: "All", value: null },
    { label: "Customers", value: "Customer" },
    { label: "Admins", value: "Admin" },
];
const statusFilters: { label: string; value: UserStatusFilter | "" }[] = [
    { label: "Any status", value: "" },
    { label: "Active", value: "Active" },
    { label: "Deactivated", value: "Inactive" },
];
const activityFilters: { label: string; value: OrderActivityFilter | "" }[] = [
    { label: "Any order activity", value: "" },
    { label: "Has orders", value: "HasOrders" },
    { label: "Has pending orders", value: "HasPending" },
    { label: "Never ordered", value: "NoOrders" },
];

function parseParams(searchParams: URLSearchParams): UserListParams {
    const role = searchParams.get("role");
    const status = searchParams.get("status");
    const activity = searchParams.get("activity");
    return {
        page: Math.max(1, Number(searchParams.get("page") ?? 1) || 1),
        pageSize: Math.max(1, Number(searchParams.get("pageSize") ?? 20) || 20),
        search: searchParams.get("search") ?? "",
        role: role === "Admin" || role === "Customer" ? role : null,
        status: status === "Active" || status === "Inactive" ? status : null,
        activity:
            activity === "HasOrders" || activity === "HasPending" || activity === "NoOrders"
                ? activity
                : null,
        sort: searchParams.get("sort") ?? "name",
        order: searchParams.get("order") === "desc" ? "desc" : "asc",
    };
}

export function UsersPage() {
    const client = useQueryClient();
    const { user: me } = useAuth();
    const [searchParams, setSearchParams] = useSearchParams();
    const params = parseParams(searchParams);
    const [search, setSearch] = useState(params.search);
    const [editing, setEditing] = useState<UserDto | "new" | null>(null);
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

    const apiParams = { ...params, search: params.search.trim() };
    const query = useQuery({
        queryKey: queryKeys.users.list(apiParams),
        queryFn: ({ signal }) => listUsers(apiParams, signal),
        placeholderData: keepPreviousData,
    });
    const remove = useMutation<void, Error, UserDto>({
        mutationFn: (user) => deleteUser(user.id),
        onSettled: () => void client.invalidateQueries({ queryKey: queryKeys.users.all }),
    });

    const total = query.data?.totalCount ?? 0;
    const filtered = Boolean(params.search || params.role || params.status || params.activity);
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
    // Text columns start A-Z; number and date columns start with the largest or most recent first.
    const sortBy = (column: string) => {
        const textColumn = column === "name" || column === "email";
        const nextOrder =
            params.sort === column
                ? params.order === "asc"
                    ? "desc"
                    : "asc"
                : textColumn
                  ? "asc"
                  : "desc";
        setSearchParams((current) => {
            current.set("sort", column);
            current.set("order", nextOrder);
            current.set("page", "1");
            return current;
        });
    };
    const sortMark = (column: string) =>
        params.sort === column ? (params.order === "asc" ? " ↑" : " ↓") : "";
    const sortHeader = (column: string, label: string) => (
        <button className="th-sort" onClick={() => sortBy(column)}>
            {label}
            {sortMark(column)}
        </button>
    );
    const clearFilters = () => {
        setSearch("");
        setSearchParams(new URLSearchParams());
    };

    return (
        <section>
            <div className="crumbs">
                Admin / <span>Users</span>
            </div>
            <div className="page-head">
                <div>
                    <h1>Users</h1>
                    <p className="page-sub">
                        Users with order history are deactivated rather than deleted, so their
                        orders stay intact.
                    </p>
                </div>
                <button className="btn btn-primary btn-sm" onClick={() => setEditing("new")}>
                    <Plus size={16} /> New user
                </button>
            </div>
            <div className="filter-tabs" role="tablist" aria-label="Filter by role">
                {roleFilters.map((filter) => (
                    <button
                        key={filter.label}
                        role="tab"
                        aria-selected={params.role === filter.value}
                        className={params.role === filter.value ? "is-active" : ""}
                        onClick={() => update("role", filter.value ?? "")}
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
                        placeholder="Search name or email..."
                        aria-label="Search users"
                    />
                </label>
                <select
                    className="text-input compact-select"
                    value={params.status ?? ""}
                    onChange={(event) => update("status", event.target.value)}
                    aria-label="Filter by status"
                >
                    {statusFilters.map((filter) => (
                        <option key={filter.label} value={filter.value}>
                            {filter.label}
                        </option>
                    ))}
                </select>
                <select
                    className="text-input compact-select"
                    value={params.activity ?? ""}
                    onChange={(event) => update("activity", event.target.value)}
                    aria-label="Filter by order activity"
                >
                    {activityFilters.map((filter) => (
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
                <div className="card on-canvas table-state">Loading users…</div>
            ) : query.isError ? (
                <div className="card on-canvas table-state">
                    <strong>Users could not be loaded.</strong>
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
                    <strong>No users found.</strong>
                    {filtered && (
                        <button className="btn btn-secondary btn-sm" onClick={clearFilters}>
                            Clear search and filters
                        </button>
                    )}
                </div>
            ) : (
                <>
                    <div className="table-wrap">
                        <table className="data">
                            <thead>
                                <tr>
                                    <th>{sortHeader("name", "User")}</th>
                                    <th>Role</th>
                                    <th>{sortHeader("orders", "Orders")}</th>
                                    <th>Pending</th>
                                    <th>{sortHeader("spent", "Spent")}</th>
                                    <th>{sortHeader("lastOrder", "Last order")}</th>
                                    <th>{sortHeader("created", "Joined")}</th>
                                    <th>Status</th>
                                    <th aria-label="Actions" />
                                </tr>
                            </thead>
                            <tbody>
                                {query.data.items.map((user) => (
                                    <tr key={user.id}>
                                        <td>
                                            <span className="cell-strong">{user.userName}</span>
                                            <span className="cell-sub">{user.email}</span>
                                        </td>
                                        <td>{user.roles.join(", ")}</td>
                                        <td>
                                            {user.orderCount > 0 ? (
                                                <Link
                                                    to={`/orders?search=${encodeURIComponent(user.userName)}`}
                                                >
                                                    {user.orderCount}
                                                </Link>
                                            ) : (
                                                0
                                            )}
                                        </td>
                                        <td>{user.pendingOrderCount}</td>
                                        <td>{money(user.totalSpent)}</td>
                                        <td>{dateTime(user.lastOrderAtUtc)}</td>
                                        <td>{dateTime(user.createdAtUtc)}</td>
                                        <td>
                                            <span
                                                className={`badge ${user.isActive ? "mint" : "coral"}`}
                                            >
                                                {user.isActive ? "Active" : "Deactivated"}
                                            </span>
                                        </td>
                                        <td className="row-actions">
                                            <button
                                                className="btn btn-secondary btn-sm"
                                                onClick={() => setEditing(user)}
                                            >
                                                Edit
                                            </button>
                                            <button
                                                className="btn btn-secondary btn-sm"
                                                disabled={
                                                    remove.isPending || user.id === me?.userId
                                                }
                                                title={
                                                    user.orderCount > 0
                                                        ? "Has orders: deactivate instead"
                                                        : undefined
                                                }
                                                onClick={() => {
                                                    if (
                                                        window.confirm(
                                                            `Delete ${user.userName}? This cannot be undone.`,
                                                        )
                                                    )
                                                        remove.mutate(user);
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
                        itemLabel="user"
                        onPageChange={goToPage}
                    />
                </>
            )}
            {editing === "new" && <CreateUserModal onClose={() => setEditing(null)} />}
            {editing && editing !== "new" && (
                <EditUserModal
                    user={editing}
                    isSelf={editing.id === me?.userId}
                    onClose={() => setEditing(null)}
                />
            )}
        </section>
    );
}

function CreateUserModal({ onClose }: { onClose: () => void }) {
    const client = useQueryClient();
    const form = useForm<z.infer<typeof createSchema>>({
        resolver: zodResolver(createSchema),
        defaultValues: { userName: "", email: "", password: "", role: "Customer" },
    });
    const save = useMutation({
        mutationFn: createUser,
        onSuccess: () => {
            void client.invalidateQueries({ queryKey: queryKeys.users.all });
            onClose();
        },
    });
    const errors = form.formState.errors;
    return (
        <Modal title="New user" onClose={onClose}>
            <form
                className="order-form"
                onSubmit={form.handleSubmit((values) => save.mutate(values))}
            >
                {save.isError && <div className="error-banner">{problemMessage(save.error)}</div>}
                <div className="form-row">
                    <label className="form-field">
                        User name
                        <input
                            className="text-input"
                            autoComplete="off"
                            {...form.register("userName")}
                        />
                        {errors.userName && (
                            <small className="field-error">{errors.userName.message}</small>
                        )}
                    </label>
                    <label className="form-field">
                        Role
                        <select className="text-input" {...form.register("role")}>
                            <option value="Customer">Customer</option>
                            <option value="Admin">Admin</option>
                        </select>
                    </label>
                </div>
                <label className="form-field">
                    Email
                    <input className="text-input" type="email" {...form.register("email")} />
                    {errors.email && <small className="field-error">{errors.email.message}</small>}
                </label>
                <label className="form-field">
                    Initial password
                    <input
                        className="text-input"
                        type="password"
                        autoComplete="new-password"
                        {...form.register("password")}
                    />
                    {errors.password && (
                        <small className="field-error">{errors.password.message}</small>
                    )}
                </label>
                <div className="form-actions">
                    <button type="button" className="btn btn-secondary" onClick={onClose}>
                        Cancel
                    </button>
                    <button className="btn btn-primary" disabled={save.isPending}>
                        {save.isPending ? "Creating…" : "Create user"}
                    </button>
                </div>
            </form>
        </Modal>
    );
}

function EditUserModal({
    user,
    isSelf,
    onClose,
}: {
    user: UserDto;
    isSelf: boolean;
    onClose: () => void;
}) {
    const client = useQueryClient();
    const form = useForm<z.infer<typeof updateSchema>>({
        resolver: zodResolver(updateSchema),
        defaultValues: {
            email: user.email ?? "",
            role: user.roles.includes("Admin") ? "Admin" : "Customer",
            isActive: user.isActive,
        },
    });
    const save = useMutation({
        mutationFn: (values: z.infer<typeof updateSchema>) => updateUser(user.id, values),
        onSuccess: () => {
            void client.invalidateQueries({ queryKey: queryKeys.users.all });
            onClose();
        },
    });
    return (
        <Modal title={`Edit ${user.userName}`} onClose={onClose}>
            <form
                className="order-form"
                onSubmit={form.handleSubmit((values) => save.mutate(values))}
            >
                {save.isError && <div className="error-banner">{problemMessage(save.error)}</div>}
                <label className="form-field">
                    Email
                    <input className="text-input" type="email" {...form.register("email")} />
                    {form.formState.errors.email && (
                        <small className="field-error">{form.formState.errors.email.message}</small>
                    )}
                </label>
                <label className="form-field">
                    Role
                    <select className="text-input" disabled={isSelf} {...form.register("role")}>
                        <option value="Customer">Customer</option>
                        <option value="Admin">Admin</option>
                    </select>
                </label>
                <label className="checkbox-field">
                    <input type="checkbox" disabled={isSelf} {...form.register("isActive")} />{" "}
                    Active (can sign in)
                </label>
                <p className="card-note">
                    Changing the role or deactivating signs the user out within 15 minutes, when
                    their access token expires.
                </p>
                <div className="form-actions">
                    <button type="button" className="btn btn-secondary" onClick={onClose}>
                        Cancel
                    </button>
                    <button className="btn btn-primary" disabled={save.isPending}>
                        {save.isPending ? "Saving…" : "Save changes"}
                    </button>
                </div>
            </form>
        </Modal>
    );
}
