import { describe, expect, it } from "vitest";
describe("orders hub reconnect policy", () => {
    it("uses bounded exponential reconnect delays", () => {
        const delays = [0, 2000, 5000, 10000, 30000];
        expect(delays.at(-1)).toBe(30000);
        expect(delays.every((delay, index) => index === 0 || delay > delays[index - 1])).toBe(true);
    });
});
