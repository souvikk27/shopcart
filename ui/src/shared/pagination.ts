export type PageItem = number | "ellipsis-start" | "ellipsis-end";

/**
 * Page buttons to render. Up to 5 pages: all of them. More than 5: the first and last page, the current page
 * with one neighbour on each side, and "…" for the gaps. A gap of a single page shows that page instead of
 * "…", since the ellipsis would take the same space and hide a number.
 *
 *   pageItems(1, 10) -> 1 2 3 4 … 10
 *   pageItems(6, 10) -> 1 … 5 6 7 … 10
 *   pageItems(9, 10) -> 1 … 7 8 9 10
 */
export function pageItems(current: number, totalPages: number): PageItem[] {
    if (totalPages <= 0) return [];
    if (totalPages <= 5) return Array.from({ length: totalPages }, (_, index) => index + 1);

    const page = Math.min(Math.max(current, 1), totalPages);
    // Near an edge, show the first or last four pages so the row keeps a steady width.
    const start = page <= 3 ? 2 : page >= totalPages - 2 ? totalPages - 3 : page - 1;
    const end = page <= 3 ? 4 : page >= totalPages - 2 ? totalPages - 1 : page + 1;

    const items: PageItem[] = [1];
    if (start === 3) items.push(2);
    else if (start > 3) items.push("ellipsis-start");
    for (let number = start; number <= end; number += 1) items.push(number);
    if (end === totalPages - 2) items.push(totalPages - 1);
    else if (end < totalPages - 2) items.push("ellipsis-end");
    items.push(totalPages);
    return items;
}

export const totalPagesFor = (total: number, pageSize: number) =>
    pageSize > 0 ? Math.ceil(total / pageSize) : 0;
