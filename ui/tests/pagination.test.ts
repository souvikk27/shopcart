import { describe, expect, it } from "vitest";
import { pageItems, totalPagesFor } from "@/shared/pagination";

const render = (current: number, total: number) =>
    pageItems(current, total)
        .map((item) => (typeof item === "number" ? String(item) : "…"))
        .join(" ");

describe("pageItems", () => {
    it("shows every page up to 5", () => {
        expect(render(1, 1)).toBe("1");
        expect(render(2, 3)).toBe("1 2 3");
        expect(render(5, 5)).toBe("1 2 3 4 5");
    });
    it("adds an ellipsis once there are more than 5 pages", () => {
        expect(render(1, 10)).toBe("1 2 3 4 … 10");
        expect(render(3, 10)).toBe("1 2 3 4 … 10");
        expect(render(6, 10)).toBe("1 … 5 6 7 … 10");
        expect(render(8, 10)).toBe("1 … 7 8 9 10");
        expect(render(10, 10)).toBe("1 … 7 8 9 10");
    });
    it("never hides a single page behind an ellipsis", () => {
        expect(render(1, 6)).toBe("1 2 3 4 5 6");
        expect(render(4, 7)).toBe("1 2 3 4 5 6 7");
        expect(render(5, 10)).toBe("1 … 4 5 6 … 10");
    });
    it("always includes the first, last and current page", () => {
        for (let total = 1; total <= 30; total += 1)
            for (let current = 1; current <= total; current += 1) {
                const items = pageItems(current, total);
                expect(items).toContain(1);
                expect(items).toContain(total);
                expect(items).toContain(current);
                expect(items.length).toBeLessThanOrEqual(7);
            }
    });
    it("handles empty results", () => {
        expect(pageItems(1, 0)).toEqual([]);
        expect(totalPagesFor(0, 20)).toBe(0);
        expect(totalPagesFor(41, 20)).toBe(3);
    });
});
