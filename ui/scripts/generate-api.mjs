import { existsSync } from "node:fs";
import { copyFile, mkdir, access, writeFile } from "node:fs/promises";
import { execFile } from "node:child_process";
import { promisify } from "node:util";
import path from "node:path";
import process from "node:process";

const exec = promisify(execFile);
const baseUrl = (process.env.VITE_API_BASE_URL ?? "http://localhost:5000").replace(/\/$/, "");
const root = process.cwd();
const output = path.join(root, "src", "api", "generated");
const snapshot = path.join(output, "openapi.snapshot.json");
const remote = path.join(output, "openapi.json");

await mkdir(output, { recursive: true });
try {
    const response = await fetch(`${baseUrl}/openapi/v1.json`);
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    await writeFile(remote, await response.text(), "utf8");
    console.log(`Downloaded OpenAPI from ${baseUrl}/openapi/v1.json`);
} catch (error) {
    if (!existsSync(snapshot))
        throw new Error(`Backend unavailable and no OpenAPI snapshot exists: ${String(error)}`);
    await copyFile(snapshot, remote);
    console.warn(
        `WARNING: backend unavailable; using committed OpenAPI snapshot (${String(error)})`,
    );
}

await access(remote);
await exec(process.platform === "win32" ? "pnpm.cmd" : "pnpm", [
    "exec",
    "openapi-ts",
    "-i",
    remote,
    "-o",
    output,
    "--client",
    "@hey-api/client-fetch",
]);
