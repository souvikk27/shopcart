import { ChevronLeft, ChevronRight } from "lucide-react";
import { useEffect } from "react";
import { pageItems, totalPagesFor } from "../pagination";

export function Pager({
    page,
    pageSize,
    total,
    itemLabel,
    onPageChange,
}: {
    page: number;
    pageSize: number;
    total: number;
    /** Singular noun for the summary, e.g. "order". */
    itemLabel: string;
    onPageChange: (page: number) => void;
}) {
    const totalPages = totalPagesFor(total, pageSize);

    // A URL like ?page=9 can outlive its data (filters changed, rows deleted): snap back to the last real page.
    useEffect(() => {
        if (totalPages > 0 && page > totalPages) onPageChange(totalPages);
    }, [page, totalPages, onPageChange]);

    const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
    const to = Math.min(page * pageSize, total);
    return (
        <nav className="pager" aria-label="Pagination">
            <span className="pager-info">
                {from}–{to} of {total} {itemLabel}
                {total === 1 ? "" : "s"}
            </span>
            {totalPages > 1 && (
                <div className="pager-btns">
                    <button
                        aria-label="Previous page"
                        disabled={page <= 1}
                        onClick={() => onPageChange(page - 1)}
                    >
                        <ChevronLeft size={16} />
                    </button>
                    {pageItems(page, totalPages).map((item) =>
                        typeof item === "number" ? (
                            <button
                                key={item}
                                className={item === page ? "is-active" : undefined}
                                aria-label={`Page ${item}`}
                                aria-current={item === page ? "page" : undefined}
                                onClick={() => item !== page && onPageChange(item)}
                            >
                                {item}
                            </button>
                        ) : (
                            <span key={item} className="pager-ellipsis" aria-hidden="true">
                                …
                            </span>
                        ),
                    )}
                    <button
                        aria-label="Next page"
                        disabled={page >= totalPages}
                        onClick={() => onPageChange(page + 1)}
                    >
                        <ChevronRight size={16} />
                    </button>
                </div>
            )}
        </nav>
    );
}
