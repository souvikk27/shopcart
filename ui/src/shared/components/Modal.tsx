import { X } from "lucide-react";
import { useEffect, useId, type ReactNode } from "react";

export function Modal({
    title,
    onClose,
    children,
    wide = false,
}: {
    title: string;
    onClose: () => void;
    children: ReactNode;
    wide?: boolean;
}) {
    const titleId = useId();
    useEffect(() => {
        const onKey = (event: KeyboardEvent) => {
            if (event.key === "Escape") onClose();
        };
        window.addEventListener("keydown", onKey);
        return () => window.removeEventListener("keydown", onKey);
    }, [onClose]);
    return (
        <div className="modal-overlay is-open" role="presentation" onMouseDown={onClose}>
            <div
                className={`modal${wide ? " order-form-modal" : ""}`}
                role="dialog"
                aria-modal="true"
                aria-labelledby={titleId}
                onMouseDown={(event) => event.stopPropagation()}
            >
                <div className="modal-head">
                    <h3 id={titleId}>{title}</h3>
                    <button className="btn-icon-circular" aria-label="Close" onClick={onClose}>
                        <X size={18} />
                    </button>
                </div>
                {children}
            </div>
        </div>
    );
}
