import { ApiError } from "@/api/client";

const currency = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" });
export const money = (value: number) => currency.format(value);

export const dateTime = (value: string | null | undefined) =>
    value
        ? new Date(value).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" })
        : "—";

/** Turns an API failure into one readable sentence, preferring the server's business message. */
export function problemMessage(error: unknown, fallback = "Something went wrong.") {
    if (!(error instanceof ApiError)) return error instanceof Error ? error.message : fallback;
    if (error.status === 0) return "Cannot reach the API. Check that it is running.";
    if (error.status === 403)
        return error.problem.detail ?? "You do not have permission to do that.";
    if (error.status === 429)
        return `Too many requests. Try again in ${error.retryAfterSeconds ?? 10} seconds.`;
    const errors = error.problem.errors;
    if (error.problem.errorCode === "validation_failed" && Array.isArray(errors) && errors.length) {
        return errors
            .map((entry) =>
                typeof entry === "string"
                    ? entry
                    : ((entry as { errorMessage?: string }).errorMessage ?? ""),
            )
            .filter(Boolean)
            .join(" ");
    }
    if (errors && !Array.isArray(errors)) return Object.values(errors).flat().join(" ");
    return error.problem.detail ?? error.problem.title ?? fallback;
}

export const isConflict = (error: unknown) => error instanceof ApiError && error.status === 409;
export const errorCode = (error: unknown) =>
    error instanceof ApiError ? error.problem.errorCode : undefined;
