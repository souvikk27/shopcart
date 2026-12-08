import path from "node:path";
import { fileURLToPath } from "node:url";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import { defineConfig } from "vite";

const root = path.dirname(fileURLToPath(import.meta.url));

export default defineConfig({
    plugins: [react(), tailwindcss()],
    resolve: { alias: { "@": path.resolve(root, "./src") } },
    server: {
        port: 5173,
        proxy: {
            "/api": { target: "http://localhost:5000", changeOrigin: true },
            "/hubs": { target: "http://localhost:5000", changeOrigin: true, ws: true },
        },
    },
});
